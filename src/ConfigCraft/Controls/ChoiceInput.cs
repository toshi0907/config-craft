using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Definitions;

namespace ConfigCraft.Controls
{
    /// <summary>選択式の値を ComboBox で入力します。選択肢にない値は未選択の状態で表示します。</summary>
    internal sealed class ChoiceInput : SettingInput
    {
        private readonly ComboBox _comboBox;

        public ChoiceInput(SettingDefinition definition)
            : this(definition, new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList })
        {
        }

        private ChoiceInput(SettingDefinition definition, ComboBox comboBox)
            : base(definition, comboBox)
        {
            _comboBox = comboBox;
            _comboBox.SelectedIndexChanged += (sender, e) =>
                AcceptInput(current => (string)_comboBox.SelectedItem ?? current);
        }

        protected override void ShowDefinition()
        {
            _comboBox.Items.Clear();
            _comboBox.Items.AddRange(((ChoiceDefinition)Definition).Options.ToArray<object>());
        }

        protected override void ShowValue(string value)
        {
            _comboBox.SelectedIndex = ((ChoiceDefinition)Definition).Options.IndexOf(value);
        }
    }
}
