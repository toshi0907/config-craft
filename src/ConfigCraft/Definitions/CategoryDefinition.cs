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
        public CategoryDefinition(
            string name, IEnumerable<string> settingKeys, bool isCheckedInitially = true, string parentName = null)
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
            SettingKeys = settingKeys.Select(FixedDefinition.NormalizeSettingKey).ToList().AsReadOnly();
            IsCheckedInitially = isCheckedInitially;
            if (parentName != null)
            {
                ParentName = parentName.Trim();
                if (ParentName.Length == 0)
                {
                    throw new ArgumentException("上位カテゴリの名称が空です。", "parentName");
                }
            }
        }

        public string Name { get; private set; }

        /// <summary>カテゴリに紐づく設定のキー。</summary>
        public ReadOnlyCollection<string> SettingKeys { get; private set; }

        /// <summary>設定が1つもないファイルを開いた時の、チェックの初期状態。</summary>
        public bool IsCheckedInitially { get; private set; }

        /// <summary>上位カテゴリの名称。最上位なら null。</summary>
        public string ParentName { get; private set; }
    }
}
