using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RevitPythonServer;

/// <summary>
/// Self-contained RFC 8259 JSON parser and serializer requiring zero external NuGet packages
/// on both .NET Framework 4.8 and .NET 8 (keeping add-in output free of Newtonsoft.Json.dll).
/// </summary>
internal static class JsonLite
{
    public static Dictionary<string, object?> ParseObject(string json)
    {
        var parsed = Parse(json);
        if (parsed is Dictionary<string, object?> dict)
        {
            return dict;
        }

        throw new FormatException("Expected a top-level JSON object.");
    }

    public static object? Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        var reader = new Reader(json);
        var value = reader.ReadValue();
        reader.SkipWhitespaceAndComments();
        if (!reader.IsAtEnd)
        {
            throw new FormatException($"Unexpected trailing character at position {reader.Position}.");
        }

        return value;
    }

    public static string Serialize(object? value)
    {
        var sb = new StringBuilder(256);
        WriteValue(sb, value);
        return sb.ToString();
    }

    private static void WriteValue(StringBuilder sb, object? value)
    {
        switch (value)
        {
            case null:
                sb.Append("null");
                break;
            case bool b:
                sb.Append(b ? "true" : "false");
                break;
            case string s:
                WriteString(sb, s);
                break;
            case sbyte or byte or short or ushort or int or uint or long or ulong:
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
            case float f:
                if (float.IsNaN(f) || float.IsInfinity(f))
                    throw new ArgumentException("JSON does not support NaN or Infinity.");
                sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                break;
            case double d:
                if (double.IsNaN(d) || double.IsInfinity(d))
                    throw new ArgumentException("JSON does not support NaN or Infinity.");
                sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                break;
            case decimal m:
                sb.Append(m.ToString(CultureInfo.InvariantCulture));
                break;
            case IDictionary<string, object?> typedDict:
                WriteTypedObject(sb, typedDict);
                break;
            case IDictionary genericDict:
                WriteUntypedObject(sb, genericDict);
                break;
            case IEnumerable enumerable:
                WriteArray(sb, enumerable);
                break;
            default:
                WriteString(sb, value.ToString() ?? string.Empty);
                break;
        }
    }

    private static void WriteTypedObject(StringBuilder sb, IDictionary<string, object?> dict)
    {
        sb.Append('{');
        bool first = true;
        foreach (var kv in dict)
        {
            if (!first) sb.Append(',');
            first = false;
            WriteString(sb, kv.Key);
            sb.Append(':');
            WriteValue(sb, kv.Value);
        }
        sb.Append('}');
    }

    private static void WriteUntypedObject(StringBuilder sb, IDictionary dict)
    {
        sb.Append('{');
        bool first = true;
        foreach (DictionaryEntry entry in dict)
        {
            if (!first) sb.Append(',');
            first = false;
            WriteString(sb, Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty);
            sb.Append(':');
            WriteValue(sb, entry.Value);
        }
        sb.Append('}');
    }

    private static void WriteArray(StringBuilder sb, IEnumerable items)
    {
        sb.Append('[');
        bool first = true;
        foreach (var item in items)
        {
            if (!first) sb.Append(',');
            first = false;
            WriteValue(sb, item);
        }
        sb.Append(']');
    }

    private static void WriteString(StringBuilder sb, string s)
    {
        sb.Append('"');
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\b':
                    sb.Append("\\b");
                    break;
                case '\f':
                    sb.Append("\\f");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                default:
                    if (c < 0x20)
                    {
                        sb.Append("\\u");
                        sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }
        sb.Append('"');
    }

    private sealed class Reader
    {
        private readonly string _text;
        private int _pos;

        public Reader(string text)
        {
            _text = text;
            if (_text.Length > 0 && _text[0] == '\uFEFF')
            {
                _pos = 1;
            }
        }

        public int Position => _pos;

        public bool IsAtEnd => _pos >= _text.Length;

        public void SkipWhitespaceAndComments()
        {
            while (_pos < _text.Length)
            {
                char c = _text[_pos];
                if (char.IsWhiteSpace(c))
                {
                    _pos++;
                    continue;
                }

                if (c == '/' && _pos + 1 < _text.Length)
                {
                    char next = _text[_pos + 1];
                    if (next == '/')
                    {
                        _pos += 2;
                        while (_pos < _text.Length && _text[_pos] != '\n')
                        {
                            _pos++;
                        }
                        continue;
                    }

                    if (next == '*')
                    {
                        _pos += 2;
                        while (_pos + 1 < _text.Length && !(_text[_pos] == '*' && _text[_pos + 1] == '/'))
                        {
                            _pos++;
                        }
                        _pos = Math.Min(_text.Length, _pos + 2);
                        continue;
                    }
                }

                break;
            }
        }

        public object? ReadValue()
        {
            SkipWhitespaceAndComments();
            if (IsAtEnd)
            {
                throw new FormatException("Unexpected end of JSON input.");
            }

            char c = _text[_pos];
            return c switch
            {
                '{' => ReadObject(),
                '[' => ReadArray(),
                '"' => ReadString(),
                't' => ReadLiteral("true", true),
                'f' => ReadLiteral("false", false),
                'n' => ReadLiteral("null", null),
                '-' or (>= '0' and <= '9') => ReadNumber(),
                _ => throw new FormatException($"Unexpected character '{c}' at position {_pos}."),
            };
        }

        private Dictionary<string, object?> ReadObject()
        {
            _pos++; // '{'
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            SkipWhitespaceAndComments();
            if (!IsAtEnd && _text[_pos] == '}')
            {
                _pos++;
                return result;
            }

            while (true)
            {
                SkipWhitespaceAndComments();
                if (!IsAtEnd && _text[_pos] == '}')
                {
                    _pos++;
                    return result;
                }

                if (IsAtEnd || _text[_pos] != '"')
                {
                    throw new FormatException($"Expected string property name at position {_pos}.");
                }

                string key = ReadString();
                SkipWhitespaceAndComments();
                if (IsAtEnd || _text[_pos] != ':')
                {
                    throw new FormatException($"Expected ':' after property '{key}' at position {_pos}.");
                }
                _pos++; // ':'

                result[key] = ReadValue();
                SkipWhitespaceAndComments();
                if (IsAtEnd)
                {
                    throw new FormatException("Unterminated JSON object.");
                }

                if (_text[_pos] == ',')
                {
                    _pos++;
                    continue;
                }

                if (_text[_pos] == '}')
                {
                    _pos++;
                    return result;
                }

                throw new FormatException($"Expected ',' or '}}' at position {_pos}.");
            }
        }

        private List<object?> ReadArray()
        {
            _pos++; // '['
            var list = new List<object?>();
            SkipWhitespaceAndComments();
            if (!IsAtEnd && _text[_pos] == ']')
            {
                _pos++;
                return list;
            }

            while (true)
            {
                SkipWhitespaceAndComments();
                if (!IsAtEnd && _text[_pos] == ']')
                {
                    _pos++;
                    return list;
                }

                list.Add(ReadValue());
                SkipWhitespaceAndComments();
                if (IsAtEnd)
                {
                    throw new FormatException("Unterminated JSON array.");
                }

                if (_text[_pos] == ',')
                {
                    _pos++;
                    continue;
                }

                if (_text[_pos] == ']')
                {
                    _pos++;
                    return list;
                }

                throw new FormatException($"Expected ',' or ']' at position {_pos}.");
            }
        }

        private string ReadString()
        {
            _pos++; // opening '"'
            var sb = new StringBuilder();
            while (_pos < _text.Length)
            {
                char c = _text[_pos++];
                if (c == '"')
                {
                    return sb.ToString();
                }

                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }

                if (_pos >= _text.Length)
                {
                    throw new FormatException("Unterminated escape sequence in JSON string.");
                }

                char esc = _text[_pos++];
                switch (esc)
                {
                    case '"':
                        sb.Append('"');
                        break;
                    case '\\':
                        sb.Append('\\');
                        break;
                    case '/':
                        sb.Append('/');
                        break;
                    case 'b':
                        sb.Append('\b');
                        break;
                    case 'f':
                        sb.Append('\f');
                        break;
                    case 'n':
                        sb.Append('\n');
                        break;
                    case 'r':
                        sb.Append('\r');
                        break;
                    case 't':
                        sb.Append('\t');
                        break;
                    case 'u':
                        sb.Append(ReadUnicodeEscape());
                        break;
                    default:
                        throw new FormatException($"Invalid JSON escape '\\{esc}' at position {_pos - 1}.");
                }
            }

            throw new FormatException("Unterminated JSON string.");
        }

        private string ReadUnicodeEscape()
        {
            if (_pos + 4 > _text.Length)
            {
                throw new FormatException("Incomplete \\uXXXX escape in JSON string.");
            }

            string hex = _text.Substring(_pos, 4);
            _pos += 4;
            ushort codeUnit = ushort.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            char high = (char)codeUnit;

            if (char.IsHighSurrogate(high) && _pos + 6 <= _text.Length && _text[_pos] == '\\' && _text[_pos + 1] == 'u')
            {
                string lowHex = _text.Substring(_pos + 2, 4);
                if (ushort.TryParse(lowHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort lowUnit)
                    && char.IsLowSurrogate((char)lowUnit))
                {
                    _pos += 6;
                    return new string(new[] { high, (char)lowUnit });
                }
            }

            return high.ToString();
        }

        private object? ReadLiteral(string expected, object? result)
        {
            if (_pos + expected.Length > _text.Length
                || string.CompareOrdinal(_text, _pos, expected, 0, expected.Length) != 0)
            {
                throw new FormatException($"Invalid literal at position {_pos}.");
            }

            _pos += expected.Length;
            return result;
        }

        private object ReadNumber()
        {
            int start = _pos;
            bool isFloat = false;
            if (_text[_pos] == '-') _pos++;
            while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;

            if (_pos < _text.Length && _text[_pos] == '.')
            {
                isFloat = true;
                _pos++;
                while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;
            }

            if (_pos < _text.Length && (_text[_pos] == 'e' || _text[_pos] == 'E'))
            {
                isFloat = true;
                _pos++;
                if (_pos < _text.Length && (_text[_pos] == '+' || _text[_pos] == '-')) _pos++;
                while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;
            }

            string raw = _text.Substring(start, _pos - start);
            if (!isFloat && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
            {
                return l;
            }

            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
            {
                return d;
            }

            throw new FormatException($"Invalid JSON number '{raw}' at position {start}.");
        }
    }
}
