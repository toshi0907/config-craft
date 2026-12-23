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

        /// <summary>ファイルを読み込みます。BOM がある場合は encoding より優先されます。</summary>
        /// <exception cref="ConfigFormatException">形式の誤った行があります。</exception>
        public static ConfigDocument Load(string path, Encoding encoding)
        {
            return Parse(File.ReadAllText(path, encoding));
        }

        /// <summary>ファイルに保存します。</summary>
        public void Save(string path, Encoding encoding)
        {
            File.WriteAllText(path, ToText(), encoding);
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
