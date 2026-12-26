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
            // 同じキーで値が違うものは、値ごとに別の設定として扱えるように分けて並べる。
            var entries = document.Entries
                .Where(e => definitions.FindForEntry(e) == null)
                .Select(e => new { e.Key, e.Value })
                .Distinct()
                .ToList();
            var fixedKeys = new HashSet<string>(definitions.Items.OfType<FixedDefinition>().Select(d => d.EntryKey)
                .Concat(entries.GroupBy(e => e.Key).Where(g => g.Count() > 1).Select(g => g.Key)));
            Items = entries
                .Select(e => new UnregisteredSetting(e.Key, e.Value, fixedKeys.Contains(e.Key)))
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
        /// <exception cref="DefinitionDraftException">
        /// キーがほかの設定と重なっています。Item は、重なっている <see cref="UnregisteredSetting"/> です。
        /// </exception>
        public SettingDefinitions CreateDefinitions(IEnumerable<UnregisteredSetting> registered)
        {
            if (registered == null)
            {
                throw new ArgumentNullException("registered");
            }
            var added = new Dictionary<object, UnregisteredSetting>();
            try
            {
                foreach (UnregisteredSetting setting in registered)
                {
                    SettingDraft draft = _draft.AddSetting(null, null);
                    added.Add(draft, setting);
                    setting.ApplyTo(draft);
                }
                return _draft.CreateDefinitions();
            }
            catch (DefinitionDraftException ex)
            {
                // 登録先の定義は読み込めているため、誤りがあるのは加えた設定だけ。
                throw new DefinitionDraftException(added[ex.Item], ex.Message, ex);
            }
            finally
            {
                // 選び直して、もう一度作成できるようにする。
                foreach (SettingDraft draft in added.Keys)
                {
                    _draft.Remove(draft);
                }
            }
        }
    }
}
