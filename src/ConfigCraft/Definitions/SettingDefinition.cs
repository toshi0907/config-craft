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
        /// <param name="key">キー。</param>
        /// <param name="label">画面に表示する名前。前後の空白は無視します。キーを使う場合は null。</param>
        /// <param name="description">設定の説明。前後の空白は無視します。ない場合は null。</param>
        /// <param name="initialValue">
        /// 初期値。種類ごとの初期値を使う場合は null。依存関係で範囲や選択肢が変わると合わなくなることがあるため、
        /// 定義に合うかどうかはここでは検査しません。
        /// </param>
        /// <param name="isRequired">依存関係によらず、常に必須かどうか。</param>
        /// <param name="isCheckedInitially">新しいファイルで、設定のチェックを最初から付けるかどうか。</param>
        /// <param name="fixedValue">値も含めて設定を区別する場合の、固定値。キーだけで区別する場合は null。</param>
        protected SettingDefinition(
            string key,
            string label,
            string description,
            string initialValue,
            bool isRequired,
            bool isCheckedInitially = true,
            string fixedValue = null)
        {
            EntryKey = EntryLine.NormalizeKey(key);
            Key = fixedValue == null ? EntryKey : FixedDefinition.CreateKey(EntryKey, fixedValue);
            Label = label == null ? Key : label.Trim();
            if (Label.Length == 0)
            {
                throw new ArgumentException("表示名が空です。");
            }
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            SpecifiedInitialValue = initialValue == null ? null : EntryLine.NormalizeValue(initialValue, "初期値");
            IsRequired = isRequired;
            IsCheckedInitially = isCheckedInitially;
        }

        /// <summary>
        /// 設定を区別するキー。固定値の設定は、同じキーで値が違うものを区別できるように「キー=値」とします。
        /// ほかの設定のキーに「=」は使えないため、重なることはありません。
        /// </summary>
        public string Key { get; private set; }

        /// <summary>設定ファイルに書くキー。固定値の設定でなければ <see cref="Key"/> と同じ。</summary>
        public string EntryKey { get; private set; }

        /// <summary>画面に表示する名前。指定がなければキー。</summary>
        public string Label { get; private set; }

        /// <summary>設定の説明。なければ null。</summary>
        public string Description { get; private set; }

        /// <summary>設定ファイルに値がない時に使う値。指定がなければ種類ごとの初期値。</summary>
        public string InitialValue
        {
            get { return SpecifiedInitialValue ?? StandardInitialValue; }
        }

        /// <summary>依存関係によらず、常に必須かどうか。</summary>
        public bool IsRequired { get; private set; }

        /// <summary>
        /// 新しいファイルで、設定のチェックを最初から付けるかどうか。チェックを外した設定は、設定ファイルに書きません。
        /// 固定値の設定は、値が行を書くかどうかを表すため、常に true です。
        /// </summary>
        public bool IsCheckedInitially { get; private set; }

        /// <summary>指定された初期値。なければ null。</summary>
        public string SpecifiedInitialValue { get; private set; }

        /// <summary>初期値の指定がない時に使う、種類ごとの初期値。</summary>
        protected abstract string StandardInitialValue { get; }

        /// <summary>
        /// 値を検査します。問題があればその理由を、なければ null を返します。
        /// 値は機密情報かもしれないため、理由に含めません。
        /// </summary>
        public abstract string Validate(string value);

        /// <summary>2つの値が、設定の値として同じかどうかを返します。</summary>
        public virtual bool AreSameValues(string first, string second)
        {
            return first == second;
        }
    }

    /// <summary>値が 0 か 1 の設定。</summary>
    public sealed class FlagDefinition : SettingDefinition
    {
        public const string Off = "0";
        public const string On = "1";

        public FlagDefinition(
            string key,
            string label = null,
            string description = null,
            string initialValue = null,
            bool isRequired = false,
            bool isCheckedInitially = true)
            : base(key, label, description, initialValue, isRequired, isCheckedInitially)
        {
        }

        protected override string StandardInitialValue
        {
            get { return Off; }
        }

        public override string Validate(string value)
        {
            return value == Off || value == On ? null : "0 か 1 ではありません。";
        }
    }

    /// <summary>
    /// 決まった値の行を、設定ファイルに書くかどうかを選ぶ設定。同じキーで、値が違うものを複数定義できます。
    /// 設定の値は、行を書くなら 1、書かないなら 0 です。
    /// </summary>
    public sealed class FixedDefinition : SettingDefinition
    {
        /// <param name="key">設定ファイルに書くキー。</param>
        /// <param name="fixedValue">設定ファイルに書く値。前後の空白は無視します。</param>
        /// <param name="label">画面に表示する名前。「キー=値」を使う場合は null。</param>
        /// <param name="description">設定の説明。ない場合は null。</param>
        /// <param name="initialValue">設定が1つもないファイルで、行を書くかどうか。書かない場合は null。</param>
        public FixedDefinition(
            string key,
            string fixedValue,
            string label = null,
            string description = null,
            string initialValue = null)
            : base(key, label, description, initialValue, false, true, EntryLine.NormalizeValue(fixedValue, "固定値"))
        {
            FixedValue = EntryLine.NormalizeValue(fixedValue, "固定値");
        }

        /// <summary>設定ファイルに書く値。</summary>
        public string FixedValue { get; private set; }

        protected override string StandardInitialValue
        {
            get { return FlagDefinition.Off; }
        }

        public override string Validate(string value)
        {
            return value == FlagDefinition.Off || value == FlagDefinition.On ? null : "0 か 1 ではありません。";
        }

        /// <summary>固定値の設定を区別するキーを返します。</summary>
        internal static string CreateKey(string entryKey, string fixedValue)
        {
            return entryKey + "=" + fixedValue;
        }

        /// <summary>前後の空白を取り除いた、設定を区別するキーを返します。キーとして使えなければ例外にします。</summary>
        internal static string NormalizeSettingKey(string key)
        {
            int separator = key == null ? -1 : key.IndexOf('=');
            return separator < 0
                ? EntryLine.NormalizeKey(key)
                : CreateKey(
                    EntryLine.NormalizeKey(key.Substring(0, separator)),
                    EntryLine.NormalizeValue(key.Substring(separator + 1), "固定値"));
        }
    }

    /// <summary>数字の設定。</summary>
    public sealed class NumberDefinition : SettingDefinition
    {
        // 数値の文字列がこの長さまでなら、decimal で必ず正確に表せる。
        internal const int MaxExactLength = 28;

        private const int MaxDecimalPlaces = 28;

        public NumberDefinition(
            string key,
            decimal minimum = decimal.MinValue,
            decimal maximum = decimal.MaxValue,
            decimal step = 1,
            int decimalPlaces = 0,
            string label = null,
            string description = null,
            string initialValue = null,
            bool isRequired = false,
            bool isCheckedInitially = true)
            : base(key, label, description, initialValue, isRequired, isCheckedInitially)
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
        protected override string StandardInitialValue
        {
            get { return Format(Math.Max(Minimum, Math.Min(Maximum, 0))); }
        }

        /// <summary>範囲だけを変えた定義を作成します。指定された初期値は、範囲から外れてもそのまま引き継ぎます。</summary>
        public NumberDefinition WithRange(decimal minimum, decimal maximum)
        {
            return new NumberDefinition(
                Key, minimum, maximum, Step, DecimalPlaces,
                Label, Description, SpecifiedInitialValue, IsRequired, IsCheckedInitially);
        }

        /// <summary>設定ファイルの値を数字として読み取ります。正確に表せない桁数の値は読み取りません。</summary>
        public static bool TryParse(string value, out decimal number)
        {
            // decimal.TryParse は多すぎる桁を丸めるため、長い値は、丸められていないことも確かめる。
            return decimal.TryParse(
                value,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out number)
                && (value.Length <= MaxExactLength
                    || TrimDigits(value) == TrimDigits(number.ToString(CultureInfo.InvariantCulture)));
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
                return "数字ではないか、桁数が多すぎます。";
            }
            if (number < Minimum)
            {
                return string.Format("最小値 {0} を下回っています。", Format(Minimum));
            }
            if (number > Maximum)
            {
                return string.Format("最大値 {0} を超えています。", Format(Maximum));
            }
            if (!FitsDecimalPlaces(number, DecimalPlaces))
            {
                return DecimalPlaces == 0
                    ? "整数ではありません。"
                    : string.Format("小数が {0} 桁を超えています。", DecimalPlaces);
            }
            return null;
        }

        /// <summary>「1」と「1.0」のように、書き方だけが違う数字は同じ値と見なします。</summary>
        public override bool AreSameValues(string first, string second)
        {
            if (first == second)
            {
                return true;
            }
            decimal firstNumber;
            decimal secondNumber;
            return TryParse(first, out firstNumber) && TryParse(second, out secondNumber)
                && firstNumber == secondNumber;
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
        /// <param name="label">画面に表示する名前。キーを使う場合は null。</param>
        /// <param name="description">設定の説明。ない場合は null。</param>
        /// <param name="initialValue">初期値。空にする場合は null。</param>
        /// <param name="isRequired">依存関係によらず、常に必須かどうか。</param>
        /// <param name="isCheckedInitially">新しいファイルで、設定のチェックを最初から付けるかどうか。</param>
        public TextDefinition(
            string key,
            int? maxLength = null,
            string label = null,
            string description = null,
            string initialValue = null,
            bool isRequired = false,
            bool isCheckedInitially = true)
            : base(key, label, description, initialValue, isRequired, isCheckedInitially)
        {
            if (maxLength < 1)
            {
                throw new ArgumentException("最大文字数は 1 以上にしてください。");
            }
            MaxLength = maxLength;
        }

        /// <summary>最大文字数。制限しない場合は null。</summary>
        public int? MaxLength { get; private set; }

        protected override string StandardInitialValue
        {
            get { return string.Empty; }
        }

        public override string Validate(string value)
        {
            if (!EntryLine.IsWritable(value))
            {
                return "「,」と「#」は使えません。";
            }
            return value.Length > MaxLength
                ? string.Format("最大文字数 {0} を超えています。", MaxLength)
                : null;
        }
    }

    /// <summary>選択式の設定。</summary>
    public sealed class ChoiceDefinition : SettingDefinition
    {
        public ChoiceDefinition(
            string key,
            IEnumerable<string> options,
            string label = null,
            string description = null,
            string initialValue = null,
            bool isRequired = false,
            bool isCheckedInitially = true)
            : base(key, label, description, initialValue, isRequired, isCheckedInitially)
        {
            if (options == null)
            {
                throw new ArgumentNullException("options");
            }
            // 設定ファイルの値と比べられるように、値と同じ規則で整える。
            List<string> values = options.Select(o => EntryLine.NormalizeValue(o, "選択肢")).ToList();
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
        protected override string StandardInitialValue
        {
            get { return Options[0]; }
        }

        /// <summary>選択肢だけを変えた定義を作成します。指定された初期値は、選択肢になくてもそのまま引き継ぎます。</summary>
        public ChoiceDefinition WithOptions(IEnumerable<string> options)
        {
            return new ChoiceDefinition(
                Key, options, Label, Description, SpecifiedInitialValue, IsRequired, IsCheckedInitially);
        }

        public override string Validate(string value)
        {
            return Options.Contains(value) ? null : "選択肢にありません。";
        }
    }
}
