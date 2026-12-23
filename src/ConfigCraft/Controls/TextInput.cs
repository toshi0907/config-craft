using System.Windows.Forms;
using ConfigCraft.Definitions;

namespace ConfigCraft.Controls
{
    /// <summary>文字の値を TextBox で入力します。</summary>
    internal sealed class TextInput : SettingInput
    {
        private readonly TextBox _textBox;

        public TextInput(SettingDefinition definition)
            : this(definition, new TextBox())
        {
        }

        private TextInput(SettingDefinition definition, TextBox textBox)
            : base(definition, textBox)
        {
            _textBox = textBox;
            _textBox.TextChanged += (sender, e) => AcceptInput(current => _textBox.Text);
        }

        protected override void ShowDefinition()
        {
            // TextBox の MaxLength は 0 が制限なしを表す。
            _textBox.MaxLength = ((TextDefinition)Definition).MaxLength ?? 0;
        }

        protected override void ShowValue(string value)
        {
            // 入力中のカーソル位置が動かないように、同じ文字列は代入しない。
            if (_textBox.Text != value)
            {
                _textBox.Text = value;
            }
        }
    }
}
