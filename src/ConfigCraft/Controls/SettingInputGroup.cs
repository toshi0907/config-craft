using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 定義されたすべての設定の値とチェック、カテゴリのチェックを持ち、必要な設定の入力用 Control を作成します。
    /// 設定が多くても使えるように、Control は <see cref="Find"/> で求められた設定の分だけを作成し、
    /// いらなくなったら <see cref="Release"/> で破棄します。値は Control がなくても保持します。
    /// 値やチェックが変わるたびに、依存関係と表示の切り替えを、作成した Control に反映します。
    /// 値の問題点は、Control の横にエラーのアイコンで表示します。
    /// 複数のカテゴリに登録した設定は、カテゴリごとの箇所（<see cref="SettingPlace"/>）に別々の Control を作成します。
    /// </summary>
    public sealed class SettingInputGroup : IDisposable
    {
        // 反映中の代入を取り込んで反映し直す回数と、プレビューの更新中の変更を通知し直す回数の上限。
        private const int MaxReflections = 100;

        // 定義された設定と、開いたファイルの行の合計がこの数以上なら、プレビューの作成に時間がかかるものとして扱う。
        private const int LargePreviewCount = 2000;

        private readonly DependencyEvaluator _evaluator;

        // 作成した Control。_inputs は作成した順に並べる。
        private readonly List<SettingInput> _inputs = new List<SettingInput>();
        private readonly Dictionary<SettingPlace, SettingInput> _byPlace = new Dictionary<SettingPlace, SettingInput>();

        // 作成した Control が表す箇所。
        private readonly Dictionary<SettingInput, SettingPlace> _places = new Dictionary<SettingInput, SettingPlace>();

        // エラーを表示している Control ごとの ErrorProvider。Control と一緒に破棄できるように、共有しない。
        private readonly Dictionary<SettingInput, ErrorProvider> _errorProviders =
            new Dictionary<SettingInput, ErrorProvider>();

        // 切り替えたが、まだ評価できていないカテゴリのチェック。
        private readonly Dictionary<string, bool> _requestedChecks = new Dictionary<string, bool>();

        // 切り替えたが、まだ評価できていない設定のチェック。
        private readonly Dictionary<SettingPlace, bool> _requestedSettingChecks = new Dictionary<SettingPlace, bool>();

        // 定義か値の表示が例外で終わり、表示し直す必要がある Control。
        private readonly HashSet<SettingInput> _incompleteInputs = new HashSet<SettingInput>();

        // 評価中の変更のきっかけになった Control。評価中でなければ null。
        private SettingInput _trigger;

        // 評価した結果を Control に反映している間は true。
        private bool _reflecting;

        // 反映している間に値が変わり、反映し直す必要があれば true。
        private bool _changedWhileReflecting;

        // 直前の評価と反映か、行っている途中の反映で、最初に出た例外。なければ null。
        private ExceptionDispatchInfo _reflectionError;

        // プレビューの内容が変わったかもしれず、まだ通知していなければ true。
        private bool _previewOutdated;

        // プレビューの更新中の変更が終わらず、通知を打ち切っていれば true。
        private bool _previewUnsettled;

        // PreviewOutdated を発生させている間は true。
        private bool _notifying;

        /// <summary>
        /// 設定ファイルの値で作成します。ファイルにない設定は初期値にします。
        /// <paramref name="document"/> は保存する内容の元として使い続けるため、渡した後は変更しないでください。
        /// </summary>
        public SettingInputGroup(DependencyRuleSet ruleSet, ConfigDocument document)
            : this(new DependencyEvaluator(ruleSet, document), ruleSet.Definitions)
        {
        }

        /// <param name="evaluator">Control と値が食い違わないように、ほかから変更できない専用のもの。</param>
        /// <param name="definitions"><paramref name="evaluator"/> の設定の定義。</param>
        private SettingInputGroup(DependencyEvaluator evaluator, SettingDefinitions definitions)
        {
            _evaluator = evaluator;
            Definitions = definitions;
        }

        /// <summary>
        /// プレビューの内容と <see cref="GetState"/> の結果が変わったかもしれない時に、評価と反映をすべて終えてから発生します。
        /// 1回の操作で複数の値が変わっても、まとめて通知します。反映が例外で終わった時も発生します。
        /// 表示の更新で設定の処理を妨げないように、受け取った側の例外は無視します。
        /// </summary>
        internal event EventHandler PreviewOutdated;

        /// <summary>すべての設定とカテゴリの定義。依存関係による変更は含みません。</summary>
        public SettingDefinitions Definitions { get; private set; }

        /// <summary>保存できるかどうか。選択肢や範囲から外れた値などがあると保存できません。</summary>
        public bool CanSave
        {
            get
            {
                Update(null);
                // プレビューの更新中に値が変わり、その反映に失敗していることがある。
                return _reflectionError == null && _evaluator.CanSave;
            }
        }

        /// <summary>
        /// 作成した時か、最後に <see cref="MarkAsSaved"/> を呼び出した時から、保存する内容が変わったかどうか。
        /// 表示のために入力を妨げないように、入力途中の数字は確定せず、確定済みの値で判定します。
        /// </summary>
        public bool IsModified
        {
            // 反映できなかった変更は評価した値に含まれないため、失わないように変更ありとして扱う。
            get { return _reflectionError != null || _evaluator.IsModified; }
        }

        /// <summary>
        /// 設定を登録した最初の箇所の入力用 Control を返します。なければ作成します。定義されていないキーなら null を返します。
        /// </summary>
        public SettingInput Find(string key)
        {
            return Definitions.Find(key) == null ? null : Find(Definitions.GetPlaces(key)[0]);
        }

        /// <summary>箇所の入力用 Control を返します。なければ作成します。</summary>
        public SettingInput Find(SettingPlace place)
        {
            SettingInput input;
            if (_byPlace.TryGetValue(place, out input))
            {
                return input;
            }
            SettingState state = _evaluator.GetState(place);
            input = SettingInput.Create(place.Definition);
            input.Definition = state.Definition;
            input.Value = _evaluator.GetValue(place);
            _inputs.Add(input);
            _byPlace.Add(place, input);
            _places.Add(input, place);
            ShowAppearance(input, state, false);
            input.ValueChanged += OnValueChanged;
            return input;
        }

        /// <summary>
        /// 入力用 Control を破棄します。値は残り、次に <see cref="Find"/> を呼び出すと作り直します。
        /// 入力途中の内容は破棄するため、先に <see cref="CommitPendingInput"/> で確定してください。
        /// </summary>
        public void Release(SettingInput input)
        {
            if (!_inputs.Remove(input))
            {
                return;
            }
            _byPlace.Remove(_places[input]);
            _places.Remove(input);
            _incompleteInputs.Remove(input);
            input.ValueChanged -= OnValueChanged;
            HideError(input);
            input.Control.Dispose();
        }

        /// <summary>設定がチェックされているかどうかを返します。無効な設定でも、保持している状態を返します。</summary>
        public bool IsSettingChecked(SettingPlace place)
        {
            bool isChecked;
            return _requestedSettingChecks.TryGetValue(place, out isChecked)
                ? isChecked
                : _evaluator.IsSettingChecked(place);
        }

        /// <summary>設定を登録した最初の箇所が、チェックされているかどうかを返します。</summary>
        public bool IsSettingChecked(string key)
        {
            return IsSettingChecked(Definitions.GetPlaces(key)[0]);
        }

        /// <summary>設定のチェックを切り替えます。外すと、値を残したまま操作できなくし、保存しません。</summary>
        public void SetSettingChecked(SettingPlace place, bool isChecked)
        {
            if (IsSettingChecked(place) != isChecked)
            {
                _requestedSettingChecks[place] = isChecked;
                Update(null);
            }
        }

        /// <summary>設定を登録した最初の箇所のチェックを切り替えます。</summary>
        public void SetSettingChecked(string key, bool isChecked)
        {
            SetSettingChecked(Definitions.GetPlaces(key)[0], isChecked);
        }

        /// <summary>カテゴリがチェックされているかどうかを返します。上位のカテゴリのチェックは含めません。</summary>
        public bool IsCategoryChecked(string name)
        {
            bool isChecked;
            return _requestedChecks.TryGetValue(name, out isChecked) ? isChecked : _evaluator.IsCategoryChecked(name);
        }

        /// <summary>
        /// カテゴリのチェックを切り替えます。外すと、紐づく設定と、下位のカテゴリの設定を非表示にします。
        /// 下位のカテゴリのチェックは変えないため、チェックを戻すと元の表示に戻ります。
        /// </summary>
        public void SetCategoryChecked(string name, bool isChecked)
        {
            if (IsCategoryChecked(name) != isChecked)
            {
                _requestedChecks[name] = isChecked;
                Update(null);
            }
        }

        /// <summary>
        /// カテゴリに直接紐づく設定のうち、値に問題があるものの数を返します。未入力の必須の設定も含めます。
        /// </summary>
        /// <param name="name">カテゴリの名称。null ならカテゴリのない設定を数えます。</param>
        public int GetErrorCount(string name)
        {
            return _evaluator.GetErrorCount(name);
        }

        /// <summary>保存を妨げる値がある箇所のうち、定義の順で最初のものを返します。なければ null を返します。</summary>
        public SettingPlace FindFirstBlockingPlace()
        {
            return _evaluator.FindFirstBlockingPlace();
        }

        /// <summary>設定の現在の状態を返します。表示や必須の印など、入力用 Control の周りの表示に使います。</summary>
        public SettingState GetState(SettingPlace place)
        {
            return _evaluator.GetState(place);
        }

        /// <summary>設定を登録した最初の箇所の状態を返します。</summary>
        public SettingState GetState(string key)
        {
            return _evaluator.GetState(key);
        }

        /// <summary>
        /// カテゴリを表示するかどうかを返します。上位のカテゴリのチェックが外れていれば表示しません。
        /// </summary>
        public bool IsCategoryVisible(string name)
        {
            return _evaluator.IsCategoryVisible(name);
        }

        /// <summary>設定の確定済みの値を返します。入力途中の数字は含めません。</summary>
        public string GetValue(SettingPlace place)
        {
            return _evaluator.GetValue(place);
        }

        /// <summary>設定を登録した最初の箇所の、確定済みの値を返します。</summary>
        public string GetValue(string key)
        {
            return _evaluator.GetValue(key);
        }

        /// <summary>設定を登録した最初の箇所の、現在の問題点を返します。なければ null を返します。</summary>
        public string GetError(string key)
        {
            return _evaluator.GetState(key).Error;
        }

        /// <summary>入力途中で、まだ値に反映していない内容があれば確定し、依存関係を反映します。</summary>
        public void CommitPendingInputs()
        {
            foreach (SettingInput input in _inputs.ToArray())
            {
                CommitPendingInput(input);
            }
        }

        /// <summary>1つの Control の、入力途中の内容を確定し、依存関係を反映します。</summary>
        public void CommitPendingInput(SettingInput input)
        {
            // ほかの Control の確定を受け取った側が、破棄していることがある。
            if (IsLive(input))
            {
                // Value を読むと、入力途中の内容が確定する。
                string committed = input.Value;
            }
        }

        /// <summary>現在の値で保存する内容を作成します。無効な設定、非表示の設定、チェックを外した設定は含めません。</summary>
        /// <exception cref="InvalidOperationException">保存できない値があります。</exception>
        public ConfigDocument CreateDocument()
        {
            Update(null);
            if (_reflectionError != null)
            {
                throw new InvalidOperationException("設定の値を反映できなかったため保存できません。");
            }
            return _evaluator.CreateDocument();
        }

        /// <summary>現在の内容を保存したものとして、以後の変更を判定する基準にします。</summary>
        public void MarkAsSaved()
        {
            _evaluator.MarkAsSaved();
        }

        /// <summary>内容が多く、プレビューの作成に時間がかかるかどうか。</summary>
        internal bool HasLargePreview
        {
            get { return Definitions.Items.Count + _evaluator.SourceLineCount >= LargePreviewCount; }
        }

        /// <summary><see cref="CreatePreviewText"/> が、表示できない理由ではなく保存する内容を返すかどうか。</summary>
        internal bool PreviewsDocument
        {
            get { return _reflectionError == null && !_previewUnsettled && _evaluator.CanSave; }
        }

        /// <summary>
        /// 保存するファイルと同じ内容の文字列を作成します。保存できない値があれば、代わりにその設定と理由を並べます。
        /// 表示のために入力を妨げないように、入力途中の数字は確定せず、確定済みの値を使います。
        /// </summary>
        public string CreatePreviewText()
        {
            if (_reflectionError != null)
            {
                return "設定の値を反映できなかったため、保存する内容を表示できません。\r\n";
            }
            if (_previewUnsettled)
            {
                return "プレビューの更新中に値が変わり続けたため、保存する内容を表示できません。\r\n";
            }
            return _evaluator.CreatePreviewText();
        }

        /// <summary>
        /// 定義と依存関係を差し替え、編集中の値を引き継いだ、新しい入力用 Control を作成します。
        /// 引き継ぎ方は <see cref="DependencyEvaluator.Redefine"/> と同じです。元の Control の値は変えません。
        /// </summary>
        public SettingInputGroup Redefine(
            DependencyRuleSet ruleSet, NameChanges keyChanges, NameChanges categoryNameChanges)
        {
            CommitPendingInputs();
            return new SettingInputGroup(
                _evaluator.Redefine(ruleSet, keyChanges, categoryNameChanges), ruleSet.Definitions);
        }

        /// <summary>
        /// 保存する内容を直接編集した結果に置き換えた、新しい入力用 Control を作成します。
        /// 引き継ぎ方は <see cref="DependencyEvaluator.Edit"/> と同じです。元の Control の値は変えません。
        /// </summary>
        public SettingInputGroup Edit(ConfigDocument document)
        {
            CommitPendingInputs();
            return new SettingInputGroup(_evaluator.Edit(document), Definitions);
        }

        /// <summary>作成したすべての入力用 Control と、エラーの表示を破棄します。</summary>
        public void Dispose()
        {
            foreach (SettingInput input in _inputs.ToArray())
            {
                Release(input);
            }
        }

        private void OnValueChanged(object sender, EventArgs e)
        {
            var input = (SettingInput)sender;
            if (!_reflecting)
            {
                Update(input);
                return;
            }

            // 反映による変更は評価済みの値と一致する。一致しなければ、
            // ValueChanged を受け取った側が反映中に代入した値なので、失わないように取り込む。
            SettingPlace place = _places[input];
            string value = input.Value;
            if (value != _evaluator.GetValue(place))
            {
                SetValue(place, value);
                _changedWhileReflecting = true;
            }
        }

        private bool IsLive(SettingInput input)
        {
            return _places.ContainsKey(input);
        }

        private void AcceptChecks()
        {
            foreach (KeyValuePair<SettingPlace, bool> request in _requestedSettingChecks.ToArray())
            {
                if (request.Value != _evaluator.IsSettingChecked(request.Key))
                {
                    _previewOutdated = true;
                    Evaluate(() => _evaluator.SetSettingChecked(request.Key, request.Value));
                    _changedWhileReflecting = true;
                }
            }
            foreach (KeyValuePair<string, bool> request in _requestedChecks.ToArray())
            {
                if (request.Value != _evaluator.IsCategoryChecked(request.Key))
                {
                    _previewOutdated = true;
                    Evaluate(() => _evaluator.SetCategoryChecked(request.Key, request.Value));
                    _changedWhileReflecting = true;
                }
            }
        }

        private void ClearRequestedChecks()
        {
            _requestedChecks.Clear();
            _requestedSettingChecks.Clear();
        }

        /// <summary>すべての Control の変更を評価し、結果を反映します。</summary>
        /// <param name="changed">値が変わった Control。特定の Control の変更によらない場合は null。</param>
        private void Update(SettingInput changed)
        {
            // 反映中は、まだ反映していない古い表示を変更と見なさない。
            // 入力途中の内容を確定して OnValueChanged で取り込み、カテゴリと設定のチェックも取り込む。それ以外の評価は済んでいる。
            if (_reflecting)
            {
                CommitPendingInputs();
                AcceptChecks();
                // 残しておくと、依存関係で変わったチェックを、次の評価で元に戻してしまう。
                ClearRequestedChecks();
                return;
            }

            bool isOutermost = _trigger == null;
            if (isOutermost)
            {
                _trigger = changed;
            }
            try
            {
                // 値が変わればその ValueChanged からここに再び入り、評価まで済ませる。
                CommitPendingInputs();

                // 自動設定した値を古い表示で上書きしないように、評価する前に変更をすべて集める。
                // 最後の操作を優先するため、きっかけになった Control は最後に評価する。
                List<KeyValuePair<SettingPlace, string>> edits = _inputs
                    .OrderBy(i => i == _trigger)
                    .Select(i => new KeyValuePair<SettingPlace, string>(_places[i], i.Value))
                    .Where(e => e.Value != _evaluator.GetValue(e.Key))
                    .ToList();
                // 一部だけを評価して終わると、自動設定した値を次に古い表示で上書きするため、
                // 途中で例外が出たらすべて戻し、次の評価でまとめてやり直す。
                Evaluate(() => _evaluator.RestoreOnError(() =>
                {
                    foreach (KeyValuePair<SettingPlace, string> edit in edits)
                    {
                        SetValue(edit.Key, edit.Value);
                    }
                    AcceptChecks();
                }));
                ClearRequestedChecks();
                Reflect();
            }
            finally
            {
                if (isOutermost)
                {
                    // 受け取った側が値を変えた場合も、独立した変更として処理できるようにしてから通知する。
                    _trigger = null;
                    NotifyPreviewOutdated();
                }
            }
        }

        private void NotifyPreviewOutdated()
        {
            // 通知中に値が変わった場合は、呼び出しを重ねずに、下の繰り返しで通知し直す。
            if (_notifying)
            {
                return;
            }
            _notifying = true;
            _previewUnsettled = false;
            // 受け取った側が値を変え続けても終わるように、回数を制限する。
            for (int i = 0; i < MaxReflections && _previewOutdated; i++)
            {
                _previewOutdated = false;
                RaisePreviewOutdated();
            }
            if (_previewOutdated)
            {
                // 古い内容を表示したままにせず、表示できないことを知らせる。次に値を評価した時に通知し直す。
                _previewUnsettled = true;
                RaisePreviewOutdated();
                _previewOutdated = true;
            }
            _notifying = false;
        }

        private void RaisePreviewOutdated()
        {
            if (PreviewOutdated == null)
            {
                return;
            }
            foreach (EventHandler handler in PreviewOutdated.GetInvocationList())
            {
                try
                {
                    handler(this, EventArgs.Empty);
                }
                catch
                {
                    // 反映できなかった原因を示す例外や保存の処理を妨げず、残りの受け取り側にも通知を続ける。
                }
            }
        }

        private void SetValue(SettingPlace place, string value)
        {
            _previewOutdated = true;
            Evaluate(() => _evaluator.SetValue(place, value));
        }

        private void Evaluate(Action change)
        {
            try
            {
                change();
            }
            catch (Exception e)
            {
                _previewOutdated = true;
                // 評価は変更前に戻っているので、次に評価し直せるまでは保存できないものとして扱う。
                KeepFirstError(e);
                throw;
            }
        }

        /// <exception cref="InvalidOperationException">
        /// 自動設定と、ValueChanged を受け取った側の代入が互いに値を変え続けて、値が決まりません。
        /// </exception>
        private void Reflect()
        {
            if (_reflectionError != null)
            {
                _reflectionError = null;
                _previewOutdated = true;
            }
            _reflecting = true;
            try
            {
                int remaining = MaxReflections;
                do
                {
                    _changedWhileReflecting = false;
                    ShowStates();
                    remaining--;
                }
                while (_changedWhileReflecting && remaining > 0);

                if (_changedWhileReflecting)
                {
                    KeepFirstError(new InvalidOperationException(
                        "依存関係による自動設定と、ValueChanged の中での代入が、互いに値を変え続けています。"));
                    // 古い値が残った Control を次の評価で入力と見なさないように、最後に決まった値にそろえる。
                    // 再び値を変えられないように、ValueChanged は発生させない。
                    foreach (SettingInput input in _inputs.ToArray().Where(IsLive))
                    {
                        Show(() => input.ReplaceValue(_evaluator.GetValue(_places[input])));
                    }
                }
            }
            finally
            {
                _reflecting = false;
            }

            if (_reflectionError != null)
            {
                _previewOutdated = true;
                _reflectionError.Throw();
            }
        }

        private void ShowStates()
        {
            // 反映による ValueChanged を受け取った側が、残りの Control を破棄することがある。
            foreach (SettingInput input in _inputs.ToArray().Where(IsLive))
            {
                ShowState(input);
            }
        }

        /// <summary>
        /// 評価した結果を Control に表示します。途中で例外が出ても、古い値が残った Control を
        /// 次の評価で入力と見なさないように、残りの表示を続けます。
        /// </summary>
        private void ShowState(SettingInput input)
        {
            SettingState state = null;
            Show(() => state = _evaluator.GetState(_places[input]));
            if (state == null)
            {
                Show(() => ShowValue(input));
                return;
            }
            // 定義を代入すると、値も表示し直す。
            bool showsDefinition = input.Definition != state.Definition || _incompleteInputs.Contains(input);
            _incompleteInputs.Add(input);
            bool isDefinitionShown = !showsDefinition || Show(() => input.Definition = state.Definition);
            bool isValueShown = Show(() => ShowValue(input));
            if (isDefinitionShown && isValueShown)
            {
                _incompleteInputs.Remove(input);
            }
            if (IsLive(input))
            {
                ShowAppearance(input, state, true);
            }
            else
            {
                _incompleteInputs.Remove(input);
            }
        }

        /// <param name="input">入力用 Control。</param>
        /// <param name="state">設定の状態。</param>
        /// <param name="blinks">新しいエラーに気付けるように、アイコンを点滅させるかどうか。</param>
        private void ShowAppearance(SettingInput input, SettingState state, bool blinks)
        {
            Show(() => input.Control.Enabled = state.CanInput);
            Show(() => input.Control.Visible = state.IsVisible);
            Show(() => ShowError(input, state.Error, blinks));
        }

        private void ShowError(SettingInput input, string error, bool blinks)
        {
            if (error == null)
            {
                HideError(input);
                return;
            }
            ErrorProvider errorProvider;
            if (!_errorProviders.TryGetValue(input, out errorProvider))
            {
                errorProvider = new ErrorProvider();
                _errorProviders.Add(input, errorProvider);
            }
            errorProvider.BlinkStyle = blinks ? ErrorBlinkStyle.BlinkIfDifferentError : ErrorBlinkStyle.NeverBlink;
            errorProvider.SetError(input.Control, error);
        }

        private void HideError(SettingInput input)
        {
            ErrorProvider errorProvider;
            if (_errorProviders.TryGetValue(input, out errorProvider))
            {
                _errorProviders.Remove(input);
                // 表示したアイコンを、破棄する前に消す。
                errorProvider.SetError(input.Control, string.Empty);
                errorProvider.Dispose();
            }
        }

        private void ShowValue(SettingInput input)
        {
            // 入力中の前後の空白を消さないように、変わった時だけ代入する。
            // Value を読むと入力途中の内容が確定し、評価済みの値も変わることがあるため、先に読む。
            string shown = input.Value;
            if (!IsLive(input))
            {
                // 確定した内容を受け取った側が、この Control を破棄した。
                return;
            }
            string value = _evaluator.GetValue(_places[input]);
            if (shown != value)
            {
                input.Value = value;
            }
        }

        /// <returns>例外が出なければ true。</returns>
        private bool Show(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception e)
            {
                KeepFirstError(e);
                return false;
            }
        }

        private void KeepFirstError(Exception error)
        {
            if (_reflectionError == null)
            {
                _reflectionError = ExceptionDispatchInfo.Capture(error);
            }
        }
    }
}
