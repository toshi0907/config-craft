using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定定義ファイル（JSON）全体を表します。
    /// </summary>
    public class SettingDefinitions
    {
        // 不正なバイト列は文字化けさせず例外にする。
        private static readonly Encoding FileEncoding = new UTF8Encoding(false, true);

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
            return Parse(File.ReadAllText(path, FileEncoding));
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
                    return new ChoiceDefinition(key, reader.RequiredStringArray("options"));
                default:
                    throw new ArgumentException(string.Format("種類「{0}」はありません。", type));
            }
        }
    }
}
