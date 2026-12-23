using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 現在の値と依存関係によって決まる、1つの設定の状態を表します。
    /// </summary>
    public sealed class SettingState
    {
        internal SettingState(bool isEnabled, bool isRequired, SettingDefinition definition, string value)
        {
            IsEnabled = isEnabled;
            IsRequired = isRequired;
            Definition = definition;

            // 無効な設定は保存しないため、検査もしない。
            if (isEnabled)
            {
                bool isEmpty = value.Length == 0;
                Error = !isEmpty ? definition.Validate(value)
                    : isRequired ? "必須の項目が入力されていません。"
                    : null;
                PreventsSaving = !isEmpty && Error != null;
            }
        }

        /// <summary>有効かどうか。無効な設定は操作できず、保存もされません。</summary>
        public bool IsEnabled { get; private set; }

        /// <summary>必須かどうか。</summary>
        public bool IsRequired { get; private set; }

        /// <summary>現在の選択肢や数字の範囲を表す定義。</summary>
        public SettingDefinition Definition { get; private set; }

        /// <summary>値の問題点。なければ null。</summary>
        public string Error { get; private set; }

        /// <summary>値に問題があり、直すまで保存できないかどうか。未入力だけでは保存を妨げません。</summary>
        public bool PreventsSaving { get; private set; }
    }
}
