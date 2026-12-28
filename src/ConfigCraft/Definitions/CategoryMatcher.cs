using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        // 定義ファイルはほかの人が作ったものかもしれないため、終わらない正規表現や、
        // 遅い正規表現と多くの設定の照合で、画面が固まらないようにする。
        private const int TimeoutSeconds = 1;
        private const int TotalTimeoutSeconds = 5;

        // すべての正規表現を、優先する順に並べる。
        private readonly List<Pattern> _patterns;

        // 作成してからの時間。
        private readonly Stopwatch _watch;

        /// <remarks>作成した時から全体の制限時間を数えるため、振り分けるたびに作成し直してください。</remarks>
        /// <param name="categories">カテゴリ。複数のカテゴリに一致した時は、先に並んでいるものを優先します。</param>
        /// <exception cref="DefinitionDraftException">正規表現に誤りがあります。Item は、そのカテゴリです。</exception>
        public CategoryMatcher(IEnumerable<CategoryDraft> categories)
        {
            _patterns = categories
                .SelectMany(c => CreateRegexes(c).Select((r, i) => new Pattern(c, r, i)))
                .ToList();
            _watch = Stopwatch.StartNew();
        }

        /// <summary>最初に一致したカテゴリを返します。なければ null を返します。</summary>
        /// <param name="key">設定ファイルに書くキー。固定値の設定でも、値を含めません。</param>
        /// <exception cref="DefinitionDraftException">
        /// 1回の照合か全体が、制限時間内に終わりませんでした。Item は、原因の正規表現のカテゴリです。
        /// </exception>
        public CategoryDraft Find(string key)
        {
            TimeSpan start = _watch.Elapsed;
            foreach (Pattern pattern in _patterns)
            {
                bool isMatch = IsMatch(pattern, key);
                TimeSpan end = _watch.Elapsed;
                pattern.Elapsed += end - start;
                start = end;
                if (end.TotalSeconds > TotalTimeoutSeconds)
                {
                    // 最後に照合したものではなく、最も時間がかかったものを原因として知らせる。
                    Pattern slowest = _patterns.OrderByDescending(p => p.Elapsed).First();
                    throw CreateException(slowest.Category, string.Format(
                        "振り分けが全体で {0} 秒以内に終わりませんでした。{1}番目の正規表現の照合に最も時間がかかっています。",
                        TotalTimeoutSeconds, slowest.Index + 1));
                }
                if (isMatch)
                {
                    return pattern.Category;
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

        private static bool IsMatch(Pattern pattern, string key)
        {
            try
            {
                return pattern.Regex.IsMatch(key);
            }
            catch (RegexMatchTimeoutException)
            {
                // 元の例外は、正規表現とキーを含むため引き継がない。
                throw CreateException(pattern.Category, string.Format(
                    "{0}番目の正規表現の照合が {1} 秒以内に終わりませんでした。", pattern.Index + 1, TimeoutSeconds));
            }
        }

        private static DefinitionDraftException CreateException(CategoryDraft category, string reason)
        {
            return new DefinitionDraftException(
                category, string.Format("カテゴリ「{0}」: {1}", category.Name.Trim(), reason));
        }

        private sealed class Pattern
        {
            public Pattern(CategoryDraft category, Regex regex, int index)
            {
                Category = category;
                Regex = regex;
                Index = index;
            }

            public CategoryDraft Category { get; private set; }

            public Regex Regex { get; private set; }

            /// <summary>カテゴリの中で何番目か。先頭は 0。</summary>
            public int Index { get; private set; }

            /// <summary>照合にかかった時間の合計。</summary>
            public TimeSpan Elapsed { get; set; }
        }
    }
}
