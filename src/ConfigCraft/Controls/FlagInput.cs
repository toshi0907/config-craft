using System.Windows.Forms;
using ConfigCraft.Definitions;

namespace ConfigCraft.Controls
{
    /// <summary>0 か 1 の値を CheckBox で入力します。どちらでもない値は不確定の状態で表示します。</summary>
    internal sealed class FlagInput : SettingInput
    {
        private readonly CheckBox _checkBox;

        public FlagInput(SettingDefinition definition)
            : this(definition, new CheckBox { AutoSize = true })
        {
        }

        private FlagInput(SettingDefinition definition, CheckBox checkBox)
            : base(definition, checkBox)
        {
            _checkBox = checkBox;
            _checkBox.CheckStateChanged += (sender, e) =>
                AcceptInput(current => _checkBox.Checked ? FlagDefinition.On : FlagDefinition.Off);
        }

        protected override void ShowValue(string value)
        {
            _checkBox.CheckState =
                value == FlagDefinition.On ? CheckState.Checked :
                value == FlagDefinition.Off ? CheckState.Unchecked :
                CheckState.Indeterminate;
        }
    }
}
