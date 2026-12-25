namespace ConfigCraft.Definitions
{
    /// <summary>編集中のカテゴリ。誤りのある途中の内容も保持します。</summary>
    public sealed class CategoryDraft
    {
        internal CategoryDraft(string name)
        {
            Name = name;
            IsCheckedInitially = true;
        }

        /// <summary>編集を始めた時の名称。新しく追加したカテゴリなら null。</summary>
        public string OriginalName { get; internal set; }

        public string Name { get; set; }

        /// <summary>上位カテゴリ。最上位なら null。</summary>
        public CategoryDraft Parent { get; set; }

        /// <summary>設定が1つもないファイルを開いた時の、チェックの初期状態。</summary>
        public bool IsCheckedInitially { get; set; }
    }
}
