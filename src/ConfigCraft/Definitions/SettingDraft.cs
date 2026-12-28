using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ConfigCraft.Definitions
{
    /// <summary>設定の種類。</summary>
    public enum SettingType
    {
        Flag,
        Number,
        Text,
        Choice,
        Fixed
    }

    /// <summary>
    /// 編集中の設定の定義。誤りのある途中の内容も保持できるように、数字も入力した文字列のまま持ちます。
    /// 種類に合わない項目も、種類を戻した時のために保持しますが、作成する定義には含めません。
    /// </summary>
    public sealed class SettingDraft
    {
        // 編集を始めた時に、固定値の設定だったかどうか。
        private readonly bool _wasFixed;

        internal SettingDraft(string key)
        {
            Key = key;
            Label = string.Empty;
            Description = string.Empty;
            InitialValue = string.Empty;
            Minimum = string.Empty;
            Maximum = string.Empty;
            Step = string.Empty;
            DecimalPlaces = string.Empty;
            MaxLength = string.Empty;
            Options = string.Empty;
            FixedValue = string.Empty;
            Type = SettingType.Text;
            Categories = new List<CategoryDraft>();
            IsCheckedInitially = true;
        }

        internal SettingDraft(SettingDefinition definition)
            : this(definition.EntryKey)
        {
            OriginalKey = definition.Key;
            Label = definition.Label == definition.Key ? string.Empty : definition.Label;
            Description = definition.Description ?? string.Empty;
            HasInitialValue = definition.SpecifiedInitialValue != null;
            InitialValue = definition.SpecifiedInitialValue ?? string.Empty;
            IsRequired = definition.IsRequired;
            IsCheckedInitially = definition.IsCheckedInitially;

            var number = definition as NumberDefinition;
            var text = definition as TextDefinition;
            var choice = definition as ChoiceDefinition;
            var fixedDefinition = definition as FixedDefinition;
            if (number != null)
            {
                Type = SettingType.Number;
                Minimum = number.Minimum == decimal.MinValue ? string.Empty : ToText(number.Minimum);
                Maximum = number.Maximum == decimal.MaxValue ? string.Empty : ToText(number.Maximum);
                Step = number.Step == 1 ? string.Empty : ToText(number.Step);
                DecimalPlaces = number.DecimalPlaces == 0 ? string.Empty : ToText(number.DecimalPlaces);
            }
            else if (text != null)
            {
                Type = SettingType.Text;
                MaxLength = text.MaxLength == null ? string.Empty : ToText(text.MaxLength.Value);
            }
            else if (choice != null)
            {
                Type = SettingType.Choice;
                Options = JoinOptions(choice.Options);
            }
            else if (fixedDefinition != null)
            {
                Type = SettingType.Fixed;
                FixedValue = fixedDefinition.FixedValue;
                _wasFixed = true;
            }
            else
            {
                Type = SettingType.Flag;
            }
        }

        /// <summary>編集を始めた時の <see cref="SettingDefinition.Key"/>。新しく追加した設定なら null。</summary>
        public string OriginalKey { get; private set; }

        /// <summary>設定ファイルに書くキー。</summary>
        public string Key { get; set; }

        /// <summary>設定を区別するキー。作成する定義の <see cref="SettingDefinition.Key"/> と同じです。</summary>
        internal string CurrentKey
        {
            get
            {
                return Type == SettingType.Fixed
                    ? FixedDefinition.CreateKey(Key.Trim(), FixedValue.Trim())
                    : Key.Trim();
            }
        }

        /// <summary>
        /// 編集を始めた時の設定の、値を引き継げるかどうか。固定値の設定とほかの種類では値の意味が違うため、
        /// その間で種類を変えたら、元の設定を削除して新しい設定を追加したものとして扱います。
        /// </summary>
        internal bool ContinuesOriginal
        {
            get { return OriginalKey != null && _wasFixed == (Type == SettingType.Fixed); }
        }

        public SettingType Type { get; set; }

        /// <summary>
        /// 登録するカテゴリ。なければ空。同じカテゴリを2つ以上加えないでください。
        /// 先に並べたものほど、設定の行として書くことを優先します。
        /// </summary>
        public IList<CategoryDraft> Categories { get; private set; }

        /// <summary>指定したカテゴリに登録しているかどうかを返します。null なら、カテゴリがないかどうかを返します。</summary>
        internal bool IsIn(CategoryDraft category)
        {
            return category == null ? Categories.Count == 0 : Categories.Contains(category);
        }

        /// <summary>画面に表示する名前。空ならキーを使います。</summary>
        public string Label { get; set; }

        public string Description { get; set; }

        /// <summary>初期値を指定するかどうか。指定しなければ、種類ごとの初期値を使います。</summary>
        public bool HasInitialValue { get; set; }

        public string InitialValue { get; set; }

        public bool IsRequired { get; set; }

        /// <summary>新しいファイルで、設定のチェックを最初から付けるかどうか。</summary>
        public bool IsCheckedInitially { get; set; }

        /// <summary>最小値。空なら制限なし。</summary>
        public string Minimum { get; set; }

        /// <summary>最大値。空なら制限なし。</summary>
        public string Maximum { get; set; }

        /// <summary>刻み幅。空なら 1。</summary>
        public string Step { get; set; }

        /// <summary>小数桁数。空なら 0。</summary>
        public string DecimalPlaces { get; set; }

        /// <summary>最大文字数。空なら制限なし。</summary>
        public string MaxLength { get; set; }

        /// <summary>選択肢。1行に1つ書きます。空の行は空の選択肢です。最後の改行は無視します。</summary>
        public string Options { get; set; }

        /// <summary>固定値の設定で、設定ファイルに書く値。</summary>
        public string FixedValue { get; set; }

        /// <summary>編集中の内容から定義を作成します。</summary>
        /// <exception cref="ArgumentException">内容に誤りがあります。</exception>
        public SettingDefinition CreateDefinition()
        {
            string label = string.IsNullOrWhiteSpace(Label) ? null : Label;
            string initialValue = HasInitialValue ? InitialValue : null;
            SettingDefinition definition;
            switch (Type)
            {
                case SettingType.Flag:
                    definition = new FlagDefinition(
                        Key, label, Description, initialValue, IsRequired, IsCheckedInitially);
                    break;
                case SettingType.Number:
                    definition = new NumberDefinition(
                        Key,
                        ParseNumber("最小値", Minimum) ?? decimal.MinValue,
                        ParseNumber("最大値", Maximum) ?? decimal.MaxValue,
                        ParseNumber("刻み幅", Step) ?? 1,
                        ParseInteger("小数桁数", DecimalPlaces) ?? 0,
                        label,
                        Description,
                        initialValue,
                        IsRequired,
                        IsCheckedInitially);
                    break;
                case SettingType.Text:
                    definition = new TextDefinition(
                        Key, ParseInteger("最大文字数", MaxLength),
                        label, Description, initialValue, IsRequired, IsCheckedInitially);
                    break;
                case SettingType.Fixed:
                    definition = new FixedDefinition(Key, FixedValue, label, Description, initialValue);
                    break;
                default:
                    definition = new ChoiceDefinition(
                        Key, SplitOptions(Options),
                        label, Description, initialValue, IsRequired, IsCheckedInitially);
                    break;
            }
            string error = definition.Validate(definition.InitialValue);
            if (error != null)
            {
                throw new ArgumentException("初期値: " + error);
            }
            return definition;
        }

        /// <summary>選択肢を、1行に1つずつ並べた文字列にします。</summary>
        internal static string JoinOptions(ICollection<string> options)
        {
            string text = string.Join("\r\n", options);
            // 最後の改行は無視するため、空の選択肢で終わる場合は改行を加える。
            return options.Count > 0 && options.Last().Length == 0 ? text + "\r\n" : text;
        }

        /// <summary>1行に1つずつ並べた選択肢を分けます。</summary>
        internal static IEnumerable<string> SplitOptions(string options)
        {
            string text = options.Replace("\r\n", "\n");
            if (text.Length == 0)
            {
                return Enumerable.Empty<string>();
            }
            return (text.EndsWith("\n", StringComparison.Ordinal) ? text.Substring(0, text.Length - 1) : text).Split('\n');
        }

        private static string ToText(decimal number)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>入力された数字を読み取ります。空なら null を返します。</summary>
        /// <exception cref="ArgumentException">数字ではありません。</exception>
        internal static decimal? ParseNumber(string name, string text)
        {
            text = text.Trim();
            if (text.Length == 0)
            {
                return null;
            }
            decimal number;
            if (!NumberDefinition.TryParse(text, out number))
            {
                throw new ArgumentException(string.Format("{0}: 数字ではないか、桁数が多すぎます。", name));
            }
            return number;
        }

        private static int? ParseInteger(string name, string text)
        {
            decimal? number = ParseNumber(name, text);
            if (number == null)
            {
                return null;
            }
            if (number < int.MinValue || number > int.MaxValue || decimal.Truncate(number.Value) != number)
            {
                throw new ArgumentException(string.Format("{0}: 整数ではないか、大きすぎます。", name));
            }
            return (int)number.Value;
        }
    }
}
