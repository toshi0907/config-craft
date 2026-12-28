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

        /// <summary>
        /// キーがカテゴリの正規表現に一致した設定の <see cref="UnregisteredSetting.Category"/> を、そのカテゴリにします。
        /// 複数のカテゴリに一致した設定は、<see cref="Categories"/> の順で最初のカテゴリにします。
        /// </summary>
        /// <exception cref="DefinitionDraftException">
        /// 照合が制限時間内に終わりませんでした。設定は1つも変わりません。
        /// </exception>
        public void AssignCategories()
        {
            var matcher = new CategoryMatcher(_draft.Categories);
            // 途中で例外が発生しても何も変えないように、すべて照合してから変える。
            var matches = Items.Select(s => new { Setting = s, Category = matcher.Find(s.Key) })
                .Where(m => m.Category != null)
                .ToList();
            matches.ForEach(m => m.Setting.Category = m.Category);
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
            List<UnregisteredSetting> settings = registered.ToList();
            List<SettingDraft> drafts = settings.Select(s =>
            {
                var draft = new SettingDraft(s.Key);
                s.ApplyTo(draft);
                return draft;
            }).ToList();
            _draft.AddSettings(drafts);
            try
            {
                return _draft.CreateDefinitions();
            }
            catch (DefinitionDraftException ex)
            {
                // 登録先の定義は読み込めているため、誤りがあるのは加えた設定だけ。
                throw new DefinitionDraftException(settings[drafts.IndexOf((SettingDraft)ex.Item)], ex.Message, ex);
            }
            finally
            {
                // 選び直して、もう一度作成できるようにする。
                _draft.RemoveSettings(drafts);
            }
        }
    }
}
