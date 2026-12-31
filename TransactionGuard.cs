using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Python.Runtime;
using System;
using System.Collections.Generic;

namespace RevitPythonServer;

/// <summary>
/// C#-enforced outer <see cref="TransactionGroup"/> guard implementing per-call stateless
/// execution modes (<c>read</c>, <c>write</c>, <c>dry_run</c>), net element change counting,
/// non-blocking Revit warning capture, leaked inner transaction unwinding, and optional
/// <c>write_policy == "confirm"</c> user confirmation.
/// </summary>
internal static class TransactionGuard
{
    private const int MaxCapturedWarnings = 200;

    private sealed class CapturedWarning
    {
        public CapturedWarning(string description, List<long> elementIds)
        {
            Description = description;
            ElementIds = elementIds;
        }

        public string Description { get; }
        public List<long> ElementIds { get; }
    }

    public static PyObject ExecuteGuarded(
        UIApplication uiapp,
        Document? doc,
        string? mode,
        string? label,
        PyObject pyCallable,
        PolicyConfig policy,
        Func<bool> hostSafeguardChecker)
    {
        string? normMode = NormalizeMode(mode);
        if (string.Equals(normMode, "write", StringComparison.Ordinal)
            && string.Equals(policy.Security.WritePolicy, "deny", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Model write execution (mode='write') is disabled by workstation security policy (write_policy='deny').");
        }

        if (doc == null)
        {
            PyObject directResult = pyCallable.Invoke();
            return BuildOutcomePyDict(
                directResult,
                committed: false,
                rolledBackBySafeguard: false,
                addedCount: 0,
                modifiedCount: 0,
                deletedCount: 0,
                warnings: Array.Empty<CapturedWarning>());
        }

        bool armed = ResolveEffectiveSafeguardState(policy, hostSafeguardChecker);
        bool forceRollbackMode = string.Equals(normMode, "read", StringComparison.Ordinal)
                                 || string.Equals(normMode, "dry_run", StringComparison.Ordinal);
        bool mustRollback = forceRollbackMode
                            || armed
                            || string.Equals(policy.Security.WritePolicy, "deny", StringComparison.OrdinalIgnoreCase);

        string tgName = string.IsNullOrWhiteSpace(label) ? "revit-rpc call" : $"revit-rpc: {label!.Trim()}";
        var rvtApp = uiapp.Application;

        var addedIds = new HashSet<long>();
        var modifiedIds = new HashSet<long>();
        var deletedIds = new HashSet<long>();
        var capturedWarnings = new List<CapturedWarning>();

        void OnDocumentChanged(object? sender, DocumentChangedEventArgs args)
        {
            try
            {
                var changedDoc = args.GetDocument();
                if (changedDoc == null || !changedDoc.Equals(doc))
                {
                    return;
                }

                foreach (var id in args.GetAddedElementIds())
                {
                    long val = GetElementIdValue(id);
                    addedIds.Add(val);
                    deletedIds.Remove(val);
                }

                foreach (var id in args.GetModifiedElementIds())
                {
                    long val = GetElementIdValue(id);
                    if (!addedIds.Contains(val))
                    {
                        modifiedIds.Add(val);
                    }
                }

                foreach (var id in args.GetDeletedElementIds())
                {
                    long val = GetElementIdValue(id);
                    if (!addedIds.Remove(val))
                    {
                        modifiedIds.Remove(val);
                        deletedIds.Add(val);
                    }
                }
            }
            catch
            {
            }
        }

        void OnFailuresProcessing(object? sender, FailuresProcessingEventArgs args)
        {
            try
            {
                var accessor = args.GetFailuresAccessor();
                if (accessor == null || !accessor.IsValidObject || !accessor.IsActive())
                {
                    return;
                }

                var failureDoc = accessor.GetDocument();
                if (failureDoc != null && !failureDoc.Equals(doc))
                {
                    return;
                }

                if (string.Equals(normMode, "read", StringComparison.Ordinal))
                {
                    accessor.DeleteAllWarnings();
                }
                else
                {
                    var messages = accessor.GetFailureMessages();
                    if (messages != null)
                    {
                        foreach (var msg in messages)
                        {
                            if (msg == null) continue;
                            if (msg.GetSeverity() == FailureSeverity.Warning)
                            {
                                if (capturedWarnings.Count < MaxCapturedWarnings)
                                {
                                    string desc = string.Empty;
                                    try { desc = msg.GetDescriptionText() ?? string.Empty; } catch { }

                                    var elList = new List<long>();
                                    try
                                    {
                                        foreach (var eid in msg.GetFailingElementIds())
                                        {
                                            elList.Add(GetElementIdValue(eid));
                                        }
                                    }
                                    catch
                                    {
                                    }

                                    capturedWarnings.Add(new CapturedWarning(desc, elList));
                                }

                                accessor.DeleteWarning(msg);
                            }
                        }
                    }
                }

                if (accessor.GetSeverity() >= FailureSeverity.Error)
                {
                    args.SetProcessingResult(FailureProcessingResult.ProceedWithRollBack);
                }
            }
            catch
            {
            }
        }

        using var tg = new TransactionGroup(doc, tgName);
        TransactionStatus startStatus;
        try
        {
            startStatus = tg.Start();
        }
        catch (Exception startEx)
        {
            throw new InvalidOperationException($"Failed to start Revit TransactionGroup: {startEx.Message}", startEx);
        }

        if (startStatus != TransactionStatus.Started)
        {
            throw new InvalidOperationException($"Failed to start Revit TransactionGroup (status: {startStatus}).");
        }

        PyObject? pyResultObj = null;
        bool succeeded = false;
        bool committed = false;
        Exception? primaryException = null;
        Exception? cleanupException = null;

        rvtApp.DocumentChanged += OnDocumentChanged;
        rvtApp.FailuresProcessing += OnFailuresProcessing;
        try
        {
            pyResultObj = pyCallable.Invoke();
            succeeded = true;
        }
        catch (Exception ex)
        {
            primaryException = ex;
            throw;
        }
        finally
        {
            rvtApp.FailuresProcessing -= OnFailuresProcessing;
            rvtApp.DocumentChanged -= OnDocumentChanged;

            bool leftOpen = false;
            try
            {
                leftOpen = doc.IsValidObject && doc.IsModifiable;
            }
            catch (Exception modEx)
            {
                cleanupException = RecordCleanupDiagnostic(
                    $"Failed to inspect doc.IsModifiable: {modEx.Message}",
                    primaryException,
                    cleanupException);
            }

            if (leftOpen)
            {
                bool rbConfirmed = false;
                string rbDetail = string.Empty;
                try
                {
                    var rbStatus = tg.RollBack();
                    rbConfirmed = rbStatus == TransactionStatus.RolledBack;
                    if (!rbConfirmed)
                    {
                        rbDetail = $"status={rbStatus}";
                    }
                }
                catch (Exception rbEx)
                {
                    rbDetail = rbEx.Message;
                }

                string openMsg = rbConfirmed
                    ? "Script left a Revit Transaction open; transaction group rollback was confirmed."
                    : $"Script left a Revit Transaction open; transaction group rollback could NOT be confirmed ({rbDetail}).";
                cleanupException = RecordCleanupDiagnostic(openMsg, primaryException, cleanupException);
            }
            else if (succeeded && !mustRollback && cleanupException == null)
            {
                bool userApproved = true;
                int totalChanges = addedIds.Count + modifiedIds.Count + deletedIds.Count;
                if (string.Equals(policy.Security.WritePolicy, "confirm", StringComparison.OrdinalIgnoreCase)
                    && totalChanges > 0)
                {
                    userApproved = PromptUserWriteConfirmation(
                        tgName,
                        addedIds.Count,
                        modifiedIds.Count,
                        deletedIds.Count,
                        capturedWarnings.Count);
                }

                if (userApproved)
                {
                    try
                    {
                        var assimStatus = tg.Assimilate();
                        if (assimStatus == TransactionStatus.Committed)
                        {
                            committed = true;
                        }
                        else
                        {
                            cleanupException = RecordCleanupDiagnostic(
                                $"TransactionGroup.Assimilate() returned unexpected status: {assimStatus}.",
                                primaryException,
                                cleanupException);
                        }
                    }
                    catch (Exception assimEx)
                    {
                        cleanupException = RecordCleanupDiagnostic(
                            $"TransactionGroup.Assimilate() failed: {assimEx.Message}",
                            primaryException,
                            cleanupException);
                        try { tg.RollBack(); } catch { }
                    }
                }
                else
                {
                    try { tg.RollBack(); } catch { }
                }
            }
            else
            {
                try
                {
                    var rbStatus = tg.RollBack();
                    if (rbStatus != TransactionStatus.RolledBack)
                    {
                        cleanupException = RecordCleanupDiagnostic(
                            $"TransactionGroup.RollBack() returned unexpected status: {rbStatus}.",
                            primaryException,
                            cleanupException);
                    }
                }
                catch (Exception rbEx)
                {
                    cleanupException = RecordCleanupDiagnostic(
                        $"TransactionGroup.RollBack() failed: {rbEx.Message}",
                        primaryException,
                        cleanupException);
                }
            }
        }

        if (cleanupException != null && primaryException == null)
        {
            pyResultObj?.Dispose();
            throw cleanupException;
        }

        bool rolledBackBySafeguard = succeeded && armed && !forceRollbackMode;
        return BuildOutcomePyDict(
            pyResultObj!,
            committed,
            rolledBackBySafeguard,
            addedIds.Count,
            modifiedIds.Count,
            deletedIds.Count,
            capturedWarnings);
    }

    private static bool ResolveEffectiveSafeguardState(PolicyConfig policy, Func<bool> hostSafeguardChecker)
    {
        if (policy.IsSafeguardLocked)
        {
            return hostSafeguardChecker();
        }

        try
        {
            using dynamic sg = Py.Import("revit_rpc.safeguard");
            return (bool)sg.is_enabled();
        }
        catch
        {
            return hostSafeguardChecker();
        }
    }

    private static bool PromptUserWriteConfirmation(
        string tgName,
        int added,
        int modified,
        int deleted,
        int warningCount)
    {
        var dialog = new TaskDialog("Revit RPC — Confirm Model Changes")
        {
            MainInstruction = tgName,
            MainContent =
                $"Elements added: {added}{Environment.NewLine}" +
                $"Elements modified: {modified}{Environment.NewLine}" +
                $"Elements deleted: {deleted}{Environment.NewLine}" +
                $"Warnings captured: {warningCount}{Environment.NewLine}{Environment.NewLine}" +
                "Choose OK to commit these changes as a single Undo step, or Cancel to roll back.",
            CommonButtons = TaskDialogCommonButtons.Ok | TaskDialogCommonButtons.Cancel,
            DefaultButton = TaskDialogResult.Ok,
        };
        return dialog.Show() == TaskDialogResult.Ok;
    }

    private static PyObject BuildOutcomePyDict(
        PyObject resultObj,
        bool committed,
        bool rolledBackBySafeguard,
        int addedCount,
        int modifiedCount,
        int deletedCount,
        IReadOnlyList<CapturedWarning> warnings)
    {
        var outcome = new PyDict();
        outcome["result"] = resultObj;

        using var pyCommitted = committed.ToPython();
        using var pyRolledBack = rolledBackBySafeguard.ToPython();
        outcome["committed"] = pyCommitted;
        outcome["rolled_back_by_safeguard"] = pyRolledBack;

        using var changesDict = new PyDict();
        using var pyAdded = addedCount.ToPython();
        using var pyMod = modifiedCount.ToPython();
        using var pyDel = deletedCount.ToPython();
        changesDict["added"] = pyAdded;
        changesDict["modified"] = pyMod;
        changesDict["deleted"] = pyDel;
        outcome["changes"] = changesDict;

        using var warningsList = new PyList();
        foreach (var w in warnings)
        {
            using var wDict = new PyDict();
            using var pyDesc = new PyString(w.Description);
            wDict["description"] = pyDesc;

            using var idsList = new PyList();
            foreach (long idVal in w.ElementIds)
            {
                using var pyId = idVal.ToPython();
                idsList.Append(pyId);
            }
            wDict["element_ids"] = idsList;
            warningsList.Append(wDict);
        }
        outcome["warnings"] = warningsList;
        return outcome;
    }

    private static Exception? RecordCleanupDiagnostic(string msg, Exception? primaryEx, Exception? pendingEx)
    {
        if (primaryEx != null || pendingEx != null)
        {
            try
            {
                using dynamic sys = Py.Import("sys");
                sys.stderr.write($"\n[revit-rpc] {msg}\n");
            }
            catch
            {
            }
            return pendingEx;
        }

        return new InvalidOperationException(msg);
    }

    private static string? NormalizeMode(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode))
        {
            return null;
        }

        string norm = mode!.Trim().ToLowerInvariant().Replace('-', '_');
        return norm switch
        {
            "read" or "write" or "dry_run" => norm,
            _ => throw new ArgumentException($"Invalid execution mode '{mode}'; expected 'read', 'write', or 'dry_run'."),
        };
    }

    private static long GetElementIdValue(ElementId id)
    {
#if REVIT2022 || REVIT2023
        return id.IntegerValue;
#else
        return id.Value;
#endif
    }
}
