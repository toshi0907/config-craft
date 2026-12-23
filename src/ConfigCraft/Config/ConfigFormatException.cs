using System;

namespace ConfigCraft.Config
{
    /// <summary>
    /// 設定ファイルに形式の誤った行があることを表します。
    /// </summary>
    public class ConfigFormatException : FormatException
    {
        public ConfigFormatException(int lineNumber, string reason)
            : base(string.Format("{0}行目: {1}", lineNumber, reason))
        {
            LineNumber = lineNumber;
        }

        /// <summary>誤りのある行の番号（1から始まる）。</summary>
        public int LineNumber { get; private set; }
    }
}
