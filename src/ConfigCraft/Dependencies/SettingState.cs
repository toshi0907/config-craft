using System.Collections.ObjectModel;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 依存関係によって決まる、1つの設定の状態を表します。
    /// </summary>
    public sealed class SettingState
    {
        public SettingState(bool isEnabled, bool isRequired, ReadOnlyCollection<string> choices, NumberRange range)
        {
            IsEnabled = isEnabled;
            IsRequired = isRequired;
            Choices = choices;
            Range = range;
        }

        /// <summary>有効かどうか。無効な設定は操作できず、保存もされません。</summary>
        public bool IsEnabled { get; private set; }

        /// <summary>必須かどうか。</summary>
        public bool IsRequired { get; private set; }

        /// <summary>選択肢。定義どおりの場合は null。</summary>
        public ReadOnlyCollection<string> Choices { get; private set; }

        /// <summary>数値の範囲。定義どおりの場合は null。</summary>
        public NumberRange Range { get; private set; }
    }
}
