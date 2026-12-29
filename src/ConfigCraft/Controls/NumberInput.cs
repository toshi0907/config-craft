using System;
using System.Windows.Forms;
using ConfigCraft.Definitions;

namespace ConfigCraft.Controls
{
    /// <summary>数字の値を NumericUpDown で入力します。数字でない値は空欄で表示します。</summary>
    internal sealed class NumberInput : SettingInput
    {
        private readonly BlankableNumericUpDown _numericUpDown;

        public NumberInput(SettingDefinition definition)
            : this(definition, new BlankableNumericUpDown())
        {
        }

        private NumberInput(SettingDefinition definition, BlankableNumericUpDown numericUpDown)
            : base(definition, numericUpDown)
        {
            _numericUpDown = numericUpDown;
            _numericUpDown.ValueChanged += (sender, e) => AcceptNumber();
            _numericUpDown.TextCommitted += (sender, e) => AcceptNumber();
        }

        protected override void ShowValue(string value)
        {
            var definition = (NumberDefinition)Definition;
            decimal number;
            bool isNumber = NumberDefinition.TryParse(value, out number);
            if (!isNumber)
            {
                // 定義を作成しただけでは初期値を検査しないため、範囲から外れていることがある。
                NumberDefinition.TryParse(definition.InitialValue, out number);
                number = Math.Max(definition.Minimum, Math.Min(definition.Maximum, number));
            }

            // NumericUpDown は範囲外の値を持てず、小数桁数を超える値は丸めて表示する。
            // 定義に合わない値もそのまま見せるため、現在の値が収まるところまで範囲と桁数を広げる。
            int decimalPlaces = definition.DecimalPlaces;
            while (Math.Round(number, decimalPlaces) != number)
            {
                decimalPlaces++;
            }

            _numericUpDown.IsBlank = !isNumber;
            _numericUpDown.Minimum = decimal.MinValue;
            _numericUpDown.Maximum = decimal.MaxValue;
            _numericUpDown.DecimalPlaces = decimalPlaces;
            _numericUpDown.Increment = definition.Step;
            _numericUpDown.Value = number;
            _numericUpDown.Minimum = Math.Min(definition.Minimum, number);
            _numericUpDown.Maximum = Math.Max(definition.Maximum, number);
            _numericUpDown.RefreshText();
        }

        protected override void CommitPendingInput()
        {
            // Value を読むと、入力途中の文字列が確定する。
            decimal committed = _numericUpDown.Value;
        }

        private void AcceptNumber()
        {
            decimal number = _numericUpDown.Value;
            AcceptInput(current =>
            {
                // 数として変わっていなければ、「007」のような元の書き方を残す。
                decimal currentNumber;
                return NumberDefinition.TryParse(current, out currentNumber) && currentNumber == number
                    ? current
                    : ((NumberDefinition)Definition).Format(number);
            });
        }

        /// <summary>空欄で表示でき、文字列の入力が確定したことを通知する NumericUpDown。</summary>
        private sealed class BlankableNumericUpDown : NumericUpDown
        {
            /// <summary>
            /// 入力した文字列が確定した時に発生します。空欄に現在の Value と同じ数を入力した場合は
            /// ValueChanged が発生しないため、このイベントで検知します。
            /// </summary>
            public event EventHandler TextCommitted;

            /// <summary>Value の代わりに空欄を表示するかどうか。</summary>
            public bool IsBlank { get; set; }

            /// <summary>現在の状態に合わせて表示を更新します。</summary>
            public void RefreshText()
            {
                UpdateEditText();
                // NumericUpDown は、空欄の時に Value が変わらなければ数字を表示し直さない。
                if (!IsBlank && Text.Length == 0)
                {
                    ChangingText = true;
                    Text = Value.ToString("F" + DecimalPlaces);
                }
                // 表示が変わらなかった場合も、次の変更がユーザーの入力として扱われるようにする。
                ChangingText = false;
            }

            /// <summary>
            /// 画面をスクロールするつもりの操作で値を変えてしまわないように、ホイールでは値を変えません。
            /// 処理済みにしないため、配置した画面のスクロールに使われます。
            /// </summary>
            protected override void OnMouseWheel(MouseEventArgs e)
            {
            }

            protected override void UpdateEditText()
            {
                if (IsBlank)
                {
                    ChangingText = true;
                    Text = string.Empty;
                }
                else
                {
                    base.UpdateEditText();
                }
            }

            protected override void ValidateEditText()
            {
                if (IsBlank && Text.Length == 0)
                {
                    UserEdit = false;
                    return;
                }
                IsBlank = false;
                base.ValidateEditText();
                if (TextCommitted != null)
                {
                    TextCommitted(this, EventArgs.Empty);
                }
            }
        }
    }
}
