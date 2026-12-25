using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ConfigCraft.Config;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定ファイルに書かれている設定のうち、設定定義ファイルに定義がないものをまとめ、選んだものを定義に加えます。
    /// </summary>
    public sealed class UnregisteredSettings
    {
        private readonly DefinitionDraft _draft;

        /// <param name="definitions">登録先の定義。</param>
        /// <param name="document">開いた設定ファイル。</param>
        public UnregisteredSettings(SettingDefinitions definitions, ConfigDocument document)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }
            Definitions = definitions;
            _draft = new DefinitionDraft(definitions);
            // 同じキーが重複していれば、定義のある設定と同じく、最後の値を使う。
            Items = document.Entries
                .Where(e => definitions.Find(e.Key) == null)
                .GroupBy(e => e.Key)
                .Select(g => new UnregisteredSetting(g.Key, g.Last().Value))
                .ToList().AsReadOnly();
        }

        /// <summary>登録先の定義。</summary>
        public SettingDefinitions Definitions { get; private set; }

        /// <summary>定義がない設定。設定ファイルに書かれている順序で並びます。</summary>
        public ReadOnlyCollection<UnregisteredSetting> Items { get; private set; }

        /// <summary>登録先に選べるカテゴリ。</summary>
        public ReadOnlyCollection<CategoryDraft> Categories
        {
            get { return _draft.Categories; }
        }

        /// <summary>指定した設定を、登録先の定義の末尾に加えた定義を作成します。</summary>
        /// <param name="registered"><see cref="Items"/> のうち、登録するもの。</param>
        public SettingDefinitions CreateDefinitions(IEnumerable<UnregisteredSetting> registered)
        {
            if (registered == null)
            {
                throw new ArgumentNullException("registered");
            }
            var added = new List<SettingDraft>();
            try
            {
                foreach (UnregisteredSetting setting in registered)
                {
                    SettingDraft draft = _draft.AddSetting(null, null);
                    added.Add(draft);
                    setting.ApplyTo(draft);
                }
                return _draft.CreateDefinitions();
            }
            finally
            {
                // 選び直して、もう一度作成できるようにする。
                added.ForEach(_draft.Remove);
            }
        }
    }
}
