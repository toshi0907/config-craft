namespace ConfigCraft.Definitions
{
    /// <summary>カテゴリの一覧を、編集中の定義に反映した結果。</summary>
    public sealed class CategoryImportResult
    {
        internal CategoryImportResult(int settingCount, int addedSettingCount, int addedCategoryCount, bool isChanged)
        {
            SettingCount = settingCount;
            AddedSettingCount = addedSettingCount;
            AddedCategoryCount = addedCategoryCount;
            IsChanged = isChanged;
        }

        /// <summary>一覧にあった設定の数。新しく追加した設定も含みます。</summary>
        public int SettingCount { get; private set; }

        /// <summary>新しく追加した設定の数。</summary>
        public int AddedSettingCount { get; private set; }

        /// <summary>新しく追加したカテゴリの数。</summary>
        public int AddedCategoryCount { get; private set; }

        /// <summary>編集中の定義が変わったかどうか。</summary>
        public bool IsChanged { get; private set; }
    }
}
