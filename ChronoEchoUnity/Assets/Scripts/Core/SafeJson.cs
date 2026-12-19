#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChronoEcho.Core
{
    public sealed class JsonObject : IEnumerable<KeyValuePair<string, object?>>
    {
        private readonly Dictionary<string, object?> _map = new Dictionary<string, object?>(StringComparer.Ordinal);
        private readonly List<string> _keys = new List<string>();

        public int Count => _keys.Count;
        public IReadOnlyList<string> Keys => _keys;

        public object? this[string key]
        {
            get => _map[key];
            set => Set(key, value);
        }

        public bool ContainsKey(string key)
        {
            return _map.ContainsKey(key);
        }

        public bool TryGetValue(string key, out object? value)
        {
            return _map.TryGetValue(key, out value);
        }

        public void Set(string key, object? value)
        {
            if (!_map.ContainsKey(key))
            {
                _keys.Add(key);
            }
            _map[key] = value;
        }

        internal bool TryAddUnique(string key, object? value)
        {
            if (_map.ContainsKey(key))
            {
                return false;
            }
            _keys.Add(key);
            _map[key] = value;
            return true;
        }

        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
        {
            for (int i = 0; i < _keys.Count; i++)
            {
                string key = _keys[i];
                yield return new KeyValuePair<string, object?>(key, _map[key]);
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    public sealed class JsonArray : List<object?>
    {
        public JsonArray()
        {
        }

        public JsonArray(int capacity) : base(capacity)
        {
        }
    }

    /// <summary>
    /// Zero-dependency RFC 8259 safe JSON parser and minimal serializer for .NET Standard 2.1 / Unity 2022.3.
    /// Defends against oversized payloads, excessive nesting, prototype-pollution keys (including \uXXXX escapes),
    /// duplicate object keys, NaN/Infinity literals, and trailing garbage.
    /// </summary>
    public static class SafeJson
    {
        public const int DefaultMaxBytes = 65536;
        public const int DefaultMaxDepth = 8;

        private static readonly HashSet<string> DefaultForbiddenKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__",
            "constructor",
            "prototype",
        };

        public static Result<object?> Parse(
            string? jsonText,
            int maxBytes = DefaultMaxBytes,
            int maxDepth = DefaultMaxDepth,
            HashSet<string>? forbiddenKeys = null)
        {
            if (jsonText == null)
            {
                return Result<object?>.Fail("JSON input must be a string.");
            }
            if (maxBytes <= 0)
            {
                return Result<object?>.Fail("maxBytes must be positive.");
            }
            if (maxDepth < 0)
            {
                return Result<object?>.Fail("maxDepth cannot be negative.");
            }

            // O(1) fast reject before Trim() or UTF-8 byte counting.
            if (jsonText.Length > maxBytes)
            {
                return Result<object?>.Fail($"JSON exceeds maximum size of {maxBytes} bytes.");
            }

            if (string.IsNullOrWhiteSpace(jsonText))
            {
                return Result<object?>.Fail("JSON input cannot be empty.");
            }

            if (Encoding.UTF8.GetByteCount(jsonText) > maxBytes)
            {
                return Result<object?>.Fail($"JSON exceeds maximum size of {maxBytes} bytes.");
            }

            HashSet<string> activeForbidden = forbiddenKeys ?? DefaultForbiddenKeys;
            Parser parser = new Parser(jsonText, maxDepth, activeForbidden);
            Result<object?> result = parser.ParseValue(0);
            if (!result.Ok)
            {
                return result;
            }

            parser.SkipWhitespace();
            if (!parser.IsAtEnd)
            {
                return Result<object?>.Fail("Malformed JSON syntax: unexpected trailing content.");
            }

            return result;
        }

        public static string Stringify(object? value, bool pretty = false)
        {
            StringBuilder sb = new StringBuilder(256);
            WriteValue(sb, value, pretty, 0);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object? value, bool pretty, int depth)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            if (value is string str)
            {
                WriteString(sb, str);
                return;
            }

            if (value is bool b)
            {
                sb.Append(b ? "true" : "false");
                return;
            }

            if (value is int i)
            {
                sb.Append(i.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is long l)
            {
                sb.Append(l.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is uint ui)
            {
                sb.Append(ui.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is float f)
            {
                if (float.IsNaN(f) || float.IsInfinity(f))
                {
                    sb.Append("null");
                }
                else
                {
                    double df = f;
                    if (df == Math.Truncate(df) && Math.Abs(df) < 9e15)
                    {
                        sb.Append(((long)df).ToString(CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                    }
                }
                return;
            }

            if (value is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d))
                {
                    sb.Append("null");
                }
                else if (d == Math.Truncate(d) && Math.Abs(d) < 9e15)
                {
                    sb.Append(((long)d).ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                }
                return;
            }

            if (value is JsonObject jsonObj)
            {
                WriteJsonObject(sb, jsonObj, pretty, depth);
                return;
            }

            if (value is IDictionary<string, object?> dictNullable)
            {
                WriteDictionary(sb, dictNullable, pretty, depth);
                return;
            }

            if (value is IDictionary dict)
            {
                WriteUntypedDictionary(sb, dict, pretty, depth);
                return;
            }

            if (value is IList list)
            {
                WriteList(sb, list, pretty, depth);
                return;
            }

            WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
        }

        private static void WriteJsonObject(StringBuilder sb, JsonObject obj, bool pretty, int depth)
        {
            if (obj.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            sb.Append('{');
            int nextDepth = depth + 1;
            IReadOnlyList<string> keys = obj.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, nextDepth);
                }
                string key = keys[i];
                WriteString(sb, key);
                sb.Append(pretty ? ": " : ":");
                WriteValue(sb, obj[key], pretty, nextDepth);
            }
            if (pretty)
            {
                sb.Append('\n');
                AppendIndent(sb, depth);
            }
            sb.Append('}');
        }

        private static void WriteDictionary(StringBuilder sb, IDictionary<string, object?> dict, bool pretty, int depth)
        {
            if (dict.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            sb.Append('{');
            int nextDepth = depth + 1;
            bool first = true;
            foreach (KeyValuePair<string, object?> kv in dict)
            {
                if (!first) sb.Append(',');
                first = false;
                if (pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, nextDepth);
                }
                WriteString(sb, kv.Key);
                sb.Append(pretty ? ": " : ":");
                WriteValue(sb, kv.Value, pretty, nextDepth);
            }
            if (pretty)
            {
                sb.Append('\n');
                AppendIndent(sb, depth);
            }
            sb.Append('}');
        }

        private static void WriteUntypedDictionary(StringBuilder sb, IDictionary dict, bool pretty, int depth)
        {
            if (dict.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            sb.Append('{');
            int nextDepth = depth + 1;
            bool first = true;
            foreach (DictionaryEntry entry in dict)
            {
                if (!first) sb.Append(',');
                first = false;
                if (pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, nextDepth);
                }
                WriteString(sb, Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty);
                sb.Append(pretty ? ": " : ":");
                WriteValue(sb, entry.Value, pretty, nextDepth);
            }
            if (pretty)
            {
                sb.Append('\n');
                AppendIndent(sb, depth);
            }
            sb.Append('}');
        }

        private static void WriteList(StringBuilder sb, IList list, bool pretty, int depth)
        {
            if (list.Count == 0)
            {
                sb.Append("[]");
                return;
            }

            sb.Append('[');
            int nextDepth = depth + 1;
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, nextDepth);
                }
                WriteValue(sb, list[i], pretty, nextDepth);
            }
            if (pretty)
            {
                sb.Append('\n');
                AppendIndent(sb, depth);
            }
            sb.Append(']');
        }

        private static void WriteString(StringBuilder sb, string str)
        {
            sb.Append('"');
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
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

        private static void AppendIndent(StringBuilder sb, int depth)
        {
            for (int i = 0; i < depth; i++)
            {
                sb.Append("  ");
            }
        }

        private struct Parser
        {
            private readonly string _text;
            private readonly int _maxDepth;
            private readonly HashSet<string> _forbiddenKeys;
            private int _pos;

            public bool IsAtEnd => _pos >= _text.Length;

            public Parser(string text, int maxDepth, HashSet<string> forbiddenKeys)
            {
                _text = text;
                _maxDepth = maxDepth;
                _forbiddenKeys = forbiddenKeys;
                _pos = 0;
            }

            public void SkipWhitespace()
            {
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            public Result<object?> ParseValue(int depth)
            {
                if (depth > _maxDepth)
                {
                    return Result<object?>.Fail($"JSON nesting depth exceeds maximum ({_maxDepth}).");
                }

                SkipWhitespace();
                if (_pos >= _text.Length)
                {
                    return Result<object?>.Fail("Malformed JSON syntax: unexpected end of input.");
                }

                char c = _text[_pos];
                switch (c)
                {
                    case '{': return ParseObject(depth);
                    case '[': return ParseArray(depth);
                    case '"':
                        Result<string> strRes = ParseString();
                        return strRes.Ok
                            ? Result<object?>.Success(strRes.Value)
                            : Result<object?>.Fail(strRes.Error ?? "Invalid string.");
                    case 't': return ParseLiteral("true", true);
                    case 'f': return ParseLiteral("false", false);
                    case 'n': return ParseLiteral("null", null);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ParseNumber();
                        }
                        return Result<object?>.Fail("Malformed JSON syntax: invalid token.");
                }
            }

            private Result<object?> ParseObject(int depth)
            {
                if (depth >= _maxDepth)
                {
                    return Result<object?>.Fail($"JSON nesting depth exceeds maximum ({_maxDepth}).");
                }

                _pos++; // skip '{'
                SkipWhitespace();

                JsonObject obj = new JsonObject();
                if (_pos < _text.Length && _text[_pos] == '}')
                {
                    _pos++;
                    return Result<object?>.Success(obj);
                }

                while (true)
                {
                    SkipWhitespace();
                    if (_pos >= _text.Length || _text[_pos] != '"')
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: expected object key string.");
                    }

                    Result<string> keyRes = ParseString();
                    if (!keyRes.Ok)
                    {
                        return Result<object?>.Fail(keyRes.Error ?? "Invalid object key.");
                    }

                    string key = keyRes.Value;
                    if (_forbiddenKeys.Contains(key))
                    {
                        return Result<object?>.Fail($"Forbidden object key detected: \"{key}\".");
                    }

                    SkipWhitespace();
                    if (_pos >= _text.Length || _text[_pos] != ':')
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: expected ':'.");
                    }
                    _pos++;

                    Result<object?> valRes = ParseValue(depth + 1);
                    if (!valRes.Ok)
                    {
                        return valRes;
                    }

                    if (!obj.TryAddUnique(key, valRes.Value))
                    {
                        return Result<object?>.Fail($"Duplicate object key detected: \"{key}\".");
                    }

                    SkipWhitespace();
                    if (_pos >= _text.Length)
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: unterminated object.");
                    }

                    char sep = _text[_pos];
                    if (sep == '}')
                    {
                        _pos++;
                        return Result<object?>.Success(obj);
                    }
                    if (sep != ',')
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: expected ',' or '}'.");
                    }
                    _pos++;
                }
            }

            private Result<object?> ParseArray(int depth)
            {
                if (depth >= _maxDepth)
                {
                    return Result<object?>.Fail($"JSON nesting depth exceeds maximum ({_maxDepth}).");
                }

                _pos++; // skip '['
                SkipWhitespace();

                JsonArray arr = new JsonArray();
                if (_pos < _text.Length && _text[_pos] == ']')
                {
                    _pos++;
                    return Result<object?>.Success(arr);
                }

                while (true)
                {
                    Result<object?> elemRes = ParseValue(depth + 1);
                    if (!elemRes.Ok)
                    {
                        return elemRes;
                    }
                    arr.Add(elemRes.Value);

                    SkipWhitespace();
                    if (_pos >= _text.Length)
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: unterminated array.");
                    }

                    char sep = _text[_pos];
                    if (sep == ']')
                    {
                        _pos++;
                        return Result<object?>.Success(arr);
                    }
                    if (sep != ',')
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: expected ',' or ']'.");
                    }
                    _pos++;
                }
            }

            private Result<string> ParseString()
            {
                _pos++; // skip opening '"'
                StringBuilder sb = new StringBuilder();

                while (_pos < _text.Length)
                {
                    char c = _text[_pos++];
                    if (c == '"')
                    {
                        return Result<string>.Success(sb.ToString());
                    }

                    if (c < 0x20)
                    {
                        return Result<string>.Fail("Malformed JSON syntax: unescaped control character in string.");
                    }

                    if (c == '\\')
                    {
                        if (_pos >= _text.Length)
                        {
                            return Result<string>.Fail("Malformed JSON syntax: incomplete escape sequence.");
                        }
                        char esc = _text[_pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (!TryParseHex4(out int codeUnit))
                                {
                                    return Result<string>.Fail("Malformed JSON syntax: invalid \\uXXXX escape.");
                                }
                                if (codeUnit >= 0xD800 && codeUnit <= 0xDBFF)
                                {
                                    if (_pos + 1 < _text.Length && _text[_pos] == '\\' && _text[_pos + 1] == 'u')
                                    {
                                        int savedPos = _pos;
                                        _pos += 2;
                                        if (TryParseHex4(out int lowUnit) && lowUnit >= 0xDC00 && lowUnit <= 0xDFFF)
                                        {
                                            sb.Append((char)codeUnit);
                                            sb.Append((char)lowUnit);
                                        }
                                        else
                                        {
                                            _pos = savedPos;
                                            sb.Append((char)codeUnit);
                                        }
                                    }
                                    else
                                    {
                                        sb.Append((char)codeUnit);
                                    }
                                }
                                else
                                {
                                    sb.Append((char)codeUnit);
                                }
                                break;
                            default:
                                return Result<string>.Fail("Malformed JSON syntax: invalid escape character.");
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                return Result<string>.Fail("Malformed JSON syntax: unterminated string.");
            }

            private bool TryParseHex4(out int value)
            {
                value = 0;
                if (_pos + 4 > _text.Length)
                {
                    return false;
                }
                int acc = 0;
                for (int i = 0; i < 4; i++)
                {
                    char c = _text[_pos++];
                    int digit;
                    if (c >= '0' && c <= '9') digit = c - '0';
                    else if (c >= 'a' && c <= 'f') digit = 10 + (c - 'a');
                    else if (c >= 'A' && c <= 'F') digit = 10 + (c - 'A');
                    else return false;
                    acc = (acc << 4) | digit;
                }
                value = acc;
                return true;
            }

            private Result<object?> ParseNumber()
            {
                int start = _pos;
                if (_pos < _text.Length && _text[_pos] == '-')
                {
                    _pos++;
                }

                if (_pos >= _text.Length)
                {
                    return Result<object?>.Fail("Malformed JSON syntax: invalid number.");
                }

                if (_text[_pos] == '0')
                {
                    _pos++;
                    // Leading zeros like 01 are forbidden in RFC 8259.
                    if (_pos < _text.Length && _text[_pos] >= '0' && _text[_pos] <= '9')
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: leading zero in number.");
                    }
                }
                else if (_text[_pos] >= '1' && _text[_pos] <= '9')
                {
                    while (_pos < _text.Length && _text[_pos] >= '0' && _text[_pos] <= '9')
                    {
                        _pos++;
                    }
                }
                else
                {
                    return Result<object?>.Fail("Malformed JSON syntax: invalid number.");
                }

                if (_pos < _text.Length && _text[_pos] == '.')
                {
                    _pos++;
                    if (_pos >= _text.Length || _text[_pos] < '0' || _text[_pos] > '9')
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: invalid fractional number.");
                    }
                    while (_pos < _text.Length && _text[_pos] >= '0' && _text[_pos] <= '9')
                    {
                        _pos++;
                    }
                }

                if (_pos < _text.Length && (_text[_pos] == 'e' || _text[_pos] == 'E'))
                {
                    _pos++;
                    if (_pos < _text.Length && (_text[_pos] == '+' || _text[_pos] == '-'))
                    {
                        _pos++;
                    }
                    if (_pos >= _text.Length || _text[_pos] < '0' || _text[_pos] > '9')
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: invalid exponent in number.");
                    }
                    while (_pos < _text.Length && _text[_pos] >= '0' && _text[_pos] <= '9')
                    {
                        _pos++;
                    }
                }

                string numStr = _text.Substring(start, _pos - start);
                if (!double.TryParse(
                        numStr,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out double numVal) ||
                    double.IsNaN(numVal) ||
                    double.IsInfinity(numVal))
                {
                    return Result<object?>.Fail("Malformed JSON syntax: number out of range.");
                }

                return Result<object?>.Success(numVal);
            }

            private Result<object?> ParseLiteral(string literal, object? value)
            {
                if (_pos + literal.Length > _text.Length)
                {
                    return Result<object?>.Fail("Malformed JSON syntax: invalid literal.");
                }
                for (int i = 0; i < literal.Length; i++)
                {
                    if (_text[_pos + i] != literal[i])
                    {
                        return Result<object?>.Fail("Malformed JSON syntax: invalid literal.");
                    }
                }
                _pos += literal.Length;
                return Result<object?>.Success(value);
            }
        }
    }
}
