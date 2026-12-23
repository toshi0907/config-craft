using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using ConfigCraft.Config;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定定義ファイル（JSON）全体を表します。
    /// </summary>
    public class SettingDefinitions
    {
        private readonly Dictionary<string, SettingDefinition> _byKey;

        /// <exception cref="ArgumentException">キーが重複しています。</exception>
        public SettingDefinitions(IEnumerable<SettingDefinition> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException("items");
            }
            Items = items.ToList().AsReadOnly();
            _byKey = new Dictionary<string, SettingDefinition>();
            foreach (SettingDefinition item in Items)
            {
                if (_byKey.ContainsKey(item.Key))
                {
                    throw new ArgumentException(string.Format("キー「{0}」が重複しています。", item.Key));
                }
                _byKey.Add(item.Key, item);
            }
        }

        /// <summary>すべての定義。ファイル内の順序で並びます。</summary>
        public ReadOnlyCollection<SettingDefinition> Items { get; private set; }

        /// <summary>キーに対応する定義を返します。なければ null を返します。</summary>
        public SettingDefinition Find(string key)
        {
            SettingDefinition definition;
            return _byKey.TryGetValue(key, out definition) ? definition : null;
        }

        /// <summary>UTF-8 のファイルを読み込みます。BOM の有無は問いません。</summary>
        /// <exception cref="DecoderFallbackException">UTF-8 として読み込めません。</exception>
        /// <exception cref="SettingDefinitionException">定義に誤りがあります。</exception>
        public static SettingDefinitions Load(string path)
        {
            return Parse(Utf8File.ReadAllText(path));
        }

        /// <summary>JSON の文字列を解析します。</summary>
        /// <exception cref="SettingDefinitionException">定義に誤りがあります。</exception>
        public static SettingDefinitions Parse(string json)
        {
            if (json == null)
            {
                throw new ArgumentNullException("json");
            }

            object root;
            try
            {
                root = new JavaScriptSerializer().DeserializeObject(json);
            }
            catch (ArgumentException ex)
            {
                throw new SettingDefinitionException("JSON の形式が正しくありません: " + ex.Message, ex);
            }
            catch (InvalidOperationException ex)
            {
                throw new SettingDefinitionException("JSON の形式が正しくありません: " + ex.Message, ex);
            }
            catch (FormatException ex)
            {
                // 「\uZZZZ」のような誤ったエスケープ。
                throw new SettingDefinitionException("JSON の形式が正しくありません: " + ex.Message, ex);
            }

            try
            {
                var reader = new PropertyReader(root);
                object[] settings = reader.RequiredArray("settings");
                reader.RejectUnread();
                return new SettingDefinitions(settings.Select(ParseItem).ToList());
            }
            catch (ArgumentException ex)
            {
                throw new SettingDefinitionException(ex.Message, ex);
            }
        }

        private static SettingDefinition ParseItem(object item, int index)
        {
            try
            {
                var reader = new PropertyReader(item);
                SettingDefinition definition = CreateDefinition(reader);
                reader.RejectUnread();
                return definition;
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
            switch (type)
            {
                case "flag":
                    return new FlagDefinition(key);
                case "number":
                    return new NumberDefinition(
                        key,
                        reader.OptionalNumber("min") ?? decimal.MinValue,
                        reader.OptionalNumber("max") ?? decimal.MaxValue,
                        reader.OptionalNumber("step") ?? 1,
                        reader.OptionalInteger("decimalPlaces") ?? 0);
                case "text":
                    return new TextDefinition(key, reader.OptionalInteger("maxLength"));
                case "choice":
                    object[] options = reader.RequiredArray("options");
                    if (!options.All(option => option is string))
                    {
                        throw new ArgumentException("「options」には文字列だけを指定してください。");
                    }
                    return new ChoiceDefinition(key, options.Cast<string>());
                default:
                    throw new ArgumentException(string.Format("種類「{0}」はありません。", type));
            }
        }

        /// <summary>
        /// JSON オブジェクトの項目を型を確かめて読み取ります。誤りは ArgumentException で通知します。
        /// </summary>
        private sealed class PropertyReader
        {
            private readonly Dictionary<string, object> _unread;

            public PropertyReader(object json)
            {
                var properties = json as IDictionary<string, object>;
                if (properties == null)
                {
                    throw new ArgumentException("JSON のオブジェクトではありません。");
                }
                _unread = new Dictionary<string, object>(properties);
            }

            public string RequiredString(string name)
            {
                var value = Take(name) as string;
                if (value == null)
                {
                    throw new ArgumentException(string.Format("「{0}」に文字列を指定してください。", name));
                }
                return value;
            }

            public object[] RequiredArray(string name)
            {
                var value = Take(name) as object[];
                if (value == null)
                {
                    throw new ArgumentException(string.Format("「{0}」に配列を指定してください。", name));
                }
                return value;
            }

            public decimal? OptionalNumber(string name)
            {
                if (!_unread.ContainsKey(name))
                {
                    return null;
                }
                object value = Take(name);
                if (value is double)
                {
                    // 指数表記や桁数の多すぎる数は double で渡され、桁が失われていることがある。
                    throw new ArgumentException(
                        string.Format("「{0}」に指数表記や桁数の多すぎる数値は使えません。", name));
                }
                if (value is int || value is long || value is decimal)
                {
                    return Convert.ToDecimal(value);
                }
                throw new ArgumentException(string.Format("「{0}」に数値を指定してください。", name));
            }

            public int? OptionalInteger(string name)
            {
                decimal? value = OptionalNumber(name);
                if (value == null)
                {
                    return null;
                }
                if (value < int.MinValue || value > int.MaxValue || decimal.Truncate(value.Value) != value)
                {
                    throw new ArgumentException(string.Format("「{0}」に整数を指定してください。", name));
                }
                return (int)value.Value;
            }

            /// <summary>書き間違いに気付けるように、使わなかった項目を誤りとして扱います。</summary>
            public void RejectUnread()
            {
                if (_unread.Count > 0)
                {
                    throw new ArgumentException(
                        string.Format("「{0}」は指定できません。", string.Join("」「", _unread.Keys)));
                }
            }

            private object Take(string name)
            {
                object value;
                _unread.TryGetValue(name, out value);
                _unread.Remove(name);
                return value;
            }
        }
    }
}
