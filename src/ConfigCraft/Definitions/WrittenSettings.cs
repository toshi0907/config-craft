using System.Collections.Generic;
using System.Linq;
using ConfigCraft.Config;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定ファイルに書かれている設定の値と、どの箇所に書かれていると見なすかを表します。
    /// 「記載済」の行があれば、設定の行とそれらの行が示すカテゴリの箇所に、なければ、登録したすべての箇所に書かれていると見なします。
    /// 設定の行がない「記載済」の行は使いません。
    /// </summary>
    internal sealed class WrittenSettings
    {
        private static readonly SettingPlace[] NoPlaces = new SettingPlace[0];

        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

        // 「記載済」の行が表す箇所。
        private readonly Dictionary<string, HashSet<SettingPlace>> _listedPlaces =
            new Dictionary<string, HashSet<SettingPlace>>();

        public WrittenSettings(IEnumerable<ConfigLine> lines, SettingDefinitions definitions)
        {
            var namedPlaces = new Dictionary<string, HashSet<SettingPlace>>();
            foreach (ConfigLine line in lines)
            {
                var entry = line as EntryLine;
                if (entry != null)
                {
                    SettingDefinition definition = definitions.FindForEntry(entry);
                    if (definition != null)
                    {
                        // 同じ設定の行が複数あれば、最後の行の値を使う。
                        _values[definition.Key] = definition is FixedDefinition ? FlagDefinition.On : entry.Value;
                    }
                    continue;
                }
                ListedComment listed = ListedComment.Find(line, definitions);
                if (listed != null)
                {
                    Add(_listedPlaces, listed.Place);
                    Add(namedPlaces, listed.Place);
                    Add(namedPlaces, listed.MainPlace);
                }
            }
            Places = new HashSet<SettingPlace>(_values.Keys.SelectMany(k =>
                namedPlaces.ContainsKey(k) ? namedPlaces[k] : (IEnumerable<SettingPlace>)definitions.GetPlaces(k)));
        }

        /// <summary>書かれていると見なす箇所。</summary>
        public HashSet<SettingPlace> Places { get; private set; }

        /// <summary>設定の行の値を返します。固定値の設定は 1 です。</summary>
        /// <returns>設定の行があれば true。</returns>
        public bool TryGetValue(string key, out string value)
        {
            return _values.TryGetValue(key, out value);
        }

        /// <summary>設定の行があるかどうかを返します。</summary>
        public bool Contains(string key)
        {
            return _values.ContainsKey(key);
        }

        /// <summary>「記載済」の行が表す箇所を返します。</summary>
        public IEnumerable<SettingPlace> GetListedPlaces(string key)
        {
            HashSet<SettingPlace> places;
            return _listedPlaces.TryGetValue(key, out places) ? places : (IEnumerable<SettingPlace>)NoPlaces;
        }

        private static void Add(Dictionary<string, HashSet<SettingPlace>> placesByKey, SettingPlace place)
        {
            HashSet<SettingPlace> places;
            if (!placesByKey.TryGetValue(place.Key, out places))
            {
                places = new HashSet<SettingPlace>();
                placesByKey.Add(place.Key, places);
            }
            places.Add(place);
        }
    }
}
