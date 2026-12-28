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
        private readonly Dictionary<string, SettingDefinition> _byKey;
        private readonly Dictionary<string, CategoryDefinition> _categoryByKey;
        private readonly Dictionary<string, CategoryDefinition> _categoryByName;

        // カテゴリごとの、紐づく設定。設定がないカテゴリは含めない。
        private readonly ILookup<CategoryDefinition, SettingDefinition> _settingsByCategory;

        // 上位カテゴリの名称ごとの、直下のカテゴリ。
        private readonly ILookup<string, CategoryDefinition> _childrenByParentName;

        /// <param name="items">すべての設定の定義。</param>
        /// <param name="categories">すべてのカテゴリの定義。省略時はカテゴリなし。</param>
        /// <exception cref="ArgumentException">
        /// キーかカテゴリの名称が重複しているか、カテゴリに、定義にない設定かほかのカテゴリの設定が含まれています。
        /// または、上位カテゴリが定義にないか、循環しています。
        /// </exception>
        public SettingDefinitions(
            IEnumerable<SettingDefinition> items, IEnumerable<CategoryDefinition> categories = null)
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
            _categoryByKey = new Dictionary<string, CategoryDefinition>();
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
                    if (_categoryByKey.ContainsKey(key))
                    {
                        throw new ArgumentException(
                            string.Format("設定「{0}」を複数のカテゴリに紐づけることはできません。", key));
                    }
                    _categoryByKey.Add(key, category);
                }
            }
            ValidateParents();
            _childrenByParentName = Categories.Where(c => c.ParentName != null).ToLookup(c => c.ParentName);
            _settingsByCategory = Items.ToLookup(d => FindCategory(d.Key));
        }

        /// <summary>すべての定義。ファイル内の順序で並びます。</summary>
        public ReadOnlyCollection<SettingDefinition> Items { get; private set; }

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

        /// <summary>設定が紐づくカテゴリを返します。なければ null を返します。</summary>
        public CategoryDefinition FindCategory(string key)
        {
            CategoryDefinition category;
            return _categoryByKey.TryGetValue(key, out category) ? category : null;
        }

        /// <summary>名称に対応するカテゴリを返します。なければ null を返します。</summary>
        public CategoryDefinition FindCategoryByName(string name)
        {
            CategoryDefinition category;
            return _categoryByName.TryGetValue(name, out category) ? category : null;
        }

        /// <summary>カテゴリに直接紐づく設定を、ファイル内の順序で返します。</summary>
        /// <param name="category">カテゴリ。null ならカテゴリのない設定を返します。</param>
        public IEnumerable<SettingDefinition> GetSettings(CategoryDefinition category)
        {
            return _settingsByCategory[category];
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
            CategoryDefinition category = FindCategory(item.Key);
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
            if (category != null)
            {
                Add(properties, "category", category.Name);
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
            ParsedSetting unknown = settings.FirstOrDefault(
                s => s.CategoryName != null && !names.Contains(s.CategoryName));
            if (unknown != null)
            {
                throw new ArgumentException(string.Format(
                    "設定「{0}」のカテゴリ「{1}」は定義されていません。", unknown.Definition.Key, unknown.CategoryName));
            }
            ILookup<string, string> keysByCategory = settings
                .Where(s => s.CategoryName != null).ToLookup(s => s.CategoryName, s => s.Definition.Key);
            return new SettingDefinitions(
                settings.Select(s => s.Definition),
                categories.Select(c => c.WithSettingKeys(keysByCategory[c.Name])));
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
                    CategoryName = reader.Contains("category") ? reader.RequiredString("category").Trim() : null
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

            /// <summary>紐づくカテゴリの名称。なければ null。</summary>
            public string CategoryName { get; set; }
        }
    }
}
