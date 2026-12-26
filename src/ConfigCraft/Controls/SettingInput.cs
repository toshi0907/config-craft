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
        private SettingDefinition _definition;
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

        /// <summary>
        /// 項目の定義。同じキーと種類の定義を代入すると、値を保ったまま範囲や選択肢を差し替えます。
        /// </summary>
        public SettingDefinition Definition
        {
            get { return _definition; }
            set
            {
                if (value == null)
                {
                    throw new ArgumentNullException("value");
                }
                if (value.Key != _definition.Key || value.GetType() != _definition.GetType())
                {
                    throw new ArgumentException("キーか種類が異なる定義には差し替えられません。", "value");
                }
                CommitPendingInput();
                _definition = value;
                UpdateControl(true);
            }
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
                string newValue = EntryLine.NormalizeValue(value);
                CommitPendingInput();
                ChangeValue(newValue);
            }
        }

        /// <summary>現在の値が定義に合わない理由。問題がなければ null。</summary>
        public string Error
        {
            get
            {
                // Value を読むと ValueChanged が発生し、その中で定義が差し替わることがあるため、先に読む。
                string value = Value;
                return _definition.Validate(value);
            }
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
            input.UpdateControl(true);
            return input;
        }

        /// <summary>値を置き換えて Control に反映します。<see cref="ValueChanged"/> は発生させません。</summary>
        internal void ReplaceValue(string value)
        {
            if (value != _value.Trim())
            {
                _value = value;
                UpdateControl(false);
            }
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
            // 値や定義を Control に反映している間の変更イベントは、入力ではないので無視する。
            if (!_updatingControl)
            {
                ChangeValue(convert(_value));
            }
        }

        private void ChangeValue(string value)
        {
            bool changed = value.Trim() != _value.Trim();
            _value = value;
            UpdateControl(false);
            if (changed && ValueChanged != null)
            {
                ValueChanged(this, EventArgs.Empty);
            }
        }

        private void UpdateControl(bool definitionChanged)
        {
            _updatingControl = true;
            try
            {
                if (definitionChanged)
                {
                    ShowDefinition();
                }
                ShowValue(_value);
            }
            finally
            {
                _updatingControl = false;
            }
        }
    }
}
