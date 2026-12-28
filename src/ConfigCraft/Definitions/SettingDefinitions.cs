using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using ConfigCraft.Config;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定定義ファイル（JSON）全体を表します。
    /// </summary>
    public class SettingDefinitions
    {
        private static readonly string[] NoNames = new string[0];

        private readonly Dictionary<string, SettingDefinition> _byKey;
        private readonly Dictionary<string, CategoryDefinition> _categoryByName;

        // 設定ごとの、登録したすべての箇所。
        private readonly Dictionary<string, ReadOnlyCollection<SettingPlace>> _placesByKey;

        // カテゴリごとの、登録した設定の箇所。設定がないカテゴリは含めない。
        private readonly ILookup<CategoryDefinition, SettingPlace> _placesByCategory;

        // 上位カテゴリの名称ごとの、直下のカテゴリ。
        private readonly ILookup<string, CategoryDefinition> _childrenByParentName;

        /// <param name="items">すべての設定の定義。</param>
        /// <param name="categories">すべてのカテゴリの定義。省略時はカテゴリなし。</param>
        /// <param name="categoryNames">
        /// 複数のカテゴリに登録した設定の、キーごとのカテゴリの名称。先に並べたものほど、設定の行として書くことを優先します。
        /// 省略した設定では、<paramref name="categories"/> の順にします。
        /// </param>
        /// <exception cref="ArgumentException">
        /// キーかカテゴリの名称が重複しているか、カテゴリに、定義にない設定か同じ設定の重複が含まれています。
        /// 複数のカテゴリに登録した設定の、カテゴリの名称に改行が含まれているか、「記載済」の行が2通りに読める組み合わせがあります。
        /// または、上位カテゴリが定義にないか、循環しています。
        /// </exception>
        public SettingDefinitions(
            IEnumerable<SettingDefinition> items,
            IEnumerable<CategoryDefinition> categories = null,
            IDictionary<string, IList<string>> categoryNames = null)
        {
            if (items == null)
            {
                throw new ArgumentNullException("items");
            }
            Items = items.ToList().AsReadOnly();
            _byKey = new Dictionary<string, SettingDefinition>();
            var keys = new UsedKeys();
            foreach (SettingDefinition item in Items)
            {
                string error = keys.Add(item);
                if (error != null)
                {
                    throw new ArgumentException(error);
                }
                _byKey.Add(item.Key, item);
            }

            Categories = (categories ?? Enumerable.Empty<CategoryDefinition>()).ToList().AsReadOnly();
            var categoriesByKey = new Dictionary<string, List<CategoryDefinition>>();
            _categoryByName = new Dictionary<string, CategoryDefinition>();
            foreach (CategoryDefinition category in Categories)
            {
                if (_categoryByName.ContainsKey(category.Name))
                {
                    throw new ArgumentException(string.Format("カテゴリ「{0}」が重複しています。", category.Name));
                }
                _categoryByName.Add(category.Name, category);
                foreach (string key in category.SettingKeys)
                {
                    if (!_byKey.ContainsKey(key))
                    {
                        throw new ArgumentException(string.Format("キー「{0}」の設定は定義されていません。", key));
                    }
                    List<CategoryDefinition> registered;
                    if (!categoriesByKey.TryGetValue(key, out registered))
                    {
                        registered = new List<CategoryDefinition>(1);
                        categoriesByKey.Add(key, registered);
                    }
                    else if (registered[registered.Count - 1] == category)
                    {
                        throw new ArgumentException(
                            string.Format("設定「{0}」のカテゴリ「{1}」が重複しています。", key, category.Name));
                    }
                    registered.Add(category);
                }
            }
            ValidateParents();
            _childrenByParentName = Categories.Where(c => c.ParentName != null).ToLookup(c => c.ParentName);
            _placesByKey = Items.ToDictionary(d => d.Key, d => CreatePlaces(d, categoriesByKey, categoryNames));
            Places = Items.SelectMany(d => _placesByKey[d.Key]).ToList().AsReadOnly();
            _placesByCategory = Places.ToLookup(p => p.Category);
            SharedItems = Items.Where(d => _placesByKey[d.Key].Count > 1).ToList().AsReadOnly();
        }

        /// <summary>すべての定義。ファイル内の順序で並びます。</summary>
        public ReadOnlyCollection<SettingDefinition> Items { get; private set; }

        /// <summary>すべての設定の、すべての箇所。<see cref="Items"/> の順に並びます。</summary>
        public ReadOnlyCollection<SettingPlace> Places { get; private set; }

        /// <summary>複数のカテゴリに登録した設定。ファイル内の順序で並びます。</summary>
        internal ReadOnlyCollection<SettingDefinition> SharedItems { get; private set; }

        /// <summary>複数のカテゴリに登録した設定が1つでもあるかどうか。</summary>
        internal bool HasSharedSettings
        {
            get { return SharedItems.Count > 0; }
        }

        /// <summary>すべてのカテゴリ。ファイル内の順序で並びます。</summary>
        public ReadOnlyCollection<CategoryDefinition> Categories { get; private set; }

        /// <summary>
        /// 読み込んだ設定定義ファイルの内容。ファイルから読み込んでいなければ null。
        /// 編集している間に、ほかで変えられたかどうかを、読み込み直さずに確かめるために使います。
        /// </summary>
        internal string SourceJson { get; private set; }

        /// <summary>キーに対応する定義を返します。なければ null を返します。</summary>
        public SettingDefinition Find(string key)
        {
            SettingDefinition definition;
            return _byKey.TryGetValue(key, out definition) ? definition : null;
        }

        /// <summary>
        /// 設定ファイルの行に対応する定義を返します。固定値の設定は、値も一致するものだけを返します。なければ null を返します。
        /// </summary>
        public SettingDefinition FindForEntry(EntryLine entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException("entry");
            }
            return Find(entry.Key) ?? Find(FixedDefinition.CreateKey(entry.Key, entry.Value));
        }

        /// <summary>設定を登録したすべての箇所を返します。カテゴリのない設定でも、カテゴリが null の箇所を1つ返します。</summary>
        /// <param name="key"><see cref="Items"/> に含まれる設定のキー。</param>
        public ReadOnlyCollection<SettingPlace> GetPlaces(string key)
        {
            return _placesByKey[key];
        }

        /// <summary>設定を登録したカテゴリのうち、最初のものを返します。なければ null を返します。</summary>
        public CategoryDefinition FindCategory(string key)
        {
            ReadOnlyCollection<SettingPlace> places;
            return _placesByKey.TryGetValue(key, out places) ? places[0].Category : null;
        }

        /// <summary>名称に対応するカテゴリを返します。なければ null を返します。</summary>
        public CategoryDefinition FindCategoryByName(string name)
        {
            CategoryDefinition category;
            return _categoryByName.TryGetValue(name, out category) ? category : null;
        }

        /// <summary>カテゴリに直接登録した設定の箇所を、ファイル内の順序で返します。</summary>
        /// <param name="category">カテゴリ。null ならカテゴリのない設定の箇所を返します。</param>
        public IEnumerable<SettingPlace> GetPlacesIn(CategoryDefinition category)
        {
            return _placesByCategory[category];
        }

        /// <summary>カテゴリ自身と、そのすべての上位カテゴリを、下位から順に返します。</summary>
        /// <param name="category"><see cref="Categories"/> に含まれるカテゴリ。</param>
        public IEnumerable<CategoryDefinition> GetSelfAndAncestors(CategoryDefinition category)
        {
            if (category == null)
            {
                throw new ArgumentNullException("category");
            }
            return EnumerateSelfAndAncestors(category);
        }

        /// <summary>直下のカテゴリを、ファイル内の順序で返します。</summary>
        /// <param name="parent">上位カテゴリ。null なら最上位のカテゴリを返します。</param>
        public IEnumerable<CategoryDefinition> GetChildCategories(CategoryDefinition parent)
        {
            return parent == null
                ? Categories.Where(c => c.ParentName == null)
                : _childrenByParentName[parent.Name];
        }

        /// <summary>UTF-8 のファイルを読み込みます。BOM の有無は問いません。</summary>
        /// <exception cref="DecoderFallbackException">UTF-8 として読み込めません。</exception>
        /// <exception cref="SettingDefinitionException">定義に誤りがあります。</exception>
        public static SettingDefinitions Load(string path)
        {
            string json = Utf8File.ReadAllText(path);
            SettingDefinitions definitions = Parse(json);
            definitions.SourceJson = json;
            return definitions;
        }

        /// <summary>JSON の文字列を解析します。</summary>
        /// <exception cref="SettingDefinitionException">定義に誤りがあります。</exception>
        public static SettingDefinitions Parse(string json)
        {
            if (json == null)
            {
                throw new ArgumentNullException("json");
            }

            try
            {
                PropertyReader reader = PropertyReader.Parse(json);
                object[] settings = reader.RequiredArray("settings");
                object[] categories = reader.Contains("categories")
                    ? reader.RequiredArray("categories")
                    : new object[0];
                reader.RejectUnread();
                return Create(
                    LargeList.Convert(settings, ParseItem),
                    categories.Select(ParseCategory).ToList());
            }
            catch (ArgumentException ex)
            {
                throw new SettingDefinitionException(ex.Message, ex);
            }
        }

        /// <summary>
        /// 設定定義ファイルに書く JSON の文字列を作成します。<see cref="Parse"/> で読み込むと同じ定義になります。
        /// 省略できる項目は、省略時と同じ内容なら書きません。
        /// </summary>
        public string ToJson()
        {
            var root = new List<KeyValuePair<string, object>>();
            if (Categories.Count > 0)
            {
                Add(root, "categories", Categories.Select(CreateProperties));
            }
            Add(root, "settings", Items.Select(CreateProperties));
            return JsonText.WriteFile(root);
        }

        private static void Add(List<KeyValuePair<string, object>> properties, string name, object value)
        {
            properties.Add(new KeyValuePair<string, object>(name, value));
        }

        private static List<KeyValuePair<string, object>> CreateProperties(CategoryDefinition category)
        {
            var properties = new List<KeyValuePair<string, object>>();
            Add(properties, "name", category.Name);
            if (category.ParentName != null)
            {
                Add(properties, "parent", category.ParentName);
            }
            if (!category.IsCheckedInitially)
            {
                Add(properties, "checked", false);
            }
            if (category.Patterns.Count > 0)
            {
                Add(properties, "patterns", category.Patterns);
            }
            return properties;
        }

        private List<KeyValuePair<string, object>> CreateProperties(SettingDefinition item)
        {
            var number = item as NumberDefinition;
            var text = item as TextDefinition;
            var choice = item as ChoiceDefinition;
            var fixedItem = item as FixedDefinition;
            IList<SettingPlace> places = GetPlaces(item.Key);
            var properties = new List<KeyValuePair<string, object>>();
            Add(properties, "key", item.EntryKey);
            Add(properties, "type", number != null ? "number"
                : text != null ? "text"
                : choice != null ? "choice"
                : fixedItem != null ? "fixed"
                : "flag");
            if (fixedItem != null)
            {
                Add(properties, "value", fixedItem.FixedValue);
            }
            if (places.Count > 1)
            {
                Add(properties, "category", places.Select(p => p.Category.Name));
            }
            else if (places[0].Category != null)
            {
                Add(properties, "category", places[0].Category.Name);
            }
            if (item.Label != item.Key)
            {
                Add(properties, "label", item.Label);
            }
            if (item.Description != null)
            {
                Add(properties, "description", item.Description);
            }
            if (number != null)
            {
                if (number.Minimum != decimal.MinValue)
                {
                    Add(properties, "min", number.Minimum);
                }
                if (number.Maximum != decimal.MaxValue)
                {
                    Add(properties, "max", number.Maximum);
                }
                if (number.Step != 1)
                {
                    Add(properties, "step", number.Step);
                }
                if (number.DecimalPlaces != 0)
                {
                    Add(properties, "decimalPlaces", number.DecimalPlaces);
                }
            }
            if (text != null && text.MaxLength != null)
            {
                Add(properties, "maxLength", text.MaxLength.Value);
            }
            if (choice != null)
            {
                Add(properties, "options", choice.Options);
            }
            if (item.SpecifiedInitialValue != null)
            {
                Add(properties, "default", text == null && choice == null
                    ? JsonText.ToNumberIfSame(item.SpecifiedInitialValue)
                    : item.SpecifiedInitialValue);
            }
            if (item.IsRequired)
            {
                Add(properties, "required", true);
            }
            if (!item.IsCheckedInitially)
            {
                Add(properties, "checked", false);
            }
            return properties;
        }

        private static ReadOnlyCollection<SettingPlace> CreatePlaces(
            SettingDefinition definition,
            Dictionary<string, List<CategoryDefinition>> categoriesByKey,
            IDictionary<string, IList<string>> categoryNames)
        {
            List<CategoryDefinition> categories;
            if (!categoriesByKey.TryGetValue(definition.Key, out categories))
            {
                return new ReadOnlyCollection<SettingPlace>(new[] { new SettingPlace(definition, null, 0, false) });
            }
            bool isShared = categories.Count > 1;
            CategoryDefinition invalid = isShared ? categories.FirstOrDefault(c => ContainsNewLine(c.Name)) : null;
            if (invalid != null)
            {
                throw new ArgumentException(CreateNewLineError(invalid.Name));
            }
            string error = isShared ? ListedComment.FindAmbiguity(categories.Select(c => c.Name)) : null;
            if (error != null)
            {
                throw new ArgumentException(string.Format("設定「{0}」: {1}", definition.Key, error));
            }
            IList<string> names;
            if (isShared && categoryNames != null && categoryNames.TryGetValue(definition.Key, out names))
            {
                Dictionary<string, CategoryDefinition> byName = categories.ToDictionary(c => c.Name);
                if (names.Count != byName.Count || names.Distinct().Count(byName.ContainsKey) != byName.Count)
                {
                    throw new ArgumentException(string.Format(
                        "設定「{0}」のカテゴリの順序が、登録したカテゴリと一致しません。", definition.Key), "categoryNames");
                }
                categories = names.Select(n => byName[n]).ToList();
            }
            return categories.Select((c, i) => new SettingPlace(definition, c, i, isShared)).ToList().AsReadOnly();
        }

        /// <summary>「記載済」の行に書くと、行が分かれてしまう名称かどうか。</summary>
        internal static bool ContainsNewLine(string categoryName)
        {
            return categoryName.IndexOfAny(new[] { '\r', '\n' }) >= 0;
        }

        internal static string CreateNewLineError(string categoryName)
        {
            return string.Format(
                "カテゴリ「{0}」の名称には改行が含まれているため、複数のカテゴリに登録した設定には使えません。",
                string.Join(" ", categoryName.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)));
        }

        private IEnumerable<CategoryDefinition> EnumerateSelfAndAncestors(CategoryDefinition category)
        {
            while (category != null)
            {
                yield return category;
                category = category.ParentName == null ? null : _categoryByName[category.ParentName];
            }
        }

        private void ValidateParents()
        {
            CategoryDefinition orphan = Categories.FirstOrDefault(
                c => c.ParentName != null && !_categoryByName.ContainsKey(c.ParentName));
            if (orphan != null)
            {
                throw new ArgumentException(string.Format(
                    "カテゴリ「{0}」の上位カテゴリ「{1}」は定義されていません。", orphan.Name, orphan.ParentName));
            }

            // 最上位までたどれると確かめたカテゴリ。
            var valid = new HashSet<CategoryDefinition>();
            foreach (CategoryDefinition category in Categories)
            {
                var path = new HashSet<CategoryDefinition>();
                foreach (CategoryDefinition current in
                    EnumerateSelfAndAncestors(category).TakeWhile(c => !valid.Contains(c)))
                {
                    if (!path.Add(current))
                    {
                        throw new ArgumentException(
                            string.Format("カテゴリ「{0}」の上位カテゴリの指定が循環しています。", current.Name));
                    }
                }
                valid.UnionWith(path);
            }
        }

        // JSON では設定ごとにカテゴリを指定するため、カテゴリごとにまとめ直す。
        private static SettingDefinitions Create(List<ParsedSetting> settings, List<CategoryDefinition> categories)
        {
            var names = new HashSet<string>(categories.Select(c => c.Name));
            var registrations = settings
                .SelectMany(s => s.CategoryNames, (s, name) => new { s.Definition.Key, CategoryName = name })
                .ToList();
            var unknown = registrations.FirstOrDefault(r => !names.Contains(r.CategoryName));
            if (unknown != null)
            {
                throw new ArgumentException(string.Format(
                    "設定「{0}」のカテゴリ「{1}」は定義されていません。", unknown.Key, unknown.CategoryName));
            }
            ILookup<string, string> keysByCategory = registrations.ToLookup(r => r.CategoryName, r => r.Key);
            var categoryNames = new Dictionary<string, IList<string>>();
            foreach (ParsedSetting setting in settings.Where(s => s.CategoryNames.Count > 1))
            {
                // キーの重複は、定義を作成する時にエラーにする。
                categoryNames[setting.Definition.Key] = setting.CategoryNames;
            }
            return new SettingDefinitions(
                settings.Select(s => s.Definition),
                categories.Select(c => c.WithSettingKeys(keysByCategory[c.Name])),
                categoryNames);
        }

        private static CategoryDefinition ParseCategory(object item, int index)
        {
            try
            {
                var reader = new PropertyReader(item);
                var category = new CategoryDefinition(
                    reader.RequiredString("name"),
                    Enumerable.Empty<string>(),
                    reader.OptionalBoolean("checked", true),
                    reader.OptionalString("parent"),
                    // 文字列でないものは null にして、何番目かを示すエラーにする。
                    reader.Contains("patterns")
                        ? reader.RequiredArray("patterns").Select(p => p as string)
                        : null);
                reader.RejectUnread();
                return category;
            }
            catch (ArgumentException ex)
            {
                throw new SettingDefinitionException(
                    string.Format("{0}番目のカテゴリ: {1}", index + 1, ex.Message), ex);
            }
        }

        private static ParsedSetting ParseItem(object item, int index)
        {
            try
            {
                var reader = new PropertyReader(item);
                var setting = new ParsedSetting
                {
                    Definition = CreateDefinition(reader),
                    CategoryNames = ParseCategoryNames(reader)
                };
                reader.RejectUnread();
                string error = setting.Definition.Validate(setting.Definition.InitialValue);
                if (error != null)
                {
                    throw new ArgumentException("初期値: " + error);
                }
                return setting;
            }
            catch (ArgumentException ex)
            {
                throw new SettingDefinitionException(
                    string.Format("{0}番目の設定: {1}", index + 1, ex.Message), ex);
            }
        }

        /// <summary>設定を登録するカテゴリの名称を、書かれた順に読み取ります。1つだけなら、配列にせずに書けます。</summary>
        private static IList<string> ParseCategoryNames(PropertyReader reader)
        {
            if (!reader.Contains("category"))
            {
                return NoNames;
            }
            string[] names = reader.RequiredStringOrStringArray("category").Select(n => n.Trim()).ToArray();
            if (names.Length == 0)
            {
                throw new ArgumentException("「category」の配列が空です。カテゴリのない設定では、「category」を省略してください。");
            }
            string duplicate = names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
            if (duplicate != null)
            {
                throw new ArgumentException(string.Format("カテゴリ「{0}」が重複しています。", duplicate));
            }
            return names;
        }

        private static SettingDefinition CreateDefinition(PropertyReader reader)
        {
            string key = reader.RequiredString("key");
            string type = reader.RequiredString("type");
            string label = reader.OptionalString("label");
            string description = reader.OptionalString("description");
            string initialValue = reader.OptionalValue("default");
            // 行を書くかどうかだけの設定に、未入力と、値とは別のチェックはないため、読まずに残し、
            // RejectUnread で誤りとして通知する。
            bool isRequired = type != "fixed" && reader.OptionalBoolean("required");
            bool isChecked = type == "fixed" || reader.OptionalBoolean("checked", true);
            switch (type)
            {
                case "flag":
                    return new FlagDefinition(key, label, description, initialValue, isRequired, isChecked);
                case "number":
                    return new NumberDefinition(
                        key,
                        reader.OptionalNumber("min") ?? decimal.MinValue,
                        reader.OptionalNumber("max") ?? decimal.MaxValue,
                        reader.OptionalNumber("step") ?? 1,
                        reader.OptionalInteger("decimalPlaces") ?? 0,
                        label,
                        description,
                        initialValue,
                        isRequired,
                        isChecked);
                case "text":
                    return new TextDefinition(
                        key, reader.OptionalInteger("maxLength"),
                        label, description, initialValue, isRequired, isChecked);
                case "choice":
                    return new ChoiceDefinition(
                        key, reader.RequiredStringArray("options"),
                        label, description, initialValue, isRequired, isChecked);
                case "fixed":
                    string fixedValue = reader.OptionalValue("value");
                    if (fixedValue == null)
                    {
                        throw new ArgumentException("「value」を指定してください。");
                    }
                    return new FixedDefinition(key, fixedValue, label, description, initialValue);
                default:
                    throw new ArgumentException(string.Format("種類「{0}」はありません。", type));
            }
        }

        /// <summary>設定を1つずつ加え、キーがほかの設定と重なっていないかを確かめます。</summary>
        internal sealed class UsedKeys
        {
            private readonly HashSet<string> _keys = new HashSet<string>();

            // 設定ファイルに書くキーごとの、固定値の設定かどうか。
            private readonly Dictionary<string, bool> _isFixed = new Dictionary<string, bool>();

            /// <returns>重なっていればその理由。なければ null。</returns>
            public string Add(SettingDefinition item)
            {
                bool isFixed;
                if (_isFixed.TryGetValue(item.EntryKey, out isFixed) && isFixed != item is FixedDefinition)
                {
                    // どちらの設定の行か、決められなくなる。
                    return string.Format("キー「{0}」は、fixed とほかの種類の両方には使えません。", item.EntryKey);
                }
                _isFixed[item.EntryKey] = item is FixedDefinition;
                return _keys.Add(item.Key) ? null
                    : string.Format("キー{0}「{1}」が重複しています。", item is FixedDefinition ? "と値の組" : "", item.Key);
            }
        }

        private sealed class ParsedSetting
        {
            public SettingDefinition Definition { get; set; }

            /// <summary>登録するカテゴリの名称。なければ空。</summary>
            public IList<string> CategoryNames { get; set; }
        }
    }
}
