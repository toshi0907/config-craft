using System.Linq;
using ConfigCraft.Definitions;

namespace ConfigCraft
{
    /// <summary>設定を選ぶ入力欄の項目。</summary>
    internal sealed class SettingChoice
    {
        private readonly SettingDefinition _definition;

        private SettingChoice(SettingDefinition definition)
        {
            _definition = definition;
        }

        /// <summary>選んだ設定の <see cref="SettingDefinition.Key"/>。</summary>
        public string Key
        {
            get { return _definition.Key; }
        }

        public static SettingChoice[] CreateAll(SettingDefinitions definitions)
        {
            return definitions.Items.Select(d => new SettingChoice(d)).ToArray();
        }

        public override string ToString()
        {
            // 選択肢が多くても遅くならないように、表示する時に作成する。
            return MainForm.GetDisplayName(_definition);
        }
    }
}
