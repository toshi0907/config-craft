using System;
using System.Collections.Generic;
using ConfigCraft.Config;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 同じ設定の行が、前の行にもあることを表します。
    /// 固定値の設定は、値が違えば別の設定なので、重複として扱いません。定義にない設定も同じです。
    /// </summary>
    public sealed class DuplicateEntry
    {
        private DuplicateEntry(string key, int firstLineNumber, int lineNumber)
        {
            Key = key;
            FirstLineNumber = firstLineNumber;
            LineNumber = lineNumber;
        }

        /// <summary>行に書かれているキー。</summary>
        public string Key { get; private set; }

        /// <summary>同じ設定の、最初の行の番号（1から始まる）。</summary>
        public int FirstLineNumber { get; private set; }

        /// <summary>重複している行の番号（1から始まる）。</summary>
        public int LineNumber { get; private set; }

        /// <summary>重複している行を、行の順にすべて返します。</summary>
        public static IList<DuplicateEntry> Find(ConfigDocument document, SettingDefinitions definitions)
        {
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            var duplicates = new List<DuplicateEntry>();
            var firstLineNumbers = new Dictionary<string, int>();
            for (int i = 0; i < document.Lines.Count; i++)
            {
                var entry = document.Lines[i] as EntryLine;
                SettingDefinition definition = entry == null ? null : definitions.FindForEntry(entry);
                if (definition == null)
                {
                    continue;
                }
                int firstLineNumber;
                if (firstLineNumbers.TryGetValue(definition.Key, out firstLineNumber))
                {
                    duplicates.Add(new DuplicateEntry(entry.Key, firstLineNumber, i + 1));
                }
                else
                {
                    firstLineNumbers.Add(definition.Key, i + 1);
                }
            }
            return duplicates;
        }
    }
}
