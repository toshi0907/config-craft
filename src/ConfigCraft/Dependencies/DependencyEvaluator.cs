using System;
using System.Collections.Generic;
using System.Linq;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 設定の値を保持し、値の変更に応じて依存関係を処理します。
    /// </summary>
    public sealed class DependencyEvaluator
    {
        private readonly DependencyRuleSet _ruleSet;
        private readonly Dictionary<string, string> _values;
        private Dictionary<string, bool> _enabled;
        private HashSet<DependencyRule> _satisfied;

        /// <summary>
        /// 初期の値で作成します。この時点で条件を満たしていても、値の自動設定は行いません。
        /// </summary>
        public DependencyEvaluator(DependencyRuleSet ruleSet, IEnumerable<KeyValuePair<string, string>> values)
        {
            if (ruleSet == null)
            {
                throw new ArgumentNullException("ruleSet");
            }
            if (values == null)
            {
                throw new ArgumentNullException("values");
            }
            _ruleSet = ruleSet;
            _values = values.ToDictionary(p => p.Key, p => p.Value);
            Evaluate();
        }

        /// <summary>値を返します。無効な設定でも、保持している値を返します。</summary>
        public string GetValue(string key)
        {
            string value;
            return _values.TryGetValue(key, out value) ? value : string.Empty;
        }

        /// <summary>
        /// 値を変更し、依存関係を処理します。この変更で新たに条件を満たした依存関係の値を自動設定します。
        /// </summary>
        /// <remarks>
        /// 自動設定が別の自動設定を引き起こす場合も続けて処理します。
        /// 互いに値を設定し合っても終わるように、1回の変更で自動設定するのは依存関係ごとに1度だけです。
        /// </remarks>
        public void SetValue(string key, string value)
        {
            if (key == null)
            {
                throw new ArgumentNullException("key");
            }
            if (value == null)
            {
                throw new ArgumentNullException("value");
            }

            _values[key] = value;
            var assigned = new HashSet<DependencyRule>();
            while (true)
            {
                HashSet<DependencyRule> before = _satisfied;
                Evaluate();
                List<DependencyRule> triggered = _ruleSet.Rules
                    .Where(r => r.AssignedValue != null && _satisfied.Contains(r) && !before.Contains(r))
                    .Where(assigned.Add)
                    .ToList();
                if (triggered.Count == 0)
                {
                    return;
                }
                foreach (IGrouping<string, DependencyRule> group in triggered.GroupBy(r => r.TargetKey))
                {
                    _values[group.Key] = group.First().AssignedValue;
                }
            }
        }

        /// <summary>依存関係によって決まる、現在の設定の状態を返します。</summary>
        public SettingState GetState(string key)
        {
            List<DependencyRule> rules = _ruleSet.Rules
                .Where(r => r.TargetKey == key && _satisfied.Contains(r))
                .ToList();
            return new SettingState(
                !rules.Any(r => r.Disables),
                rules.Any(r => r.Requires),
                rules.Select(r => r.Choices).FirstOrDefault(c => c != null),
                rules.Select(r => r.Range).FirstOrDefault(r => r != null));
        }

        private void Evaluate()
        {
            _enabled = new Dictionary<string, bool>();
            _satisfied = new HashSet<DependencyRule>(
                _ruleSet.Rules.Where(r => r.Condition.IsSatisfied(GetEffectiveValue)));
        }

        // 無効な設定は保存されないため、条件の中では値がないものとして扱う。
        private string GetEffectiveValue(string key)
        {
            return IsEnabled(key) ? GetValue(key) : string.Empty;
        }

        private bool IsEnabled(string key)
        {
            bool enabled;
            if (!_enabled.TryGetValue(key, out enabled))
            {
                enabled = !_ruleSet.Rules.Any(
                    r => r.Disables && r.TargetKey == key && r.Condition.IsSatisfied(GetEffectiveValue));
                _enabled.Add(key, enabled);
            }
            return enabled;
        }
    }
}
