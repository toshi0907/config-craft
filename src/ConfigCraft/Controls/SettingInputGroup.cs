using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 定義されたすべての設定の入力用 Control と、カテゴリの CheckBox をまとめます。
    /// 値やチェックが変わるたびに、依存関係と表示の切り替えを各 Control に反映します。
    /// 値の問題点は、Control の横にエラーのアイコンで表示します。
    /// </summary>
    public sealed class SettingInputGroup : IDisposable
    {
        // 反映中の代入を取り込んで反映し直す回数と、プレビューの更新中の変更を通知し直す回数の上限。
        private const int MaxReflections = 100;

        private readonly DependencyEvaluator _evaluator;
        private readonly Dictionary<string, SettingInput> _byKey;
        private readonly Dictionary<CheckBox, string> _categoryNames;
        private readonly ErrorProvider _errorProvider = new ErrorProvider();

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
            : this(ruleSet, new DependencyEvaluator(ruleSet, document))
        {
        }

        /// <param name="ruleSet">設定の定義と依存関係。</param>
        /// <param name="evaluator">Control と値が食い違わないように、ほかから変更できない専用のもの。</param>
        private SettingInputGroup(DependencyRuleSet ruleSet, DependencyEvaluator evaluator)
        {
            _evaluator = evaluator;
            Definitions = ruleSet.Definitions;
            Inputs = ruleSet.Definitions.Items.Select(SettingInput.Create).ToList().AsReadOnly();
            _byKey = Inputs.ToDictionary(i => i.Key);
            CategoryCheckBoxes = ruleSet.Definitions.Categories
                .Select(c => CreateCategoryCheckBox(c.Name)).ToList().AsReadOnly();
            // Name や Text は配置した画面が変えられるため、対応するカテゴリは別に覚えておく。
            _categoryNames = CategoryCheckBoxes.ToDictionary(c => c, c => c.Name);

            Reflect();
            foreach (SettingInput input in Inputs)
            {
                input.ValueChanged += OnValueChanged;
            }
            foreach (CheckBox checkBox in CategoryCheckBoxes)
            {
                checkBox.CheckedChanged += OnCategoryCheckedChanged;
            }
        }

        /// <summary>
        /// プレビューの内容と <see cref="GetState"/> の結果が変わったかもしれない時に、評価と反映をすべて終えてから発生します。
        /// 1回の操作で複数の値が変わっても、まとめて通知します。反映が例外で終わった時も発生します。
        /// 表示の更新で設定の処理を妨げないように、受け取った側の例外は無視します。
        /// </summary>
        internal event EventHandler PreviewOutdated;

        /// <summary>すべての設定とカテゴリの定義。依存関係による変更は含みません。</summary>
        public SettingDefinitions Definitions { get; private set; }

        /// <summary>すべての入力用 Control。定義の順序で並びます。</summary>
        public ReadOnlyCollection<SettingInput> Inputs { get; private set; }

        /// <summary>
        /// カテゴリを表す CheckBox。定義の順序で並び、Name と Text の初期値はカテゴリの名称です。
        /// チェックを外すと、紐づく設定の Control と、下位のカテゴリの CheckBox、その設定の Control を非表示にします。
        /// 下位のカテゴリのチェックは変えないため、チェックを戻すと元の表示に戻ります。
        /// </summary>
        public ReadOnlyCollection<CheckBox> CategoryCheckBoxes { get; private set; }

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

        /// <summary>キーに対応する入力用 Control を返します。なければ null を返します。</summary>
        public SettingInput Find(string key)
        {
            SettingInput input;
            return _byKey.TryGetValue(key, out input) ? input : null;
        }

        /// <summary>設定の現在の状態を返します。表示や必須の印など、入力用 Control の周りの表示に使います。</summary>
        public SettingState GetState(string key)
        {
            return _evaluator.GetState(key);
        }

        /// <summary>
        /// カテゴリの CheckBox を表示するかどうかを返します。上位のカテゴリのチェックが外れていれば表示しません。
        /// </summary>
        public bool IsCategoryVisible(string name)
        {
            return _evaluator.IsCategoryVisible(name);
        }

        /// <summary>設定の現在の問題点を返します。なければ null を返します。</summary>
        public string GetError(string key)
        {
            return _evaluator.GetState(key).Error;
        }

        /// <summary>入力途中で、まだ値に反映していない内容があれば確定し、依存関係を反映します。</summary>
        public void CommitPendingInputs()
        {
            foreach (SettingInput input in Inputs)
            {
                // Value を読むと、入力途中の内容が確定する。
                string committed = input.Value;
            }
        }

        /// <summary>現在の値で保存する内容を作成します。無効な設定と、非表示の設定は含めません。</summary>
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
            return new SettingInputGroup(ruleSet, _evaluator.Redefine(ruleSet, keyChanges, categoryNameChanges));
        }

        /// <summary>エラーの表示を破棄します。入力用 Control とカテゴリの CheckBox は、配置した画面が破棄します。</summary>
        public void Dispose()
        {
            _errorProvider.Dispose();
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
            if (input.Value != _evaluator.GetValue(input.Key))
            {
                SetValue(input.Key, input.Value);
                _changedWhileReflecting = true;
            }
        }

        private CheckBox CreateCategoryCheckBox(string name)
        {
            return new CheckBox
            {
                AutoSize = true,
                Checked = _evaluator.IsCategoryChecked(name),
                Name = name,
                Text = name,
                // 名称の「&」をアクセスキーの指定にせず、そのまま表示する。
                UseMnemonic = false
            };
        }

        private void OnCategoryCheckedChanged(object sender, EventArgs e)
        {
            Update(null);
        }

        private void AcceptCategoryChecks()
        {
            foreach (CheckBox checkBox in CategoryCheckBoxes)
            {
                string name = _categoryNames[checkBox];
                if (checkBox.Checked != _evaluator.IsCategoryChecked(name))
                {
                    _previewOutdated = true;
                    Evaluate(() => _evaluator.SetCategoryChecked(name, checkBox.Checked));
                    _changedWhileReflecting = true;
                }
            }
        }

        /// <summary>すべての Control の変更を評価し、結果を反映します。</summary>
        /// <param name="changed">値が変わった Control。特定の Control の変更によらない場合は null。</param>
        private void Update(SettingInput changed)
        {
            // 反映中は、まだ反映していない古い表示を変更と見なさない。
            // 入力途中の内容を確定して OnValueChanged で取り込み、カテゴリのチェックも取り込む。それ以外の評価は済んでいる。
            if (_reflecting)
            {
                CommitPendingInputs();
                AcceptCategoryChecks();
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
                List<KeyValuePair<string, string>> edits = Inputs
                    .OrderBy(i => i == _trigger)
                    .Select(i => new KeyValuePair<string, string>(i.Key, i.Value))
                    .Where(e => e.Value != _evaluator.GetValue(e.Key))
                    .ToList();
                // 一部だけを評価して終わると、自動設定した値を次に古い表示で上書きするため、
                // 途中で例外が出たらすべて戻し、次の評価でまとめてやり直す。
                Evaluate(() => _evaluator.RestoreOnError(() =>
                {
                    foreach (KeyValuePair<string, string> edit in edits)
                    {
                        SetValue(edit.Key, edit.Value);
                    }
                    AcceptCategoryChecks();
                }));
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

        private void SetValue(string key, string value)
        {
            _previewOutdated = true;
            Evaluate(() => _evaluator.SetValue(key, value));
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
                    foreach (SettingInput input in Inputs)
                    {
                        Show(() => input.ReplaceValue(_evaluator.GetValue(input.Key)));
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
            foreach (SettingInput input in Inputs)
            {
                ShowState(input);
            }
            foreach (CheckBox checkBox in CategoryCheckBoxes)
            {
                Show(() => checkBox.Visible = _evaluator.IsCategoryVisible(_categoryNames[checkBox]));
            }
        }

        /// <summary>
        /// 評価した結果を Control に表示します。途中で例外が出ても、古い値が残った Control を
        /// 次の評価で入力と見なさないように、残りの表示を続けます。
        /// </summary>
        private void ShowState(SettingInput input)
        {
            SettingState state = null;
            Show(() => state = _evaluator.GetState(input.Key));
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
            Show(() => input.Control.Enabled = state.IsEnabled);
            Show(() => input.Control.Visible = state.IsVisible);
            Show(() => _errorProvider.SetError(input.Control, state.Error ?? string.Empty));
        }

        private void ShowValue(SettingInput input)
        {
            // 入力中の前後の空白を消さないように、変わった時だけ代入する。
            // Value を読むと入力途中の内容が確定し、評価済みの値も変わることがあるため、先に読む。
            string shown = input.Value;
            string value = _evaluator.GetValue(input.Key);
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
