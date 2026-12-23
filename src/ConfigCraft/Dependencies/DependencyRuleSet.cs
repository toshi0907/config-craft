using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 依存関係の一覧を表します。並び順は優先順位を兼ね、先にあるものを優先します。
    /// </summary>
    public sealed class DependencyRuleSet
    {
        /// <exception cref="ArgumentException">無効にする依存関係が循環しています。</exception>
        public DependencyRuleSet(IEnumerable<DependencyRule> rules)
        {
            if (rules == null)
            {
                throw new ArgumentNullException("rules");
            }
            Rules = new ReadOnlyCollection<DependencyRule>(rules.ToList());
            ThrowIfDisablingIsCircular();
        }

        public ReadOnlyCollection<DependencyRule> Rules { get; private set; }

        // 無効な設定は条件の中で空として扱うため、循環していると有効・無効が1つに決まらない。
        private void ThrowIfDisablingIsCircular()
        {
            var sources = Rules.Where(r => r.Disables)
                .GroupBy(r => r.TargetKey)
                .ToDictionary(g => g.Key, g => g.SelectMany(r => r.Condition.ReferencedKeys).Distinct().ToList());
            var finished = new HashSet<string>();
            foreach (string key in sources.Keys)
            {
                Visit(key, sources, new List<string>(), finished);
            }
        }

        private static void Visit(
            string key, Dictionary<string, List<string>> sources, List<string> path, HashSet<string> finished)
        {
            if (!sources.ContainsKey(key) || finished.Contains(key))
            {
                return;
            }
            int start = path.IndexOf(key);
            if (start >= 0)
            {
                throw new ArgumentException(
                    "無効にする依存関係が循環しています: " + string.Join(" → ", path.Skip(start).Concat(new[] { key })));
            }
            path.Add(key);
            foreach (string source in sources[key])
            {
                Visit(source, sources, path, finished);
            }
            path.RemoveAt(path.Count - 1);
            finished.Add(key);
        }
    }
}
