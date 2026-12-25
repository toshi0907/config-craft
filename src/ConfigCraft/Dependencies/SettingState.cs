using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 現在の値、依存関係、カテゴリのチェックによって決まる、1つの設定の状態を表します。
    /// </summary>
    public sealed class SettingState
    {
        internal SettingState(
            bool isVisible, bool isEnabled, bool isRequired, SettingDefinition definition, string value)
        {
            IsVisible = isVisible;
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

        /// <summary>表示するかどうか。属するカテゴリか、その上位のカテゴリのチェックが外れている設定は表示しません。</summary>
        public bool IsVisible { get; private set; }

        /// <summary>有効かどうか。無効な設定は操作できず、保存もされません。表示しない設定は常に無効です。</summary>
        public bool IsEnabled { get; private set; }

        /// <summary>必須かどうか。定義で常に必須としたか、依存関係で必須にした設定が該当します。</summary>
        public bool IsRequired { get; private set; }

        /// <summary>現在の選択肢や数字の範囲を表す定義。</summary>
        public SettingDefinition Definition { get; private set; }

        /// <summary>値の問題点。なければ null。</summary>
        public string Error { get; private set; }

        /// <summary>値に問題があり、直すまで保存できないかどうか。未入力だけでは保存を妨げません。</summary>
        public bool PreventsSaving { get; private set; }
    }
}
