using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ConfigCraft.Config
{
    /// <summary>
    /// 「key=value,」形式の設定ファイル全体を表します。
    /// コメントと空行も行として保持するため、読み込んで保存しても失われません。
    /// </summary>
    public class ConfigDocument
    {
        // BOM なしの UTF-8。不正なバイト列は文字化けさせず例外にする。
        private static readonly Encoding FileEncoding = new UTF8Encoding(false, true);

        private readonly List<ConfigLine> _lines = new List<ConfigLine>();

        /// <summary>コメントと空行を含むすべての行。</summary>
        public IList<ConfigLine> Lines
        {
            get { return _lines; }
        }

        /// <summary>設定行のみをファイル内の順序で返します。</summary>
        public IEnumerable<EntryLine> Entries
        {
            get { return _lines.OfType<EntryLine>(); }
        }

        /// <summary>文字列を解析します。</summary>
        /// <exception cref="ConfigFormatException">形式の誤った行があります。</exception>
        public static ConfigDocument Parse(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException("text");
            }

            var document = new ConfigDocument();
            using (var reader = new StringReader(text))
            {
                string line;
                int lineNumber = 0;
                while ((line = reader.ReadLine()) != null)
                {
                    lineNumber++;
                    document._lines.Add(ParseLine(line.Trim(), lineNumber));
                }
            }
            return document;
        }

        /// <summary>UTF-8 のファイルを読み込みます。BOM の有無は問いません。</summary>
        /// <exception cref="DecoderFallbackException">UTF-8 として読み込めません。</exception>
        /// <exception cref="ConfigFormatException">形式の誤った行があります。</exception>
        public static ConfigDocument Load(string path)
        {
            return Parse(File.ReadAllText(path, FileEncoding));
        }

        /// <summary>BOM なしの UTF-8 でファイルに保存します。</summary>
        public void Save(string path)
        {
            File.WriteAllText(path, ToText(), FileEncoding);
        }

        /// <summary>ファイルに書き出す文字列を返します。改行は CRLF です。</summary>
        public string ToText()
        {
            return string.Concat(_lines.Select(line => line.ToText() + "\r\n"));
        }

        private static ConfigLine ParseLine(string line, int lineNumber)
        {
            if (line.Length == 0)
            {
                return new BlankLine();
            }
            if (line[0] == '#')
            {
                return new CommentLine(line.Substring(1));
            }

            int separator = line.IndexOf('=');
            if (separator < 0)
            {
                throw new ConfigFormatException(lineNumber, "「=」がありません。");
            }
            if (line.Substring(0, separator).Trim().Length == 0)
            {
                throw new ConfigFormatException(lineNumber, "キーが空です。");
            }
            if (line[line.Length - 1] != ',')
            {
                throw new ConfigFormatException(lineNumber, "行末に「,」がありません。");
            }

            string value = line.Substring(separator + 1, line.Length - separator - 2);
            return new EntryLine(line.Substring(0, separator), value);
        }
    }
}
