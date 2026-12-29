using System;
using System.Collections.Generic;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft.Values
{
    /// <summary>
    /// 定義されたすべての設定の値とチェック、カテゴリのチェックを保持します。
    /// 値と設定のチェックは、設定を登録したカテゴリごと（<see cref="SettingPlace"/>）に別々に持ちます。
    /// 属するカテゴリか、その上位のカテゴリのチェックが外れている設定は表示せず、保存もしません。
    /// 固定値の設定（<see cref="FixedDefinition"/>）の値は、行を書くなら 1、書かないなら 0 です。
    /// 設定が多くても遅くならないように、変更の影響がある設定だけを調べ直します。
    /// </summary>
    public sealed class SettingValues
    {
        // 値が食い違う相手として、エラーに表示するカテゴリの数。多すぎるとメッセージが画面に収まらない。
        private const int MaxShownConflicts = 5;

        private readonly SettingDefinitions _definitions;
        private readonly Dictionary<SettingPlace, string> _values;
        private readonly Dictionary<string, bool> _categoryChecked;

        // カテゴリに紐づく設定を表示するかどうか。カテゴリ自身と、すべての上位のチェックが付いていれば true。
        private readonly Dictionary<string, bool> _categoryShown = new Dictionary<string, bool>();

        // 設定のチェックが付いているかどうか。固定値の設定は、値が行を書くかどうかを表すため、常に true。
        private readonly Dictionary<SettingPlace, bool> _checked;

        // 今の状態から求めた、値に問題がある箇所と、保存を妨げる箇所。
        private readonly HashSet<SettingPlace> _errorPlaces = new HashSet<SettingPlace>();
        private readonly HashSet<SettingPlace> _blockingPlaces = new HashSet<SettingPlace>();

        // 今の状態から求めた、箇所によって値が食い違う設定と、最後に保存した時から変わった設定のキー。
        private readonly HashSet<string> _conflictingKeys = new HashSet<string>();
        private readonly HashSet<string> _modifiedKeys = new HashSet<string>();

        // カテゴリに直接紐づく設定のうち、値に問題があるものの数。カテゴリのない設定は空のキーで数える。
        private readonly Dictionary<string, int> _errorCounts = new Dictionary<string, int>();

        // 保存する内容の元にする行。
        private ConfigDocument _source;

        // 作成した時の _source に設定の行があるかどうか。
        private readonly bool _sourceHasEntries;

        // _source の、キーごとの最後の行の値。使うまで作成しない。
        private Dictionary<string, string> _lastSourceValues;

        // 作成した時か、最後に保存した時に、保存の対象だった箇所の値。
        private Dictionary<SettingPlace, string> _savedValues;

        // ファイルに書かれていると見なす箇所。
        private HashSet<SettingPlace> _writtenPlaces;

        // 作成した後に保存していて、ファイルの内容が _source と異なるかもしれなければ true。
        private bool _savedSinceCreated;

        // 定義の変更によって、保存していないキーの変更か行の削除があれば true。
        private bool _hasUnsavedLineChanges;

        /// <summary>
        /// 設定ファイルの値で作成します。ファイルにない設定は初期値にします。
        /// ただし、ファイルに設定が1つでもあれば、ファイルにない固定値の設定は 0 にします。
        /// 設定のチェックは、ファイルに設定が1つもなければ定義の初期状態に、あれば、その設定がファイルにあるかどうかに合わせます。
        /// ただし、非表示のためファイルにない設定は、定義の初期状態にします。
        /// 複数のカテゴリに登録した設定は、「記載済」の行があれば、それが示すカテゴリの箇所だけを、ファイルにあるものとして扱います。
        /// ほかの箇所にも、後でチェックを付けた時に食い違わないように、同じ値を入れます。
        /// カテゴリのチェックは、紐づく設定がファイルにあるかどうかに合わせます。
        /// ファイルに設定が1つもない場合と、紐づく設定がないカテゴリは、定義の初期状態にします。
        /// ただし、下位のカテゴリに紐づく設定がファイルにあるカテゴリは、常にチェックします。
        /// </summary>
        public SettingValues(SettingDefinitions definitions, ConfigDocument document)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }
            _definitions = definitions;
            _checked = new Dictionary<SettingPlace, bool>(_definitions.Places.Count);
            _source = document;
            _sourceHasEntries = document.Entries.Any();
            bool isNewFile = !_sourceHasEntries;
            var written = new WrittenSettings(document.Lines, _definitions);
            _values = new Dictionary<SettingPlace, string>(_definitions.Places.Count);
            foreach (SettingPlace place in _definitions.Places)
            {
                string value;
                _values.Add(place, written.TryGetValue(place.Key, out value)
                    ? value
                    : GetUnwrittenValue(place.Definition, isNewFile));
            }
            _writtenPlaces = written.Places;
            // 非表示の設定は保存されないため、ファイルにあるかどうかで保存した時のチェックを再現できる。
            _categoryChecked = _definitions.Categories.ToDictionary(
                c => c.Name, c => (isNewFile || c.SettingKeys.Count == 0) && c.IsCheckedInitially);
            // 上位のチェックが外れていると下位の設定も保存されないため、ファイルにあれば上位もチェックされていた。
            CheckSelfAndAncestors(GetCategories(_writtenPlaces), _categoryChecked);
            foreach (SettingPlace place in _definitions.Places)
            {
                _checked.Add(place, place.Definition.IsCheckedInitially || _writtenPlaces.Contains(place));
            }
            InitializeVisibility(isNewFile ? new HashSet<SettingPlace>() : FindUnwrittenPlaces(_writtenPlaces));
            KeepSavedValues();
            UpdateAllStatuses();
        }

        /// <summary>
        /// 定義だけを差し替え、編集中の値とカテゴリのチェックを引き継いで作成します。
        /// </summary>
        private SettingValues(
            SettingValues previous,
            SettingDefinitions definitions,
            NameChanges keyChanges,
            NameChanges categoryNameChanges)
        {
            _definitions = definitions;
            _checked = new Dictionary<SettingPlace, bool>(_definitions.Places.Count);
            int count = _definitions.Items.Count;
            _values = new Dictionary<SettingPlace, string>(_definitions.Places.Count);
            _writtenPlaces = new HashSet<SettingPlace>();

            // 変更後のキーから元のキーへの対応。新しく追加した設定は含めない。
            var origins = new Dictionary<string, string>(count);
            // そのうち、値を引き継ぐもの。ファイルにも書かれておらず、編集もしていない設定は、新しい定義の初期値に従う。
            var carried = new Dictionary<string, string>(count);
            // carried の逆の、元のキーから変更後のキーへの対応。
            var currentKeys = new Dictionary<string, string>(count);
            // 変更後の箇所と元の箇所の対応。
            var places = new PlaceOrigins(previous, categoryNameChanges, _definitions.Places.Count);
            foreach (SettingDefinition definition in _definitions.Items)
            {
                string original = keyChanges.GetOriginalName(definition.Key);
                if (original == null || previous._definitions.Find(original) == null)
                {
                    continue;
                }
                origins.Add(definition.Key, original);
                places.Add(previous._definitions.GetPlaces(original), _definitions.GetPlaces(definition.Key));
                if (previous.HasContent(original))
                {
                    carried.Add(definition.Key, original);
                    currentKeys.Add(original, definition.Key);
                }
            }
            // 開いた後の保存で加わった設定も、ファイルに書かれているものとして扱う。
            List<ConfigLine> previousLines = previous.GetLinesWith(previous._writtenPlaces.Select(p => p.Key));
            // 定義になかったか、定義から削除された設定の行の値を使う設定。
            var adopted = new WrittenSettings(
                previousLines
                    .Select(l => l is EntryLine
                        ? GetRemainingEntry(previous, (EntryLine)l, carried, currentKeys)
                        : l)
                    .Where(l => l != null),
                _definitions);
            foreach (SettingPlace place in _definitions.Places)
            {
                string value;
                if (carried.ContainsKey(place.Key))
                {
                    _values[place] = previous._values[places.GetOrigin(place)];
                    if (places.IsSuccessor(place) && previous._writtenPlaces.Contains(places.GetOrigin(place)))
                    {
                        _writtenPlaces.Add(place);
                    }
                }
                else if (adopted.TryGetValue(place.Key, out value))
                {
                    _values[place] = value;
                }
                else
                {
                    _values[place] = GetUnwrittenValue(place.Definition, previous.IsNewFile);
                }
            }
            _writtenPlaces.UnionWith(adopted.Places);
            // ファイルを開いた時と同じ規則で、チェックを決める箇所。
            var undecidedPlaces = new HashSet<SettingPlace>();
            foreach (SettingPlace place in _definitions.Places)
            {
                bool isDecided = place.Definition is FixedDefinition || adopted.Places.Contains(place);
                bool isNew = !origins.ContainsKey(place.Key) || adopted.Contains(place.Key);
                _checked[place] = isDecided || (isNew
                    ? place.Definition.IsCheckedInitially
                    : CarryCheck(previous, places.GetOrigin(place), place.Definition));
                if (isNew && !previous.IsNewFile && !isDecided)
                {
                    undecidedPlaces.Add(place);
                }
            }

            _hasUnsavedLineChanges = previous._hasUnsavedLineChanges;
            _source = CreateRedefinedSource(previous, previousLines, carried, currentKeys, places);
            _sourceHasEntries = _source.Entries.Any();
            // 表示していた値が、カテゴリの変更で非表示になり、保存で失われることを防ぐ。
            // 登録するカテゴリを加えただけなら、加えたカテゴリのチェックは変えない。
            _categoryChecked = CarryCategoryChecks(previous, categoryNameChanges, _definitions.Places.Where(
                p => carried.ContainsKey(p.Key)
                    ? places.IsSuccessor(p) && previous.IsVisible(places.GetOrigin(p))
                    : _writtenPlaces.Contains(p)));
            InitializeVisibility(undecidedPlaces);

            _savedValues = new Dictionary<SettingPlace, string>(_definitions.Places.Count);
            foreach (SettingPlace place in _definitions.Places)
            {
                string original;
                string savedValue;
                bool hasOrigin = origins.TryGetValue(place.Key, out original);
                // 登録するカテゴリを加えただけで変更ありにならないように、加えた箇所は、今の表示の状態を基準にする。
                bool wasSaved = hasOrigin
                    && previous._savedValues.ContainsKey(places.GetOrigin(place))
                    && (places.IsSuccessor(place) || IsSaved(place));
                if (carried.ContainsKey(place.Key))
                {
                    if (wasSaved && previous._savedValues.TryGetValue(places.GetOrigin(place), out savedValue))
                    {
                        _savedValues[place] = savedValue;
                    }
                }
                else if (adopted.Contains(place.Key))
                {
                    if (adopted.Places.Contains(place) || IsSaved(place))
                    {
                        _savedValues[place] = _values[place];
                    }
                }
                else
                {
                    // 初期値のままの設定は、定義の変更だけで変更ありにならないように、今の表示の状態を基準にする。
                    // すでに表示の切り替えで変更ありになっていれば、その状態は残す。
                    if (!hasOrigin || !previous.IsSettingModified(original))
                    {
                        wasSaved = IsSaved(place);
                    }
                    if (wasSaved && WritesLine(place))
                    {
                        _savedValues[place] = _values[place];
                    }
                }
            }
            UpdateAllStatuses();
        }

        /// <summary>
        /// 保存する内容を直接編集した結果に置き換え、編集に現れない、非表示の設定の値と保存の基準を引き継いで作成します。
        /// </summary>
        private SettingValues(SettingValues previous, ConfigDocument document)
        {
            _definitions = previous._definitions;
            _checked = new Dictionary<SettingPlace, bool>(_definitions.Places.Count);
            _source = document;
            _sourceHasEntries = document.Entries.Any();
            bool isNewFile = !_sourceHasEntries;

            var written = new WrittenSettings(document.Lines, _definitions);
            HashSet<SettingPlace> writtenPlaces = written.Places;
            // 編集の前後で、設定の行があり、「記載済」の行が示す箇所も同じ設定。
            var keptKeys = new HashSet<string>();
            foreach (SettingDefinition definition in _definitions.SharedItems.Where(d => written.Contains(d.Key)))
            {
                List<SettingPlace> savedPlaces =
                    _definitions.GetPlaces(definition.Key).Where(previous.IsSaved).ToList();
                // 保存の対象の箇所が1つだけなら、「記載済」の行はない。
                IEnumerable<SettingPlace> namedPlaces = written.GetNamedPlaces(definition.Key);
                if (savedPlaces.Count == 1
                    ? !namedPlaces.Any()
                    : savedPlaces.Count > 1 && new HashSet<SettingPlace>(savedPlaces).SetEquals(namedPlaces))
                {
                    // 保存の対象の箇所が1つだけで「記載済」の行がなくても、関係のない編集で、ほかの箇所のチェックを付けない。
                    keptKeys.Add(definition.Key);
                    writtenPlaces.ExceptWith(_definitions.GetPlaces(definition.Key));
                    writtenPlaces.UnionWith(savedPlaces);
                }
            }
            // 編集する内容に含まれていて、行を取り除いたか、書かれている箇所を変えた設定。
            var changedKeys = new HashSet<string>(_definitions.Items.Select(d => d.Key)
                .Where(k => previous.FindMainPlace(k) != null && !keptKeys.Contains(k)));
            _values = new Dictionary<SettingPlace, string>(_definitions.Places.Count);
            foreach (SettingPlace place in _definitions.Places)
            {
                string value;
                if (!written.TryGetValue(place.Key, out value))
                {
                    // 保存の対象だった設定は、行が取り除かれている。それ以外は、編集する内容に含まれていなかった。
                    // 設定が1つもなくなれば、隠れていた値も含めて、新しいファイルと同じ状態にする。
                    value = isNewFile || changedKeys.Contains(place.Key)
                        ? GetUnwrittenValue(place.Definition, isNewFile)
                        : previous._values[place];
                }
                else if (keptKeys.Contains(place.Key)
                    && !writtenPlaces.Contains(place)
                    && place.Definition.AreSameValues(value, previous.GetLineValue(place.Key)))
                {
                    // 値も変えていなければ、行に現れない箇所の値を残す。
                    value = previous._values[place];
                }
                _values.Add(place, value);
            }
            _writtenPlaces = new HashSet<SettingPlace>(
                previous._writtenPlaces.Where(p => !previous.IsSaved(p) && !changedKeys.Contains(p.Key)));
            _writtenPlaces.UnionWith(writtenPlaces);

            // 開いた時と同じ規則で決める。ただし、編集の前から行がないカテゴリのチェックは変えない。
            var savedCategories = new HashSet<CategoryDefinition>(GetCategories(_definitions.Places.Where(previous.IsSaved)));
            _categoryChecked = _definitions.Categories.ToDictionary(
                c => c.Name,
                c => isNewFile
                    ? c.IsCheckedInitially
                    : previous._categoryChecked[c.Name] && !savedCategories.Contains(c));
            CheckSelfAndAncestors(GetCategories(writtenPlaces), _categoryChecked);
            foreach (SettingPlace place in _definitions.Places)
            {
                // 行を取り除いた設定が非表示になれば、開いた時と同じく、定義の初期状態にする。
                bool isReset = isNewFile || changedKeys.Contains(place.Key)
                    || (written.Contains(place.Key) && !keptKeys.Contains(place.Key));
                _checked[place] = writtenPlaces.Contains(place)
                    || (isReset ? place.Definition.IsCheckedInitially : previous._checked[place]);
            }
            // 編集した内容にない行が、適用した後に加わらないようにする。
            InitializeVisibility(isNewFile ? new HashSet<SettingPlace>() : FindUnwrittenPlaces(writtenPlaces));

            _savedValues = new Dictionary<SettingPlace, string>(previous._savedValues);
            // 値の変更は保存の基準と比べて判定できるため、それ以外の、行の並びやコメントなどの変更だけを調べる。
            // 加えても非表示で保存されない設定の行は、変更に含めない。
            _hasUnsavedLineChanges = previous._hasUnsavedLineChanges
                || !previous.CreateDocument().Lines.Select(GetTextWithoutValue)
                    .SequenceEqual(document.Lines.Where(IsLineSaved).Select(GetTextWithoutValue));
            UpdateAllStatuses();
        }

        /// <summary>元の設定ファイルの行を保存するかどうか。非表示の設定と、チェックを外した設定の行は保存しません。</summary>
        private bool IsLineSaved(ConfigLine line)
        {
            var entry = line as EntryLine;
            if (entry == null)
            {
                ListedComment listed = ListedComment.Find(line, _definitions);
                return listed == null || IsListed(listed.Place);
            }
            SettingDefinition definition = _definitions.FindForEntry(entry);
            return definition == null || FindMainPlace(definition.Key) != null;
        }

        /// <summary>行の内容を、定義のある設定の値を除いて返します。</summary>
        private string GetTextWithoutValue(ConfigLine line)
        {
            var entry = line as EntryLine;
            if (entry == null)
            {
                ListedComment listed = ListedComment.Find(line, _definitions);
                return listed == null
                    ? line.ToText()
                    : ListedComment.Create(listed.Place, listed.MainPlace, string.Empty).ToText();
            }
            SettingDefinition definition = _definitions.FindForEntry(entry);
            return definition == null ? line.ToText() : definition.Key + "=," + entry.Comment;
        }

        /// <summary>保存できるかどうか。選択肢や範囲から外れた値などがあると保存できません。</summary>
        public bool CanSave
        {
            get { return _blockingPlaces.Count == 0; }
        }

        /// <summary>
        /// 作成した時か、最後に <see cref="MarkAsSaved"/> を呼び出した時から、保存する内容が変わったかどうか。
        /// 元に戻せば false に戻ります。保存できない値がある間も判定できます。
        /// 複数のカテゴリに登録した設定は、保存の対象の箇所が変わっても、ファイルに書く内容が同じなら変更と見なしません。
        /// </summary>
        /// <remarks>
        /// 非表示の設定と、チェックを外した設定が保持している値は保存しないため、変わっても変更と見なしません。
        /// ファイルにない設定を初期値で補うことも、作成した時の状態と比べるため、変更には含まれません。
        /// </remarks>
        public bool IsModified
        {
            get { return _hasUnsavedLineChanges || _modifiedKeys.Count > 0; }
        }

        /// <summary>
        /// 定義を差し替えたものを作成します。編集中の値、カテゴリのチェック、未保存の変更の有無を引き継ぎます。
        /// </summary>
        /// <remarks>
        /// ファイルに書かれておらず、編集もしていない設定は、新しい定義の初期値にします。
        /// 定義から削除された設定のうち、ファイルに書かれているものは、定義にない設定として残します。
        /// ファイルに書かれているか編集した、表示中の設定が、カテゴリの変更で非表示になる場合は、そのカテゴリをチェックします。
        /// 登録するカテゴリを加えた設定では、加えた箇所に、元の箇所の値とチェックを入れます。
        /// </remarks>
        /// <param name="definitions">新しい定義。</param>
        /// <param name="keyChanges">設定のキーの変更。</param>
        /// <param name="categoryNameChanges">カテゴリの名称の変更。</param>
        public SettingValues Redefine(
            SettingDefinitions definitions, NameChanges keyChanges, NameChanges categoryNameChanges)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            if (keyChanges == null)
            {
                throw new ArgumentNullException("keyChanges");
            }
            if (categoryNameChanges == null)
            {
                throw new ArgumentNullException("categoryNameChanges");
            }
            return new SettingValues(this, definitions, keyChanges, categoryNameChanges);
        }

        /// <summary>
        /// 保存する内容を、<see cref="CreateDocument"/> の内容を直接編集した結果に置き換えたものを作成します。
        /// </summary>
        /// <remarks>
        /// 行を取り除いた設定は、チェックを外し、ファイルに書かれていない時の値にします。
        /// 非表示か、チェックが外れていて、行がなかった設定の値は引き継ぎます。
        /// ただし、すべての設定の行を取り除くと、それらの値も含めて、新しいファイルと同じ状態にします。
        /// カテゴリのチェックは、属する設定の行を加えると付け、属する設定の行をすべて取り除くと外します。
        /// 複数のカテゴリに登録した設定は、「記載済」の行を変えていなければ、保存の対象の箇所を変えません。
        /// 同じ設定の行が複数ある内容は、先に <see cref="DuplicateEntry"/> で調べて取り除いてください。
        /// </remarks>
        /// <param name="document">編集した結果。元として使い続けるため、渡した後は変更しないでください。</param>
        /// <exception cref="InvalidOperationException">今の値が保存できないため、編集する前の内容がありません。</exception>
        public SettingValues Edit(ConfigDocument document)
        {
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }
            return new SettingValues(this, document);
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
            _writtenPlaces = new HashSet<SettingPlace>(_savedValues.Keys);
            if (_definitions.HasSharedSettings && CanSave)
            {
                // 保存した「記載済」の行の位置を、以後も変えない。
                var source = new ConfigDocument();
                foreach (PlacedLine line in CreateLines(true))
                {
                    source.Lines.Add(line.Line);
                }
                _source = source;
            }
            _hasUnsavedLineChanges = false;
            _savedSinceCreated = true;
            _modifiedKeys.Clear();
        }

        private void KeepSavedValues()
        {
            _savedValues = new Dictionary<SettingPlace, string>(_definitions.Places.Count);
            foreach (SettingPlace place in _definitions.Places.Where(IsSaved))
            {
                _savedValues.Add(place, _values[place]);
            }
        }

        /// <summary>値を返します。非表示の設定でも、保持している値を返します。</summary>
        public string GetValue(SettingPlace place)
        {
            ThrowIfUndefined(place);
            return _values[place];
        }

        /// <summary>設定を登録した最初の箇所の値を返します。</summary>
        public string GetValue(string key)
        {
            return GetValue(GetFirstPlace(key));
        }

        /// <summary>値を変更します。</summary>
        public void SetValue(SettingPlace place, string value)
        {
            ThrowIfUndefined(place);
            _values[place] = EntryLine.NormalizeInput(value);
            UpdateStatuses(place.Key);
        }

        /// <summary>設定を登録した最初の箇所の値を変更します。</summary>
        public void SetValue(string key, string value)
        {
            SetValue(GetFirstPlace(key), value);
        }

        /// <summary>設定がチェックされているかどうかを返します。非表示の設定でも、保持している状態を返します。</summary>
        public bool IsSettingChecked(SettingPlace place)
        {
            ThrowIfUndefined(place);
            return _checked[place];
        }

        /// <summary>設定を登録した最初の箇所が、チェックされているかどうかを返します。</summary>
        public bool IsSettingChecked(string key)
        {
            return IsSettingChecked(GetFirstPlace(key));
        }

        /// <summary>設定のチェックを変更します。外した設定は、値を保持しますが保存しません。</summary>
        /// <exception cref="ArgumentException">固定値の設定です。行を書くかどうかは、値で変えます。</exception>
        public void SetSettingChecked(SettingPlace place, bool isChecked)
        {
            ThrowIfUndefined(place);
            if (place.Definition is FixedDefinition)
            {
                throw new ArgumentException(
                    string.Format("「{0}」は、値でチェックを変えてください。", place.Key), "place");
            }
            _checked[place] = isChecked;
            UpdateStatuses(place.Key);
        }

        /// <summary>設定を登録した最初の箇所のチェックを変更します。</summary>
        public void SetSettingChecked(string key, bool isChecked)
        {
            SetSettingChecked(GetFirstPlace(key), isChecked);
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
        /// カテゴリのチェックを変更します。下位のカテゴリも含めて、紐づく設定を表示するかどうかが変わりますが、
        /// 下位のカテゴリのチェックは変えません。
        /// </summary>
        public void SetCategoryChecked(string name, bool isChecked)
        {
            ThrowIfUndefinedCategory(name);
            _categoryChecked[name] = isChecked;
            // 複数のカテゴリに登録した設定も、1度だけ調べ直す。
            foreach (string key in UpdateCategoriesShown(_definitions.FindCategoryByName(name)).Distinct())
            {
                UpdateStatuses(key);
            }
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

        /// <summary>保存を妨げる値がある箇所のうち、定義の順で最初のものを返します。なければ null を返します。</summary>
        public SettingPlace FindFirstBlockingPlace()
        {
            return _blockingPlaces.Count == 0 ? null : _definitions.Places.First(_blockingPlaces.Contains);
        }

        /// <summary>現在の設定の状態を返します。</summary>
        public SettingState GetState(SettingPlace place)
        {
            ThrowIfUndefined(place);
            return new SettingState(
                IsVisible(place),
                _checked[place],
                place.Definition,
                _values[place],
                place.IsShared && _definitions.GetPlaces(place.Key).Any(p => p != place && IsActive(p)),
                _conflictingKeys.Contains(place.Key) && IsActive(place) ? CreateConflictError(place) : null);
        }

        /// <summary>設定を登録した最初の箇所の状態を返します。</summary>
        public SettingState GetState(string key)
        {
            return GetState(GetFirstPlace(key));
        }

        /// <summary>値が食い違う相手のカテゴリを知らせる文を作成します。値は機密情報かもしれないため含めません。</summary>
        private string CreateConflictError(SettingPlace place)
        {
            List<string> names = _definitions.GetPlaces(place.Key)
                .Where(p => IsActive(p) && !place.Definition.AreSameValues(_values[p], _values[place]))
                .Take(MaxShownConflicts + 1)
                .Select(p => "「" + p.Category.Name + "」")
                .ToList();
            return string.Format(
                "カテゴリ{0}{1}と値が違います。同じ値にしてください。",
                string.Concat(names.Take(MaxShownConflicts)),
                names.Count > MaxShownConflicts ? "など" : string.Empty);
        }

        /// <summary>
        /// 現在の値で保存する内容を作成します。元の設定ファイルの文字コード、コメント、並び順、定義にない設定は維持します。
        /// 非表示の設定、チェックを外した設定、値が 0 の固定値の設定は含めません。元のファイルにない設定は末尾に加えます。
        /// ただし、固定値の設定は、同じキーの行があればその最後の行の直後に加えます。
        /// 複数のカテゴリに登録した設定は、保存の対象の最初の箇所を設定の行に、残りを「記載済」のコメントにします。
        /// </summary>
        /// <exception cref="InvalidOperationException">保存できない値があります。</exception>
        public ConfigDocument CreateDocument()
        {
            if (!CanSave)
            {
                throw new InvalidOperationException("定義に合わない値があるため保存できません。");
            }

            var document = new ConfigDocument();
            foreach (PlacedLine line in CreateLines(false))
            {
                document.Lines.Add(line.Line);
            }
            return document;
        }

        /// <summary>元の設定ファイルの行に、保存の対象の行と「記載済」の行を加えて返します。</summary>
        /// <param name="keepsUnsaved">保存しない設定の、元の行と「記載済」の行も残すかどうか。</param>
        private List<PlacedLine> CreateLines(bool keepsUnsaved)
        {
            var lines = new List<PlacedLine>();
            // すでに行がある「記載済」の箇所。
            var listedPlaces = new HashSet<SettingPlace>();
            var sourceLines = new HashSet<ConfigLine>(_source.Lines);
            foreach (ConfigLine line in GetLinesWith(_definitions.Items.Select(d => d.Key).Where(k => FindMainPlace(k) != null)))
            {
                var entry = line as EntryLine;
                if (entry == null)
                {
                    ListedComment listed = ListedComment.Find(line, _definitions);
                    if (listed == null)
                    {
                        lines.Add(new PlacedLine(line, null));
                    }
                    else if (IsListed(listed.Place))
                    {
                        // 同じ箇所の行が複数あれば、最初のものだけを残す。
                        if (listedPlaces.Add(listed.Place))
                        {
                            lines.Add(CreateListedLine(listed.Place));
                        }
                    }
                    else if (keepsUnsaved)
                    {
                        lines.Add(new PlacedLine(line, null));
                    }
                    continue;
                }
                SettingDefinition definition = _definitions.FindForEntry(entry);
                SettingPlace mainPlace = definition == null ? null : FindMainPlace(definition.Key);
                if (definition == null)
                {
                    // 値を書き換えられる行なので、元のファイルの行と共有しない。
                    lines.Add(new PlacedLine(new EntryLine(entry.Key, entry.Value, entry.Comment), null));
                }
                else if (mainPlace == null)
                {
                    if (keepsUnsaved)
                    {
                        lines.Add(new PlacedLine(entry, null));
                    }
                }
                else
                {
                    // 元のファイルにない行は、今の値で作成したもの。
                    lines.Add(new PlacedLine(
                        sourceLines.Contains(line) ? CreateEntry(definition, entry) : entry, mainPlace));
                }
            }
            return AddListedLines(lines, listedPlaces);
        }

        /// <summary>
        /// まだ行がない「記載済」の行を、同じカテゴリに直接属するほかの設定の、最後の行の直後に加えます。なければ末尾に加えます。
        /// </summary>
        private List<PlacedLine> AddListedLines(List<PlacedLine> lines, HashSet<SettingPlace> listedPlaces)
        {
            // 加える行を、カテゴリごとにまとめる。カテゴリは、最初に加える順に並べる。
            var added = new Dictionary<CategoryDefinition, List<PlacedLine>>();
            var categories = new List<CategoryDefinition>();
            foreach (SettingPlace place in _definitions.SharedItems.SelectMany(d => _definitions.GetPlaces(d.Key)))
            {
                if (!IsListed(place) || listedPlaces.Contains(place))
                {
                    continue;
                }
                List<PlacedLine> group;
                if (!added.TryGetValue(place.Category, out group))
                {
                    group = new List<PlacedLine>();
                    added.Add(place.Category, group);
                    categories.Add(place.Category);
                }
                group.Add(CreateListedLine(place));
            }
            if (added.Count == 0)
            {
                return lines;
            }

            // 最後の行の直後に加えるため、後ろから並べる。
            var remaining = new HashSet<CategoryDefinition>(categories);
            var result = new List<PlacedLine>();
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                SettingPlace place = lines[i].Place;
                if (place != null && place.Category != null && remaining.Remove(place.Category))
                {
                    result.AddRange(Enumerable.Reverse(added[place.Category]));
                }
                result.Add(lines[i]);
            }
            result.Reverse();
            result.AddRange(categories.Where(remaining.Contains).SelectMany(c => added[c]));
            return result;
        }

        private PlacedLine CreateListedLine(SettingPlace place)
        {
            return new PlacedLine(
                ListedComment.Create(place, FindMainPlace(place.Key), GetWritableValue(place.Key, null)), place);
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

            IEnumerable<string> errors = _definitions.Places
                .Where(_blockingPlaces.Contains)
                .Select(p => p.AddCategoryName(p.Key) + ": " + GetState(p).Error + "\r\n");
            return "次の設定を直すまで保存できません。\r\n" + string.Concat(errors);
        }

        private bool IsSettingModified(string key)
        {
            IList<SettingPlace> places = _definitions.GetPlaces(key);
            if (places.Count > 1 && places.Count(IsSaved) == 1 && places.Count(_savedValues.ContainsKey) == 1)
            {
                // 設定の行だけを書く時は、どの箇所のものでも、書く内容は変わらない。
                return !places[0].Definition.AreSameValues(
                    _values[places.First(IsSaved)], _savedValues[places.First(_savedValues.ContainsKey)]);
            }
            return places.Any(IsPlaceModified);
        }

        private bool IsPlaceModified(SettingPlace place)
        {
            string savedValue;
            bool wasSaved = _savedValues.TryGetValue(place, out savedValue);
            return IsSaved(place) != wasSaved
                || (wasSaved && !place.Definition.AreSameValues(_values[place], savedValue));
        }

        /// <summary>設定が1つもない、まだ保存していないファイルかどうか。</summary>
        private bool IsNewFile
        {
            get { return _writtenPlaces.Count == 0 && !_sourceHasEntries; }
        }

        /// <summary>
        /// ファイルに書かれていない設定の値を返します。固定値の設定は、行がないこと自体が 0 を表すため、
        /// 新しいファイルでだけ初期値を使います。
        /// </summary>
        private static string GetUnwrittenValue(SettingDefinition definition, bool isNewFile)
        {
            return definition is FixedDefinition && !isNewFile ? FlagDefinition.Off : definition.InitialValue;
        }

        /// <summary>固定値の設定を除いて、行が書かれていない箇所を返します。</summary>
        private HashSet<SettingPlace> FindUnwrittenPlaces(HashSet<SettingPlace> writtenPlaces)
        {
            return new HashSet<SettingPlace>(_definitions.Places
                .Where(p => !(p.Definition is FixedDefinition) && !writtenPlaces.Contains(p)));
        }

        /// <summary>箇所のカテゴリを、重複を除いて返します。</summary>
        private static IEnumerable<CategoryDefinition> GetCategories(IEnumerable<SettingPlace> places)
        {
            return places.Select(p => p.Category).Where(c => c != null).Distinct();
        }

        /// <summary>定義を差し替える時に、設定のチェックを引き継ぎます。</summary>
        private static bool CarryCheck(SettingValues previous, SettingPlace original, SettingDefinition definition)
        {
            bool isChecked = previous._checked[original];
            // 切り替えていないチェックは、値と同じく新しい定義の初期状態に従う。
            bool followsDefinition = !previous._writtenPlaces.Contains(original)
                && (previous.IsNewFile || !previous.IsVisible(original))
                && isChecked == original.Definition.IsCheckedInitially;
            return followsDefinition ? definition.IsCheckedInitially : isChecked;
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

        /// <summary>設定の行に書く箇所の値を返します。保存の対象の箇所がなければ、最初の箇所の値を返します。</summary>
        private string GetLineValue(string key)
        {
            return _values[FindMainPlace(key) ?? _definitions.GetPlaces(key)[0]];
        }

        /// <summary>
        /// 現在の値を返します。設定ファイルに書けない値を入力している間に定義を変えた場合は、
        /// 壊れた行を作らないように、最後に保存した値を返します。それもなければ、元の行の値を返します。
        /// </summary>
        private string GetWritableValue(string key, EntryLine written)
        {
            string value = GetLineValue(key);
            if (EntryLine.IsWritable(value))
            {
                return value;
            }
            SettingPlace savedPlace = _definitions.GetPlaces(key).FirstOrDefault(_savedValues.ContainsKey);
            return savedPlace != null ? _savedValues[savedPlace] : written == null ? null : written.Value;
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
                    && lastValue == GetLineValue(definition.Key));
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
            return _definitions.GetPlaces(key).Any(p => _writtenPlaces.Contains(p)
                || !p.Definition.AreSameValues(_values[p], GetUnwrittenValue(p.Definition, IsNewFile)));
        }

        /// <summary>
        /// 値を引き継ぐ設定のものではない行のうち、定義の変更後も残す行を返します。残さなければ null を返します。
        /// </summary>
        /// <param name="previous">定義を差し替える前のもの。</param>
        /// <param name="entry">差し替える前の行。</param>
        /// <param name="carried">値を引き継ぐ設定の、変更後のキーから元のキーへの対応。</param>
        /// <param name="currentKeys"><paramref name="carried"/> の逆の対応。</param>
        private EntryLine GetRemainingEntry(
            SettingValues previous,
            EntryLine entry,
            Dictionary<string, string> carried,
            Dictionary<string, string> currentKeys)
        {
            SettingDefinition original = previous._definitions.FindForEntry(entry);
            if (original != null)
            {
                // 削除された設定は、保存の対象だったものだけを残す。
                if (currentKeys.ContainsKey(original.Key) || previous.FindMainPlace(original.Key) == null)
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
        /// <param name="places">変更後の箇所と元の箇所の対応。</param>
        private ConfigDocument CreateRedefinedSource(
            SettingValues previous,
            IEnumerable<ConfigLine> previousLines,
            Dictionary<string, string> carried,
            Dictionary<string, string> currentKeys,
            PlaceOrigins places)
        {
            var source = new ConfigDocument();
            foreach (ConfigLine line in previousLines)
            {
                var entry = line as EntryLine;
                if (entry == null)
                {
                    ListedComment listed = ListedComment.Find(line, previous._definitions);
                    ConfigLine redefined = listed == null ? line : RedefineListedLine(listed, places);
                    if (redefined != null)
                    {
                        source.Lines.Add(redefined);
                    }
                    _hasUnsavedLineChanges |= listed != null
                        && previous._writtenPlaces.Contains(listed.Place)
                        && IsListedLineChanged(listed, places);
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
                        currentKey != original.Key && previous.IsWritten(original.Key);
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
                            && previous._definitions.GetPlaces(original.Key).Any(previous._savedValues.ContainsKey)
                            && previous.IsWritten(original.Key));
            }
            return source;
        }

        /// <summary>「記載済」の行を、変更後の設定のキーとカテゴリの名称で作り直します。その箇所がなくなれば null を返します。</summary>
        private CommentLine RedefineListedLine(ListedComment listed, PlaceOrigins places)
        {
            SettingPlace place = places.FindSuccessor(listed.Place);
            if (place == null || !place.IsShared)
            {
                return null;
            }
            // 設定の行の箇所がなくなっていれば、仮にほかの箇所を書く。保存する内容を作成する時に、今の状態に合わせて書き直す。
            SettingPlace mainPlace = places.FindSuccessor(listed.MainPlace)
                ?? _definitions.GetPlaces(place.Key).First(p => p != place);
            // 値も書き直すため、仮に空にする。元の行の値は、手で直されて、設定の値として使えないことがある。
            return ListedComment.Create(place, mainPlace, string.Empty);
        }

        /// <summary>定義の変更によって、「記載済」の行の値以外の内容が変わるか、行がなくなるかどうか。</summary>
        private static bool IsListedLineChanged(ListedComment listed, PlaceOrigins places)
        {
            SettingPlace place = places.FindSuccessor(listed.Place);
            SettingPlace mainPlace = places.FindSuccessor(listed.MainPlace);
            return place == null || mainPlace == null
                || place.Category.Name != listed.Place.Category.Name
                || mainPlace.Category.Name != listed.MainPlace.Category.Name
                // カテゴリの順序が変わると、設定の行になる箇所も変わる。
                || mainPlace.Index > place.Index;
        }

        /// <summary>設定が、ファイルに書かれているかどうか。</summary>
        private bool IsWritten(string key)
        {
            return _definitions.GetPlaces(key).Any(_writtenPlaces.Contains);
        }

        /// <param name="previous">定義を差し替える前のもの。</param>
        /// <param name="nameChanges">カテゴリの名称の変更。</param>
        /// <param name="visiblePlaces">非表示にしない箇所。</param>
        private Dictionary<string, bool> CarryCategoryChecks(
            SettingValues previous, NameChanges nameChanges, IEnumerable<SettingPlace> visiblePlaces)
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

            CheckSelfAndAncestors(GetCategories(visiblePlaces), checks);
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

        /// <summary>集合に含めるかどうかを変えます。</summary>
        /// <returns>変われば true。</returns>
        private static bool Include<T>(HashSet<T> items, T item, bool isIncluded)
        {
            return isIncluded ? items.Add(item) : items.Remove(item);
        }

        /// <summary>値、チェック、表示するかどうかのどれかが変わった設定の、問題と変更の有無を求め直します。</summary>
        private void UpdateStatuses(string key)
        {
            UpdateConflict(key);
            foreach (SettingPlace place in _definitions.GetPlaces(key))
            {
                UpdateStatus(place, GetState(place));
            }
            Include(_modifiedKeys, key, IsSettingModified(key));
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
                _categoryShown[category.Name] = isShown;
                keys.AddRange(category.SettingKeys);
                foreach (CategoryDefinition child in _definitions.GetChildCategories(category))
                {
                    remaining.Push(child);
                }
            }
            return keys;
        }

        /// <summary>表示していてチェックも付いている箇所の値が、食い違っているかどうかを求め直します。</summary>
        private void UpdateConflict(string key)
        {
            IList<SettingPlace> places = _definitions.GetPlaces(key);
            if (places.Count > 1)
            {
                SettingPlace first = places.FirstOrDefault(IsActive);
                Include(_conflictingKeys, key, first != null && places.Any(
                    p => IsActive(p) && !p.Definition.AreSameValues(_values[p], _values[first])));
            }
        }

        /// <summary>箇所の状態が変わった時に、問題の有無を求め直します。</summary>
        private void UpdateStatus(SettingPlace place, SettingState state)
        {
            Include(_blockingPlaces, place, state.PreventsSaving);
            if (Include(_errorPlaces, place, state.Error != null))
            {
                string name = place.Category == null ? string.Empty : place.Category.Name;
                _errorCounts[name] += state.Error == null ? -1 : 1;
            }
        }

        private void UpdateAllStatuses()
        {
            _errorCounts[string.Empty] = 0;
            foreach (CategoryDefinition category in _definitions.Categories)
            {
                _errorCounts[category.Name] = 0;
            }
            foreach (SettingDefinition definition in _definitions.SharedItems)
            {
                UpdateConflict(definition.Key);
            }
            List<SettingState> states = LargeList.Convert(_definitions.Places, (p, index) => GetState(p));
            for (int i = 0; i < states.Count; i++)
            {
                UpdateStatus(_definitions.Places[i], states[i]);
            }
            foreach (SettingDefinition definition in _definitions.Items)
            {
                Include(_modifiedKeys, definition.Key, IsSettingModified(definition.Key));
            }
        }

        /// <summary>設定を登録した最初の箇所を返します。</summary>
        private SettingPlace GetFirstPlace(string key)
        {
            if (key == null)
            {
                throw new ArgumentNullException("key");
            }
            if (_definitions.Find(key) == null)
            {
                throw new ArgumentException(string.Format("キー「{0}」の設定は定義されていません。", key), "key");
            }
            return _definitions.GetPlaces(key)[0];
        }

        private void ThrowIfUndefined(SettingPlace place)
        {
            if (place == null)
            {
                throw new ArgumentNullException("place");
            }
            if (!_values.ContainsKey(place))
            {
                throw new ArgumentException(
                    string.Format("キー「{0}」の設定の、この定義に含まれない箇所です。", place.Key), "place");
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

        /// <summary>作成した時に、カテゴリのチェックに合わせて、設定を表示するかどうかを決めます。</summary>
        /// <param name="undecidedPlaces">表示するならチェックを外す箇所。非表示なら、チェックを変えません。</param>
        private void InitializeVisibility(HashSet<SettingPlace> undecidedPlaces)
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
            foreach (SettingPlace place in undecidedPlaces.Where(IsVisible))
            {
                _checked[place] = false;
            }
        }

        private bool IsVisible(SettingPlace place)
        {
            return place.Category == null || _categoryShown[place.Category.Name];
        }

        /// <summary>表示していて、設定のチェックも付いているかどうか。値の食い違いは、これに該当する箇所だけで比べる。</summary>
        private bool IsActive(SettingPlace place)
        {
            return IsVisible(place) && _checked[place];
        }

        /// <summary>現在の値で、設定の行か「記載済」の行を書くかどうか。</summary>
        private bool IsSaved(SettingPlace place)
        {
            return IsActive(place) && WritesLine(place);
        }

        /// <summary>設定の行として書く箇所を返します。設定を保存しなければ null を返します。</summary>
        private SettingPlace FindMainPlace(string key)
        {
            foreach (SettingPlace place in _definitions.GetPlaces(key))
            {
                if (IsSaved(place))
                {
                    return place;
                }
            }
            return null;
        }

        /// <summary>「記載済」の行として書く箇所かどうか。</summary>
        private bool IsListed(SettingPlace place)
        {
            return place.IsShared && IsSaved(place) && FindMainPlace(place.Key) != place;
        }

        /// <summary>保存の対象なら行を書く値かどうか。固定値の設定は、値が 1 の時だけ行を書く。</summary>
        private bool WritesLine(SettingPlace place)
        {
            return !(place.Definition is FixedDefinition) || _values[place] == FlagDefinition.On;
        }

        /// <summary>保存する内容の行と、それを書く箇所。</summary>
        private struct PlacedLine
        {
            public PlacedLine(ConfigLine line, SettingPlace place)
                : this()
            {
                Line = line;
                Place = place;
            }

            public ConfigLine Line { get; private set; }

            /// <summary>設定の行なら、設定の行として書く箇所。「記載済」の行なら、その行が表す箇所。どちらでもなければ null。</summary>
            public SettingPlace Place { get; private set; }
        }

        /// <summary>定義を差し替える時の、変更後の箇所と元の箇所の対応。</summary>
        private sealed class PlaceOrigins
        {
            private readonly SettingValues _previous;
            private readonly NameChanges _categoryNameChanges;
            private readonly Dictionary<SettingPlace, SettingPlace> _origins;
            private readonly Dictionary<SettingPlace, SettingPlace> _successors;

            public PlaceOrigins(SettingValues previous, NameChanges categoryNameChanges, int count)
            {
                _previous = previous;
                _categoryNameChanges = categoryNameChanges;
                _origins = new Dictionary<SettingPlace, SettingPlace>(count);
                _successors = new Dictionary<SettingPlace, SettingPlace>(count);
            }

            /// <summary>値とチェックを引き継ぐ、元の箇所を返します。登録するカテゴリを加えた箇所にも、元の箇所があります。</summary>
            public SettingPlace GetOrigin(SettingPlace place)
            {
                return _origins[place];
            }

            /// <summary>元の箇所が変わったものかどうか。元の箇所の値を写しただけの、新しく加えた箇所なら false を返します。</summary>
            public bool IsSuccessor(SettingPlace place)
            {
                return _successors[_origins[place]] == place;
            }

            /// <summary>元の箇所が変わったものを返します。なくなっていれば null を返します。</summary>
            public SettingPlace FindSuccessor(SettingPlace original)
            {
                SettingPlace place;
                return _successors.TryGetValue(original, out place) ? place : null;
            }

            /// <summary>1つの設定の、すべての箇所の対応を決めます。</summary>
            /// <param name="originals">元の箇所。</param>
            /// <param name="currents">変更後の箇所。</param>
            public void Add(IList<SettingPlace> originals, IList<SettingPlace> currents)
            {
                if (originals.Count == 1 && currents.Count == 1)
                {
                    _origins.Add(currents[0], originals[0]);
                    _successors.Add(originals[0], currents[0]);
                    return;
                }
                // 新しく加えた箇所に使う、元の箇所。
                SettingPlace source = originals.FirstOrDefault(_previous.IsSaved)
                    ?? originals.FirstOrDefault(_previous.IsVisible)
                    ?? originals[0];
                Dictionary<string, SettingPlace> byCategory = originals.Where(p => p.Category != null)
                    .ToDictionary(p => p.Category.Name);
                var same = new Dictionary<SettingPlace, SettingPlace>();
                foreach (SettingPlace current in currents.Where(p => p.Category != null))
                {
                    string originalName = _categoryNameChanges.GetOriginalName(current.Category.Name);
                    SettingPlace original;
                    if (originalName != null && byCategory.TryGetValue(originalName, out original))
                    {
                        same.Add(current, original);
                    }
                }
                if (_previous.IsSaved(source) && !same.Values.Any(_previous.IsSaved))
                {
                    // 保存する値を持つ箇所がすべてなくなれば、値を失わないように、残る箇所に引き継ぐ。
                    same.Clear();
                }
                foreach (KeyValuePair<SettingPlace, SettingPlace> pair in same)
                {
                    _origins.Add(pair.Key, pair.Value);
                    _successors.Add(pair.Value, pair.Key);
                }
                foreach (SettingPlace current in currents.Where(p => !same.ContainsKey(p)))
                {
                    _origins.Add(current, source);
                    if (!_successors.ContainsKey(source))
                    {
                        _successors.Add(source, current);
                    }
                }
            }
        }
    }
}
