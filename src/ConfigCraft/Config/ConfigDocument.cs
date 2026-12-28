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

        /// <summary>
        /// Shift-JIS、UTF-8、EUC-JP のファイルを、文字コードを判定して読み込みます。UTF-8 の BOM の有無は問いません。
        /// </summary>
        /// <exception cref="DecoderFallbackException">どの文字コードとしても読み込めません。</exception>
        /// <exception cref="ConfigFormatException">形式の誤った行があります。</exception>
        public static ConfigDocument Load(string path)
        {
            return Parse(ConfigEncoding.DecodeAny(File.ReadAllBytes(path)));
        }

        /// <summary>
        /// 読み込んだ時の文字コードによらず、Shift-JIS でファイルに保存します。
        /// 保存できなかった場合、元のファイルは変更しません。
        /// </summary>
        /// <exception cref="EncoderFallbackException">Shift-JIS で表せない文字があります。</exception>
        /// <exception cref="IOException">書き込めないか、保存すると、次に開いた時に別の文字コードと取り違えます。</exception>
        public void Save(string path)
        {
            string text = ToText();
            byte[] bytes = ConfigEncoding.EncodeShiftJis(text);
            // 気付かないうちに文字化けした値を使わないように、開き直しても同じ内容になることを確かめる。
            if (ConfigEncoding.DecodeAny(bytes) != text)
            {
                throw new IOException(
                    "Shift-JIS で保存すると、次に開いた時に別の文字コードと取り違えて文字化けする内容です。"
                    + "「# あ」のように、全角のひらがなを含むコメントの行を加えてください。");
            }
            SafeFile.WriteAllBytes(path, bytes);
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

            // 値に「,」と「#」は使えないため、最初の「,」が値の終わりになる。
            int end = line.IndexOfAny(new[] { ',', '#' }, separator + 1);
            if (end < 0)
            {
                throw new ConfigFormatException(lineNumber, "行末に「,」がありません。");
            }
            if (line[end] == '#')
            {
                throw new ConfigFormatException(
                    lineNumber, "値に「#」は使えません。コメントは、値の終わりの「,」の後ろに書いてください。");
            }
            string comment = line.Substring(end + 1);
            if (!EntryLine.IsComment(comment))
            {
                throw new ConfigFormatException(
                    lineNumber, "値に「,」は使えません。値の終わりの「,」の後ろには、「#」で始まるコメントだけを書けます。");
            }
            return new EntryLine(
                line.Substring(0, separator), line.Substring(separator + 1, end - separator - 1), comment);
        }
    }
}
