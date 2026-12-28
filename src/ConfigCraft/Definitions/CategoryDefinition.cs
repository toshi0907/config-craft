using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定の表示をまとめて切り替えるカテゴリの定義を表します。作成後に内容は変わりません。
    /// </summary>
    public sealed class CategoryDefinition
    {
        /// <param name="name">画面に表示する名称。前後の空白は無視します。</param>
        /// <param name="settingKeys">カテゴリに紐づける設定の <see cref="SettingDefinition.Key"/>。</param>
        /// <param name="isCheckedInitially">設定が1つもないファイルを開いた時の、チェックの初期状態。</param>
        /// <param name="parentName">上位カテゴリの名称。前後の空白は無視します。最上位なら null。</param>
        /// <param name="patterns">自動で振り分ける設定のキーの正規表現。省略時は自動で振り分けません。</param>
        public CategoryDefinition(
            string name,
            IEnumerable<string> settingKeys,
            bool isCheckedInitially = true,
            string parentName = null,
            IEnumerable<string> patterns = null)
        {
            if (name == null)
            {
                throw new ArgumentNullException("name");
            }
            if (settingKeys == null)
            {
                throw new ArgumentNullException("settingKeys");
            }
            Name = name.Trim();
            if (Name.Length == 0)
            {
                throw new ArgumentException("カテゴリの名称が空です。", "name");
            }
            SettingKeys = NormalizeKeys(settingKeys);
            IsCheckedInitially = isCheckedInitially;
            if (parentName != null)
            {
                ParentName = parentName.Trim();
                if (ParentName.Length == 0)
                {
                    throw new ArgumentException("上位カテゴリの名称が空です。", "parentName");
                }
            }
            Patterns = (patterns ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            // 誤りがあれば例外になる。
            CategoryMatcher.CreateRegexes(Patterns);
        }

        public string Name { get; private set; }

        /// <summary>カテゴリに紐づく設定のキー。</summary>
        public ReadOnlyCollection<string> SettingKeys { get; private set; }

        /// <summary>設定が1つもないファイルを開いた時の、チェックの初期状態。</summary>
        public bool IsCheckedInitially { get; private set; }

        /// <summary>上位カテゴリの名称。最上位なら null。</summary>
        public string ParentName { get; private set; }

        /// <summary>
        /// 自動で振り分ける設定のキーの正規表現。1つでも一致すれば、このカテゴリに一致したと見なします。
        /// </summary>
        public ReadOnlyCollection<string> Patterns { get; private set; }

        /// <summary>紐づける設定だけが違う定義を作成します。</summary>
        internal CategoryDefinition WithSettingKeys(IEnumerable<string> settingKeys)
        {
            // 確かめ終えた正規表現を、もう一度解析しないように写す。
            var category = (CategoryDefinition)MemberwiseClone();
            category.SettingKeys = NormalizeKeys(settingKeys);
            return category;
        }

        private static ReadOnlyCollection<string> NormalizeKeys(IEnumerable<string> settingKeys)
        {
            return settingKeys.Select(FixedDefinition.NormalizeSettingKey).ToList().AsReadOnly();
        }
    }
}
