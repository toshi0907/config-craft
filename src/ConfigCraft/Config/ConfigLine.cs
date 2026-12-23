using System;

namespace ConfigCraft.Config
{
    /// <summary>
    /// 設定ファイルの1行を表します。
    /// </summary>
    public abstract class ConfigLine
    {
        // 行の種類は、このファイルにある3つだけとする。
        internal ConfigLine()
        {
        }

        /// <summary>ファイルに書き出す文字列（改行を含まない）を返します。</summary>
        public abstract string ToText();

        protected static bool ContainsNewLine(string text)
        {
            return text.IndexOfAny(new[] { '\r', '\n' }) >= 0;
        }
    }

    /// <summary>空行。</summary>
    public sealed class BlankLine : ConfigLine
    {
        public override string ToText()
        {
            return string.Empty;
        }
    }

    /// <summary>「#」で始まるコメント行。</summary>
    public sealed class CommentLine : ConfigLine
    {
        /// <param name="text">「#」より後ろの文字列。</param>
        public CommentLine(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException("text");
            }
            if (ContainsNewLine(text))
            {
                throw new ArgumentException("コメントに改行は使えません。", "text");
            }
            Text = text;
        }

        /// <summary>「#」より後ろの文字列。</summary>
        public string Text { get; private set; }

        public override string ToText()
        {
            return "#" + Text;
        }
    }

    /// <summary>「key=value,」の設定行。</summary>
    public sealed class EntryLine : ConfigLine
    {
        private string _value;

        public EntryLine(string key, string value)
        {
            Key = NormalizeKey(key);
            Value = value;
        }

        public string Key { get; private set; }

        /// <summary>値。前後の空白は取り除かれます。</summary>
        public string Value
        {
            get { return _value; }
            set
            {
                _value = NormalizeValue(value);
            }
        }

        public override string ToText()
        {
            return Key + "=" + Value + ",";
        }

        /// <summary>前後の空白を取り除いたキーを返します。キーとして使えなければ例外にします。</summary>
        internal static string NormalizeKey(string key)
        {
            if (key == null)
            {
                throw new ArgumentNullException("key");
            }
            key = key.Trim();
            if (key.Length == 0)
            {
                throw new ArgumentException("キーが空です。");
            }
            if (key[0] == '#' || key.IndexOf('=') >= 0 || ContainsNewLine(key))
            {
                throw new ArgumentException("キーの先頭の「#」、キーの中の「=」と改行は使えません。");
            }
            return key;
        }

        /// <summary>前後の空白を取り除いた値を返します。値として使えなければ例外にします。</summary>
        internal static string NormalizeValue(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException("value");
            }
            value = value.Trim();
            if (ContainsNewLine(value))
            {
                throw new ArgumentException("値に改行は使えません。");
            }
            return value;
        }
    }
}
