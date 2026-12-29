using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Values;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 定義されたすべての設定の値とチェック、カテゴリのチェックを持ち、必要な設定の入力用 Control を作成します。
    /// 設定が多くても使えるように、Control は <see cref="Find"/> で求められた設定の分だけを作成し、
    /// いらなくなったら <see cref="Release"/> で破棄します。値は Control がなくても保持します。
    /// 値やチェックが変わるたびに、操作できるかどうかと表示の切り替えを、作成した Control に反映します。
    /// 値の問題点は、Control の横にエラーのアイコンで表示します。
    /// 複数のカテゴリに登録した設定は、カテゴリごとの箇所（<see cref="SettingPlace"/>）に別々の Control を作成します。
    /// </summary>
    public sealed class SettingInputGroup : IDisposable
    {
        // 反映している間や、プレビューの更新中に値が変わった時に、やり直す回数の上限。
        private const int MaxRetries = 100;

        // 定義された設定と、開いたファイルの行の合計がこの数以上なら、プレビューの作成に時間がかかるものとして扱う。
        private const int LargePreviewCount = 2000;

        private readonly SettingValues _settingValues;

        // 作成した Control。_inputs は作成した順に並べる。
        private readonly List<SettingInput> _inputs = new List<SettingInput>();
        private readonly Dictionary<SettingPlace, SettingInput> _byPlace = new Dictionary<SettingPlace, SettingInput>();

        // 作成した Control が表す箇所。
        private readonly Dictionary<SettingInput, SettingPlace> _places = new Dictionary<SettingInput, SettingPlace>();

        // エラーを表示している Control ごとの ErrorProvider。Control と一緒に破棄できるように、共有しない。
        private readonly Dictionary<SettingInput, ErrorProvider> _errorProviders =
            new Dictionary<SettingInput, ErrorProvider>();

        // 変更を反映している間は true。
        private bool _updating;

        // 状態を Control に表示している間は true。
        private bool _showing;

        // 表示している間に値かチェックが変わり、表示し直す必要があれば true。
        private bool _changedWhileShowing;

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
        public SettingInputGroup(SettingDefinitions definitions, ConfigDocument document)
            : this(new SettingValues(definitions, document), definitions)
        {
        }

        /// <param name="settingValues">Control と値が食い違わないように、ほかから変更できない専用のもの。</param>
        /// <param name="definitions"><paramref name="settingValues"/> の設定の定義。</param>
        private SettingInputGroup(SettingValues settingValues, SettingDefinitions definitions)
        {
            _settingValues = settingValues;
            Definitions = definitions;
        }

        /// <summary>
        /// プレビューの内容と <see cref="GetState"/> の結果が変わったかもしれない時に、反映をすべて終えてから発生します。
        /// 1回の操作で複数の値が変わっても、まとめて通知します。
        /// 表示の更新で設定の処理を妨げないように、受け取った側の例外は無視します。
        /// </summary>
        internal event EventHandler PreviewOutdated;

        /// <summary>すべての設定とカテゴリの定義。</summary>
        public SettingDefinitions Definitions { get; private set; }

        /// <summary>保存できるかどうか。選択肢や範囲から外れた値などがあると保存できません。</summary>
        public bool CanSave
        {
            get
            {
                CommitPendingInputs();
                return _settingValues.CanSave;
            }
        }

        /// <summary>
        /// 作成した時か、最後に <see cref="MarkAsSaved"/> を呼び出した時から、保存する内容が変わったかどうか。
        /// 表示のために入力を妨げないように、入力途中の数字は確定せず、確定済みの値で判定します。
        /// </summary>
        public bool IsModified
        {
            get { return _settingValues.IsModified; }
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
            input = SettingInput.Create(place.Definition);
            input.Value = _settingValues.GetValue(place);
            _inputs.Add(input);
            _byPlace.Add(place, input);
            _places.Add(input, place);
            // まだ誰も受け取っていないため、イベントによる例外は出ない。
            ShowState(input, false);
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
            input.ValueChanged -= OnValueChanged;
            HideError(input);
            input.Control.Dispose();
        }

        /// <summary>設定がチェックされているかどうかを返します。非表示の設定でも、保持している状態を返します。</summary>
        public bool IsSettingChecked(SettingPlace place)
        {
            return _settingValues.IsSettingChecked(place);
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
                Update(() => _settingValues.SetSettingChecked(place, isChecked));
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
            return _settingValues.IsCategoryChecked(name);
        }

        /// <summary>
        /// カテゴリのチェックを切り替えます。外すと、紐づく設定と、下位のカテゴリの設定を非表示にします。
        /// 下位のカテゴリのチェックは変えないため、チェックを戻すと元の表示に戻ります。
        /// </summary>
        public void SetCategoryChecked(string name, bool isChecked)
        {
            if (IsCategoryChecked(name) != isChecked)
            {
                Update(() => _settingValues.SetCategoryChecked(name, isChecked));
            }
        }

        /// <summary>
        /// カテゴリに直接紐づく設定のうち、値に問題があるものの数を返します。未入力の必須の設定も含めます。
        /// </summary>
        /// <param name="name">カテゴリの名称。null ならカテゴリのない設定を数えます。</param>
        public int GetErrorCount(string name)
        {
            return _settingValues.GetErrorCount(name);
        }

        /// <summary>保存を妨げる値がある箇所のうち、定義の順で最初のものを返します。なければ null を返します。</summary>
        public SettingPlace FindFirstBlockingPlace()
        {
            return _settingValues.FindFirstBlockingPlace();
        }

        /// <summary>設定の現在の状態を返します。表示や必須の印など、入力用 Control の周りの表示に使います。</summary>
        public SettingState GetState(SettingPlace place)
        {
            return _settingValues.GetState(place);
        }

        /// <summary>設定を登録した最初の箇所の状態を返します。</summary>
        public SettingState GetState(string key)
        {
            return _settingValues.GetState(key);
        }

        /// <summary>
        /// カテゴリを表示するかどうかを返します。上位のカテゴリのチェックが外れていれば表示しません。
        /// </summary>
        public bool IsCategoryVisible(string name)
        {
            return _settingValues.IsCategoryVisible(name);
        }

        /// <summary>設定の確定済みの値を返します。入力途中の数字は含めません。</summary>
        public string GetValue(SettingPlace place)
        {
            return _settingValues.GetValue(place);
        }

        /// <summary>設定を登録した最初の箇所の、確定済みの値を返します。</summary>
        public string GetValue(string key)
        {
            return _settingValues.GetValue(key);
        }

        /// <summary>設定を登録した最初の箇所の、現在の問題点を返します。なければ null を返します。</summary>
        public string GetError(string key)
        {
            return _settingValues.GetState(key).Error;
        }

        /// <summary>入力途中で、まだ値に反映していない内容があれば確定します。</summary>
        public void CommitPendingInputs()
        {
            foreach (SettingInput input in _inputs.ToArray())
            {
                CommitPendingInput(input);
            }
            if (!_updating && _previewOutdated)
            {
                // 値が変わり続けて表示できなかったプレビューを、変わらなくなっていれば戻す。
                NotifyPreviewOutdated();
            }
        }

        /// <summary>1つの Control の、入力途中の内容を確定します。</summary>
        public void CommitPendingInput(SettingInput input)
        {
            // ほかの Control の確定を受け取った側が、破棄していることがある。
            if (IsLive(input))
            {
                // Value を読むと、入力途中の内容が確定する。
                AcceptValue(input, input.Value);
            }
        }

        /// <summary>現在の値で保存する内容を作成します。非表示の設定と、チェックを外した設定は含めません。</summary>
        /// <exception cref="InvalidOperationException">保存できない値があります。</exception>
        public ConfigDocument CreateDocument()
        {
            CommitPendingInputs();
            return _settingValues.CreateDocument();
        }

        /// <summary>現在の内容を保存したものとして、以後の変更を判定する基準にします。</summary>
        public void MarkAsSaved()
        {
            _settingValues.MarkAsSaved();
        }

        /// <summary>内容が多く、プレビューの作成に時間がかかるかどうか。</summary>
        internal bool HasLargePreview
        {
            get { return Definitions.Items.Count + _settingValues.SourceLineCount >= LargePreviewCount; }
        }

        /// <summary><see cref="CreatePreviewText"/> が、表示できない理由ではなく保存する内容を返すかどうか。</summary>
        internal bool PreviewsDocument
        {
            get { return !_previewUnsettled && _settingValues.CanSave; }
        }

        /// <summary>
        /// 保存するファイルと同じ内容の文字列を作成します。保存できない値があれば、代わりにその設定と理由を並べます。
        /// 表示のために入力を妨げないように、入力途中の数字は確定せず、確定済みの値を使います。
        /// </summary>
        public string CreatePreviewText()
        {
            if (_previewUnsettled)
            {
                return "プレビューの更新中に値が変わり続けたため、保存する内容を表示できません。\r\n";
            }
            return _settingValues.CreatePreviewText();
        }

        /// <summary>
        /// 定義を差し替え、編集中の値を引き継いだ、新しい入力用 Control を作成します。
        /// 引き継ぎ方は <see cref="SettingValues.Redefine"/> と同じです。元の Control の値は変えません。
        /// </summary>
        public SettingInputGroup Redefine(
            SettingDefinitions definitions, NameChanges keyChanges, NameChanges categoryNameChanges)
        {
            CommitPendingInputs();
            return new SettingInputGroup(
                _settingValues.Redefine(definitions, keyChanges, categoryNameChanges), definitions);
        }

        /// <summary>
        /// 保存する内容を直接編集した結果に置き換えた、新しい入力用 Control を作成します。
        /// 引き継ぎ方は <see cref="SettingValues.Edit"/> と同じです。元の Control の値は変えません。
        /// </summary>
        public SettingInputGroup Edit(ConfigDocument document)
        {
            CommitPendingInputs();
            return new SettingInputGroup(_settingValues.Edit(document), Definitions);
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
            AcceptValue(input, input.Value);
        }

        private void AcceptValue(SettingInput input, string value)
        {
            // 確定した内容を受け取った側が、この Control を破棄していることがある。
            if (IsLive(input) && value != _settingValues.GetValue(_places[input]))
            {
                Update(() => _settingValues.SetValue(_places[input], value));
            }
        }

        private bool IsLive(SettingInput input)
        {
            return _places.ContainsKey(input);
        }

        /// <summary>値かチェックを変え、作成したすべての Control に反映します。</summary>
        private void Update(Action change)
        {
            // 反映している間に、ValueChanged などを受け取った側が値を変えることもある。その場合は、最後にまとめて通知する。
            bool isOutermost = !_updating;
            _updating = true;
            try
            {
                change();
                _previewOutdated = true;
                CommitPendingInputs();
                ShowStates();
            }
            finally
            {
                if (isOutermost)
                {
                    // 受け取った側が値を変えた場合も、独立した変更として処理できるようにしてから通知する。
                    _updating = false;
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
            for (int i = 0; i < MaxRetries && _previewOutdated; i++)
            {
                _previewOutdated = false;
                RaisePreviewOutdated();
            }
            if (_previewOutdated)
            {
                // 古い内容を表示したままにせず、表示できないことを知らせる。次に値が変わった時に通知し直す。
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
                    // 値の変更や保存の処理を妨げず、残りの受け取り側にも通知を続ける。
                }
            }
        }

        /// <summary>すべての Control に状態を表示します。途中で例外が出ても残りの表示を続け、最初の例外を最後に発生させます。</summary>
        /// <exception cref="InvalidOperationException">表示によるイベントを受け取った側が、値かチェックを変え続けています。</exception>
        private void ShowStates()
        {
            // 表示している間に変わった場合は、呼び出しを重ねずに、下の繰り返しで表示し直す。
            _changedWhileShowing = true;
            if (_showing)
            {
                return;
            }
            _showing = true;
            ExceptionDispatchInfo error = null;
            for (int i = 0; i < MaxRetries && _changedWhileShowing; i++)
            {
                _changedWhileShowing = false;
                // イベントを受け取った側が、残りの Control を破棄することがある。
                foreach (SettingInput input in _inputs.ToArray().Where(IsLive))
                {
                    ExceptionDispatchInfo thrown = ShowState(input, true);
                    error = error ?? thrown;
                }
            }
            _showing = false;
            if (error != null)
            {
                error.Throw();
            }
            if (_changedWhileShowing)
            {
                throw new InvalidOperationException("入力欄の表示を切り替えるたびに、値かチェックが変わり続けています。");
            }
        }

        /// <param name="input">入力用 Control。</param>
        /// <param name="blinks">新しいエラーに気付けるように、アイコンを点滅させるかどうか。</param>
        /// <returns>イベントを受け取った側で最初に出た例外。なければ null。</returns>
        private ExceptionDispatchInfo ShowState(SettingInput input, bool blinks)
        {
            SettingState state = _settingValues.GetState(_places[input]);
            var steps = new Action[]
            {
                () => input.Control.Enabled = state.CanInput,
                () => input.Control.Visible = state.IsVisible,
                () => ShowError(input, state.Error, blinks)
            };
            ExceptionDispatchInfo error = null;
            // イベントを受け取った側が、この Control を破棄することがある。
            foreach (Action step in steps.TakeWhile(s => IsLive(input)))
            {
                try
                {
                    step();
                }
                catch (Exception ex)
                {
                    error = error ?? ExceptionDispatchInfo.Capture(ex);
                }
            }
            return error;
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
    }
}
