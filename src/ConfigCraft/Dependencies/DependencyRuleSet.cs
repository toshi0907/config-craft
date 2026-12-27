using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 依存関係の一覧と、それが前提とする設定の定義を表します。
    /// 並び順は優先順位を兼ね、先にあるものを優先します。
    /// </summary>
    public sealed class DependencyRuleSet
    {
        /// <param name="definitions">すべての設定の定義。</param>
        /// <param name="rules">依存関係。definitions に含まれる定義を使って作成したもの。</param>
        /// <exception cref="ArgumentException">
        /// definitions にない定義を使っているか、自動設定する値が対象に合わないか、無効にする依存関係が循環しています。
        /// </exception>
        public DependencyRuleSet(SettingDefinitions definitions, IEnumerable<DependencyRule> rules)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            if (rules == null)
            {
                throw new ArgumentNullException("rules");
            }
            Definitions = definitions;
            Rules = new ReadOnlyCollection<DependencyRule>(rules.ToList());
            for (int i = 0; i < Rules.Count; i++)
            {
                string error = FindDefinitionError(Rules[i]) ?? FindAssignedValueError(Rules[i]);
                if (error != null)
                {
                    throw new DependencyRuleException(i, string.Format("{0}番目の依存関係: {1}", i + 1, error));
                }
            }
            ThrowIfDisablingIsCircular();
        }

        public SettingDefinitions Definitions { get; private set; }

        public ReadOnlyCollection<DependencyRule> Rules { get; private set; }

        // 別の定義から作った依存関係は、キーが同じでも種類や範囲が異なり得るため、同じ定義かどうかを確かめる。
        private string FindDefinitionError(DependencyRule rule)
        {
            SettingDefinition unknown = rule.Condition.ReferencedDefinitions
                .Concat(new[] { rule.Target })
                .FirstOrDefault(d => Definitions.Find(d.Key) != d);
            return unknown == null
                ? null
                : string.Format("設定「{0}」の定義が、一覧の定義と異なります。", unknown.Key);
        }

        // 選択肢や範囲は依存関係で変わるため、対象がとり得る定義のどれかに合えばよいものとする。
        private string FindAssignedValueError(DependencyRule rule)
        {
            if (rule.AssignedValue == null)
            {
                return null;
            }
            bool isValid = Rules
                .Where(r => r.Target == rule.Target && r.Definition != null)
                .Select(r => r.Definition)
                .Concat(new[] { rule.Target })
                .Any(d => d.Validate(rule.AssignedValue) == null);
            return isValid
                ? null
                : "自動設定する値: " + (rule.Definition ?? rule.Target).Validate(rule.AssignedValue);
        }

        // 無効な設定は条件の中で空として扱うため、循環していると有効・無効が1つに決まらない。
        private void ThrowIfDisablingIsCircular()
        {
            var sources = Rules.Where(r => r.Disables)
                .GroupBy(r => r.Target.Key)
                .ToDictionary(
                    g => g.Key,
                    g => g.SelectMany(r => r.Condition.ReferencedDefinitions).Select(d => d.Key).Distinct().ToList());
            var finished = new HashSet<string>();
            foreach (string key in sources.Keys)
            {
                Visit(key, sources, new List<string>(), finished);
            }
        }

        private void Visit(
            string key, Dictionary<string, List<string>> sources, List<string> path, HashSet<string> finished)
        {
            if (!sources.ContainsKey(key) || finished.Contains(key))
            {
                return;
            }
            int start = path.IndexOf(key);
            if (start >= 0)
            {
                // 同じ対象でも、循環に関わらない依存関係は選ばない。
                string next = start + 1 < path.Count ? path[start + 1] : key;
                DependencyRule rule = Rules.First(r => r.Disables
                    && r.Target.Key == key
                    && r.Condition.ReferencedDefinitions.Any(d => d.Key == next));
                throw new DependencyRuleException(
                    Rules.IndexOf(rule),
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
