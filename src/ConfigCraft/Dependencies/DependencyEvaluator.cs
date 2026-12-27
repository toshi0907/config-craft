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
    /// 固定値の設定（<see cref="FixedDefinition"/>）の値は、行を書くなら 1、書かないなら 0 です。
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

        // ファイルに書かれている、定義のある設定のキー。
        private HashSet<string> _writtenKeys;

        // 作成した後に保存していて、ファイルの内容が _source と異なるかもしれなければ true。
        private bool _savedSinceCreated;

        // 定義の変更によって、保存していないキーの変更か行の削除があれば true。
        private bool _hasUnsavedLineChanges;

        /// <summary>
        /// 設定ファイルの値で作成します。ファイルにない設定は初期値にします。
        /// ただし、ファイルに設定が1つでもあれば、ファイルにない固定値の設定は 0 にします。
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
            bool isNewFile = !document.Entries.Any();
            _values = _definitions.Items.ToDictionary(d => d.Key, d => GetUnwrittenValue(d, isNewFile));
            _writtenKeys = new HashSet<string>();
            foreach (EntryLine entry in document.Entries)
            {
                SettingDefinition definition = _definitions.FindForEntry(entry);
                if (definition != null)
                {
                    _values[definition.Key] = GetWrittenValue(definition, entry);
                    _writtenKeys.Add(definition.Key);
                }
            }
            // 非表示の設定は保存されないため、ファイルにあるかどうかで保存した時のチェックを再現できる。
            _categoryChecked = _definitions.Categories.ToDictionary(
                c => c.Name,
                c => isNewFile || c.SettingKeys.Count == 0
                    ? c.IsCheckedInitially
                    : c.SettingKeys.Any(_writtenKeys.Contains));
            // 上位のチェックが外れていると下位の設定も保存されないため、ファイルにあれば上位もチェックされていた。
            foreach (CategoryDefinition category in _definitions.Categories
                .Where(c => c.SettingKeys.Any(_writtenKeys.Contains))
                .SelectMany(c => _definitions.GetSelfAndAncestors(c)))
            {
                _categoryChecked[category.Name] = true;
            }
            Evaluate();
            KeepSavedValues();
        }

        /// <summary>
        /// 定義と依存関係だけを差し替え、編集中の値とカテゴリのチェックを引き継いで作成します。
        /// ファイルを開いた時と同じく、条件を満たしていても値の自動設定は行いません。
        /// </summary>
        private DependencyEvaluator(
            DependencyEvaluator previous,
            DependencyRuleSet ruleSet,
            NameChanges keyChanges,
            NameChanges categoryNameChanges)
        {
            _definitions = ruleSet.Definitions;
            _ruleSet = ruleSet;
            _values = new Dictionary<string, string>();
            _writtenKeys = new HashSet<string>();

            // 変更後のキーから元のキーへの対応。新しく追加した設定は含めない。
            Dictionary<string, string> origins = _definitions.Items
                .Select(d => new { d.Key, Original = keyChanges.GetOriginalName(d.Key) })
                .Where(o => o.Original != null && previous._values.ContainsKey(o.Original))
                .ToDictionary(o => o.Key, o => o.Original);
            // ファイルにも書かれておらず、編集もしていない設定は、新しい定義の初期値に従う。
            Dictionary<string, string> carried = origins
                .Where(o => previous.HasContent(o.Value))
                .ToDictionary(o => o.Key, o => o.Value);
            // 定義になかったか、定義から削除された設定の行の値を使う設定。
            var adoptedValues = new Dictionary<string, string>();
            foreach (EntryLine entry in previous.GetLinesWith(previous._writtenKeys).OfType<EntryLine>())
            {
                EntryLine remaining = GetRemainingEntry(previous, entry, carried);
                SettingDefinition definition = remaining == null ? null : _definitions.FindForEntry(remaining);
                if (definition != null)
                {
                    adoptedValues[definition.Key] = GetWrittenValue(definition, remaining);
                }
            }
            foreach (SettingDefinition definition in _definitions.Items)
            {
                string key = definition.Key;
                string value;
                if (carried.ContainsKey(key))
                {
                    _values[key] = previous._values[carried[key]];
                    if (previous._writtenKeys.Contains(carried[key]))
                    {
                        _writtenKeys.Add(key);
                    }
                }
                else if (adoptedValues.TryGetValue(key, out value))
                {
                    _values[key] = value;
                    _writtenKeys.Add(key);
                }
                else
                {
                    _values[key] = GetUnwrittenValue(definition, previous.IsNewFile);
                }
            }

            _hasUnsavedLineChanges = previous._hasUnsavedLineChanges;
            _source = CreateRedefinedSource(previous, carried);
            _categoryChecked = CarryCategoryChecks(previous, categoryNameChanges, carried);
            Evaluate();

            _savedValues = new Dictionary<string, string>();
            foreach (string key in _values.Keys)
            {
                string original;
                string savedValue;
                if (carried.TryGetValue(key, out original))
                {
                    if (previous._savedValues.TryGetValue(original, out savedValue))
                    {
                        _savedValues[key] = savedValue;
                    }
                }
                else if (adoptedValues.ContainsKey(key))
                {
                    _savedValues[key] = _values[key];
                }
                else
                {
                    // 初期値のままの設定は、定義の変更だけで変更ありにならないように、今の表示の状態を基準にする。
                    // すでに表示の切り替えで変更ありになっていれば、その状態は残す。
                    bool wasSaved = origins.TryGetValue(key, out original) && previous.IsSettingModified(original)
                        ? previous._savedValues.ContainsKey(original)
                        : IsEnabled(key);
                    if (wasSaved && WritesLine(key))
                    {
                        _savedValues[key] = _values[key];
                    }
                }
            }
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
                return _hasUnsavedLineChanges || _definitions.Items.Any(d => IsSettingModified(d.Key));
            }
        }

        /// <summary>
        /// 定義と依存関係を差し替えたものを作成します。編集中の値、カテゴリのチェック、未保存の変更の有無を引き継ぎます。
        /// </summary>
        /// <remarks>
        /// ファイルに書かれておらず、編集もしていない設定は、新しい定義の初期値にします。
        /// 定義から削除された設定のうち、ファイルに書かれているものは、定義にない設定として残します。
        /// ファイルに書かれているか編集した、表示中の設定が、カテゴリの変更で非表示になる場合は、そのカテゴリをチェックします。
        /// </remarks>
        /// <param name="ruleSet">新しい定義と依存関係。</param>
        /// <param name="keyChanges">設定のキーの変更。</param>
        /// <param name="categoryNameChanges">カテゴリの名称の変更。</param>
        public DependencyEvaluator Redefine(
            DependencyRuleSet ruleSet, NameChanges keyChanges, NameChanges categoryNameChanges)
        {
            if (ruleSet == null)
            {
                throw new ArgumentNullException("ruleSet");
            }
            if (keyChanges == null)
            {
                throw new ArgumentNullException("keyChanges");
            }
            if (categoryNameChanges == null)
            {
                throw new ArgumentNullException("categoryNameChanges");
            }
            return new DependencyEvaluator(this, ruleSet, keyChanges, categoryNameChanges);
        }

        /// <summary>現在の内容を保存したものとして、以後の変更を判定する基準にします。</summary>
        public void MarkAsSaved()
        {
            KeepSavedValues();
            _writtenKeys = new HashSet<string>(_savedValues.Keys);
            _hasUnsavedLineChanges = false;
            _savedSinceCreated = true;
        }

        private void KeepSavedValues()
        {
            _savedValues = _definitions.Items
                .Where(d => IsSaved(d.Key))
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
            string newValue = EntryLine.NormalizeInput(value);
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
        /// 現在の値で保存する内容を作成します。元の設定ファイルの文字コード、コメント、並び順、定義にない設定は維持します。
        /// 無効な設定と、値が 0 の固定値の設定は含めません。元のファイルにない設定は末尾に加えます。
        /// ただし、固定値の設定は、同じキーの行があればその最後の行の直後に加えます。
        /// </summary>
        /// <exception cref="InvalidOperationException">保存できない値があります。</exception>
        public ConfigDocument CreateDocument()
        {
            if (!CanSave)
            {
                throw new InvalidOperationException("定義に合わない値があるため保存できません。");
            }

            var document = new ConfigDocument(_source.Encoding);
            IEnumerable<string> savedKeys = _definitions.Items.Select(d => d.Key).Where(IsSaved);
            foreach (ConfigLine line in GetLinesWith(savedKeys))
            {
                var entry = line as EntryLine;
                if (entry == null)
                {
                    document.Lines.Add(line);
                    continue;
                }
                SettingDefinition definition = _definitions.FindForEntry(entry);
                if (definition == null)
                {
                    // 値を書き換えられる行なので、元のファイルの行と共有しない。
                    document.Lines.Add(new EntryLine(entry.Key, entry.Value, entry.Comment));
                }
                else if (IsSaved(definition.Key))
                {
                    document.Lines.Add(CreateEntry(definition, entry));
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

        private bool IsSettingModified(string key)
        {
            string savedValue;
            bool wasSaved = _savedValues.TryGetValue(key, out savedValue);
            return IsSaved(key) != wasSaved
                || (wasSaved && !_definitions.Find(key).AreSameValues(_values[key], savedValue));
        }

        /// <summary>設定が1つもない、まだ保存していないファイルかどうか。</summary>
        private bool IsNewFile
        {
            get { return _writtenKeys.Count == 0 && !_source.Entries.Any(); }
        }

        /// <summary>
        /// ファイルに書かれていない設定の値を返します。固定値の設定は、行がないこと自体が 0 を表すため、
        /// 新しいファイルでだけ初期値を使います。
        /// </summary>
        private static string GetUnwrittenValue(SettingDefinition definition, bool isNewFile)
        {
            return definition is FixedDefinition && !isNewFile ? FlagDefinition.Off : definition.InitialValue;
        }

        /// <summary>ファイルに行が書かれている設定の値を返します。</summary>
        private static string GetWrittenValue(SettingDefinition definition, EntryLine entry)
        {
            return definition is FixedDefinition ? FlagDefinition.On : entry.Value;
        }

        /// <summary>現在の値で、設定ファイルに書く行を作成します。固定値の設定は、値によらず固定値の行にします。</summary>
        /// <param name="definition">設定の定義。</param>
        /// <param name="written">置き換える元の行。行内コメントを引き継ぎます。なければ null。</param>
        private EntryLine CreateEntry(SettingDefinition definition, EntryLine written = null)
        {
            var fixedDefinition = definition as FixedDefinition;
            return new EntryLine(
                definition.EntryKey,
                fixedDefinition == null ? GetWritableValue(definition.Key, written) : fixedDefinition.FixedValue,
                written == null ? string.Empty : written.Comment);
        }

        /// <summary>
        /// 現在の値を返します。設定ファイルに書けない値を入力している間に定義を変えた場合は、
        /// 壊れた行を作らないように、最後に保存した値を返します。それもなければ、元の行の値を返します。
        /// </summary>
        private string GetWritableValue(string key, EntryLine written)
        {
            string value = _values[key];
            if (EntryLine.IsWritable(value))
            {
                return value;
            }
            string savedValue;
            return _savedValues.TryGetValue(key, out savedValue) || written == null ? savedValue : written.Value;
        }

        /// <summary>
        /// 定義の変更後に残す、元の設定ファイルの行の内容を返します。同じキーの行が複数あり、値を変えも保存もしていなければ、
        /// 後で固定値の設定に変えられるように、書かれているそれぞれの値を残します。
        /// </summary>
        private EntryLine GetCurrentEntry(SettingDefinition definition, EntryLine entry)
        {
            EntryLine last = _source.Entries.LastOrDefault(e => e.Key == definition.EntryKey);
            bool keepsLine = definition is FixedDefinition
                || (!_savedSinceCreated && last != null && last.Value == _values[definition.Key]);
            return keepsLine ? entry : CreateEntry(definition, entry);
        }

        /// <summary>
        /// 元の設定ファイルの行に、指定した設定のうち行がないものを加えて返します。元の行の値は変えません。
        /// </summary>
        private List<ConfigLine> GetLinesWith(IEnumerable<string> keys)
        {
            List<ConfigLine> lines = _source.Lines.ToList();
            var missingKeys = new HashSet<string>(keys);
            missingKeys.ExceptWith(_source.Entries
                .Select(_definitions.FindForEntry).Where(d => d != null).Select(d => d.Key));
            foreach (SettingDefinition definition in _definitions.Items.Where(d => missingKeys.Contains(d.Key)))
            {
                // 同じキーの行はまとめて並べる。
                int previousIndex = definition is FixedDefinition
                    ? lines.FindLastIndex(l => l is EntryLine && ((EntryLine)l).Key == definition.EntryKey)
                    : -1;
                lines.Insert(previousIndex < 0 ? lines.Count : previousIndex + 1, CreateEntry(definition));
            }
            return lines;
        }

        /// <summary>ファイルに書かれているか、書かれていない時の値から変えているかどうか。</summary>
        private bool HasContent(string key)
        {
            SettingDefinition definition = _definitions.Find(key);
            return _writtenKeys.Contains(key) || !definition.AreSameValues(
                _values[key], GetUnwrittenValue(definition, IsNewFile));
        }

        /// <summary>
        /// 値を引き継ぐ設定のものではない行のうち、定義の変更後も残す行を返します。残さなければ null を返します。
        /// </summary>
        /// <param name="previous">定義を差し替える前のもの。</param>
        /// <param name="entry">差し替える前の行。</param>
        /// <param name="carried">値を引き継ぐ設定の、変更後のキーから元のキーへの対応。</param>
        private EntryLine GetRemainingEntry(
            DependencyEvaluator previous, EntryLine entry, Dictionary<string, string> carried)
        {
            SettingDefinition original = previous._definitions.FindForEntry(entry);
            if (original != null)
            {
                // 削除された設定は、保存の対象だったものだけを残す。
                if (carried.ContainsValue(original.Key) || !previous.IsSaved(original.Key))
                {
                    return null;
                }
                entry = previous.GetCurrentEntry(original, entry);
            }
            SettingDefinition current = _definitions.FindForEntry(entry);
            // 同じキーがほかの設定に使われていれば、重複しないように取り除く。
            bool isReplaced = current != null
                && (carried.ContainsKey(current.Key) || (original != null && original.Key == current.Key));
            return isReplaced ? null : entry;
        }

        /// <summary>元の設定ファイルの行を、新しい定義に合わせて作り直します。</summary>
        /// <param name="previous">定義を差し替える前のもの。</param>
        /// <param name="carried">値を引き継ぐ設定の、変更後のキーから元のキーへの対応。</param>
        private ConfigDocument CreateRedefinedSource(DependencyEvaluator previous, Dictionary<string, string> carried)
        {
            Dictionary<string, string> currentKeys = carried.ToDictionary(c => c.Value, c => c.Key);
            var source = new ConfigDocument(previous._source.Encoding);
            // 開いた後の保存で加わった設定も、ファイルに書かれているものとして扱う。
            foreach (ConfigLine line in previous.GetLinesWith(previous._writtenKeys))
            {
                var entry = line as EntryLine;
                if (entry == null)
                {
                    source.Lines.Add(line);
                    continue;
                }
                SettingDefinition original = previous._definitions.FindForEntry(entry);
                string currentKey;
                if (original != null && currentKeys.TryGetValue(original.Key, out currentKey))
                {
                    SettingDefinition current = _definitions.Find(currentKey);
                    source.Lines.Add(current is FixedDefinition
                        ? CreateEntry(current, entry)
                        : new EntryLine(
                            current.EntryKey, previous.GetCurrentEntry(original, entry).Value, entry.Comment));
                    _hasUnsavedLineChanges |=
                        currentKey != original.Key && previous._writtenKeys.Contains(original.Key);
                    continue;
                }
                EntryLine remaining = GetRemainingEntry(previous, entry, carried);
                if (remaining != null)
                {
                    source.Lines.Add(remaining);
                }
                _hasUnsavedLineChanges |= original == null
                    ? remaining == null
                    : previous.IsSettingModified(original.Key)
                        || (remaining == null
                            && previous._savedValues.ContainsKey(original.Key)
                            && previous._writtenKeys.Contains(original.Key));
            }
            return source;
        }

        private Dictionary<string, bool> CarryCategoryChecks(
            DependencyEvaluator previous, NameChanges nameChanges, Dictionary<string, string> carried)
        {
            var checks = new Dictionary<string, bool>();
            foreach (CategoryDefinition category in _definitions.Categories)
            {
                string original = nameChanges.GetOriginalName(category.Name);
                bool isChecked;
                if (original == null || !previous._categoryChecked.TryGetValue(original, out isChecked))
                {
                    isChecked = category.IsCheckedInitially;
                }
                else if (previous.IsNewFile
                    && isChecked == previous._definitions.Categories.First(c => c.Name == original).IsCheckedInitially)
                {
                    // 切り替えていないチェックは、値と同じく新しい定義の初期状態に従う。
                    isChecked = category.IsCheckedInitially;
                }
                checks[category.Name] = isChecked;
            }

            // 表示していた値が、カテゴリの変更で非表示になり、保存で失われることを防ぐ。
            IEnumerable<string> visibleKeys = _values.Keys.Where(
                k => carried.ContainsKey(k) ? previous.IsVisible(carried[k]) : _writtenKeys.Contains(k));
            foreach (CategoryDefinition category in visibleKeys
                .Select(k => _definitions.FindCategory(k))
                .Where(c => c != null)
                .SelectMany(c => _definitions.GetSelfAndAncestors(c)))
            {
                checks[category.Name] = true;
            }
            return checks;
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

        /// <summary>現在の値で、設定ファイルに行を書くかどうか。</summary>
        private bool IsSaved(string key)
        {
            return IsEnabled(key) && WritesLine(key);
        }

        /// <summary>有効なら行を書く値かどうか。固定値の設定は、値が 1 の時だけ行を書く。</summary>
        private bool WritesLine(string key)
        {
            return !(_definitions.Find(key) is FixedDefinition) || _values[key] == FlagDefinition.On;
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
