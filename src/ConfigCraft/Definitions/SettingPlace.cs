namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定と、それを登録したカテゴリの組を表します。複数のカテゴリに登録した設定は、カテゴリごとに別々の箇所になり、
    /// 値とチェックを別々に持ちます。カテゴリのない設定は、カテゴリが null の箇所を1つだけ持ちます。
    /// </summary>
    public sealed class SettingPlace
    {
        internal SettingPlace(SettingDefinition definition, CategoryDefinition category, int index, bool isShared)
        {
            Definition = definition;
            Category = category;
            Index = index;
            IsShared = isShared;
        }

        public SettingDefinition Definition { get; private set; }

        /// <summary>設定の <see cref="SettingDefinition.Key"/>。</summary>
        public string Key
        {
            get { return Definition.Key; }
        }

        /// <summary>登録したカテゴリ。カテゴリのない設定なら null。</summary>
        public CategoryDefinition Category { get; private set; }

        /// <summary>設定を登録したカテゴリの中で何番目か。先頭は 0。小さいものほど、設定の行として書くことを優先します。</summary>
        public int Index { get; private set; }

        /// <summary>設定を複数のカテゴリに登録しているかどうか。</summary>
        public bool IsShared { get; private set; }

        /// <summary>どの箇所かを見分けられる名前を返します。複数のカテゴリに登録していなければ、指定した名前のままです。</summary>
        internal string AddCategoryName(string name)
        {
            return IsShared ? string.Format("{0}（カテゴリ「{1}」）", name, Category.Name) : name;
        }
    }
}
