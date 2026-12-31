using System;
using System.Collections.Generic;
using System.Linq;
using ConfigCraft.Config;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 複数のカテゴリに登録した設定の、2つ目以降の箇所を表す「記載済」のコメントです。
    /// 「# port=8080, #（監視: 通信で記載済）」のように、その箇所のカテゴリと、設定の行として書いた箇所のカテゴリを書きます。
    /// </summary>
    internal sealed class ListedComment
    {
        private const string Prefix = " #（";
        private const string Separator = ": ";
        private const string Suffix = "で記載済）";

        private ListedComment(SettingPlace place, SettingPlace mainPlace)
        {
            Place = place;
            MainPlace = mainPlace;
        }

        /// <summary>この行が表す箇所。</summary>
        public SettingPlace Place { get; private set; }

        /// <summary>設定の行として書いた箇所。</summary>
        public SettingPlace MainPlace { get; private set; }

        /// <summary>「記載済」の行を作成します。</summary>
        /// <param name="place">この行が表す箇所。</param>
        /// <param name="mainPlace">設定の行として書いた箇所。</param>
        /// <param name="value">設定の値。固定値の設定では使わず、固定値を書きます。</param>
        public static CommentLine Create(SettingPlace place, SettingPlace mainPlace, string value)
        {
            var fixedDefinition = place.Definition as FixedDefinition;
            var entry = new EntryLine(
                place.Definition.EntryKey, fixedDefinition == null ? value : fixedDefinition.FixedValue);
            return new CommentLine(
                " " + entry.ToText() + Prefix + place.Category.Name + Separator + mainPlace.Category.Name + Suffix);
        }

        /// <summary>
        /// アプリが書いた「記載済」の行なら、その内容を返します。定義にある設定と、その設定を登録したカテゴリの名称に
        /// 一致しない行は、利用者が書いたコメントと見なして null を返します。
        /// 書かれている値は、手で直されて設定の値として使えないこともあるため、返しません。
        /// </summary>
        public static ListedComment Find(ConfigLine line, SettingDefinitions definitions)
        {
            var comment = line as CommentLine;
            // ほとんどのコメントを、すぐに除く。
            if (comment == null || !definitions.HasSharedSettings
                || !comment.Text.EndsWith(Suffix, StringComparison.Ordinal) || comment.Text[0] != ' ')
            {
                return null;
            }
            string text = comment.Text;
            int separator = text.IndexOf('=');
            int end = separator < 0 ? -1 : text.IndexOf(',', separator);
            if (end < 0 || string.CompareOrdinal(text, end + 1, Prefix, 0, Prefix.Length) != 0)
            {
                return null;
            }
            string key = text.Substring(1, separator - 1);
            string value = text.Substring(separator + 1, end - separator - 1);
            SettingDefinition definition =
                definitions.Find(key) ?? definitions.Find(FixedDefinition.CreateKey(key, value));
            int start = end + 1 + Prefix.Length;
            int length = text.Length - Suffix.Length - start;
            if (definition == null || length < 0)
            {
                return null;
            }
            IList<SettingPlace> places = definitions.GetPlaces(definition.Key);
            // 1つのカテゴリだけに登録した設定と、カテゴリのない設定には、「記載済」の行を書かない。
            return places.Count > 1 ? Find(places, text.Substring(start, length)) : null;
        }

        /// <summary>
        /// 1つの設定を登録するカテゴリの名称の中に、「記載済」の行が2通りに読める組み合わせがあれば、その理由を返します。
        /// なければ null を返します。
        /// </summary>
        /// <remarks>「A: B」と「C」の行は、「A」と「B: C」の行と同じ文字になるため、4つがそろうと見分けられない。</remarks>
        public static string FindAmbiguity(IEnumerable<string> categoryNames)
        {
            var names = new HashSet<string>(categoryNames);
            // 「前: 後」と読める名称の、前の部分ごとの後の部分。後の部分もカテゴリの名称であるものだけを集める。
            // カテゴリが多くても遅くならないように、名称の組み合わせをすべて比べることはしない。
            var endsByStart = new Dictionary<string, List<string>>();
            foreach (KeyValuePair<string, string> parts in names.SelectMany(Split).Where(p => names.Contains(p.Value)))
            {
                List<string> ends;
                if (!endsByStart.TryGetValue(parts.Key, out ends))
                {
                    ends = new List<string>();
                    endsByStart.Add(parts.Key, ends);
                }
                ends.Add(parts.Value);
            }
            if (endsByStart.Count == 0)
            {
                return null;
            }
            foreach (string name in names)
            {
                foreach (KeyValuePair<string, string> parts in Split(name).Where(p => names.Contains(p.Key)))
                {
                    string start = parts.Key;
                    string end = parts.Value;
                    List<string> others;
                    string other = !endsByStart.TryGetValue(end, out others) ? null : others.FirstOrDefault(
                        n => n != name && end + Separator + n != start);
                    if (other != null)
                    {
                        return string.Format(
                            "カテゴリ「{0}」「{1}」「{2}」「{3}」を同じ設定に登録すると、「記載済」の行がどのカテゴリのものか区別できません。"
                                + "名称を変えるか、登録するカテゴリを減らしてください。",
                            name, other, start, end + Separator + other);
                    }
                }
            }
            return null;
        }

        /// <summary>名称を「: 」で2つに分ける、すべての分け方を返します。</summary>
        private static IEnumerable<KeyValuePair<string, string>> Split(string name)
        {
            for (int i = name.IndexOf(Separator, StringComparison.Ordinal);
                i >= 0;
                i = name.IndexOf(Separator, i + 1, StringComparison.Ordinal))
            {
                yield return new KeyValuePair<string, string>(
                    name.Substring(0, i), name.Substring(i + Separator.Length));
            }
        }

        /// <remarks>
        /// 名称には「: 」や「で記載済」も使えるため、文字で区切らずに、登録したカテゴリの名称と比べる。
        /// 2通りに読める名称の組み合わせは、定義のエラーにしている。
        /// </remarks>
        private static ListedComment Find(IList<SettingPlace> places, string names)
        {
            foreach (SettingPlace place in places)
            {
                string start = place.Category.Name + Separator;
                if (!names.StartsWith(start, StringComparison.Ordinal))
                {
                    continue;
                }
                string mainName = names.Substring(start.Length);
                SettingPlace mainPlace = places.FirstOrDefault(p => p != place && p.Category.Name == mainName);
                if (mainPlace != null)
                {
                    return new ListedComment(place, mainPlace);
                }
            }
            return null;
        }
    }
}
