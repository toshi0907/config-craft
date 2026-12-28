using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定ファイルに書くキーを、カテゴリの正規表現と照合し、振り分けるカテゴリを決めます。
    /// 正規表現は、作成する時に1度だけ解析します。
    /// </summary>
    internal sealed class CategoryMatcher
    {
        // 定義ファイルはほかの人が作ったものかもしれないため、終わらない正規表現で画面が固まらないようにする。
        private const int TimeoutSeconds = 1;

        // 正規表現のあるカテゴリだけを、優先する順に並べる。
        private readonly List<KeyValuePair<CategoryDraft, List<Regex>>> _categories;

        /// <param name="categories">カテゴリ。複数のカテゴリに一致した時は、先に並んでいるものを優先します。</param>
        /// <exception cref="DefinitionDraftException">正規表現に誤りがあります。Item は、そのカテゴリです。</exception>
        public CategoryMatcher(IEnumerable<CategoryDraft> categories)
        {
            _categories = categories
                .Select(c => new KeyValuePair<CategoryDraft, List<Regex>>(c, CreateRegexes(c)))
                .Where(c => c.Value.Count > 0)
                .ToList();
        }

        /// <summary>最初に一致したカテゴリを返します。なければ null を返します。</summary>
        /// <param name="key">設定ファイルに書くキー。固定値の設定でも、値を含めません。</param>
        /// <exception cref="DefinitionDraftException">
        /// 照合が制限時間内に終わりませんでした。Item は、その正規表現のカテゴリです。
        /// </exception>
        public CategoryDraft Find(string key)
        {
            foreach (KeyValuePair<CategoryDraft, List<Regex>> category in _categories)
            {
                for (int i = 0; i < category.Value.Count; i++)
                {
                    if (IsMatch(category.Key, category.Value[i], i, key))
                    {
                        return category.Key;
                    }
                }
            }
            return null;
        }

        /// <summary>正規表現を解析します。</summary>
        /// <exception cref="ArgumentException">正規表現に誤りがあります。Message に、何番目かを含みます。</exception>
        internal static List<Regex> CreateRegexes(IEnumerable<string> patterns)
        {
            return patterns.Select(CreateRegex).ToList();
        }

        /// <summary>編集中のカテゴリの正規表現を解析します。</summary>
        /// <exception cref="DefinitionDraftException">正規表現に誤りがあります。</exception>
        internal static List<Regex> CreateRegexes(CategoryDraft category)
        {
            try
            {
                return CreateRegexes(category.GetPatterns());
            }
            catch (ArgumentException ex)
            {
                throw CreateException(category, ex.Message);
            }
        }

        private static Regex CreateRegex(string pattern, int index)
        {
            if (pattern == null)
            {
                throw new ArgumentException(string.Format("{0}番目の正規表現に文字列を指定してください。", index + 1));
            }
            if (string.IsNullOrWhiteSpace(pattern))
            {
                throw new ArgumentException(string.Format("{0}番目の正規表現が空です。", index + 1));
            }
            try
            {
                return new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(TimeoutSeconds));
            }
            catch (ArgumentException)
            {
                // 元の例外の Message には正規表現が含まれるため、Message も例外も引き継がない。
                throw new ArgumentException(string.Format("{0}番目の正規表現の書き方が正しくありません。", index + 1));
            }
        }

        private static bool IsMatch(CategoryDraft category, Regex regex, int index, string key)
        {
            try
            {
                return regex.IsMatch(key);
            }
            catch (RegexMatchTimeoutException)
            {
                // 元の例外は、正規表現とキーを含むため引き継がない。
                throw CreateException(category, string.Format(
                    "{0}番目の正規表現の照合が {1} 秒以内に終わりませんでした。", index + 1, TimeoutSeconds));
            }
        }

        private static DefinitionDraftException CreateException(CategoryDraft category, string reason)
        {
            return new DefinitionDraftException(
                category, string.Format("カテゴリ「{0}」: {1}", category.Name.Trim(), reason));
        }
    }
}
