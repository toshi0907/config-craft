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

        private ListedComment(SettingPlace place, SettingPlace mainPlace, string value)
        {
            Place = place;
            MainPlace = mainPlace;
            Value = value;
        }

        /// <summary>この行が表す箇所。</summary>
        public SettingPlace Place { get; private set; }

        /// <summary>設定の行として書いた箇所。</summary>
        public SettingPlace MainPlace { get; private set; }

        /// <summary>この行に書かれている値。設定の行だけが直されていて、古いことがあります。</summary>
        public string Value { get; private set; }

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
            return definition == null || length < 0
                ? null
                : Find(definitions.GetPlaces(definition.Key), text.Substring(start, length), value);
        }

        /// <remarks>名称には「: 」や「で記載済」も使えるため、文字で区切らずに、登録したカテゴリの名称と比べる。</remarks>
        private static ListedComment Find(IList<SettingPlace> places, string names, string value)
        {
            // 「: 」を含む名称の組み合わせでは、2通りに読めることがある。その時は、アプリが書く順に合うものを優先する。
            ListedComment result = null;
            foreach (SettingPlace place in places)
            {
                string start = place.Category.Name + Separator;
                if (!names.StartsWith(start, StringComparison.Ordinal))
                {
                    continue;
                }
                string mainName = names.Substring(start.Length);
                SettingPlace mainPlace = places.FirstOrDefault(p => p != place && p.Category.Name == mainName);
                if (mainPlace != null && (result == null || mainPlace.Index < place.Index))
                {
                    result = new ListedComment(place, mainPlace, value);
                    if (mainPlace.Index < place.Index)
                    {
                        break;
                    }
                }
            }
            return result;
        }
    }
}
