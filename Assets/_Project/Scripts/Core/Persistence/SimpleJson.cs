using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StockSim.Core.Persistence
{
    /// <summary>
    /// Compact, zero-dependency, invariant-culture JSON serializer/deserializer for StockSim.Core.
    /// Supports objects, arrays, strings, numbers, booleans, and null.
    /// </summary>
    public static class SimpleJson
    {
        public static string Serialize(object value, bool prettyPrint = false)
        {
            var sb = new StringBuilder(1024);
            WriteValue(sb, value, prettyPrint, 0);
            return sb.ToString();
        }

        public static object Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("JSON string is null or empty.");
            }

            var parser = new Parser(json);
            object result = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.IsAtEnd)
            {
                throw new FormatException($"Unexpected trailing character at index {parser.Position}.");
            }
            return result;
        }

        private static void WriteValue(StringBuilder sb, object value, bool pretty, int indent)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            if (value is string s)
            {
                WriteString(sb, s);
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

            if (value is ulong ul)
            {
                sb.Append(ul.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d))
                {
                    sb.Append('0');
                }
                else
                {
                    sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                }
                return;
            }

            if (value is float f)
            {
                if (float.IsNaN(f) || float.IsInfinity(f))
                {
                    sb.Append('0');
                }
                else
                {
                    sb.Append(((double)f).ToString("R", CultureInfo.InvariantCulture));
                }
                return;
            }

            if (value is IDictionary<string, object> dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> kv in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    if (pretty)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, indent + 1);
                    }
                    WriteString(sb, kv.Key);
                    sb.Append(pretty ? ": " : ":");
                    WriteValue(sb, kv.Value, pretty, indent + 1);
                }
                if (!first && pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent);
                }
                sb.Append('}');
                return;
            }

            if (value is IList<object> list)
            {
                sb.Append('[');
                for (int idx = 0; idx < list.Count; idx++)
                {
                    if (idx > 0) sb.Append(',');
                    if (pretty)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, indent + 1);
                    }
                    WriteValue(sb, list[idx], pretty, indent + 1);
                }
                if (list.Count > 0 && pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent);
                }
                sb.Append(']');
                return;
            }

            throw new NotSupportedException($"Unsupported JSON value type: {value.GetType().FullName}");
        }

        private static void AppendIndent(StringBuilder sb, int level)
        {
            for (int i = 0; i < level; i++)
            {
                sb.Append("  ");
            }
        }

        private static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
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

        private sealed class Parser
        {
            private readonly string _json;
            public int Position { get; private set; }
            public bool IsAtEnd => Position >= _json.Length;

            public Parser(string json)
            {
                _json = json;
                Position = 0;
            }

            public void SkipWhitespace()
            {
                while (Position < _json.Length && char.IsWhiteSpace(_json[Position]))
                {
                    Position++;
                }
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (IsAtEnd) throw new FormatException("Unexpected end of JSON input.");

                char c = _json[Position];
                switch (c)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': return ParseLiteral("true", true);
                    case 'f': return ParseLiteral("false", false);
                    case 'n': return ParseLiteral("null", null);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ParseNumber();
                        }
                        throw new FormatException($"Unexpected character '{c}' at index {Position}.");
                }
            }

            private Dictionary<string, object> ParseObject()
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                Position++; // '{'
                SkipWhitespace();
                if (!IsAtEnd && _json[Position] == '}')
                {
                    Position++;
                    return dict;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (IsAtEnd || _json[Position] != '"')
                    {
                        throw new FormatException($"Expected string key at index {Position}.");
                    }

                    string key = ParseString();
                    SkipWhitespace();
                    if (IsAtEnd || _json[Position] != ':')
                    {
                        throw new FormatException($"Expected ':' at index {Position}.");
                    }
                    Position++; // ':'

                    object val = ParseValue();
                    dict[key] = val;

                    SkipWhitespace();
                    if (IsAtEnd) throw new FormatException("Unterminated JSON object.");

                    char sep = _json[Position++];
                    if (sep == '}') return dict;
                    if (sep != ',') throw new FormatException($"Expected ',' or '}}' at index {Position - 1}.");
                }
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                Position++; // '['
                SkipWhitespace();
                if (!IsAtEnd && _json[Position] == ']')
                {
                    Position++;
                    return list;
                }

                while (true)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (IsAtEnd) throw new FormatException("Unterminated JSON array.");

                    char sep = _json[Position++];
                    if (sep == ']') return list;
                    if (sep != ',') throw new FormatException($"Expected ',' or ']' at index {Position - 1}.");
                }
            }

            private string ParseString()
            {
                var sb = new StringBuilder();
                Position++; // '"'
                while (Position < _json.Length)
                {
                    char c = _json[Position++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\')
                    {
                        if (Position >= _json.Length) throw new FormatException("Unterminated escape sequence.");
                        char esc = _json[Position++];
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
                                if (Position + 4 > _json.Length) throw new FormatException("Incomplete unicode escape.");
                                string hex = _json.Substring(Position, 4);
                                Position += 4;
                                sb.Append((char)Convert.ToInt32(hex, 16));
                                break;
                            default:
                                throw new FormatException($"Invalid escape sequence '\\{esc}' at index {Position - 1}.");
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                throw new FormatException("Unterminated JSON string.");
            }

            private object ParseLiteral(string literal, object value)
            {
                if (Position + literal.Length > _json.Length ||
                    string.Compare(_json, Position, literal, 0, literal.Length, StringComparison.Ordinal) != 0)
                {
                    throw new FormatException($"Expected '{literal}' at index {Position}.");
                }
                Position += literal.Length;
                return value;
            }

            private double ParseNumber()
            {
                int start = Position;
                if (_json[Position] == '-') Position++;
                while (Position < _json.Length && char.IsDigit(_json[Position])) Position++;
                if (Position < _json.Length && _json[Position] == '.')
                {
                    Position++;
                    while (Position < _json.Length && char.IsDigit(_json[Position])) Position++;
                }
                if (Position < _json.Length && (_json[Position] == 'e' || _json[Position] == 'E'))
                {
                    Position++;
                    if (Position < _json.Length && (_json[Position] == '+' || _json[Position] == '-')) Position++;
                    while (Position < _json.Length && char.IsDigit(_json[Position])) Position++;
                }

                string token = _json.Substring(start, Position - start);
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
                {
                    throw new FormatException($"Invalid number '{token}' at index {start}.");
                }
                return result;
            }
        }
    }
}
