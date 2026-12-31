using Python.Runtime;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RevitPythonServer;

/// <summary>
/// Persistent outbound <see cref="ClientWebSocket"/> relay connecting a Revit workstation
/// to a central <c>revit_rpc.hub.RevitHub</c> endpoint without opening inbound ports.
/// </summary>
internal sealed class HubWebSocketClient : IDisposable
{
    private const int ChunkThresholdBytes = 262_144; // 256 KiB per WebSocket text frame
    private const int MaxReassembledBytes = 128 * 1024 * 1024; // 128 MiB cap
    private const int MaxConcurrentTransfers = 16;

    private readonly PolicyConfig _policy;
    private readonly ResolvedUserIdentity _identity;
    private readonly string _sessionId = Guid.NewGuid().ToString("D");
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly CancellationTokenSource _cts = new();
    private readonly object _debounceLock = new();
    private readonly Random _rng = new();

    private CancellationTokenSource? _debounceCts;
    private ClientWebSocket? _activeSocket;
    private Task? _loopTask;
    private bool _disposed;

    public HubWebSocketClient(PolicyConfig policy, ResolvedUserIdentity identity)
    {
        _policy = policy;
        _identity = identity;
    }

    public void Start()
    {
        if (!_policy.Hub.IsConfigured || _loopTask != null)
        {
            return;
        }

        _loopTask = Task.Run(() => RunLoopAsync(_cts.Token));
    }

    public void NotifyStateChanged()
    {
        if (_disposed || _cts.IsCancellationRequested)
        {
            return;
        }

        CancellationTokenSource nextCts;
        lock (_debounceLock)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            nextCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            _debounceCts = nextCts;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(250, nextCts.Token).ConfigureAwait(false);
                var ws = _activeSocket;
                if (ws != null && ws.State == WebSocketState.Open)
                {
                    await SendSessionStateAsync(ws, _cts.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.Warning("Non-fatal error pushing updated session_state to RevitHub.", ex);
            }
        });
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        string hubUrl = _policy.Hub.Url!.Trim();
        int attempt = 0;

        while (!ct.IsCancellationRequested)
        {
            DateTimeOffset connectedSince = DateTimeOffset.MinValue;
            using var ws = new ClientWebSocket();
            try
            {
                string? token = await ResolveBearerTokenAsync(ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(token))
                {
                    ws.Options.SetRequestHeader("Authorization", $"Bearer {token}");
                }
                ws.Options.SetRequestHeader("X-Revit-RPC-Protocol", "1");
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(_policy.Hub.PingIntervalSeconds);

                await ws.ConnectAsync(new Uri(hubUrl), ct).ConfigureAwait(false);
                connectedSince = DateTimeOffset.UtcNow;
                _activeSocket = ws;

                Logger.Info($"Connected to RevitHub at '{hubUrl}' as '{_identity.UserEmail}' on '{_identity.MachineName}' (session={_sessionId}).");
                await SendSessionStateAsync(ws, ct).ConfigureAwait(false);

                await ReceiveLoopAsync(ws, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Logger.Warning($"RevitHub WebSocket connection '{hubUrl}' interrupted (attempt {attempt + 1}).", ex);
            }
            finally
            {
                if (ReferenceEquals(_activeSocket, ws))
                {
                    _activeSocket = null;
                }
            }

            if (ct.IsCancellationRequested)
            {
                break;
            }

            if (connectedSince != DateTimeOffset.MinValue
                && (DateTimeOffset.UtcNow - connectedSince).TotalSeconds >= 10.0)
            {
                attempt = 0;
            }
            else
            {
                attempt++;
            }

            double baseDelay = Math.Min(_policy.Hub.ReconnectMaxSeconds, Math.Pow(2, Math.Min(attempt, 6)));
            double jitterFactor;
            lock (_rng)
            {
                jitterFactor = 0.75 + (_rng.NextDouble() * 0.5);
            }

            var delay = TimeSpan.FromSeconds(Math.Max(0.5, baseDelay * jitterFactor));
            try
            {
                await Task.Delay(delay, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        var reassembler = new InboundChunkReassembler();
        using var messageStream = new MemoryStream();

        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            messageStream.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    try
                    {
                        await ws.CloseOutputAsync(
                            WebSocketCloseStatus.NormalClosure,
                            "Closing",
                            ct).ConfigureAwait(false);
                    }
                    catch
                    {
                    }
                    return;
                }

                if (result.Count > 0)
                {
                    messageStream.Write(buffer, 0, result.Count);
                    if (messageStream.Length > MaxReassembledBytes)
                    {
                        throw new InvalidDataException("Inbound WebSocket frame exceeded 128 MiB limit.");
                    }
                }
            }
            while (!result.EndOfMessage);

            if (result.MessageType != WebSocketMessageType.Text || messageStream.Length == 0)
            {
                continue;
            }

            string rawJson = Encoding.UTF8.GetString(messageStream.GetBuffer(), 0, (int)messageStream.Length);
            var frame = JsonLite.ParseObject(rawJson);
            string? frameType = frame.TryGetValue("type", out var tObj) ? Convert.ToString(tObj, CultureInfo.InvariantCulture) : null;

            if (string.Equals(frameType, "chunk", StringComparison.Ordinal))
            {
                var assembled = reassembler.FeedChunk(frame);
                if (assembled == null)
                {
                    continue;
                }

                frame = assembled;
                frameType = frame.TryGetValue("type", out var innerTObj)
                    ? Convert.ToString(innerTObj, CultureInfo.InvariantCulture)
                    : null;
            }

            if (string.Equals(frameType, "cancel", StringComparison.Ordinal))
            {
                string? cancelId = frame.TryGetValue("id", out var idObj)
                    ? Convert.ToString(idObj, CultureInfo.InvariantCulture)
                    : null;
                if (!string.IsNullOrWhiteSpace(cancelId))
                {
                    _ = Task.Run(() => HandleCancelFrame(cancelId!));
                }
            }
            else if (string.Equals(frameType, "request", StringComparison.Ordinal))
            {
                _ = Task.Run(() => HandleRequestFrameAsync(ws, frame, ct), ct);
            }
        }
    }

    private static void HandleCancelFrame(string requestId)
    {
        if (!Python.IsInitialized)
        {
            return;
        }

        try
        {
            using (Py.GIL())
            {
                using dynamic serverMod = Py.Import("revit_rpc.server");
                serverMod.cancel_job(requestId);
            }
        }
        catch (Exception ex)
        {
            Logger.Warning($"Error cancelling queued job '{requestId}'.", ex);
        }
    }

    private async Task HandleRequestFrameAsync(
        ClientWebSocket ws,
        Dictionary<string, object?> frame,
        CancellationToken ct)
    {
        string reqId = frame.TryGetValue("id", out var idVal)
            ? (Convert.ToString(idVal, CultureInfo.InvariantCulture) ?? string.Empty)
            : string.Empty;
        string op = frame.TryGetValue("op", out var opVal)
            ? (Convert.ToString(opVal, CultureInfo.InvariantCulture) ?? string.Empty)
            : string.Empty;

        var payloadDict = frame.TryGetValue("payload", out var pVal) && pVal is Dictionary<string, object?> sub
            ? sub
            : new Dictionary<string, object?>(StringComparer.Ordinal);
        if (!payloadDict.ContainsKey("job_id") && !string.IsNullOrEmpty(reqId))
        {
            payloadDict["job_id"] = reqId;
        }

        bool wantStream = payloadDict.TryGetValue("stream", out var sVal) && sVal is true;
        string payloadJson = JsonLite.Serialize(payloadDict);
        string responseEnvelopeJson;

        try
        {
            responseEnvelopeJson = ExecutePythonRpcRequest(ws, reqId, op, payloadJson, wantStream, ct);
        }
        catch (Exception ex)
        {
            var errPayload = new Dictionary<string, object?>
            {
                ["status"] = "error",
                ["error"] = ex.Message,
                ["error_type"] = ex.GetType().Name,
                ["traceback"] = string.Empty,
                ["stdout"] = string.Empty,
                ["stderr"] = string.Empty,
            };
            responseEnvelopeJson = JsonLite.Serialize(new Dictionary<string, object?>
            {
                ["type"] = "response",
                ["id"] = reqId,
                ["status"] = 200,
                ["payload"] = errPayload,
            });
        }

        if (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            await SendJsonTextAsync(ws, responseEnvelopeJson, ct).ConfigureAwait(false);
        }
    }

    private string ExecutePythonRpcRequest(
        ClientWebSocket ws,
        string reqId,
        string op,
        string payloadJson,
        bool wantStream,
        CancellationToken ct)
    {
        using (Py.GIL())
        {
            using dynamic pyJson = Py.Import("json");
            using dynamic serverMod = Py.Import("revit_rpc.server");
            using PyObject pyPayload = pyJson.loads(payloadJson);

            Action<PyObject>? streamCallback = null;
            if (wantStream)
            {
                streamCallback = evtObj =>
                {
                    try
                    {
                        string evtJson = (string)pyJson.dumps(evtObj);
                        var parsedEvt = JsonLite.ParseObject(evtJson);
                        var eventFrame = new Dictionary<string, object?>
                        {
                            ["type"] = "event",
                            ["id"] = reqId,
                            ["event"] = parsedEvt.TryGetValue("event", out var ek) ? ek : "stdout",
                            ["data"] = parsedEvt.TryGetValue("data", out var ed) ? ed : string.Empty,
                        };
                        string outText = JsonLite.Serialize(eventFrame);
                        if (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
                        {
                            _ = SendJsonTextAsync(ws, outText, ct);
                        }
                    }
                    catch
                    {
                    }
                };
            }

            using PyObject pyResp = streamCallback != null
                ? serverMod.dispatch_rpc_request(op, pyPayload, "hub", null, (object)streamCallback)
                : serverMod.dispatch_rpc_request(op, pyPayload, "hub");

            using var wrapper = new PyDict();
            using var pyType = new PyString("response");
            using var pyId = new PyString(reqId);
            using var pyStatus = 200.ToPython();
            wrapper["type"] = pyType;
            wrapper["id"] = pyId;
            wrapper["status"] = pyStatus;
            wrapper["payload"] = pyResp;
            return (string)pyJson.dumps(wrapper);
        }
    }

    private async Task SendSessionStateAsync(ClientWebSocket ws, CancellationToken ct)
    {
        if (!Python.IsInitialized)
        {
            return;
        }

        string stateJson;
        using (Py.GIL())
        {
            using dynamic pyJson = Py.Import("json");
            using dynamic serverMod = Py.Import("revit_rpc.server");
            using var extra = new PyDict();
            using var pySessId = new PyString(_sessionId);
            using var pyEmail = new PyString(_identity.UserEmail);
            using var pyWinUser = new PyString(_identity.WindowsUser);
            using var pyMachine = new PyString(_identity.MachineName);
            using var pyMachineId = new PyString(_identity.MachineId);
            extra["session_id"] = pySessId;
            extra["user_email"] = pyEmail;
            extra["windows_user"] = pyWinUser;
            extra["machine"] = pyMachine;
            extra["machine_id"] = pyMachineId;

            using PyObject snapshot = serverMod.get_session_state_snapshot(extra);
            stateJson = (string)pyJson.dumps(snapshot);
        }

        await SendJsonTextAsync(ws, stateJson, ct).ConfigureAwait(false);
    }

    private async Task SendJsonTextAsync(ClientWebSocket ws, string jsonText, CancellationToken ct)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(jsonText);
        await _sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (ws.State != WebSocketState.Open)
            {
                return;
            }

            if (utf8.Length <= ChunkThresholdBytes)
            {
                await ws.SendAsync(
                    new ArraySegment<byte>(utf8, 0, utf8.Length),
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    ct).ConfigureAwait(false);
                return;
            }

            int rawSliceSize = Math.Max(1024, ((ChunkThresholdBytes * 3) / 4) - 256);
            int totalChunks = (utf8.Length + rawSliceSize - 1) / rawSliceSize;
            string transferId = "tr_" + Guid.NewGuid().ToString("N").Substring(0, 16);

            for (int i = 0; i < totalChunks; i++)
            {
                int offset = i * rawSliceSize;
                int count = Math.Min(rawSliceSize, utf8.Length - offset);
                string b64 = Convert.ToBase64String(utf8, offset, count);

                string chunkJson = JsonLite.Serialize(new Dictionary<string, object?>
                {
                    ["type"] = "chunk",
                    ["transfer_id"] = transferId,
                    ["index"] = i,
                    ["total"] = totalChunks,
                    ["data_b64"] = b64,
                });

                byte[] chunkBytes = Encoding.UTF8.GetBytes(chunkJson);
                await ws.SendAsync(
                    new ArraySegment<byte>(chunkBytes, 0, chunkBytes.Length),
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    ct).ConfigureAwait(false);
            }
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task<string?> ResolveBearerTokenAsync(CancellationToken ct)
    {
        var cmd = _policy.Hub.TokenCommand;
        if (!string.IsNullOrWhiteSpace(cmd))
        {
            try
            {
                bool isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
                var psi = new ProcessStartInfo
                {
                    FileName = isWindows ? "cmd.exe" : "/bin/sh",
                    Arguments = isWindows ? $"/c {cmd}" : $"-c \"{cmd!.Replace("\"", "\\\"")}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };

                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    var stdoutTask = proc.StandardOutput.ReadToEndAsync();
                    var completed = await Task.WhenAny(stdoutTask, Task.Delay(TimeSpan.FromSeconds(10), ct))
                        .ConfigureAwait(false);
                    if (completed == stdoutTask)
                    {
                        string output = (await stdoutTask.ConfigureAwait(false)).Trim();
                        if (proc.WaitForExit(1000) && proc.ExitCode == 0 && !string.IsNullOrEmpty(output))
                        {
                            return output;
                        }
                    }
                    else
                    {
                        try { proc.Kill(); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warning("hub.token_command failed; falling back to static hub.token if configured.", ex);
            }
        }

        return _policy.Hub.Token;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        var ws = _activeSocket;
        if (ws != null && ws.State == WebSocketState.Open)
        {
            try
            {
                using var closeCts = new CancellationTokenSource(TimeSpan.FromSeconds(1.5));
                ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Revit shutting down", closeCts.Token)
                    .GetAwaiter()
                    .GetResult();
            }
            catch
            {
            }
        }

        _cts.Cancel();
        lock (_debounceLock)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = null;
        }

        try
        {
            _loopTask?.Wait(TimeSpan.FromSeconds(1.5));
        }
        catch
        {
        }

        _cts.Dispose();
        _sendLock.Dispose();
    }

    private sealed class InboundChunkReassembler
    {
        private sealed class TransferBuffer
        {
            public TransferBuffer(int total)
            {
                Total = total;
                Parts = new Dictionary<int, byte[]>();
            }

            public int Total { get; }
            public Dictionary<int, byte[]> Parts { get; }
            public int AccumulatedBytes { get; set; }
        }

        private readonly Dictionary<string, TransferBuffer> _buffers = new(StringComparer.Ordinal);
        private readonly Queue<string> _order = new();

        public Dictionary<string, object?>? FeedChunk(Dictionary<string, object?> frame)
        {
            string transferId = frame.TryGetValue("transfer_id", out var tidObj)
                ? (Convert.ToString(tidObj, CultureInfo.InvariantCulture) ?? string.Empty)
                : string.Empty;
            int index = frame.TryGetValue("index", out var idxObj) && idxObj != null
                ? Convert.ToInt32(idxObj, CultureInfo.InvariantCulture)
                : -1;
            int total = frame.TryGetValue("total", out var totObj) && totObj != null
                ? Convert.ToInt32(totObj, CultureInfo.InvariantCulture)
                : 0;

            if (string.IsNullOrEmpty(transferId) || index < 0 || total <= 0 || index >= total)
            {
                throw new InvalidDataException("Malformed WebSocket chunk metadata.");
            }

            byte[] chunkBytes;
            if (frame.TryGetValue("data_b64", out var b64Obj) && b64Obj != null)
            {
                chunkBytes = Convert.FromBase64String(Convert.ToString(b64Obj, CultureInfo.InvariantCulture)!);
            }
            else if (frame.TryGetValue("data", out var dataObj) && dataObj != null)
            {
                chunkBytes = Encoding.UTF8.GetBytes(Convert.ToString(dataObj, CultureInfo.InvariantCulture)!);
            }
            else
            {
                throw new InvalidDataException("WebSocket chunk frame missing data_b64.");
            }

            if (!_buffers.TryGetValue(transferId, out var transfer))
            {
                while (_buffers.Count >= MaxConcurrentTransfers && _order.Count > 0)
                {
                    _buffers.Remove(_order.Dequeue());
                }

                transfer = new TransferBuffer(total);
                _buffers[transferId] = transfer;
                _order.Enqueue(transferId);
            }
            else if (transfer.Total != total)
            {
                _buffers.Remove(transferId);
                throw new InvalidDataException("Mismatched total count on WebSocket chunk stream.");
            }

            if (!transfer.Parts.ContainsKey(index))
            {
                if (transfer.AccumulatedBytes + chunkBytes.Length > MaxReassembledBytes)
                {
                    _buffers.Remove(transferId);
                    throw new InvalidDataException("Chunked WebSocket transfer exceeded 128 MiB cap.");
                }

                transfer.Parts[index] = chunkBytes;
                transfer.AccumulatedBytes += chunkBytes.Length;
            }

            if (transfer.Parts.Count < total)
            {
                return null;
            }

            _buffers.Remove(transferId);
            var combined = new byte[transfer.AccumulatedBytes];
            int pos = 0;
            for (int i = 0; i < total; i++)
            {
                var part = transfer.Parts[i];
                Buffer.BlockCopy(part, 0, combined, pos, part.Length);
                pos += part.Length;
            }

            return JsonLite.ParseObject(Encoding.UTF8.GetString(combined));
        }
    }
}
