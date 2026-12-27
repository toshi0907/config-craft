using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 定義ファイルの JSON の文字列を作成します。読み込みは <see cref="PropertyReader"/> で行います。
    /// オブジェクトは名前と値の組の並び、配列は文字列以外の IEnumerable で表します。
    /// </summary>
    internal static class JsonText
    {
        /// <summary>
        /// 一番外側のオブジェクトを書きます。値はすべて配列とし、要素を1行に1つずつ並べます。改行は CRLF です。
        /// </summary>
        public static string WriteFile(IEnumerable<KeyValuePair<string, object>> root)
        {
            // 項目が多くても遅くならないように、文字列を作らずに1つの StringBuilder に書き足していく。
            var result = new StringBuilder("{\r\n");
            string rootSeparator = string.Empty;
            foreach (KeyValuePair<string, object> property in root)
            {
                result.Append(rootSeparator).Append("  ");
                WriteString(result, property.Key);
                result.Append(": [");
                string separator = "\r\n";
                foreach (object item in (IEnumerable)property.Value)
                {
                    result.Append(separator).Append("    ");
                    Write(result, item);
                    separator = ",\r\n";
                }
                // 要素がなければ「[]」とする。
                result.Append(separator == "\r\n" ? "]" : "\r\n  ]");
                rootSeparator = ",\r\n";
            }
            return result.Append("\r\n}\r\n").ToString();
        }

        /// <summary>
        /// 数値で書いても変わらない値なら数値に、「007」や「+1」のように変わってしまう値なら文字列のままにします。
        /// </summary>
        public static object ToNumberIfSame(string value)
        {
            decimal number;
            return NumberDefinition.TryParse(value, out number)
                && number.ToString(CultureInfo.InvariantCulture) == value
                ? (object)number
                : value;
        }

        private static void Write(StringBuilder result, object value)
        {
            var text = value as string;
            if (text != null)
            {
                WriteString(result, text);
                return;
            }
            if (value is bool)
            {
                result.Append((bool)value ? "true" : "false");
                return;
            }
            if (value is int || value is long || value is decimal)
            {
                result.Append(((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
                return;
            }
            string separator = string.Empty;
            var properties = value as IEnumerable<KeyValuePair<string, object>>;
            if (properties != null)
            {
                result.Append("{ ");
                foreach (KeyValuePair<string, object> property in properties)
                {
                    result.Append(separator);
                    WriteString(result, property.Key);
                    result.Append(": ");
                    Write(result, property.Value);
                    separator = ", ";
                }
                result.Append(" }");
                return;
            }
            var items = value as IEnumerable;
            if (items == null)
            {
                throw new ArgumentException("JSON に書けない値です。");
            }
            result.Append('[');
            foreach (object item in items)
            {
                result.Append(separator);
                Write(result, item);
                separator = ", ";
            }
            result.Append(']');
        }

        private static void WriteString(StringBuilder result, string text)
        {
            result.Append('"');
            foreach (char c in text)
            {
                if (c == '"' || c == '\\')
                {
                    result.Append('\\').Append(c);
                }
                else if (c == '\r')
                {
                    result.Append("\\r");
                }
                else if (c == '\n')
                {
                    result.Append("\\n");
                }
                else if (c == '\t')
                {
                    result.Append("\\t");
                }
                else if (c < ' ')
                {
                    result.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    result.Append(c);
                }
            }
            result.Append('"');
        }
    }
}
