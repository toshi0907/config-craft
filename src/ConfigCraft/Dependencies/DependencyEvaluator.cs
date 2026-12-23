using System;
using System.Collections.Generic;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 定義されたすべての設定の値を保持し、値の変更に応じて依存関係を処理します。
    /// </summary>
    public sealed class DependencyEvaluator
    {
        private readonly SettingDefinitions _definitions;
        private readonly DependencyRuleSet _ruleSet;
        private readonly ConfigDocument _source;
        private readonly Dictionary<string, string> _values;
        private Dictionary<string, bool> _enabled;
        private HashSet<DependencyRule> _satisfied;

        /// <summary>
        /// 設定ファイルの値で作成します。ファイルにない設定は初期値にします。
        /// この時点で条件を満たしていても、値の自動設定は行いません。
        /// </summary>
        /// <exception cref="ArgumentException">依存関係が設定の定義と合いません。</exception>
        public DependencyEvaluator(
            SettingDefinitions definitions, DependencyRuleSet ruleSet, ConfigDocument document)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            if (ruleSet == null)
            {
                throw new ArgumentNullException("ruleSet");
            }
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }
            foreach (DependencyRule rule in ruleSet.Rules)
            {
                ThrowIfMismatched(rule, definitions);
            }
            _definitions = definitions;
            _ruleSet = ruleSet;
            _source = document;
            _values = definitions.Items.ToDictionary(d => d.Key, d => d.InitialValue);
            foreach (EntryLine entry in document.Entries.Where(e => _values.ContainsKey(e.Key)))
            {
                _values[entry.Key] = entry.Value;
            }
            Evaluate();
        }

        /// <summary>保存できるかどうか。選択肢や範囲から外れた値などがあると保存できません。</summary>
        public bool CanSave
        {
            get { return !_definitions.Items.Any(d => GetState(d.Key).PreventsSaving); }
        }

        /// <summary>値を返します。無効な設定でも、保持している値を返します。</summary>
        public string GetValue(string key)
        {
            ThrowIfUndefined(key);
            return _values[key];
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
            ThrowIfUndefined(key);
            _values[key] = EntryLine.NormalizeValue(value);
            var assigned = new HashSet<DependencyRule>();
            while (true)
            {
                HashSet<DependencyRule> before = _satisfied;
                Evaluate();
                // 成立中の依存関係のうち、対象ごとに先に書いたものだけを使う。
                List<DependencyRule> triggered = _ruleSet.Rules
                    .Where(r => r.AssignedValue != null && _satisfied.Contains(r))
                    .GroupBy(r => r.TargetKey)
                    .Select(g => g.First())
                    .Where(r => !before.Contains(r) && assigned.Add(r))
                    .ToList();
                if (triggered.Count == 0)
                {
                    return;
                }
                foreach (DependencyRule rule in triggered)
                {
                    _values[rule.TargetKey] = rule.AssignedValue;
                }
            }
        }

        /// <summary>現在の設定の状態を返します。</summary>
        public SettingState GetState(string key)
        {
            ThrowIfUndefined(key);
            List<DependencyRule> rules = _ruleSet.Rules
                .Where(r => r.TargetKey == key && _satisfied.Contains(r))
                .ToList();
            return new SettingState(
                IsEnabled(key),
                rules.Any(r => r.Requires),
                rules.Select(r => r.Definition).FirstOrDefault(d => d != null) ?? _definitions.Find(key),
                _values[key]);
        }

        /// <summary>
        /// 現在の値で保存する内容を作成します。元の設定ファイルのコメントや並び順、定義にない設定は維持します。
        /// 無効な設定は含めず、元のファイルにない設定は末尾に加えます。
        /// </summary>
        /// <exception cref="InvalidOperationException">保存できない値があります。</exception>
        public ConfigDocument CreateDocument()
        {
            if (!CanSave)
            {
                throw new InvalidOperationException("定義に合わない値があるため保存できません。");
            }

            var document = new ConfigDocument();
            foreach (ConfigLine line in _source.Lines)
            {
                var entry = line as EntryLine;
                if (entry == null)
                {
                    document.Lines.Add(line);
                }
                else if (!_values.ContainsKey(entry.Key))
                {
                    // 値を書き換えられる行なので、元のファイルの行と共有しない。
                    document.Lines.Add(new EntryLine(entry.Key, entry.Value));
                }
                else if (IsEnabled(entry.Key))
                {
                    document.Lines.Add(new EntryLine(entry.Key, _values[entry.Key]));
                }
            }

            var existingKeys = new HashSet<string>(_source.Entries.Select(e => e.Key));
            foreach (SettingDefinition definition in _definitions.Items)
            {
                if (!existingKeys.Contains(definition.Key) && IsEnabled(definition.Key))
                {
                    document.Lines.Add(new EntryLine(definition.Key, _values[definition.Key]));
                }
            }
            return document;
        }

        private static void ThrowIfMismatched(DependencyRule rule, SettingDefinitions definitions)
        {
            foreach (string key in rule.Condition.ReferencedKeys.Concat(new[] { rule.TargetKey }))
            {
                if (definitions.Find(key) == null)
                {
                    throw new ArgumentException(
                        string.Format("依存関係が、定義されていない設定「{0}」を使っています。", key), "ruleSet");
                }
            }
            if (rule.Definition != null
                && rule.Definition.GetType() != definitions.Find(rule.TargetKey).GetType())
            {
                throw new ArgumentException(
                    string.Format("依存関係と定義で、設定「{0}」の種類が異なります。", rule.TargetKey), "ruleSet");
            }
        }

        private void ThrowIfUndefined(string key)
        {
            if (key == null)
            {
                throw new ArgumentNullException("key");
            }
            if (!_values.ContainsKey(key))
            {
                throw new ArgumentException(string.Format("キー「{0}」の設定は定義されていません。", key), "key");
            }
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
            return IsEnabled(key) ? _values[key] : string.Empty;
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
