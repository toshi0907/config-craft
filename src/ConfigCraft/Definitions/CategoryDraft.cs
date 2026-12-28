using System.Collections.Generic;
using System.Linq;

namespace ConfigCraft.Definitions
{
    /// <summary>編集中のカテゴリ。誤りのある途中の内容も保持します。</summary>
    public sealed class CategoryDraft
    {
        // 編集を始めた時の正規表現と、それを Patterns の形にした文字列。
        private readonly ICollection<string> _originalPatterns = new string[0];
        private readonly string _originalPatternsText = string.Empty;

        internal CategoryDraft(string name)
        {
            Name = name;
            Patterns = string.Empty;
            IsCheckedInitially = true;
        }

        internal CategoryDraft(CategoryDefinition definition)
            : this(definition.Name)
        {
            OriginalName = definition.Name;
            IsCheckedInitially = definition.IsCheckedInitially;
            _originalPatterns = definition.Patterns;
            _originalPatternsText = string.Join("\r\n", _originalPatterns);
            Patterns = _originalPatternsText;
        }

        /// <summary>編集を始めた時の名称。新しく追加したカテゴリなら null。</summary>
        public string OriginalName { get; private set; }

        public string Name { get; set; }

        /// <summary>上位カテゴリ。最上位なら null。</summary>
        public CategoryDraft Parent { get; set; }

        /// <summary>設定が1つもないファイルを開いた時の、チェックの初期状態。</summary>
        public bool IsCheckedInitially { get; set; }

        /// <summary>自動で振り分ける設定のキーの正規表現。1行に1つ書きます。空か空白だけの行は無視します。</summary>
        public string Patterns { get; set; }

        /// <summary>正規表現を1つずつに分けます。前後の空白も正規表現の一部として残します。</summary>
        internal IEnumerable<string> GetPatterns()
        {
            // 改行を含む正規表現も、変えていなければ、分けずに元のまま残す。
            return Patterns == _originalPatternsText
                ? _originalPatterns
                : Patterns.Replace("\r\n", "\n").Split('\n').Where(p => !string.IsNullOrWhiteSpace(p));
        }
    }
}
