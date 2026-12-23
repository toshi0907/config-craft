using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using ConfigCraft.Config;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定1項目の定義を表します。作成後に内容は変わりません。
    /// </summary>
    public abstract class SettingDefinition
    {
        protected SettingDefinition(string key)
        {
            Key = EntryLine.NormalizeKey(key);
        }

        public string Key { get; private set; }

        /// <summary>値が指定されていない時に使う値。</summary>
        public abstract string InitialValue { get; }

        /// <summary>値を検査します。問題があればその理由を、なければ null を返します。</summary>
        public abstract string Validate(string value);
    }

    /// <summary>値が 0 か 1 の設定。</summary>
    public sealed class FlagDefinition : SettingDefinition
    {
        public const string Off = "0";
        public const string On = "1";

        public FlagDefinition(string key)
            : base(key)
        {
        }

        public override string InitialValue
        {
            get { return Off; }
        }

        public override string Validate(string value)
        {
            return value == Off || value == On
                ? null
                : string.Format("「{0}」は 0 か 1 ではありません。", value);
        }
    }

    /// <summary>数字の設定。</summary>
    public sealed class NumberDefinition : SettingDefinition
    {
        private const int MaxDecimalPlaces = 28;

        public NumberDefinition(
            string key,
            decimal minimum = decimal.MinValue,
            decimal maximum = decimal.MaxValue,
            decimal step = 1,
            int decimalPlaces = 0)
            : base(key)
        {
            if (decimalPlaces < 0 || decimalPlaces > MaxDecimalPlaces)
            {
                throw new ArgumentException(
                    string.Format("小数桁数は 0 から {0} の範囲で指定してください。", MaxDecimalPlaces));
            }
            if (minimum > maximum)
            {
                throw new ArgumentException("最小値が最大値を超えています。");
            }
            if (step <= 0)
            {
                throw new ArgumentException("刻み幅は 0 より大きくしてください。");
            }
            if (!FitsDecimalPlaces(minimum, decimalPlaces)
                || !FitsDecimalPlaces(maximum, decimalPlaces)
                || !FitsDecimalPlaces(step, decimalPlaces))
            {
                throw new ArgumentException("最小値・最大値・刻み幅が小数桁数に収まっていません。");
            }
            Minimum = minimum;
            Maximum = maximum;
            Step = step;
            DecimalPlaces = decimalPlaces;
        }

        public decimal Minimum { get; private set; }

        public decimal Maximum { get; private set; }

        public decimal Step { get; private set; }

        public int DecimalPlaces { get; private set; }

        /// <summary>0。範囲外なら 0 に最も近い範囲内の値。</summary>
        public override string InitialValue
        {
            get { return Format(Math.Max(Minimum, Math.Min(Maximum, 0))); }
        }

        /// <summary>設定ファイルの値を数字として読み取ります。正確に表せない桁数の値は読み取りません。</summary>
        public static bool TryParse(string value, out decimal number)
        {
            // decimal.TryParse は多すぎる桁を丸めるため、丸められていないことも確かめる。
            return decimal.TryParse(
                value,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out number)
                && TrimDigits(value) == TrimDigits(number.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>小数桁数に丸め、設定ファイルに書く文字列にします。</summary>
        public string Format(decimal number)
        {
            return Math.Round(number, DecimalPlaces, MidpointRounding.AwayFromZero)
                .ToString("F" + DecimalPlaces, CultureInfo.InvariantCulture);
        }

        public override string Validate(string value)
        {
            decimal number;
            if (!TryParse(value, out number))
            {
                return string.Format("「{0}」は数字ではないか、桁数が多すぎます。", value);
            }
            if (number < Minimum)
            {
                return string.Format("「{0}」は最小値 {1} を下回っています。", value, Format(Minimum));
            }
            if (number > Maximum)
            {
                return string.Format("「{0}」は最大値 {1} を超えています。", value, Format(Maximum));
            }
            if (!FitsDecimalPlaces(number, DecimalPlaces))
            {
                return DecimalPlaces == 0
                    ? string.Format("「{0}」は整数ではありません。", value)
                    : string.Format("「{0}」は小数が {1} 桁を超えています。", value, DecimalPlaces);
            }
            return null;
        }

        /// <summary>符号と、値に影響しない 0 を取り除きます。</summary>
        private static string TrimDigits(string number)
        {
            number = number.TrimStart('+', '-').TrimStart('0');
            return number.Contains(".") ? number.TrimEnd('0').TrimEnd('.') : number;
        }

        private static bool FitsDecimalPlaces(decimal number, int decimalPlaces)
        {
            return Math.Round(number, decimalPlaces) == number;
        }
    }

    /// <summary>文字の設定。</summary>
    public sealed class TextDefinition : SettingDefinition
    {
        /// <param name="key">キー。</param>
        /// <param name="maxLength">最大文字数。制限しない場合は null。</param>
        public TextDefinition(string key, int? maxLength = null)
            : base(key)
        {
            if (maxLength < 1)
            {
                throw new ArgumentException("最大文字数は 1 以上にしてください。");
            }
            MaxLength = maxLength;
        }

        /// <summary>最大文字数。制限しない場合は null。</summary>
        public int? MaxLength { get; private set; }

        public override string InitialValue
        {
            get { return string.Empty; }
        }

        public override string Validate(string value)
        {
            return value.Length > MaxLength
                ? string.Format("最大文字数 {0} を超えています。", MaxLength)
                : null;
        }
    }

    /// <summary>選択式の設定。</summary>
    public sealed class ChoiceDefinition : SettingDefinition
    {
        public ChoiceDefinition(string key, IEnumerable<string> options)
            : base(key)
        {
            if (options == null)
            {
                throw new ArgumentNullException("options");
            }
            // 設定ファイルの値と比べられるように、値と同じ規則で整える。
            List<string> values = options.Select(EntryLine.NormalizeValue).ToList();
            if (values.Count == 0)
            {
                throw new ArgumentException("選択肢がありません。");
            }
            if (values.Distinct().Count() != values.Count)
            {
                throw new ArgumentException("選択肢が重複しています。");
            }
            Options = values.AsReadOnly();
        }

        public ReadOnlyCollection<string> Options { get; private set; }

        /// <summary>先頭の選択肢。</summary>
        public override string InitialValue
        {
            get { return Options[0]; }
        }

        public override string Validate(string value)
        {
            return Options.Contains(value)
                ? null
                : string.Format("「{0}」は選択肢にありません。", value);
        }
    }
}
