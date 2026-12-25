using System;
using System.Collections.Generic;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 定義されたすべての設定の値を保持し、値やカテゴリのチェックの変更に応じて依存関係を処理します。
    /// 属するカテゴリか、その上位のカテゴリのチェックが外れている設定は、無効な設定として扱います。
    /// </summary>
    public sealed class DependencyEvaluator
    {
        private readonly SettingDefinitions _definitions;
        private readonly DependencyRuleSet _ruleSet;
        private readonly ConfigDocument _source;
        private readonly Dictionary<string, string> _values;
        private readonly Dictionary<string, bool> _categoryChecked;
        private Dictionary<string, bool> _enabled;
        private HashSet<DependencyRule> _satisfied;

        // 作成した時か、最後に保存した時に、保存の対象だった設定の値。
        private Dictionary<string, string> _savedValues;

        /// <summary>
        /// 設定ファイルの値で作成します。ファイルにない設定は初期値にします。
        /// この時点で条件を満たしていても、値の自動設定は行いません。
        /// カテゴリのチェックは、紐づく設定がファイルにあるかどうかに合わせます。
        /// ファイルに設定が1つもない場合と、紐づく設定がないカテゴリは、定義の初期状態にします。
        /// ただし、下位のカテゴリに紐づく設定がファイルにあるカテゴリは、常にチェックします。
        /// </summary>
        public DependencyEvaluator(DependencyRuleSet ruleSet, ConfigDocument document)
        {
            if (ruleSet == null)
            {
                throw new ArgumentNullException("ruleSet");
            }
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }
            _definitions = ruleSet.Definitions;
            _ruleSet = ruleSet;
            _source = document;
            _values = _definitions.Items.ToDictionary(d => d.Key, d => d.InitialValue);
            foreach (EntryLine entry in document.Entries.Where(e => _values.ContainsKey(e.Key)))
            {
                _values[entry.Key] = entry.Value;
            }
            var existingKeys = new HashSet<string>(document.Entries.Select(e => e.Key));
            // 非表示の設定は保存されないため、ファイルにあるかどうかで保存した時のチェックを再現できる。
            _categoryChecked = _definitions.Categories.ToDictionary(
                c => c.Name,
                c => existingKeys.Count == 0 || c.SettingKeys.Count == 0
                    ? c.IsCheckedInitially
                    : c.SettingKeys.Any(existingKeys.Contains));
            // 上位のチェックが外れていると下位の設定も保存されないため、ファイルにあれば上位もチェックされていた。
            foreach (CategoryDefinition category in _definitions.Categories
                .Where(c => c.SettingKeys.Any(existingKeys.Contains))
                .SelectMany(c => _definitions.GetSelfAndAncestors(c)))
            {
                _categoryChecked[category.Name] = true;
            }
            Evaluate();
            MarkAsSaved();
        }

        /// <summary>保存できるかどうか。選択肢や範囲から外れた値などがあると保存できません。</summary>
        public bool CanSave
        {
            get { return !_definitions.Items.Any(d => GetState(d.Key).PreventsSaving); }
        }

        /// <summary>
        /// 作成した時か、最後に <see cref="MarkAsSaved"/> を呼び出した時から、保存する内容が変わったかどうか。
        /// 元に戻せば false に戻ります。保存できない値がある間も判定できます。
        /// </summary>
        /// <remarks>
        /// 無効な設定が保持している値は保存しないため、変わっても変更と見なしません。
        /// ファイルにない設定を初期値で補うことも、作成した時の状態と比べるため、変更には含まれません。
        /// </remarks>
        public bool IsModified
        {
            get
            {
                return _definitions.Items.Any(d =>
                {
                    string savedValue;
                    bool wasEnabled = _savedValues.TryGetValue(d.Key, out savedValue);
                    return IsEnabled(d.Key) != wasEnabled
                        || (wasEnabled && !d.AreSameValues(_values[d.Key], savedValue));
                });
            }
        }

        /// <summary>現在の内容を保存したものとして、以後の変更を判定する基準にします。</summary>
        public void MarkAsSaved()
        {
            _savedValues = _definitions.Items
                .Where(d => IsEnabled(d.Key))
                .ToDictionary(d => d.Key, d => _values[d.Key]);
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
        /// 条件の評価で例外が出た場合は、変更する前の状態に戻します。
        /// </remarks>
        public void SetValue(string key, string value)
        {
            ThrowIfUndefined(key);
            string newValue = EntryLine.NormalizeValue(value);
            Change(() => _values[key] = newValue);
        }

        /// <summary>カテゴリがチェックされているかどうかを返します。上位カテゴリのチェックは含めません。</summary>
        public bool IsCategoryChecked(string name)
        {
            ThrowIfUndefinedCategory(name);
            return _categoryChecked[name];
        }

        /// <summary>カテゴリを表示するかどうかを返します。上位のカテゴリが1つでもチェックされていなければ表示しません。</summary>
        public bool IsCategoryVisible(string name)
        {
            ThrowIfUndefinedCategory(name);
            CategoryDefinition category = _definitions.Categories.First(c => c.Name == name);
            return _definitions.GetSelfAndAncestors(category).Skip(1).All(c => _categoryChecked[c.Name]);
        }

        /// <summary>
        /// カテゴリのチェックを変更し、依存関係を処理します。下位のカテゴリのチェックは変えません。
        /// 下位のカテゴリも含めて、紐づく設定の有効・無効が変わるため、
        /// 値の変更と同じく、この変更で新たに条件を満たした依存関係の値を自動設定します。
        /// </summary>
        public void SetCategoryChecked(string name, bool isChecked)
        {
            ThrowIfUndefinedCategory(name);
            Change(() => _categoryChecked[name] = isChecked);
        }

        /// <summary>現在の設定の状態を返します。</summary>
        public SettingState GetState(string key)
        {
            ThrowIfUndefined(key);
            List<DependencyRule> rules = _ruleSet.Rules
                .Where(r => r.Target.Key == key && _satisfied.Contains(r))
                .ToList();
            SettingDefinition definition = _definitions.Find(key);
            return new SettingState(
                IsVisible(key),
                IsEnabled(key),
                definition.IsRequired || rules.Any(r => r.Requires),
                rules.Select(r => r.Definition).FirstOrDefault(d => d != null) ?? definition,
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

        /// <summary>
        /// 保存するファイルと同じ内容の文字列を作成します。保存できない値があれば、代わりにその設定と理由を並べます。
        /// 改行は CRLF です。
        /// </summary>
        public string CreatePreviewText()
        {
            if (CanSave)
            {
                return CreateDocument().ToText();
            }

            IEnumerable<string> errors = _definitions.Items
                .Select(d => new { d.Key, State = GetState(d.Key) })
                .Where(e => e.State.PreventsSaving)
                .Select(e => e.Key + ": " + e.State.Error + "\r\n");
            return "次の設定を直すまで保存できません。\r\n" + string.Concat(errors);
        }

        private void Change(Action change)
        {
            RestoreOnError(() =>
            {
                change();
                ProcessChange();
            });
        }

        /// <summary>変更を行います。例外が出た場合は、すべての値とチェックを変更する前の状態に戻します。</summary>
        internal void RestoreOnError(Action change)
        {
            List<KeyValuePair<string, string>> previousValues = _values.ToList();
            List<KeyValuePair<string, bool>> previousChecks = _categoryChecked.ToList();
            Dictionary<string, bool> previousEnabled = _enabled;
            HashSet<DependencyRule> previousSatisfied = _satisfied;
            try
            {
                change();
            }
            catch
            {
                foreach (KeyValuePair<string, string> previous in previousValues)
                {
                    _values[previous.Key] = previous.Value;
                }
                foreach (KeyValuePair<string, bool> previous in previousChecks)
                {
                    _categoryChecked[previous.Key] = previous.Value;
                }
                _enabled = previousEnabled;
                _satisfied = previousSatisfied;
                throw;
            }
        }

        private void ProcessChange()
        {
            var assigned = new HashSet<DependencyRule>();
            while (true)
            {
                HashSet<DependencyRule> before = _satisfied;
                Evaluate();
                // 成立中の依存関係のうち、対象ごとに先に書いたものだけを使う。
                List<DependencyRule> triggered = _ruleSet.Rules
                    .Where(r => r.AssignedValue != null && _satisfied.Contains(r))
                    .GroupBy(r => r.Target.Key)
                    .Select(g => g.First())
                    .Where(r => !before.Contains(r) && assigned.Add(r))
                    .ToList();
                if (triggered.Count == 0)
                {
                    return;
                }
                foreach (DependencyRule rule in triggered)
                {
                    _values[rule.Target.Key] = rule.AssignedValue;
                }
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

        private void ThrowIfUndefinedCategory(string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException("name");
            }
            if (!_categoryChecked.ContainsKey(name))
            {
                throw new ArgumentException(string.Format("カテゴリ「{0}」は定義されていません。", name), "name");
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

        private bool IsVisible(string key)
        {
            CategoryDefinition category = _definitions.FindCategory(key);
            return category == null
                || _definitions.GetSelfAndAncestors(category).All(c => _categoryChecked[c.Name]);
        }

        private bool IsEnabled(string key)
        {
            bool enabled;
            if (!_enabled.TryGetValue(key, out enabled))
            {
                enabled = IsVisible(key) && !_ruleSet.Rules.Any(
                    r => r.Disables && r.Target.Key == key && r.Condition.IsSatisfied(GetEffectiveValue));
                _enabled.Add(key, enabled);
            }
            return enabled;
        }
    }
}
