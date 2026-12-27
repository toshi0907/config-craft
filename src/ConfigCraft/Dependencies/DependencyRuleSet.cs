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
        private static readonly DependencyRule[] NoRules = new DependencyRule[0];

        // 設定が多くても、値が変わるたびにすべての依存関係を調べずに済むように、設定のキーごとにまとめておく。
        private readonly Dictionary<string, List<DependencyRule>> _byTarget =
            new Dictionary<string, List<DependencyRule>>();
        private readonly Dictionary<string, List<DependencyRule>> _bySource =
            new Dictionary<string, List<DependencyRule>>();
        private readonly Dictionary<string, int> _evaluationIndexes = new Dictionary<string, int>();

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
            ILookup<SettingDefinition, SettingDefinition> changedDefinitions =
                Rules.Where(r => r.Definition != null).ToLookup(r => r.Target, r => r.Definition);
            for (int i = 0; i < Rules.Count; i++)
            {
                string error = FindDefinitionError(Rules[i]) ?? FindAssignedValueError(Rules[i], changedDefinitions);
                if (error != null)
                {
                    throw new DependencyRuleException(i, string.Format("{0}番目の依存関係: {1}", i + 1, error));
                }
            }
            foreach (DependencyRule rule in Rules)
            {
                Add(_byTarget, rule.Target.Key, rule);
                foreach (SettingDefinition source in rule.Condition.ReferencedDefinitions)
                {
                    Add(_bySource, source.Key, rule);
                }
            }
            EvaluationOrder = CreateEvaluationOrder().AsReadOnly();
            for (int i = 0; i < EvaluationOrder.Count; i++)
            {
                _evaluationIndexes.Add(EvaluationOrder[i], i);
            }
        }

        public SettingDefinitions Definitions { get; private set; }

        public ReadOnlyCollection<DependencyRule> Rules { get; private set; }

        /// <summary>
        /// すべての設定のキー。有効かどうかを決めるために使う設定が、必ず先になるように並びます。
        /// </summary>
        internal ReadOnlyCollection<string> EvaluationOrder { get; private set; }

        /// <summary><see cref="EvaluationOrder"/> の中の位置を返します。</summary>
        internal int GetEvaluationIndex(string key)
        {
            return _evaluationIndexes[key];
        }

        /// <summary>対象が指定した設定の依存関係を、優先する順に返します。</summary>
        internal IList<DependencyRule> GetRulesFor(string targetKey)
        {
            List<DependencyRule> rules;
            return _byTarget.TryGetValue(targetKey, out rules) ? (IList<DependencyRule>)rules : NoRules;
        }

        /// <summary>条件の中で、指定した設定の値を使う依存関係を返します。</summary>
        internal IList<DependencyRule> GetRulesUsing(string sourceKey)
        {
            List<DependencyRule> rules;
            return _bySource.TryGetValue(sourceKey, out rules) ? (IList<DependencyRule>)rules : NoRules;
        }

        private static void Add(Dictionary<string, List<DependencyRule>> rulesByKey, string key, DependencyRule rule)
        {
            List<DependencyRule> rules;
            if (!rulesByKey.TryGetValue(key, out rules))
            {
                rules = new List<DependencyRule>(1);
                rulesByKey.Add(key, rules);
            }
            rules.Add(rule);
        }

        // 別の定義から作った依存関係は、キーが同じでも種類や範囲が異なり得るため、同じ定義かどうかを確かめる。
        private string FindDefinitionError(DependencyRule rule)
        {
            foreach (SettingDefinition definition in rule.Condition.ReferencedDefinitions)
            {
                if (Definitions.Find(definition.Key) != definition)
                {
                    return CreateDefinitionError(definition);
                }
            }
            return Definitions.Find(rule.Target.Key) == rule.Target ? null : CreateDefinitionError(rule.Target);
        }

        private static string CreateDefinitionError(SettingDefinition unknown)
        {
            return string.Format("設定「{0}」の定義が、一覧の定義と異なります。", unknown.Key);
        }

        // 選択肢や範囲は依存関係で変わるため、対象がとり得る定義のどれかに合えばよいものとする。
        private static string FindAssignedValueError(
            DependencyRule rule, ILookup<SettingDefinition, SettingDefinition> changedDefinitions)
        {
            // ほとんどの値は、対象の定義か、この依存関係で変えた定義に合うため、先に調べる。
            if (rule.AssignedValue == null
                || rule.Target.Validate(rule.AssignedValue) == null
                || (rule.Definition != null && rule.Definition.Validate(rule.AssignedValue) == null))
            {
                return null;
            }
            bool isValid = changedDefinitions[rule.Target].Any(d => d.Validate(rule.AssignedValue) == null);
            return isValid
                ? null
                : "自動設定する値: " + (rule.Definition ?? rule.Target).Validate(rule.AssignedValue);
        }

        /// <summary>
        /// 有効かどうかを決める順序を作成します。無効な設定は条件の中で空として扱うため、
        /// 循環していると有効・無効が1つに決まらず、例外にします。
        /// </summary>
        private List<string> CreateEvaluationOrder()
        {
            var sources = Rules.Where(r => r.Disables)
                .GroupBy(r => r.Target.Key)
                .ToDictionary(
                    g => g.Key,
                    g => g.SelectMany(r => r.Condition.ReferencedDefinitions).Select(d => d.Key).Distinct().ToList());
            List<string> order = Definitions.Items.Select(d => d.Key).Where(k => !sources.ContainsKey(k)).ToList();
            var finished = new HashSet<string>(order);
            foreach (string key in sources.Keys)
            {
                AddInEvaluationOrder(key, sources, finished, order);
            }
            return order;
        }

        // 依存関係がいくつ連なっても終わるように、再帰呼び出しは使わない。
        private void AddInEvaluationOrder(
            string first, Dictionary<string, List<string>> sources, HashSet<string> finished, List<string> order)
        {
            if (finished.Contains(first))
            {
                return;
            }
            // たどっている途中の設定と、次に調べる条件の設定の番号。
            var path = new List<string> { first };
            var nextSources = new Dictionary<string, int> { { first, 0 } };
            while (path.Count > 0)
            {
                string key = path[path.Count - 1];
                int next = nextSources[key];
                if (next == sources[key].Count)
                {
                    path.RemoveAt(path.Count - 1);
                    nextSources.Remove(key);
                    finished.Add(key);
                    order.Add(key);
                    continue;
                }
                nextSources[key] = next + 1;
                string source = sources[key][next];
                if (nextSources.ContainsKey(source))
                {
                    throw CreateCircularException(path.Skip(path.IndexOf(source)).ToList());
                }
                if (!finished.Contains(source))
                {
                    path.Add(source);
                    nextSources.Add(source, 0);
                }
            }
        }

        private DependencyRuleException CreateCircularException(List<string> circle)
        {
            string key = circle[0];
            // 同じ対象でも、循環に関わらない依存関係は選ばない。
            string next = circle.Count > 1 ? circle[1] : key;
            DependencyRule rule = GetRulesFor(key).First(r => r.Disables
                && r.Condition.ReferencedDefinitions.Any(d => d.Key == next));
            return new DependencyRuleException(
                Rules.IndexOf(rule),
                "無効にする依存関係が循環しています: " + string.Join(" → ", circle.Concat(new[] { key })));
        }
    }
}
