using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 編集中の設定定義ファイル全体を表します。カテゴリは名称ではなくオブジェクトで参照するため、
    /// 名称を変えても、下位のカテゴリと属する設定の指定は変わりません。
    /// </summary>
    public sealed class DefinitionDraft
    {
        private readonly List<CategoryDraft> _categories = new List<CategoryDraft>();
        private readonly List<SettingDraft> _settings;

        public DefinitionDraft(SettingDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            Dictionary<string, CategoryDraft> byName = definitions.Categories.ToDictionary(
                c => c.Name, c => new CategoryDraft(c));
            foreach (CategoryDefinition category in definitions.Categories)
            {
                CategoryDraft draft = byName[category.Name];
                draft.Parent = category.ParentName == null ? null : byName[category.ParentName];
                _categories.Add(draft);
            }
            _settings = definitions.Items.Select(d =>
            {
                var setting = new SettingDraft(d);
                foreach (SettingPlace place in definitions.GetPlaces(d.Key).Where(p => p.Category != null))
                {
                    setting.Categories.Add(byName[place.Category.Name]);
                }
                return setting;
            }).ToList();
            Categories = _categories.AsReadOnly();
            Settings = _settings.AsReadOnly();
        }

        /// <summary>すべてのカテゴリ。ファイルに書く順序で並びます。</summary>
        public ReadOnlyCollection<CategoryDraft> Categories { get; private set; }

        /// <summary>すべての設定。ファイルに書く順序で並びます。</summary>
        public ReadOnlyCollection<SettingDraft> Settings { get; private set; }

        /// <summary>編集を始めた時からの、設定のキーの変更。</summary>
        public NameChanges KeyChanges
        {
            get
            {
                return new NameChanges(_settings
                    .Where(s => s.ContinuesOriginal && s.OriginalKey != s.CurrentKey)
                    .ToDictionary(s => s.CurrentKey, s => s.OriginalKey));
            }
        }

        /// <summary>編集を始めた時からの、カテゴリの名称の変更。</summary>
        public NameChanges CategoryNameChanges
        {
            get
            {
                return new NameChanges(_categories
                    .Where(c => c.OriginalName != null && c.OriginalName != c.Name.Trim())
                    .ToDictionary(c => c.Name.Trim(), c => c.OriginalName));
            }
        }

        /// <summary>カテゴリを、指定したカテゴリのすぐ後ろに同じ階層で追加します。</summary>
        /// <param name="previous">null なら、最上位の末尾に追加します。</param>
        public CategoryDraft AddCategory(CategoryDraft previous)
        {
            var category = new CategoryDraft(CreateUniqueName("新しいカテゴリ", _categories.Select(c => c.Name)))
            {
                Parent = previous == null ? null : previous.Parent
            };
            _categories.Insert(previous == null ? _categories.Count : _categories.IndexOf(previous) + 1, category);
            return category;
        }

        /// <summary>設定を追加します。</summary>
        /// <param name="category">属するカテゴリ。なければ null。</param>
        /// <param name="previous">この設定のすぐ後ろに追加します。null なら末尾に追加します。</param>
        public SettingDraft AddSetting(CategoryDraft category, SettingDraft previous)
        {
            var setting = new SettingDraft(CreateUniqueName("new_setting", _settings.Select(s => s.Key)));
            if (category != null)
            {
                setting.Categories.Add(category);
            }
            _settings.Insert(previous == null ? _settings.Count : _settings.IndexOf(previous) + 1, setting);
            return setting;
        }

        /// <summary>設定をまとめて末尾に追加します。キーがほかの設定と重ならないかどうかは、定義を作成する時に確かめます。</summary>
        internal void AddSettings(IEnumerable<SettingDraft> settings)
        {
            _settings.AddRange(settings);
        }

        /// <summary>設定をまとめて削除します。</summary>
        internal void RemoveSettings(ICollection<SettingDraft> settings)
        {
            var removed = new HashSet<SettingDraft>(settings);
            _settings.RemoveAll(removed.Contains);
        }

        /// <summary>
        /// カテゴリを削除し、下位のカテゴリと属する設定を、削除したカテゴリの上位カテゴリへ移します。
        /// ほかのカテゴリにも属する設定は、削除したカテゴリから外すだけにします。
        /// </summary>
        public void Remove(CategoryDraft category)
        {
            List<CategoryDraft> children = _categories.Where(c => c.Parent == category).ToList();
            foreach (CategoryDraft child in children)
            {
                child.Parent = category.Parent;
                _categories.Remove(child);
            }
            // 下位のカテゴリが、削除したカテゴリのあった場所に並ぶようにする。
            int index = _categories.IndexOf(category);
            _categories.RemoveAt(index);
            _categories.InsertRange(index, children);
            foreach (SettingDraft setting in _settings)
            {
                if (setting.Categories.Remove(category) && setting.Categories.Count == 0 && category.Parent != null)
                {
                    setting.Categories.Add(category.Parent);
                }
            }
        }

        public void Remove(SettingDraft setting)
        {
            _settings.Remove(setting);
        }

        /// <summary>同じ階層の中で、1つ前か後ろへ動かします。端にあれば何もしません。</summary>
        /// <returns>動かせば true。</returns>
        public bool Move(CategoryDraft category, bool forward)
        {
            return Move(_categories, category, c => c.Parent == category.Parent, forward);
        }

        /// <summary>同じカテゴリの中で、1つ前か後ろへ動かします。端にあれば何もしません。</summary>
        /// <param name="setting">動かす設定。</param>
        /// <param name="category">設定が属するカテゴリのうち、並べ替えるもの。カテゴリのない設定なら null。</param>
        /// <param name="forward">後ろへ動かすなら true。</param>
        /// <returns>動かせば true。</returns>
        public bool Move(SettingDraft setting, CategoryDraft category, bool forward)
        {
            return Move(_settings, setting, s => s.IsIn(category), forward);
        }

        /// <summary>上位カテゴリに指定できるカテゴリを返します。循環しないように、自身とすべての下位を除きます。</summary>
        public IEnumerable<CategoryDraft> GetPossibleParents(CategoryDraft category)
        {
            ILookup<CategoryDraft, CategoryDraft> children = _categories.ToLookup(c => c.Parent);
            var excluded = new HashSet<CategoryDraft>();
            var remaining = new Stack<CategoryDraft>();
            remaining.Push(category);
            while (remaining.Count > 0)
            {
                CategoryDraft current = remaining.Pop();
                excluded.Add(current);
                foreach (CategoryDraft child in children[current])
                {
                    remaining.Push(child);
                }
            }
            return _categories.Where(c => !excluded.Contains(c));
        }

        /// <summary>
        /// カテゴリのない設定を、キーがカテゴリの正規表現に一致すれば、そのカテゴリに移します。
        /// 複数のカテゴリに一致した設定は、<see cref="Categories"/> の順で最初のカテゴリに移します。
        /// </summary>
        /// <returns>カテゴリに移した設定の数。</returns>
        /// <exception cref="DefinitionDraftException">
        /// 正規表現に誤りがあるか、照合が制限時間内に終わりませんでした。設定は1つも変わりません。Item は、そのカテゴリです。
        /// </exception>
        public int AssignCategories()
        {
            var matcher = new CategoryMatcher(_categories);
            // 途中で例外が発生しても何も変えないように、すべて照合してから移す。
            var matches = _settings
                .Where(s => s.Categories.Count == 0)
                .Select(s => new { Setting = s, Category = matcher.Find(s.Key.Trim()) })
                .Where(m => m.Category != null)
                .ToList();
            matches.ForEach(m => m.Setting.Categories.Add(m.Category));
            return matches.Count;
        }

        /// <summary>
        /// 一覧にある設定のカテゴリと、カテゴリの上位カテゴリを、一覧のとおりに置き換えます。
        /// 編集中の定義にない設定とカテゴリは、末尾に追加します。一覧にない設定と、上位カテゴリとしてだけ書かれた
        /// カテゴリの上位は変えません。
        /// 一覧では固定値を区別できないため、固定値の設定は、同じキーのすべてに反映します。
        /// </summary>
        /// <exception cref="CategoryImportException">カテゴリの階層が循環するか、登録する箇所か、その名称の長さの合計が上限を超えます。何も変わりません。</exception>
        /// <exception cref="DefinitionDraftException">
        /// 編集中の定義に、一覧に書かれた名称のカテゴリが2つ以上あります。何も変わりません。Item は、その2つ目のカテゴリです。
        /// </exception>
        public CategoryImportResult ImportCategories(CategoryImport import)
        {
            if (import == null)
            {
                throw new ArgumentNullException("import");
            }
            // 途中で例外が発生しても何も変えないように、すべて調べてから反映する。
            ILookup<string, CategoryDraft> existing = _categories.ToLookup(c => c.Name.Trim());
            var byName = new Dictionary<string, CategoryDraft>();
            var addedCategories = new List<CategoryDraft>();
            Func<string, CategoryDraft> getCategory = name =>
            {
                CategoryDraft category;
                if (!byName.TryGetValue(name, out category))
                {
                    CategoryDraft duplicate = existing[name].Skip(1).FirstOrDefault();
                    if (duplicate != null)
                    {
                        throw new DefinitionDraftException(
                            duplicate, "編集中のカテゴリに、同じ名称のものが2つ以上あります。名称を変えてから読み込んでください。");
                    }
                    category = existing[name].FirstOrDefault();
                    if (category == null)
                    {
                        category = new CategoryDraft(name);
                        addedCategories.Add(category);
                    }
                    byName.Add(name, category);
                }
                return category;
            };

            var parents = new Dictionary<CategoryDraft, CategoryDraft>();
            var lineNumbers = new Dictionary<CategoryDraft, int>();
            var categoriesByKey = new Dictionary<string, List<CategoryDraft>>();
            var keys = new List<string>();
            foreach (CategoryImport.Row row in import.Rows)
            {
                CategoryDraft parent = row.Parent == null ? null : getCategory(row.Parent);
                CategoryDraft category = getCategory(row.Category);
                if (!parents.ContainsKey(category))
                {
                    parents.Add(category, parent);
                    lineNumbers.Add(category, row.LineNumber);
                }
                List<CategoryDraft> categories;
                if (!categoriesByKey.TryGetValue(row.Key, out categories))
                {
                    categories = new List<CategoryDraft>();
                    categoriesByKey.Add(row.Key, categories);
                    keys.Add(row.Key);
                }
                categories.Add(category);
            }
            ValidateParents(parents, lineNumbers);

            List<SettingDraft> settings = _settings.Where(s => categoriesByKey.ContainsKey(s.Key.Trim())).ToList();
            var existingKeys = new HashSet<string>(settings.Select(s => s.Key.Trim()));
            List<SettingDraft> addedSettings =
                keys.Where(k => !existingKeys.Contains(k)).Select(k => new SettingDraft(k)).ToList();
            settings.AddRange(addedSettings);
            // 同じキーの固定値の設定が多いと、行の数よりずっと多くなることがある。
            if (settings.Sum(s => (long)categoriesByKey[s.Key.Trim()].Count) > CategoryImport.MaxRowCount)
            {
                throw new CategoryImportException(string.Format(
                    "同じ key の設定が多いため、設定とカテゴリの組が多すぎます。{0} 組までにしてください。",
                    CategoryImport.MaxRowCount));
            }
            Dictionary<string, long> nameLengths = categoriesByKey.ToDictionary(
                p => p.Key, p => p.Value.Sum(c => (long)c.Name.Length));
            if (settings.Sum(s => nameLengths[s.Key.Trim()]) > CategoryImport.MaxTotalNameLength)
            {
                throw new CategoryImportException(string.Format(
                    "設定に登録するカテゴリの名称が、全体で長すぎます。合わせて {0} 文字までにしてください。",
                    CategoryImport.MaxTotalNameLength));
            }

            bool isChanged = addedSettings.Count > 0 || addedCategories.Count > 0;
            _categories.AddRange(addedCategories);
            foreach (KeyValuePair<CategoryDraft, CategoryDraft> pair in parents.Where(p => p.Key.Parent != p.Value))
            {
                pair.Key.Parent = pair.Value;
                isChanged = true;
            }
            _settings.AddRange(addedSettings);
            foreach (SettingDraft setting in settings)
            {
                List<CategoryDraft> categories = categoriesByKey[setting.Key.Trim()];
                if (!setting.Categories.SequenceEqual(categories))
                {
                    setting.Categories.Clear();
                    categories.ForEach(setting.Categories.Add);
                    isChanged = true;
                }
            }
            return new CategoryImportResult(settings.Count, addedSettings.Count, addedCategories.Count, isChanged);
        }

        /// <summary>カテゴリ自身と、そのすべての上位カテゴリを、下位から順に返します。</summary>
        public static IEnumerable<CategoryDraft> GetSelfAndAncestors(CategoryDraft category)
        {
            for (; category != null; category = category.Parent)
            {
                yield return category;
            }
        }

        /// <summary>編集中の内容から定義を作成します。</summary>
        /// <exception cref="DefinitionDraftException">内容に誤りがあります。</exception>
        public SettingDefinitions CreateDefinitions()
        {
            var names = new HashSet<string>();
            foreach (CategoryDraft category in _categories)
            {
                string name = category.Name.Trim();
                if (name.Length == 0)
                {
                    throw new DefinitionDraftException(category, "カテゴリの名称が空です。");
                }
                if (!names.Add(name))
                {
                    throw new DefinitionDraftException(category, string.Format("カテゴリ「{0}」が重複しています。", name));
                }
                // 誤りがあれば例外になる。
                CategoryMatcher.CreateRegexes(category);
            }

            var items = new List<SettingDefinition>();
            var keys = new SettingDefinitions.UsedKeys();
            // 前から順に最初の誤りを知らせるため、作成できない設定があっても、すべて作成してから調べる。
            List<KeyValuePair<SettingDefinition, ArgumentException>> results =
                LargeList.Convert(_settings, (setting, index) => TryCreateDefinition(setting));
            for (int i = 0; i < results.Count; i++)
            {
                SettingDraft setting = _settings[i];
                SettingDefinition item = results[i].Key;
                if (item == null)
                {
                    ArgumentException ex = results[i].Value;
                    throw new DefinitionDraftException(
                        setting, string.Format("設定「{0}」: {1}", setting.Key.Trim(), ex.Message), ex);
                }
                string error = keys.Add(item);
                if (error != null)
                {
                    throw new DefinitionDraftException(setting, error);
                }
                items.Add(item);
            }

            List<SettingDraft> sharedSettings = _settings.Where(s => s.Categories.Count > 1).ToList();
            CategoryDraft invalid = sharedSettings.SelectMany(s => s.Categories)
                .FirstOrDefault(c => SettingDefinitions.ContainsNewLine(c.Name.Trim()));
            if (invalid != null)
            {
                throw new DefinitionDraftException(
                    invalid, SettingDefinitions.CreateNewLineError(invalid.Name.Trim()));
            }
            foreach (SettingDraft setting in sharedSettings)
            {
                string error = ListedComment.FindAmbiguity(setting.Categories.Select(c => c.Name.Trim()));
                if (error != null)
                {
                    throw new DefinitionDraftException(
                        setting, string.Format("設定「{0}」: {1}", setting.Key.Trim(), error));
                }
            }
            ILookup<CategoryDraft, string> keysByCategory = _settings
                .SelectMany(s => s.Categories, (s, c) => new { s.CurrentKey, Category = c })
                .ToLookup(r => r.Category, r => r.CurrentKey);
            return new SettingDefinitions(
                items,
                _categories.Select(c => new CategoryDefinition(
                    c.Name,
                    keysByCategory[c],
                    c.IsCheckedInitially,
                    c.Parent == null ? null : c.Parent.Name,
                    c.GetPatterns())),
                sharedSettings.ToDictionary(
                    s => s.CurrentKey, s => (IList<string>)s.Categories.Select(c => c.Name.Trim()).ToArray()));
        }

        /// <summary>上位カテゴリを置き換えても、階層が循環しないことを確かめます。</summary>
        /// <param name="parents">置き換えるカテゴリと、その新しい上位カテゴリ。</param>
        /// <param name="lineNumbers">置き換えるカテゴリが最初に書かれた行。</param>
        private static void ValidateParents(
            Dictionary<CategoryDraft, CategoryDraft> parents, Dictionary<CategoryDraft, int> lineNumbers)
        {
            Func<CategoryDraft, CategoryDraft> getParent = c =>
            {
                CategoryDraft parent;
                return parents.TryGetValue(c, out parent) ? parent : c.Parent;
            };
            // 最上位までたどれると確かめたカテゴリ。
            var valid = new HashSet<CategoryDraft>();
            foreach (CategoryDraft category in parents.Keys)
            {
                var path = new HashSet<CategoryDraft>();
                CategoryDraft current = category;
                while (current != null && !valid.Contains(current) && path.Add(current))
                {
                    current = getParent(current);
                }
                if (current != null && !valid.Contains(current))
                {
                    var cycle = new List<CategoryDraft> { current };
                    for (CategoryDraft c = getParent(current); c != current; c = getParent(c))
                    {
                        cycle.Add(c);
                    }
                    // 今の階層だけでは循環しないため、一覧に書かれたカテゴリが必ず含まれる。
                    throw new CategoryImportException(
                        cycle.Where(lineNumbers.ContainsKey).Max(c => lineNumbers[c]),
                        cycle.All(lineNumbers.ContainsKey)
                            ? "親カテゴリの指定が循環しています。"
                            : "親カテゴリの指定が、編集中のカテゴリの階層と合わせると循環します。");
                }
                valid.UnionWith(path);
            }
        }

        /// <returns>作成した定義。作成できなければ、代わりにその理由の例外。</returns>
        private static KeyValuePair<SettingDefinition, ArgumentException> TryCreateDefinition(SettingDraft setting)
        {
            try
            {
                return new KeyValuePair<SettingDefinition, ArgumentException>(setting.CreateDefinition(), null);
            }
            catch (ArgumentException ex)
            {
                return new KeyValuePair<SettingDefinition, ArgumentException>(null, ex);
            }
        }

        private static bool Move<T>(List<T> items, T item, Func<T, bool> isSibling, bool forward)
        {
            List<T> siblings = items.Where(isSibling).ToList();
            int target = siblings.IndexOf(item) + (forward ? 1 : -1);
            if (target < 0 || target >= siblings.Count)
            {
                return false;
            }
            // 間にある、ほかの階層やカテゴリのものとの順序は変えてよいため、隣の位置へ差し込む。
            int index = items.IndexOf(siblings[target]);
            items.Remove(item);
            items.Insert(index, item);
            return true;
        }

        private static string CreateUniqueName(string baseName, IEnumerable<string> existingNames)
        {
            var names = new HashSet<string>(existingNames.Select(n => n.Trim()));
            string name = baseName;
            for (int i = 2; names.Contains(name); i++)
            {
                name = baseName + i;
            }
            return name;
        }
    }
}
