using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Dependencies;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 定義されたすべての設定の入力用 Control をまとめ、値が変わるたびに依存関係を各 Control に反映します。
    /// 値の問題点は、Control の横にエラーのアイコンで表示します。
    /// </summary>
    public sealed class SettingInputGroup : IDisposable
    {
        // 反映中の代入を取り込んで反映し直す回数の上限。
        private const int MaxReflections = 100;

        private readonly DependencyEvaluator _evaluator;
        private readonly Dictionary<string, SettingInput> _byKey;
        private readonly ErrorProvider _errorProvider = new ErrorProvider();

        // 評価中の変更のきっかけになった Control。評価中でなければ null。
        private SettingInput _trigger;

        // 評価した結果を Control に反映している間は true。
        private bool _reflecting;

        // 反映している間に値が変わり、反映し直す必要があれば true。
        private bool _changedWhileReflecting;

        // 評価した値が変わり、Changed をまだ発生させていなければ true。
        private bool _changedPending;

        // 直前の反映が例外で終わり、値が Control と一致していないかもしれなければ true。
        private bool _reflectionFailed;

        // 失敗した後に反映し直せたことを、まだ通知していなければ true。
        private bool _recoveryPending;

        /// <summary>
        /// 設定ファイルの値で作成します。ファイルにない設定は初期値にします。
        /// <paramref name="document"/> は保存する内容の元として使い続けるため、渡した後は変更しないでください。
        /// </summary>
        public SettingInputGroup(DependencyRuleSet ruleSet, ConfigDocument document)
        {
            // Control と値が食い違わないように、ほかから変更できない専用のものを使う。
            _evaluator = new DependencyEvaluator(ruleSet, document);
            Inputs = ruleSet.Definitions.Items.Select(SettingInput.Create).ToList().AsReadOnly();
            _byKey = Inputs.ToDictionary(i => i.Key);

            Reflect();
            foreach (SettingInput input in Inputs)
            {
                input.ValueChanged += OnValueChanged;
            }
        }

        /// <summary>
        /// いずれかの値が変わり、依存関係をすべての Control に反映し終えた時に発生します。
        /// 1回の操作で複数の値が変わっても、まとめて通知します。
        /// </summary>
        public event EventHandler Changed;

        /// <summary>
        /// Control への反映が例外で終わる時と、その後に値が変わらないまま反映し直せた時に発生します。
        /// 古い内容を表示し続けないように、プレビューの更新に使います。
        /// </summary>
        internal event EventHandler ReflectionStateChanged;

        /// <summary>すべての入力用 Control。定義の順序で並びます。</summary>
        public ReadOnlyCollection<SettingInput> Inputs { get; private set; }

        /// <summary>保存できるかどうか。選択肢や範囲から外れた値などがあると保存できません。</summary>
        public bool CanSave
        {
            get
            {
                Update(null);
                return _evaluator.CanSave;
            }
        }

        /// <summary>キーに対応する入力用 Control を返します。なければ null を返します。</summary>
        public SettingInput Find(string key)
        {
            SettingInput input;
            return _byKey.TryGetValue(key, out input) ? input : null;
        }

        /// <summary>設定の現在の問題点を返します。なければ null を返します。</summary>
        public string GetError(string key)
        {
            return _evaluator.GetState(key).Error;
        }

        /// <summary>現在の値で保存する内容を作成します。無効な設定は含めません。</summary>
        /// <exception cref="InvalidOperationException">保存できない値があります。</exception>
        public ConfigDocument CreateDocument()
        {
            Update(null);
            return _evaluator.CreateDocument();
        }

        /// <summary>
        /// 確定済みの値に、保存を妨げる問題があるかどうか。<see cref="CanSave"/> と違い、入力途中の数字は確定しません。
        /// </summary>
        internal bool HasErrorPreventingSave
        {
            get { return _reflectionFailed || !_evaluator.CanSave; }
        }

        /// <summary>
        /// 保存するファイルと同じ内容の文字列を作成します。保存できない値があれば、代わりにその設定と理由を並べます。
        /// 表示のために入力を妨げないように、入力途中の数字は確定せず、確定済みの値を使います。
        /// </summary>
        public string CreatePreviewText()
        {
            if (_reflectionFailed)
            {
                return "設定の値を反映できなかったため、保存する内容を表示できません。\r\n";
            }
            return _evaluator.CreatePreviewText();
        }

        /// <summary>エラーの表示を破棄します。入力用 Control は、配置した画面が破棄します。</summary>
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

        /// <summary>すべての Control の変更を評価し、結果を反映します。</summary>
        /// <param name="changed">値が変わった Control。特定の Control の変更によらない場合は null。</param>
        private void Update(SettingInput changed)
        {
            // 反映中は、まだ反映していない古い表示を変更と見なさない。
            // 入力途中の内容だけを確定し、OnValueChanged で取り込む。それ以外の評価は済んでいる。
            if (_reflecting)
            {
                CommitPendingInputs();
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
                foreach (KeyValuePair<string, string> edit in edits)
                {
                    SetValue(edit.Key, edit.Value);
                }
                Reflect();
            }
            catch
            {
                if (isOutermost)
                {
                    // 受け取った側が値を変えた場合も、独立した変更として処理し Changed を発生させる。
                    _trigger = null;
                    NotifyReflectionStateChanged();
                }
                throw;
            }
            finally
            {
                if (isOutermost)
                {
                    _trigger = null;
                }
            }

            // 受け取った側が値を変えても正しく処理できるように、評価と反映をすべて終えてから通知する。
            if (isOutermost && (_changedPending || _recoveryPending))
            {
                bool valueChanged = _changedPending;
                _changedPending = false;
                _recoveryPending = false;
                if (!valueChanged)
                {
                    NotifyReflectionStateChanged();
                }
                else if (Changed != null)
                {
                    Changed(this, EventArgs.Empty);
                }
            }
        }

        private void NotifyReflectionStateChanged()
        {
            if (ReflectionStateChanged == null)
            {
                return;
            }
            foreach (EventHandler handler in ReflectionStateChanged.GetInvocationList())
            {
                try
                {
                    handler(this, EventArgs.Empty);
                }
                catch
                {
                    // 表示の更新での例外で、反映できなかった原因を示す例外や保存の処理を妨げない。
                    // 残りの受け取り側にも通知を続ける。
                }
            }
        }

        private void SetValue(string key, string value)
        {
            _evaluator.SetValue(key, value);
            _changedPending = true;
        }

        private void CommitPendingInputs()
        {
            foreach (SettingInput input in Inputs)
            {
                // Value を読むと、入力途中の内容が確定する。
                string committed = input.Value;
            }
        }

        /// <exception cref="InvalidOperationException">
        /// 自動設定と、ValueChanged を受け取った側の代入が互いに値を変え続けて、値が決まりません。
        /// </exception>
        private void Reflect()
        {
            bool completed = false;
            _reflecting = true;
            try
            {
                for (int i = 0; i < MaxReflections; i++)
                {
                    _changedWhileReflecting = false;
                    ShowStates();
                    if (!_changedWhileReflecting)
                    {
                        completed = true;
                        return;
                    }
                }
                throw new InvalidOperationException(
                    "依存関係による自動設定と、ValueChanged の中での代入が、互いに値を変え続けています。");
            }
            finally
            {
                _reflecting = false;
                _recoveryPending = completed && (_recoveryPending || _reflectionFailed);
                _reflectionFailed = !completed;
            }
        }

        private void ShowStates()
        {
            foreach (SettingInput input in Inputs)
            {
                SettingState state = _evaluator.GetState(input.Key);
                if (input.Definition != state.Definition)
                {
                    input.Definition = state.Definition;
                }
                // 入力中の前後の空白を消さないように、変わった時だけ代入する。
                // Value を読むと入力途中の内容が確定し、評価済みの値も変わることがあるため、先に読む。
                string shown = input.Value;
                string value = _evaluator.GetValue(input.Key);
                if (shown != value)
                {
                    input.Value = value;
                }
                input.Control.Enabled = state.IsEnabled;
                _errorProvider.SetError(input.Control, state.Error ?? string.Empty);
            }
        }
    }
}
