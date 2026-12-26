using System;
using System.Globalization;

namespace ConfigCraft.Definitions
{
    /// <summary>設定ファイルに書かれていて、設定定義ファイルに定義がない設定。定義の内容を選んで登録します。</summary>
    public sealed class UnregisteredSetting
    {
        /// <param name="key">キー。</param>
        /// <param name="value">設定ファイルに書かれている値。</param>
        /// <param name="isFixed">同じキーで値が違うものがあり、固定値の設定と見なすかどうか。</param>
        internal UnregisteredSetting(string key, string value, bool isFixed)
        {
            Key = key;
            Value = value;
            Type = isFixed ? SettingType.Fixed : GuessType(value);
        }

        public string Key { get; private set; }

        /// <summary>設定ファイルに書かれている値。</summary>
        public string Value { get; private set; }

        /// <summary>登録する種類。最初は、値と、同じキーのほかの値から推測したものです。</summary>
        public SettingType Type { get; set; }

        /// <summary>登録するカテゴリ。なければ null。</summary>
        public CategoryDraft Category { get; set; }

        /// <summary>値が種類に合わず、登録すると設定ファイルを保存できなくなる場合に、その理由を返します。なければ null を返します。</summary>
        public string Validate()
        {
            // 空の値は未入力として扱われ、どの種類でも保存できる。固定値の設定は、値をそのまま定義にする。
            if (Value.Length == 0 || Type == SettingType.Fixed)
            {
                return null;
            }
            var draft = new SettingDraft(Key);
            ApplyTo(draft);
            return draft.CreateDefinition().Validate(Value);
        }

        /// <summary>選んだ内容を、編集中の定義に設定します。</summary>
        internal void ApplyTo(SettingDraft draft)
        {
            draft.Key = Key;
            draft.Type = Type;
            draft.Category = Category;
            if (Type == SettingType.Number)
            {
                draft.DecimalPlaces = GetDecimalPlaces(Value).ToString(CultureInfo.InvariantCulture);
            }
            else if (Type == SettingType.Choice)
            {
                // ほかの選択肢は分からないため、今の値だけにする。空の値も選択肢になるように改行を加える。
                draft.Options = Value + "\r\n";
            }
            else if (Type == SettingType.Fixed)
            {
                draft.FixedValue = Value;
            }
        }

        private static SettingType GuessType(string value)
        {
            if (value == FlagDefinition.Off || value == FlagDefinition.On)
            {
                return SettingType.Flag;
            }
            // 「007」や「+1」のように、数字として書き直すと変わる値は、番号などの文字と見なす。
            decimal number;
            return NumberDefinition.TryParse(value, out number)
                && number.ToString(CultureInfo.InvariantCulture) == value
                ? SettingType.Number
                : SettingType.Text;
        }

        /// <summary>値に書かれている小数の桁数を返します。数字でなければ 0 を返します。</summary>
        private static int GetDecimalPlaces(string value)
        {
            decimal number;
            return NumberDefinition.TryParse(value, out number) ? (decimal.GetBits(number)[3] >> 16) & 0xFF : 0;
        }
    }
}
