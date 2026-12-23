using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 定義されたすべての設定の入力用 Control をまとめ、値が変わるたびに依存関係を各 Control に反映します。
    /// 値の問題点は、Control の横にエラーのアイコンで表示します。
    /// </summary>
    public sealed class SettingInputGroup : IDisposable
    {
        private readonly DependencyEvaluator _evaluator;
        private readonly Dictionary<string, SettingInput> _byKey;
        private readonly ErrorProvider _errorProvider = new ErrorProvider();
        private bool _updating;

        /// <summary>設定ファイルの値で作成します。ファイルにない設定は初期値にします。</summary>
        public SettingInputGroup(
            SettingDefinitions definitions, DependencyRuleSet ruleSet, ConfigDocument document)
        {
            // Control と値が食い違わないように、ほかから変更できない専用のものを使う。
            _evaluator = new DependencyEvaluator(definitions, ruleSet, document);
            Inputs = definitions.Items.Select(SettingInput.Create).ToList().AsReadOnly();
            _byKey = Inputs.ToDictionary(i => i.Key);

            ShowStates();
            foreach (SettingInput input in Inputs)
            {
                input.ValueChanged += OnValueChanged;
            }
        }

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

        /// <summary>エラーの表示を破棄します。入力用 Control は、配置した画面が破棄します。</summary>
        public void Dispose()
        {
            _errorProvider.Dispose();
        }

        private void OnValueChanged(object sender, EventArgs e)
        {
            Update((SettingInput)sender);
        }

        /// <param name="changed">値が変わった Control。特定の Control の変更によらない場合は null。</param>
        private void Update(SettingInput changed)
        {
            // 評価した結果を Control に反映している間は、まだ反映していない古い表示を変更と見なさない。
            // 反映中の ValueChanged のほか、その中で CanSave などを使った場合もここに来る。
            if (_updating)
            {
                return;
            }

            _updating = true;
            try
            {
                // Value を読むと入力途中の内容が確定するため、ほかの Control の値も変わることがある。
                // 自動設定した値を古い表示で上書きしないように、評価する前に変更をすべて集める。
                // 最後の操作を優先するため、changed は最後に評価する。
                List<KeyValuePair<string, string>> edits = Inputs
                    .OrderBy(i => i == changed)
                    .Select(i => new KeyValuePair<string, string>(i.Key, i.Value))
                    .Where(e => e.Value != _evaluator.GetValue(e.Key))
                    .ToList();
                foreach (KeyValuePair<string, string> edit in edits)
                {
                    _evaluator.SetValue(edit.Key, edit.Value);
                }
                ShowStates();
            }
            finally
            {
                _updating = false;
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
                string value = _evaluator.GetValue(input.Key);
                if (input.Value != value)
                {
                    input.Value = value;
                }
                input.Control.Enabled = state.IsEnabled;
                _errorProvider.SetError(input.Control, state.Error ?? string.Empty);
            }
        }
    }
}
