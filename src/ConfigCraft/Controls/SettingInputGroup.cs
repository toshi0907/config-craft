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
    /// 定義されたすべての設定の入力用 Control と、カテゴリの CheckBox をまとめます。
    /// 値やチェックが変わるたびに、依存関係と表示の切り替えを各 Control に反映します。
    /// 値の問題点は、Control の横にエラーのアイコンで表示します。
    /// </summary>
    public sealed class SettingInputGroup : IDisposable
    {
        // 反映中の代入を取り込んで反映し直す回数の上限。
        private const int MaxReflections = 100;

        private readonly DependencyEvaluator _evaluator;
        private readonly Dictionary<string, SettingInput> _byKey;
        private readonly Dictionary<CheckBox, string> _categoryNames;
        private readonly ErrorProvider _errorProvider = new ErrorProvider();

        // 評価中の変更のきっかけになった Control。評価中でなければ null。
        private SettingInput _trigger;

        // 評価した結果を Control に反映している間は true。
        private bool _reflecting;

        // 反映している間に値が変わり、反映し直す必要があれば true。
        private bool _changedWhileReflecting;

        /// <summary>設定ファイルの値で作成します。ファイルにない設定は初期値にします。</summary>
        public SettingInputGroup(DependencyRuleSet ruleSet, ConfigDocument document)
        {
            // Control と値が食い違わないように、ほかから変更できない専用のものを使う。
            _evaluator = new DependencyEvaluator(ruleSet, document);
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

        /// <summary>すべての入力用 Control。定義の順序で並びます。</summary>
        public ReadOnlyCollection<SettingInput> Inputs { get; private set; }

        /// <summary>
        /// カテゴリを表す CheckBox。定義の順序で並び、Name と Text の初期値はカテゴリの名称です。
        /// チェックを外すと、紐づく設定の Control を非表示にします。
        /// </summary>
        public ReadOnlyCollection<CheckBox> CategoryCheckBoxes { get; private set; }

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

        /// <summary>現在の値で保存する内容を作成します。無効な設定と、非表示の設定は含めません。</summary>
        /// <exception cref="InvalidOperationException">保存できない値があります。</exception>
        public ConfigDocument CreateDocument()
        {
            Update(null);
            return _evaluator.CreateDocument();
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
                _evaluator.SetValue(input.Key, input.Value);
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
                    _evaluator.SetCategoryChecked(name, checkBox.Checked);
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
                foreach (KeyValuePair<string, string> edit in edits)
                {
                    _evaluator.SetValue(edit.Key, edit.Value);
                }
                AcceptCategoryChecks();
                Reflect();
            }
            finally
            {
                if (isOutermost)
                {
                    _trigger = null;
                }
            }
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
            _reflecting = true;
            try
            {
                for (int i = 0; i < MaxReflections; i++)
                {
                    _changedWhileReflecting = false;
                    ShowStates();
                    if (!_changedWhileReflecting)
                    {
                        return;
                    }
                }
                throw new InvalidOperationException(
                    "依存関係による自動設定と、ValueChanged の中での代入が、互いに値を変え続けています。");
            }
            finally
            {
                _reflecting = false;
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
                input.Control.Visible = state.IsVisible;
                _errorProvider.SetError(input.Control, state.Error ?? string.Empty);
            }
        }
    }
}
