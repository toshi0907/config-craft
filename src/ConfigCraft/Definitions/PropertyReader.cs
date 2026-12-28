using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// JSON オブジェクトの項目を型を確かめて読み取ります。誤りは ArgumentException で通知します。
    /// </summary>
    internal sealed class PropertyReader
    {
        // 読み込む JSON の最大の文字数。10万件の設定や依存関係を読み込めて、メモリを使い切らない大きさにする。
        private const int MaxJsonLength = 50000000;

        private readonly IDictionary<string, object> _properties;

        // 読み取った項目の名前。項目は数個しかないため、一覧のまま調べる。
        private readonly List<string> _read = new List<string>();

        public PropertyReader(object json)
        {
            _properties = json as IDictionary<string, object>;
            if (_properties == null)
            {
                throw new ArgumentException("JSON のオブジェクトではありません。");
            }
        }

        /// <summary>JSON の文字列を解析し、一番外側のオブジェクトを読み取る PropertyReader を返します。</summary>
        public static PropertyReader Parse(string json)
        {
            return new PropertyReader(ParseObject(json));
        }

        /// <summary>
        /// JSON の文字列を解析します。オブジェクトは IDictionary&lt;string, object&gt;、配列は object[] で返します。
        /// 内容は機密情報かもしれないため、誤りの通知に含めません。
        /// </summary>
        public static object ParseObject(string json)
        {
            ThrowIfTooLong(json);
            object value;
            if (FastJsonParser.TryParse(json, out value))
            {
                return value;
            }
            var serializer = new JavaScriptSerializer { MaxJsonLength = MaxJsonLength };
            object root;
            try
            {
                root = serializer.DeserializeObject(json);
            }
            catch (ArgumentException ex)
            {
                throw CreateSyntaxException(json, ex);
            }
            catch (InvalidOperationException ex)
            {
                throw CreateSyntaxException(json, ex);
            }
            catch (FormatException ex)
            {
                // 「\uZZZZ」のような誤ったエスケープ。
                throw CreateSyntaxException(json, ex);
            }
            RejectRoundedNumbers(json);
            return root;
        }

        /// <summary>読み込めない大きさの JSON を例外にします。保存する前に確かめる時にも使います。</summary>
        public static void ThrowIfTooLong(string json)
        {
            if (json.Length > MaxJsonLength)
            {
                throw new ArgumentException(
                    string.Format("内容が大きすぎます。{0} 文字以内にしてください。", MaxJsonLength));
            }
        }

        public bool Contains(string name)
        {
            return !_read.Contains(name) && _properties.ContainsKey(name);
        }

        public string RequiredString(string name)
        {
            var value = Take(name) as string;
            if (value == null)
            {
                throw new ArgumentException(string.Format("「{0}」に文字列を指定してください。", name));
            }
            return value;
        }

        /// <summary>文字列を読み取ります。なければ null を返します。</summary>
        public string OptionalString(string name)
        {
            return Contains(name) ? RequiredString(name) : null;
        }

        public object[] RequiredArray(string name)
        {
            var value = Take(name) as object[];
            if (value == null)
            {
                throw new ArgumentException(string.Format("「{0}」に配列を指定してください。", name));
            }
            return value;
        }

        public string[] RequiredStringArray(string name)
        {
            object[] values = RequiredArray(name);
            if (!values.All(value => value is string))
            {
                throw new ArgumentException(string.Format("「{0}」には文字列だけを指定してください。", name));
            }
            return values.Cast<string>().ToArray();
        }

        /// <summary>文字列か、文字列だけの配列を読み取ります。文字列なら、それだけの配列にして返します。</summary>
        public string[] RequiredStringOrStringArray(string name)
        {
            object value;
            _properties.TryGetValue(name, out value);
            if (value is object[])
            {
                return RequiredStringArray(name);
            }
            if (!(value is string))
            {
                throw new ArgumentException(string.Format("「{0}」に文字列か、文字列の配列を指定してください。", name));
            }
            return new[] { RequiredString(name) };
        }

        /// <summary>設定の値を読み取ります。数値で書かれている場合は文字列に直します。なければ null を返します。</summary>
        public string OptionalValue(string name)
        {
            object value;
            if (_read.Contains(name) || !_properties.TryGetValue(name, out value))
            {
                return null;
            }
            if (value is string)
            {
                return RequiredString(name);
            }
            decimal? number = OptionalNumber(name);
            return number.Value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>真偽値を読み取ります。なければ defaultValue を返します。</summary>
        public bool OptionalBoolean(string name, bool defaultValue = false)
        {
            if (!Contains(name))
            {
                return defaultValue;
            }
            object value = Take(name);
            if (!(value is bool))
            {
                throw new ArgumentException(string.Format("「{0}」に true か false を指定してください。", name));
            }
            return (bool)value;
        }

        /// <summary>オブジェクトを読み取ります。</summary>
        public PropertyReader RequiredObject(string name)
        {
            if (!Contains(name))
            {
                throw new ArgumentException(string.Format("「{0}」を指定してください。", name));
            }
            return new PropertyReader(Take(name));
        }

        public decimal? OptionalNumber(string name)
        {
            if (!Contains(name))
            {
                return null;
            }
            object value = Take(name);
            if (value is double)
            {
                // 指数表記や桁数の多すぎる数は double で渡され、桁が失われていることがある。
                throw new ArgumentException(
                    string.Format("「{0}」に指数表記や桁数の多すぎる数値は使えません。", name));
            }
            if (value is int || value is long || value is decimal)
            {
                return Convert.ToDecimal(value);
            }
            throw new ArgumentException(string.Format("「{0}」に数値を指定してください。", name));
        }

        public int? OptionalInteger(string name)
        {
            decimal? value = OptionalNumber(name);
            if (value == null)
            {
                return null;
            }
            if (value < int.MinValue || value > int.MaxValue || decimal.Truncate(value.Value) != value)
            {
                throw new ArgumentException(string.Format("「{0}」に整数を指定してください。", name));
            }
            return (int)value.Value;
        }

        /// <summary>書き間違いに気付けるように、使わなかった項目を誤りとして扱います。</summary>
        public void RejectUnread()
        {
            if (_read.Count != _properties.Count)
            {
                throw new ArgumentException(
                    string.Format("「{0}」は指定できません。", string.Join("」「", _properties.Keys.Except(_read))));
            }
        }

        // 元の例外の Message にはファイル全体の内容が含まれることがあるため、Message も例外も引き継がず、行番号だけを使う。
        private static ArgumentException CreateSyntaxException(string json, Exception ex)
        {
            int? index = FindErrorIndex(json, ex.Message);
            return new ArgumentException(index == null
                ? "JSON の形式が正しくありません。"
                : string.Format("JSON の形式が正しくありません。{0}行目の付近を確かめてください。", GetLineNumber(json, index.Value)));
        }

        /// <summary>
        /// JavaScriptSerializer の「理由 (位置): 元の JSON」という形の Message から、誤りの位置を取り出します。
        /// 位置を含まない Message なら null を返します。
        /// </summary>
        private static int? FindErrorIndex(string json, string message)
        {
            string suffix = "): " + json;
            if (!message.EndsWith(suffix, StringComparison.Ordinal))
            {
                return null;
            }
            string reason = message.Substring(0, message.Length - suffix.Length);
            int index;
            return int.TryParse(
                reason.Substring(reason.LastIndexOf('(') + 1), NumberStyles.None, CultureInfo.InvariantCulture, out index)
                ? index
                : (int?)null;
        }

        private static int GetLineNumber(string json, int index)
        {
            // 改行は LF、CRLF、CR のどれでもよい。CRLF は LF の方だけを数える。
            return json.Take(index)
                .Where((c, i) => c == '\n' || (c == '\r' && (i + 1 == json.Length || json[i + 1] != '\n')))
                .Count() + 1;
        }

        // JavaScriptSerializer は桁数の多すぎる小数を黙って丸めるため、元の文字列で確かめる。
        private static void RejectRoundedNumbers(string json)
        {
            int index = 0;
            while (index < json.Length)
            {
                int start = index;
                char c = json[index];
                if (c == '"' || c == '\'')
                {
                    // 文字列の中の数字は拾わない。
                    index = SkipString(json, index);
                    continue;
                }
                if (!IsDigit(json, c == '-' ? index + 1 : index))
                {
                    index++;
                    continue;
                }
                index = SkipDigits(json, index + 1);
                if (index < json.Length && json[index] == '.' && IsDigit(json, index + 1))
                {
                    index = SkipDigits(json, index + 1);
                }
                decimal parsed;
                if (index - start > NumberDefinition.MaxExactLength
                    && !NumberDefinition.TryParse(json.Substring(start, index - start), out parsed))
                {
                    throw new ArgumentException(string.Format(
                        "{0}行目の数値は桁数が多すぎます。", GetLineNumber(json, start)));
                }
            }
        }

        /// <summary>引用符で囲まれた文字列の、次の位置を返します。</summary>
        private static int SkipString(string json, int start)
        {
            int index = start + 1;
            while (index < json.Length && json[index] != json[start])
            {
                index += json[index] == '\\' ? 2 : 1;
            }
            return index + 1;
        }

        private static int SkipDigits(string json, int index)
        {
            while (IsDigit(json, index))
            {
                index++;
            }
            return index;
        }

        private static bool IsDigit(string json, int index)
        {
            return index < json.Length && json[index] >= '0' && json[index] <= '9';
        }

        private object Take(string name)
        {
            object value;
            if (_read.Contains(name) || !_properties.TryGetValue(name, out value))
            {
                return null;
            }
            _read.Add(name);
            return value;
        }
    }
}
