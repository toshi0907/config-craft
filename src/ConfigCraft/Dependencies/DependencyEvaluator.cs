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
    /// 設定や依存関係が多くても遅くならないように、変更の影響がある設定だけを評価し直します。
    /// </summary>
    public sealed class DependencyEvaluator
    {
        private readonly SettingDefinitions _definitions;
        private readonly DependencyRuleSet _ruleSet;
        private readonly ConfigDocument _source;
        private readonly Dictionary<string, string> _values;
        private readonly Dictionary<string, bool> _categoryChecked;

        // カテゴリに紐づく設定を表示するかどうか。カテゴリ自身と、すべての上位のチェックが付いていれば true。
        private readonly Dictionary<string, bool> _categoryShown = new Dictionary<string, bool>();

        // 設定のチェックが付いているかどうか。固定値の設定は、値が行を書くかどうかを表すため、常に true。
        private readonly Dictionary<string, bool> _checked;

        private readonly Dictionary<string, bool> _enabled;
        private readonly HashSet<DependencyRule> _satisfied = new HashSet<DependencyRule>();

        // 今の状態から求めた、値に問題がある設定、保存を妨げる設定、最後に保存した時から変わった設定のキー。
        private readonly HashSet<string> _errorKeys = new HashSet<string>();
        private readonly HashSet<string> _blockingKeys = new HashSet<string>();
        private readonly HashSet<string> _modifiedKeys = new HashSet<string>();

        // カテゴリに直接紐づく設定のうち、値に問題があるものの数。カテゴリのない設定は空のキーで数える。
        private readonly Dictionary<string, int> _errorCounts = new Dictionary<string, int>();

        // _source に設定の行があるかどうか。
        private readonly bool _sourceHasEntries;

        // _source の、キーごとの最後の行の値。使うまで作成しない。
        private Dictionary<string, string> _lastSourceValues;

        // 条件の評価に渡す GetEffectiveValue。呼び出すたびに作り直さないように、覚えておく。
        private readonly Func<string, string> _getEffectiveValue;

        // 変更を取り消す処理。変更していなければ null。
        private List<Action> _undo;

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
        /// 設定のチェックは、ファイルに設定が1つもなければ定義の初期状態に、あれば、その設定がファイルにあるかどうかに合わせます。
        /// ただし、無効か非表示のためファイルにない設定は、定義の初期状態にします。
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
            _enabled = new Dictionary<string, bool>(_definitions.Items.Count);
            _checked = new Dictionary<string, bool>(_definitions.Items.Count);
            _getEffectiveValue = GetEffectiveValue;
            _source = document;
            _sourceHasEntries = document.Entries.Any();
            bool isNewFile = !_sourceHasEntries;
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
            CheckSelfAndAncestors(
                _definitions.Categories.Where(c => c.SettingKeys.Any(_writtenKeys.Contains)), _categoryChecked);
            foreach (SettingDefinition definition in _definitions.Items)
            {
                _checked.Add(definition.Key, definition.IsCheckedInitially || _writtenKeys.Contains(definition.Key));
            }
            EvaluateAll(isNewFile ? new HashSet<string>() : FindUnwrittenKeys(_writtenKeys));
            KeepSavedValues();
            UpdateAllStatuses();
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
            _enabled = new Dictionary<string, bool>(_definitions.Items.Count);
            _checked = new Dictionary<string, bool>(_definitions.Items.Count);
            _getEffectiveValue = GetEffectiveValue;
            int count = _definitions.Items.Count;
            _values = new Dictionary<string, string>(count);
            _writtenKeys = new HashSet<string>();

            // 変更後のキーから元のキーへの対応。新しく追加した設定は含めない。
            var origins = new Dictionary<string, string>(count);
            // そのうち、値を引き継ぐもの。ファイルにも書かれておらず、編集もしていない設定は、新しい定義の初期値に従う。
            var carried = new Dictionary<string, string>(count);
            // carried の逆の、元のキーから変更後のキーへの対応。
            var currentKeys = new Dictionary<string, string>(count);
            foreach (SettingDefinition definition in _definitions.Items)
            {
                string original = keyChanges.GetOriginalName(definition.Key);
                if (original == null || !previous._values.ContainsKey(original))
                {
                    continue;
                }
                origins.Add(definition.Key, original);
                if (previous.HasContent(original))
                {
                    carried.Add(definition.Key, original);
                    currentKeys.Add(original, definition.Key);
                }
            }
            // 開いた後の保存で加わった設定も、ファイルに書かれているものとして扱う。
            List<ConfigLine> previousLines = previous.GetLinesWith(previous._writtenKeys);
            // 定義になかったか、定義から削除された設定の行の値を使う設定。
            var adoptedValues = new Dictionary<string, string>();
            foreach (EntryLine entry in previousLines.OfType<EntryLine>())
            {
                EntryLine remaining = GetRemainingEntry(previous, entry, carried, currentKeys);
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
            // ファイルを開いた時と同じ規則で、チェックを決める設定。
            var undecidedKeys = new HashSet<string>();
            foreach (SettingDefinition definition in _definitions.Items)
            {
                string key = definition.Key;
                string original;
                bool isNew = !origins.TryGetValue(key, out original);
                _checked[key] = definition is FixedDefinition || adoptedValues.ContainsKey(key)
                    || (isNew ? definition.IsCheckedInitially : CarryCheck(previous, original, definition));
                if (isNew && !previous.IsNewFile && !(definition is FixedDefinition) && !adoptedValues.ContainsKey(key))
                {
                    undecidedKeys.Add(key);
                }
            }

            _hasUnsavedLineChanges = previous._hasUnsavedLineChanges;
            _source = CreateRedefinedSource(previous, previousLines, carried, currentKeys);
            _sourceHasEntries = _source.Entries.Any();
            _categoryChecked = CarryCategoryChecks(previous, categoryNameChanges, carried);
            EvaluateAll(undecidedKeys);

            _savedValues = new Dictionary<string, string>(count);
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
                        : IsSaved(key);
                    if (wasSaved && WritesLine(key))
                    {
                        _savedValues[key] = _values[key];
                    }
                }
            }
            UpdateAllStatuses();
        }

        /// <summary>
        /// 保存する内容を直接編集した結果に置き換え、編集に現れない、無効な設定の値と保存の基準を引き継いで作成します。
        /// ファイルを開いた時と同じく、条件を満たしていても値の自動設定は行いません。
        /// </summary>
        private DependencyEvaluator(DependencyEvaluator previous, ConfigDocument document)
        {
            _definitions = previous._definitions;
            _ruleSet = previous._ruleSet;
            _enabled = new Dictionary<string, bool>(_definitions.Items.Count);
            _checked = new Dictionary<string, bool>(_definitions.Items.Count);
            _getEffectiveValue = GetEffectiveValue;
            _source = document;
            _sourceHasEntries = document.Entries.Any();
            bool isNewFile = !_sourceHasEntries;

            // 編集した内容に書かれている設定の値。
            var writtenValues = new Dictionary<string, string>();
            foreach (EntryLine entry in document.Entries)
            {
                SettingDefinition definition = _definitions.FindForEntry(entry);
                if (definition != null)
                {
                    writtenValues[definition.Key] = GetWrittenValue(definition, entry);
                }
            }
            _values = new Dictionary<string, string>(_definitions.Items.Count);
            foreach (SettingDefinition definition in _definitions.Items)
            {
                string value;
                if (!writtenValues.TryGetValue(definition.Key, out value))
                {
                    // 保存の対象だった設定は、行が取り除かれている。それ以外は、編集する内容に含まれていなかった。
                    // 設定が1つもなくなれば、隠れていた値も含めて、新しいファイルと同じ状態にする。
                    value = isNewFile || previous.IsSaved(definition.Key)
                        ? GetUnwrittenValue(definition, isNewFile)
                        : previous._values[definition.Key];
                }
                _values.Add(definition.Key, value);
            }
            _writtenKeys = new HashSet<string>(previous._writtenKeys.Where(k => !previous.IsSaved(k)));
            _writtenKeys.UnionWith(writtenValues.Keys);

            // 開いた時と同じ規則で決める。ただし、編集の前から行がないカテゴリのチェックは変えない。
            _categoryChecked = _definitions.Categories.ToDictionary(
                c => c.Name,
                c => isNewFile
                    ? c.IsCheckedInitially
                    : previous._categoryChecked[c.Name] && !c.SettingKeys.Any(previous.IsSaved));
            CheckSelfAndAncestors(
                _definitions.Categories.Where(c => c.SettingKeys.Any(writtenValues.ContainsKey)), _categoryChecked);
            foreach (SettingDefinition definition in _definitions.Items)
            {
                string key = definition.Key;
                // 行を取り除いた設定が無効か非表示になれば、開いた時と同じく、定義の初期状態にする。
                _checked[key] = writtenValues.ContainsKey(key)
                    || (isNewFile || previous.IsSaved(key) ? definition.IsCheckedInitially : previous._checked[key]);
            }
            // 編集した内容にない行が、適用した後に加わらないようにする。
            EvaluateAll(isNewFile
                ? new HashSet<string>()
                : FindUnwrittenKeys(new HashSet<string>(writtenValues.Keys)));

            _savedValues = new Dictionary<string, string>(previous._savedValues);
            // 値の変更は保存の基準と比べて判定できるため、それ以外の、行の並びやコメントなどの変更だけを調べる。
            // 加えても無効で保存されない設定の行は、変更に含めない。
            _hasUnsavedLineChanges = previous._hasUnsavedLineChanges
                || !previous.CreateDocument().Lines.Select(GetTextWithoutValue)
                    .SequenceEqual(document.Lines.Where(IsLineSaved).Select(GetTextWithoutValue));
            UpdateAllStatuses();
        }

        /// <summary>元の設定ファイルの行を保存するかどうか。無効な設定の行は保存しません。</summary>
        private bool IsLineSaved(ConfigLine line)
        {
            var entry = line as EntryLine;
            SettingDefinition definition = entry == null ? null : _definitions.FindForEntry(entry);
            return definition == null || IsSaved(definition.Key);
        }

        /// <summary>行の内容を、定義のある設定の値を除いて返します。</summary>
        private string GetTextWithoutValue(ConfigLine line)
        {
            var entry = line as EntryLine;
            SettingDefinition definition = entry == null ? null : _definitions.FindForEntry(entry);
            return definition == null ? line.ToText() : definition.Key + "=," + entry.Comment;
        }

        /// <summary>保存できるかどうか。選択肢や範囲から外れた値などがあると保存できません。</summary>
        public bool CanSave
        {
            get { return _blockingKeys.Count == 0; }
        }

        /// <summary>
        /// 作成した時か、最後に <see cref="MarkAsSaved"/> を呼び出した時から、保存する内容が変わったかどうか。
        /// 元に戻せば false に戻ります。保存できない値がある間も判定できます。
        /// </summary>
        /// <remarks>
        /// 無効な設定と、チェックを外した設定が保持している値は保存しないため、変わっても変更と見なしません。
        /// ファイルにない設定を初期値で補うことも、作成した時の状態と比べるため、変更には含まれません。
        /// </remarks>
        public bool IsModified
        {
            get { return _hasUnsavedLineChanges || _modifiedKeys.Count > 0; }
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

        /// <summary>
        /// 保存する内容を、<see cref="CreateDocument"/> の内容を直接編集した結果に置き換えたものを作成します。
        /// </summary>
        /// <remarks>
        /// 行を取り除いた設定は、チェックを外し、ファイルに書かれていない時の値にします。
        /// 無効か非表示か、チェックが外れていて、行がなかった設定の値は引き継ぎます。
        /// ただし、すべての設定の行を取り除くと、それらの値も含めて、新しいファイルと同じ状態にします。
        /// カテゴリのチェックは、属する設定の行を加えると付け、属する設定の行をすべて取り除くと外します。
        /// 同じ設定の行が複数ある内容は、先に <see cref="DuplicateEntry"/> で調べて取り除いてください。
        /// </remarks>
        /// <param name="document">編集した結果。元として使い続けるため、渡した後は変更しないでください。</param>
        /// <exception cref="InvalidOperationException">今の値が保存できないため、編集する前の内容がありません。</exception>
        public DependencyEvaluator Edit(ConfigDocument document)
        {
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }
            return new DependencyEvaluator(this, document);
        }

        /// <summary>元の設定ファイルの行の数。</summary>
        internal int SourceLineCount
        {
            get { return _source.Lines.Count; }
        }

        /// <summary>現在の内容を保存したものとして、以後の変更を判定する基準にします。</summary>
        public void MarkAsSaved()
        {
            KeepSavedValues();
            _writtenKeys = new HashSet<string>(_savedValues.Keys);
            _hasUnsavedLineChanges = false;
            _savedSinceCreated = true;
            _modifiedKeys.Clear();
        }

        private void KeepSavedValues()
        {
            _savedValues = new Dictionary<string, string>(_definitions.Items.Count);
            foreach (SettingDefinition definition in _definitions.Items.Where(d => IsSaved(d.Key)))
            {
                _savedValues.Add(definition.Key, _values[definition.Key]);
            }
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
            RestoreOnError(() =>
            {
                Set(_values, key, newValue);
                ProcessChange(new[] { key }, new string[0]);
            });
        }

        /// <summary>設定がチェックされているかどうかを返します。無効な設定でも、保持している状態を返します。</summary>
        public bool IsSettingChecked(string key)
        {
            ThrowIfUndefined(key);
            return _checked[key];
        }

        /// <summary>
        /// 設定のチェックを変更し、依存関係を処理します。外した設定は、値を保持しますが保存しません。
        /// 値の変更と同じく、この変更で新たに条件を満たした依存関係の値とチェックを自動設定します。
        /// </summary>
        /// <exception cref="ArgumentException">固定値の設定です。行を書くかどうかは、値で変えます。</exception>
        public void SetSettingChecked(string key, bool isChecked)
        {
            ThrowIfUndefined(key);
            if (_definitions.Find(key) is FixedDefinition)
            {
                throw new ArgumentException(string.Format("「{0}」は、値でチェックを変えてください。", key), "key");
            }
            RestoreOnError(() =>
            {
                Set(_checked, key, isChecked);
                ProcessChange(new[] { key }, new string[0]);
            });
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
            string parentName = _definitions.FindCategoryByName(name).ParentName;
            return parentName == null || _categoryShown[parentName];
        }

        /// <summary>
        /// カテゴリのチェックを変更し、依存関係を処理します。下位のカテゴリのチェックは変えません。
        /// 下位のカテゴリも含めて、紐づく設定の有効・無効が変わるため、
        /// 値の変更と同じく、この変更で新たに条件を満たした依存関係の値を自動設定します。
        /// </summary>
        public void SetCategoryChecked(string name, bool isChecked)
        {
            ThrowIfUndefinedCategory(name);
            RestoreOnError(() =>
            {
                Set(_categoryChecked, name, isChecked);
                ProcessChange(new string[0], UpdateCategoriesShown(_definitions.FindCategoryByName(name)));
            });
        }

        /// <summary>
        /// カテゴリに直接紐づく設定のうち、値に問題があるものの数を返します。未入力の必須の設定も含めます。
        /// </summary>
        /// <param name="name">カテゴリの名称。null ならカテゴリのない設定を数えます。</param>
        public int GetErrorCount(string name)
        {
            if (name != null)
            {
                ThrowIfUndefinedCategory(name);
            }
            int count;
            return _errorCounts.TryGetValue(name ?? string.Empty, out count) ? count : 0;
        }

        /// <summary>保存を妨げる値がある設定のうち、定義の順で最初のもののキーを返します。なければ null を返します。</summary>
        public string FindFirstBlockingKey()
        {
            SettingDefinition definition = _blockingKeys.Count == 0
                ? null
                : _definitions.Items.First(d => _blockingKeys.Contains(d.Key));
            return definition == null ? null : definition.Key;
        }

        /// <summary>現在の設定の状態を返します。</summary>
        public SettingState GetState(string key)
        {
            ThrowIfUndefined(key);
            SettingDefinition definition = _definitions.Find(key);
            bool isRequired = definition.IsRequired;
            SettingDefinition changedDefinition = null;
            foreach (DependencyRule rule in _ruleSet.GetRulesFor(key))
            {
                if (_satisfied.Contains(rule))
                {
                    isRequired |= rule.Requires;
                    changedDefinition = changedDefinition ?? rule.Definition;
                }
            }
            return new SettingState(
                IsVisible(key), _enabled[key], _checked[key], isRequired, changedDefinition ?? definition, _values[key]);
        }

        /// <summary>
        /// 現在の値で保存する内容を作成します。元の設定ファイルの文字コード、コメント、並び順、定義にない設定は維持します。
        /// 無効な設定、チェックを外した設定、値が 0 の固定値の設定は含めません。元のファイルにない設定は末尾に加えます。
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
            var sourceLines = new HashSet<ConfigLine>(_source.Lines);
            foreach (ConfigLine line in GetLinesWith(savedKeys))
            {
                var entry = line as EntryLine;
                // 元のファイルにない行は、今の値で作成したもの。
                if (entry == null || !sourceLines.Contains(line))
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
                .Where(d => _blockingKeys.Contains(d.Key))
                .Select(d => new { d.Key, State = GetState(d.Key) })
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
            get { return _writtenKeys.Count == 0 && !_sourceHasEntries; }
        }

        /// <summary>
        /// ファイルに書かれていない設定の値を返します。固定値の設定は、行がないこと自体が 0 を表すため、
        /// 新しいファイルでだけ初期値を使います。
        /// </summary>
        private static string GetUnwrittenValue(SettingDefinition definition, bool isNewFile)
        {
            return definition is FixedDefinition && !isNewFile ? FlagDefinition.Off : definition.InitialValue;
        }

        /// <summary>固定値の設定を除いて、行が書かれていない設定のキーを返します。</summary>
        private HashSet<string> FindUnwrittenKeys(HashSet<string> writtenKeys)
        {
            return new HashSet<string>(_definitions.Items
                .Where(d => !(d is FixedDefinition) && !writtenKeys.Contains(d.Key)).Select(d => d.Key));
        }

        /// <summary>定義を差し替える時に、設定のチェックを引き継ぎます。</summary>
        private static bool CarryCheck(DependencyEvaluator previous, string original, SettingDefinition definition)
        {
            bool isChecked = previous._checked[original];
            // 切り替えていないチェックは、値と同じく新しい定義の初期状態に従う。
            bool followsDefinition = !previous._writtenKeys.Contains(original)
                && (previous.IsNewFile || !previous._enabled[original])
                && isChecked == previous._definitions.Find(original).IsCheckedInitially;
            return followsDefinition ? definition.IsCheckedInitially : isChecked;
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
            if (_lastSourceValues == null)
            {
                _lastSourceValues = new Dictionary<string, string>();
                foreach (EntryLine sourceEntry in _source.Entries)
                {
                    _lastSourceValues[sourceEntry.Key] = sourceEntry.Value;
                }
            }
            string lastValue;
            bool keepsLine = definition is FixedDefinition
                || (!_savedSinceCreated
                    && _lastSourceValues.TryGetValue(definition.EntryKey, out lastValue)
                    && lastValue == _values[definition.Key]);
            return keepsLine ? entry : CreateEntry(definition, entry);
        }

        /// <summary>
        /// 元の設定ファイルの行に、指定した設定のうち行がないものを加えて返します。元の行の値は変えません。
        /// </summary>
        private List<ConfigLine> GetLinesWith(IEnumerable<string> keys)
        {
            var missingKeys = new HashSet<string>(keys);
            missingKeys.ExceptWith(_source.Entries
                .Select(_definitions.FindForEntry).Where(d => d != null).Select(d => d.Key));

            // 固定値の設定と同じキーの、元の行の後ろか末尾に加える行。同じキーの行はまとめて並べる。
            var fixedLines = new Dictionary<string, List<ConfigLine>>();
            var addedLines = new List<List<ConfigLine>>();
            var sourceKeys = new HashSet<string>(_source.Entries.Select(e => e.Key));
            foreach (SettingDefinition definition in _definitions.Items.Where(d => missingKeys.Contains(d.Key)))
            {
                List<ConfigLine> group = null;
                bool isFixed = definition is FixedDefinition;
                if (!isFixed || !fixedLines.TryGetValue(definition.EntryKey, out group))
                {
                    group = new List<ConfigLine>();
                    if (isFixed)
                    {
                        fixedLines.Add(definition.EntryKey, group);
                    }
                    if (!isFixed || !sourceKeys.Contains(definition.EntryKey))
                    {
                        addedLines.Add(group);
                    }
                }
                group.Add(CreateEntry(definition));
            }

            // 最後の行の直後に加えるため、後ろから並べる。
            var lines = new List<ConfigLine>();
            for (int i = _source.Lines.Count - 1; i >= 0; i--)
            {
                var entry = _source.Lines[i] as EntryLine;
                List<ConfigLine> group;
                if (entry != null && sourceKeys.Remove(entry.Key) && fixedLines.TryGetValue(entry.Key, out group))
                {
                    lines.AddRange(Enumerable.Reverse(group));
                }
                lines.Add(_source.Lines[i]);
            }
            lines.Reverse();
            lines.AddRange(addedLines.SelectMany(g => g));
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
        /// <param name="currentKeys"><paramref name="carried"/> の逆の対応。</param>
        private EntryLine GetRemainingEntry(
            DependencyEvaluator previous,
            EntryLine entry,
            Dictionary<string, string> carried,
            Dictionary<string, string> currentKeys)
        {
            SettingDefinition original = previous._definitions.FindForEntry(entry);
            if (original != null)
            {
                // 削除された設定は、保存の対象だったものだけを残す。
                if (currentKeys.ContainsKey(original.Key) || !previous.IsSaved(original.Key))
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
        /// <param name="previousLines">差し替える前の行。</param>
        /// <param name="carried">値を引き継ぐ設定の、変更後のキーから元のキーへの対応。</param>
        /// <param name="currentKeys"><paramref name="carried"/> の逆の対応。</param>
        private ConfigDocument CreateRedefinedSource(
            DependencyEvaluator previous,
            IEnumerable<ConfigLine> previousLines,
            Dictionary<string, string> carried,
            Dictionary<string, string> currentKeys)
        {
            var source = new ConfigDocument(previous._source.Encoding);
            foreach (ConfigLine line in previousLines)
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
                EntryLine remaining = GetRemainingEntry(previous, entry, carried, currentKeys);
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
                    && isChecked == previous._definitions.FindCategoryByName(original).IsCheckedInitially)
                {
                    // 切り替えていないチェックは、値と同じく新しい定義の初期状態に従う。
                    isChecked = category.IsCheckedInitially;
                }
                checks[category.Name] = isChecked;
            }

            // 表示していた値が、カテゴリの変更で非表示になり、保存で失われることを防ぐ。
            IEnumerable<string> visibleKeys = _values.Keys.Where(
                k => carried.ContainsKey(k) ? previous.IsVisible(carried[k]) : _writtenKeys.Contains(k));
            CheckSelfAndAncestors(
                visibleKeys.Select(k => _definitions.FindCategory(k)).Where(c => c != null).Distinct(), checks);
            return checks;
        }

        /// <summary>指定したカテゴリと、そのすべての上位のカテゴリのチェックを付けます。</summary>
        private void CheckSelfAndAncestors(
            IEnumerable<CategoryDefinition> categories, Dictionary<string, bool> checks)
        {
            var done = new HashSet<CategoryDefinition>();
            foreach (CategoryDefinition category in categories)
            {
                // 付け終えたカテゴリの上位は、すべて付け終えている。
                foreach (CategoryDefinition current in
                    _definitions.GetSelfAndAncestors(category).TakeWhile(done.Add))
                {
                    checks[current.Name] = true;
                }
            }
        }

        /// <summary>変更を行います。例外が出た場合は、すべての値とチェックを変更する前の状態に戻します。</summary>
        internal void RestoreOnError(Action change)
        {
            bool isOutermost = _undo == null;
            if (isOutermost)
            {
                _undo = new List<Action>();
            }
            int start = _undo.Count;
            try
            {
                change();
            }
            catch
            {
                for (int i = _undo.Count - 1; i >= start; i--)
                {
                    _undo[i]();
                }
                _undo.RemoveRange(start, _undo.Count - start);
                throw;
            }
            finally
            {
                if (isOutermost)
                {
                    _undo = null;
                }
            }
        }

        /// <summary>例外が出た時に戻せるように、値を置き換えます。キーは必ず含まれているものとします。</summary>
        private void Set<T>(Dictionary<string, T> values, string key, T value)
        {
            T previous = values[key];
            _undo.Add(() => values[key] = previous);
            values[key] = value;
        }

        /// <summary>例外が出た時に戻せるように、集合に含めるかどうかを変えます。</summary>
        /// <returns>変われば true。</returns>
        private bool Include<T>(HashSet<T> items, T item, bool isIncluded)
        {
            if (!(isIncluded ? items.Add(item) : items.Count > 0 && items.Remove(item)))
            {
                return false;
            }
            if (_undo != null)
            {
                _undo.Add(() =>
                {
                    if (isIncluded)
                    {
                        items.Remove(item);
                    }
                    else
                    {
                        items.Add(item);
                    }
                });
            }
            return true;
        }

        /// <summary>変更の影響がある設定と依存関係を評価し直し、新たに条件を満たした依存関係の値とチェックを自動設定します。</summary>
        /// <param name="valueChangedKeys">値か設定のチェックが変わった設定。</param>
        /// <param name="visibilityChangedKeys">表示するかどうかが変わった設定。</param>
        private void ProcessChange(IEnumerable<string> valueChangedKeys, IEnumerable<string> visibilityChangedKeys)
        {
            var assignedValues = new HashSet<DependencyRule>();
            var assignedChecks = new HashSet<DependencyRule>();
            // 状態が変わったかもしれない設定。
            var affectedKeys = new HashSet<string>(valueChangedKeys);
            HashSet<DependencyRule> satisfied = Evaluate(
                new HashSet<string>(affectedKeys), visibilityChangedKeys, affectedKeys);
            while (true)
            {
                List<DependencyRule> valueRules = FindTriggeredRules(satisfied, r => r.AssignedValue != null, assignedValues);
                List<DependencyRule> checkRules = FindTriggeredRules(satisfied, r => r.AssignedChecked != null, assignedChecks);
                if (valueRules.Count == 0 && checkRules.Count == 0)
                {
                    break;
                }
                foreach (DependencyRule rule in valueRules)
                {
                    Set(_values, rule.Target.Key, rule.AssignedValue);
                }
                foreach (DependencyRule rule in checkRules)
                {
                    Set(_checked, rule.Target.Key, rule.AssignedChecked.Value);
                }
                var changedKeys = new HashSet<string>(valueRules.Concat(checkRules).Select(r => r.Target.Key));
                affectedKeys.UnionWith(changedKeys);
                satisfied = Evaluate(changedKeys, new string[0], affectedKeys);
            }
            foreach (string key in affectedKeys)
            {
                UpdateStatus(key, GetState(key));
            }
        }

        /// <summary>
        /// 新たに条件を満たした依存関係のうち、自動設定に使うものを返します。
        /// 成立中の依存関係のうち、対象ごとに先に書いたものだけを、1度だけ使います。
        /// </summary>
        /// <param name="satisfied">新たに条件を満たした依存関係。</param>
        /// <param name="hasEffect">自動設定の効果があるかどうかを返す関数。</param>
        /// <param name="assigned">この効果の自動設定に使った依存関係。返すものを加えます。</param>
        private List<DependencyRule> FindTriggeredRules(
            HashSet<DependencyRule> satisfied, Func<DependencyRule, bool> hasEffect, HashSet<DependencyRule> assigned)
        {
            return satisfied
                .Where(hasEffect)
                .Select(r => r.Target.Key)
                .Distinct()
                .Select(k => _ruleSet.GetRulesFor(k).First(r => hasEffect(r) && _satisfied.Contains(r)))
                .Where(r => satisfied.Contains(r) && assigned.Add(r))
                .ToList();
        }

        /// <summary>変わった設定を条件に使う依存関係だけを評価し直します。</summary>
        /// <param name="valueChangedKeys">値か設定のチェックが変わった設定。</param>
        /// <param name="visibilityChangedKeys">表示するかどうかが変わった設定。</param>
        /// <param name="affectedKeys">状態が変わったかもしれない設定を加える集合。</param>
        /// <returns>新たに条件を満たした依存関係。</returns>
        private HashSet<DependencyRule> Evaluate(
            HashSet<string> valueChangedKeys, IEnumerable<string> visibilityChangedKeys, HashSet<string> affectedKeys)
        {
            var changedRules = new HashSet<DependencyRule>();
            // 条件に使う設定の有効・無効が先に決まるように、評価する順に取り出す。
            var pending = new SortedSet<int>(
                valueChangedKeys.Concat(visibilityChangedKeys).Select(_ruleSet.GetEvaluationIndex));
            while (pending.Count > 0)
            {
                int index = pending.Min;
                pending.Remove(index);
                string key = _ruleSet.EvaluationOrder[index];
                bool isEnabled = DetermineEnabled(key);
                bool isChanged = isEnabled != _enabled[key];
                if (isChanged)
                {
                    Set(_enabled, key, isEnabled);
                    affectedKeys.Add(key);
                }
                // 無効なままの設定は、値が変わっても条件の中では空のまま変わらない。
                if (isChanged || (isEnabled && valueChangedKeys.Contains(key)))
                {
                    foreach (DependencyRule rule in _ruleSet.GetRulesUsing(key).Where(changedRules.Add))
                    {
                        if (rule.Disables)
                        {
                            pending.Add(_ruleSet.GetEvaluationIndex(rule.Target.Key));
                        }
                    }
                }
            }

            var satisfied = new HashSet<DependencyRule>();
            foreach (DependencyRule rule in changedRules)
            {
                bool isSatisfied = rule.Condition.IsSatisfied(_getEffectiveValue);
                if (Include(_satisfied, rule, isSatisfied))
                {
                    affectedKeys.Add(rule.Target.Key);
                    if (isSatisfied)
                    {
                        satisfied.Add(rule);
                    }
                }
            }
            return satisfied;
        }

        /// <summary>カテゴリと下位のカテゴリの設定を表示するかどうかを決め直し、変わった設定のキーを返します。</summary>
        private List<string> UpdateCategoriesShown(CategoryDefinition changed)
        {
            var keys = new List<string>();
            // 階層の数に上限がないため、再帰呼び出しは使わない。
            var remaining = new Stack<CategoryDefinition>();
            remaining.Push(changed);
            while (remaining.Count > 0)
            {
                CategoryDefinition category = remaining.Pop();
                bool isShown = IsCategoryVisible(category.Name) && _categoryChecked[category.Name];
                // 変わらなければ、下位も変わらない。
                if (isShown == _categoryShown[category.Name])
                {
                    continue;
                }
                Set(_categoryShown, category.Name, isShown);
                keys.AddRange(category.SettingKeys);
                foreach (CategoryDefinition child in _definitions.GetChildCategories(category))
                {
                    remaining.Push(child);
                }
            }
            return keys;
        }

        /// <summary>設定の状態が変わった時に、問題の有無と変更の有無を求め直します。</summary>
        private void UpdateStatus(string key, SettingState state)
        {
            Include(_blockingKeys, key, state.PreventsSaving);
            Include(_modifiedKeys, key, IsSettingModified(key));
            if (Include(_errorKeys, key, state.Error != null))
            {
                CategoryDefinition category = _definitions.FindCategory(key);
                string name = category == null ? string.Empty : category.Name;
                int count = state.Error == null ? -1 : 1;
                _errorCounts[name] += count;
                if (_undo != null)
                {
                    _undo.Add(() => _errorCounts[name] -= count);
                }
            }
        }

        private void UpdateAllStatuses()
        {
            _errorCounts[string.Empty] = 0;
            foreach (CategoryDefinition category in _definitions.Categories)
            {
                _errorCounts[category.Name] = 0;
            }
            List<SettingState> states = LargeList.Convert(_definitions.Items, (d, index) => GetState(d.Key));
            for (int i = 0; i < states.Count; i++)
            {
                UpdateStatus(_definitions.Items[i].Key, states[i]);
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

        /// <summary>作成した時に、すべての設定と依存関係を評価します。</summary>
        /// <param name="undecidedKeys">有効ならチェックを外す設定。無効か非表示なら、チェックを変えません。</param>
        private void EvaluateAll(HashSet<string> undecidedKeys)
        {
            var remaining = new Stack<CategoryDefinition>(_definitions.GetChildCategories(null));
            while (remaining.Count > 0)
            {
                CategoryDefinition category = remaining.Pop();
                _categoryShown[category.Name] = _categoryChecked[category.Name]
                    && (category.ParentName == null || _categoryShown[category.ParentName]);
                foreach (CategoryDefinition child in _definitions.GetChildCategories(category))
                {
                    remaining.Push(child);
                }
            }
            foreach (string key in _ruleSet.EvaluationOrder)
            {
                _enabled[key] = DetermineEnabled(key);
                if (_enabled[key] && undecidedKeys.Contains(key))
                {
                    // 後に続く設定の有効・無効に影響するため、ここで決める。
                    _checked[key] = false;
                }
            }
            _satisfied.UnionWith(_ruleSet.Rules.Where(r => r.Condition.IsSatisfied(_getEffectiveValue)));
        }

        // 無効な設定と、チェックを外した設定は保存されないため、条件の中では値がないものとして扱う。
        private string GetEffectiveValue(string key)
        {
            return _enabled[key] && _checked[key] ? _values[key] : null;
        }

        private bool IsVisible(string key)
        {
            CategoryDefinition category = _definitions.FindCategory(key);
            return category == null || _categoryShown[category.Name];
        }

        /// <summary>現在の値で、設定ファイルに行を書くかどうか。</summary>
        private bool IsSaved(string key)
        {
            return _enabled[key] && _checked[key] && WritesLine(key);
        }

        /// <summary>有効なら行を書く値かどうか。固定値の設定は、値が 1 の時だけ行を書く。</summary>
        private bool WritesLine(string key)
        {
            return !(_definitions.Find(key) is FixedDefinition) || _values[key] == FlagDefinition.On;
        }

        /// <summary>有効かどうかを求めます。条件に使う設定の有効・無効は、先に決まっているものとします。</summary>
        private bool DetermineEnabled(string key)
        {
            if (!IsVisible(key))
            {
                return false;
            }
            foreach (DependencyRule rule in _ruleSet.GetRulesFor(key))
            {
                if (rule.Disables && rule.Condition.IsSatisfied(_getEffectiveValue))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
