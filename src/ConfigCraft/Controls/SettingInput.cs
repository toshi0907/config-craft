using System;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 設定1項目の値を入力する Control を、種類によらず同じ方法で扱えるようにします。
    /// 定義に合わない値も丸めずに保持し、理由を <see cref="Error"/> で返します。
    /// </summary>
    public abstract class SettingInput
    {
        private readonly Control _control;
        private readonly SettingDefinition _definition;
        private string _value;
        private bool _updatingControl;

        protected SettingInput(SettingDefinition definition, Control control)
        {
            _definition = definition;
            _value = definition.InitialValue;
            _control = control;
        }

        /// <summary>ユーザーが値を変えた時と、<see cref="Value"/> の代入で値が変わった時に発生します。</summary>
        public event EventHandler ValueChanged;

        /// <summary>画面に配置する Control。</summary>
        public Control Control
        {
            get { return _control; }
        }

        public string Key
        {
            get { return _definition.Key; }
        }

        /// <summary>項目の定義。</summary>
        public SettingDefinition Definition
        {
            get { return _definition; }
        }

        /// <summary>設定ファイルに書く形式の値。前後の空白は取り除かれます。</summary>
        public string Value
        {
            get
            {
                CommitPendingInput();
                return _value.Trim();
            }
            set
            {
                string newValue = EntryLine.NormalizeInput(value);
                CommitPendingInput();
                ChangeValue(newValue);
            }
        }

        /// <summary>現在の値が定義に合わない理由。問題がなければ null。</summary>
        public string Error
        {
            get { return _definition.Validate(Value); }
        }

        /// <summary>定義の種類に対応する Control を作成します。</summary>
        public static SettingInput Create(SettingDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException("definition");
            }

            SettingInput input;
            if (definition is FlagDefinition || definition is FixedDefinition)
            {
                input = new FlagInput(definition);
            }
            else if (definition is NumberDefinition)
            {
                input = new NumberInput(definition);
            }
            else if (definition is TextDefinition)
            {
                input = new TextInput(definition);
            }
            else if (definition is ChoiceDefinition)
            {
                input = new ChoiceInput(definition);
            }
            else
            {
                throw new ArgumentException("対応する Control がありません。", "definition");
            }
            input.ShowDefinition();
            input.UpdateControl();
            return input;
        }

        /// <summary>定義の内容を Control に反映します。</summary>
        protected virtual void ShowDefinition()
        {
        }

        /// <summary>値を Control に反映します。</summary>
        protected abstract void ShowValue(string value);

        /// <summary>入力途中で、まだ値に反映していない内容があれば反映します。</summary>
        protected virtual void CommitPendingInput()
        {
        }

        /// <summary>Control の変更イベントから呼び出し、ユーザーの入力を値に反映します。</summary>
        /// <param name="convert">現在の値を受け取り、入力後の値を返す関数。</param>
        protected void AcceptInput(Func<string, string> convert)
        {
            // 値を Control に反映している間の変更イベントは、入力ではないので無視する。
            if (!_updatingControl)
            {
                ChangeValue(convert(_value));
            }
        }

        private void ChangeValue(string value)
        {
            bool changed = value.Trim() != _value.Trim();
            _value = value;
            UpdateControl();
            if (changed && ValueChanged != null)
            {
                ValueChanged(this, EventArgs.Empty);
            }
        }

        private void UpdateControl()
        {
            _updatingControl = true;
            try
            {
                ShowValue(_value);
            }
            finally
            {
                _updatingControl = false;
            }
        }
    }
}
