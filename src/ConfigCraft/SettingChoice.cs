using System.Linq;
using ConfigCraft.Definitions;

namespace ConfigCraft
{
    /// <summary>設定を選ぶ入力欄の項目。</summary>
    internal sealed class SettingChoice
    {
        private readonly string _text;

        private SettingChoice(SettingDefinition definition)
        {
            Key = definition.Key;
            _text = MainForm.GetDisplayName(definition);
        }

        /// <summary>選んだ設定の <see cref="SettingDefinition.Key"/>。</summary>
        public string Key { get; private set; }

        public static SettingChoice[] CreateAll(SettingDefinitions definitions)
        {
            return definitions.Items.Select(d => new SettingChoice(d)).ToArray();
        }

        public override string ToString()
        {
            return _text;
        }
    }
}
