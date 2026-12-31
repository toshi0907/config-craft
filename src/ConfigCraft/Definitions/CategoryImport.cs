using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Config;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定を登録するカテゴリの一覧です。1行に1つ、「key,カテゴリ,親カテゴリ」の CSV 形式で書きます。
    /// </summary>
    public sealed class CategoryImport
    {
        /// <summary>読み込むファイルの大きさの上限。</summary>
        public const int MaxFileSize = 20 * 1024 * 1024;

        /// <summary>行の数と、登録する設定とカテゴリの組の数の上限。</summary>
        public const int MaxRowCount = 300000;

        /// <summary>カテゴリの数の上限。親カテゴリとしてだけ書かれたものも数えます。</summary>
        public const int MaxCategoryCount = 20000;

        /// <summary>
        /// 1つの設定を登録するカテゴリの数の上限。値の比較などに、この数の2乗に比例する時間がかかります。
        /// </summary>
        public const int MaxCategoryCountPerKey = 100;

        /// <summary>
        /// 登録する設定とカテゴリの組の、カテゴリの名称の長さの合計の上限。大きすぎて保存できない定義になることを防ぎます。
        /// </summary>
        public const int MaxTotalNameLength = 10000000;

        /// <summary>キーとカテゴリの名称の長さの上限。長すぎる名称は、保存する時の検査に時間がかかります。</summary>
        public const int MaxNameLength = 200;

        private static readonly string[] Header = { "key", "カテゴリ", "親カテゴリ" };

        private CategoryImport(IList<Row> rows)
        {
            Rows = new ReadOnlyCollection<Row>(rows);
        }

        /// <summary>見出しと空行を除いた、すべての行。同じカテゴリの行の <see cref="Row.Parent"/> は、どれも同じです。</summary>
        public ReadOnlyCollection<Row> Rows { get; private set; }

        /// <summary>ファイルを読み込みます。</summary>
        /// <exception cref="CategoryImportException">読み込めないか、内容に誤りがあります。</exception>
        public static CategoryImport Load(string path)
        {
            try
            {
                return Parse(ConfigEncoding.DecodeShiftJis(ReadAllBytes(path)));
            }
            catch (FileNotFoundException ex)
            {
                throw new CategoryImportException("ファイルがありません。", ex);
            }
            catch (DecoderFallbackException ex)
            {
                throw new CategoryImportException(
                    "文字コードが Shift-JIS ではありません。Shift-JIS（メモ帳では「ANSI」）で保存し直してください。", ex);
            }
            catch (IOException ex)
            {
                throw new CategoryImportException(ex.Message, ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new CategoryImportException(ex.Message, ex);
            }
        }

        /// <exception cref="CategoryImportException">内容に誤りがあります。</exception>
        public static CategoryImport Parse(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException("text");
            }
            var rows = new List<Row>();
            var firstRows = new Dictionary<string, Row>();
            var categories = new HashSet<string>();
            var categoriesByKey = new Dictionary<string, HashSet<string>>();
            using (var reader = new StringReader(text))
            {
                bool isFirst = true;
                string line;
                for (int lineNumber = 1; (line = reader.ReadLine()) != null; lineNumber++)
                {
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }
                    List<string> fields = SplitFields(line, lineNumber);
                    // 行と同じく、見出しの親カテゴリも、空にするか列ごと省略できる。
                    bool isHeader = isFirst && fields.Count > 1 && fields.Take(2).SequenceEqual(Header.Take(2))
                        && (fields.Count == 2 || fields[2].Length == 0 || fields[2] == Header[2]);
                    isFirst = false;
                    if (isHeader)
                    {
                        continue;
                    }
                    Row row = CreateRow(fields, lineNumber);

                    Row firstRow;
                    if (!firstRows.TryGetValue(row.Category, out firstRow))
                    {
                        firstRows.Add(row.Category, row);
                    }
                    else if (firstRow.Parent != row.Parent)
                    {
                        throw new CategoryImportException(lineNumber, string.Format(
                            "同じカテゴリの親カテゴリが、{0}行目と違います。", firstRow.LineNumber));
                    }
                    HashSet<string> keyCategories;
                    if (!categoriesByKey.TryGetValue(row.Key, out keyCategories))
                    {
                        keyCategories = new HashSet<string>();
                        categoriesByKey.Add(row.Key, keyCategories);
                    }
                    if (!keyCategories.Add(row.Category))
                    {
                        throw new CategoryImportException(lineNumber, "同じ key とカテゴリの行が、前にもあります。");
                    }
                    if (keyCategories.Count > MaxCategoryCountPerKey)
                    {
                        throw new CategoryImportException(lineNumber, string.Format(
                            "同じ key の行が多すぎます。{0} 行までにしてください。", MaxCategoryCountPerKey));
                    }
                    categories.Add(row.Category);
                    if (row.Parent != null)
                    {
                        categories.Add(row.Parent);
                    }
                    if (categories.Count > MaxCategoryCount)
                    {
                        throw new CategoryImportException(
                            lineNumber, string.Format("カテゴリが多すぎます。{0} 個までにしてください。", MaxCategoryCount));
                    }
                    if (rows.Count == MaxRowCount)
                    {
                        throw new CategoryImportException(
                            lineNumber, string.Format("行が多すぎます。{0} 行までにしてください。", MaxRowCount));
                    }
                    rows.Add(row);
                }
            }
            if (rows.Count == 0)
            {
                throw new CategoryImportException("読み込む行がありません。");
            }
            return new CategoryImport(rows);
        }

        private static byte[] ReadAllBytes(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > MaxFileSize)
                {
                    throw new CategoryImportException(string.Format(
                        "ファイルが大きすぎます。{0} MB までにしてください。", MaxFileSize / 1024 / 1024));
                }
                using (var reader = new BinaryReader(stream))
                {
                    return reader.ReadBytes((int)stream.Length);
                }
            }
        }

        /// <summary>行を項目に分け、「"」の囲みと前後の空白を取り除きます。</summary>
        private static List<string> SplitFields(string line, int lineNumber)
        {
            var fields = new List<string>();
            int index = 0;
            while (true)
            {
                if (fields.Count == Header.Length)
                {
                    throw new CategoryImportException(
                        lineNumber, "項目が多すぎます。「,」を含む名称は「\"」で囲んでください。");
                }
                while (index < line.Length && char.IsWhiteSpace(line[index]))
                {
                    index++;
                }
                bool isQuoted = index < line.Length && line[index] == '"';
                string field = isQuoted ? ReadQuotedField(line, lineNumber, ref index) : string.Empty;
                int end = line.IndexOf(',', index);
                string rest = line.Substring(index, (end < 0 ? line.Length : end) - index);
                if (isQuoted ? !string.IsNullOrWhiteSpace(rest) : rest.IndexOf('"') >= 0)
                {
                    throw new CategoryImportException(
                        lineNumber, "「\"」の書き方が正しくありません。項目の全体を「\"」で囲み、中の「\"」は「\"\"」と書いてください。");
                }
                field = (isQuoted ? field : rest).Trim();
                if (field.Any(char.IsControl))
                {
                    throw new CategoryImportException(lineNumber, "タブなどの制御文字は使えません。");
                }
                if (field.Length > MaxNameLength)
                {
                    throw new CategoryImportException(
                        lineNumber, string.Format("項目が長すぎます。{0} 文字までにしてください。", MaxNameLength));
                }
                fields.Add(field);
                if (end < 0)
                {
                    return fields;
                }
                index = end + 1;
            }
        }

        /// <summary>「"」で囲んだ項目の中の文字を返し、<paramref name="index"/> を、終わりの「"」の後ろへ進めます。</summary>
        private static string ReadQuotedField(string line, int lineNumber, ref int index)
        {
            var field = new StringBuilder();
            for (index++; index < line.Length; index++)
            {
                if (line[index] == '"')
                {
                    index++;
                    if (index == line.Length || line[index] != '"')
                    {
                        return field.ToString();
                    }
                }
                field.Append(line[index]);
            }
            throw new CategoryImportException(lineNumber, "「\"」が閉じられていません。名称に改行は使えません。");
        }

        private static Row CreateRow(List<string> fields, int lineNumber)
        {
            if (fields.Count < 2)
            {
                throw new CategoryImportException(lineNumber, "「key,カテゴリ,親カテゴリ」の形ではありません。");
            }
            string key;
            try
            {
                key = EntryLine.NormalizeKey(fields[0]);
            }
            catch (ArgumentException ex)
            {
                throw new CategoryImportException(lineNumber, ex.Message);
            }
            if (fields[1].Length == 0)
            {
                throw new CategoryImportException(lineNumber, "カテゴリが空です。");
            }
            return new Row(
                lineNumber, key, fields[1], fields.Count < 3 || fields[2].Length == 0 ? null : fields[2]);
        }

        /// <summary>設定を1つのカテゴリに登録する行。</summary>
        public sealed class Row
        {
            internal Row(int lineNumber, string key, string category, string parent)
            {
                LineNumber = lineNumber;
                Key = key;
                Category = category;
                Parent = parent;
            }

            /// <summary>行の番号（1から始まる）。</summary>
            public int LineNumber { get; private set; }

            /// <summary>設定ファイルに書くキー。</summary>
            public string Key { get; private set; }

            public string Category { get; private set; }

            /// <summary>カテゴリの上位カテゴリ。最上位なら null。</summary>
            public string Parent { get; private set; }
        }
    }
}
