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
            IEnumerable<string> properties = root.Select(p =>
            {
                List<string> items = ((IEnumerable)p.Value).Cast<object>().Select(i => "    " + Write(i)).ToList();
                return "  " + WriteString(p.Key) + ": "
                    + (items.Count == 0 ? "[]" : "[\r\n" + string.Join(",\r\n", items) + "\r\n  ]");
            });
            return "{\r\n" + string.Join(",\r\n", properties) + "\r\n}\r\n";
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

        private static string Write(object value)
        {
            var text = value as string;
            if (text != null)
            {
                return WriteString(text);
            }
            if (value is bool)
            {
                return (bool)value ? "true" : "false";
            }
            if (value is int || value is long || value is decimal)
            {
                return ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture);
            }
            var properties = value as IEnumerable<KeyValuePair<string, object>>;
            if (properties != null)
            {
                return "{ " + string.Join(", ", properties.Select(p => WriteString(p.Key) + ": " + Write(p.Value))) + " }";
            }
            var items = value as IEnumerable;
            if (items != null)
            {
                return "[" + string.Join(", ", items.Cast<object>().Select(Write)) + "]";
            }
            throw new ArgumentException("JSON に書けない値です。");
        }

        private static string WriteString(string text)
        {
            var result = new StringBuilder("\"");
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
            return result.Append('"').ToString();
        }
    }
}
