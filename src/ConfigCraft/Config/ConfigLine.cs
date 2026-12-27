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

    /// <summary>「key=value,」の設定行。「,」の後ろに「#」で始まるコメントを書けます。</summary>
    public sealed class EntryLine : ConfigLine
    {
        private string _value;

        /// <param name="key">キー。</param>
        /// <param name="value">値。</param>
        /// <param name="comment">行内コメント。「#」と、その前の空白を含みます。なければ空文字列。</param>
        public EntryLine(string key, string value, string comment = "")
        {
            if (comment == null)
            {
                throw new ArgumentNullException("comment");
            }
            if (!IsComment(comment) || ContainsNewLine(comment))
            {
                throw new ArgumentException("行内コメントは「#」で始めてください。改行は使えません。", "comment");
            }
            Key = NormalizeKey(key);
            Value = value;
            Comment = comment;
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

        /// <summary>
        /// 「,」より後ろの行内コメント。なければ空文字列。書かれたとおりに保存できるように、「#」と、その前の空白を含みます。
        /// </summary>
        public string Comment { get; private set; }

        public override string ToText()
        {
            return Key + "=" + Value + "," + Comment;
        }

        /// <summary>「,」の後ろに書ける文字列（空か、「#」で始まるコメント）かどうかを返します。前の空白は無視します。</summary>
        internal static bool IsComment(string text)
        {
            text = text.TrimStart();
            return text.Length == 0 || text[0] == '#';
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
        /// <param name="value">値。</param>
        /// <param name="name">例外の理由に書く、値の呼び名。</param>
        internal static string NormalizeValue(string value, string name = "値")
        {
            value = NormalizeInput(value, name);
            if (!IsWritable(value))
            {
                throw new ArgumentException(string.Format("{0}に「,」と「#」は使えません。", name));
            }
            return value;
        }

        /// <summary>
        /// 前後の空白を取り除いた、入力途中の値を返します。入力を妨げずに理由を表示できるように、
        /// 設定ファイルに書けない「,」と「#」も残します。書けるかどうかは <see cref="IsWritable"/> で確かめます。
        /// </summary>
        internal static string NormalizeInput(string value, string name = "値")
        {
            if (value == null)
            {
                throw new ArgumentNullException("value");
            }
            value = value.Trim();
            if (ContainsNewLine(value))
            {
                throw new ArgumentException(string.Format("{0}に改行は使えません。", name));
            }
            return value;
        }

        /// <summary>
        /// 値を設定ファイルに書けるかどうかを返します。「,」は値の終わり、「#」はコメントの始まりを表すため、値には使えません。
        /// </summary>
        internal static bool IsWritable(string value)
        {
            return value.IndexOfAny(new[] { ',', '#' }) < 0;
        }
    }
}
