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
        Choice
    }

    /// <summary>
    /// 編集中の設定の定義。誤りのある途中の内容も保持できるように、数字も入力した文字列のまま持ちます。
    /// 種類に合わない項目も、種類を戻した時のために保持しますが、作成する定義には含めません。
    /// </summary>
    public sealed class SettingDraft
    {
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
            Type = SettingType.Text;
        }

        internal SettingDraft(SettingDefinition definition)
            : this(definition.Key)
        {
            OriginalKey = definition.Key;
            Label = definition.Label == definition.Key ? string.Empty : definition.Label;
            Description = definition.Description ?? string.Empty;
            HasInitialValue = definition.SpecifiedInitialValue != null;
            InitialValue = definition.SpecifiedInitialValue ?? string.Empty;
            IsRequired = definition.IsRequired;

            var number = definition as NumberDefinition;
            var text = definition as TextDefinition;
            var choice = definition as ChoiceDefinition;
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
                Options = string.Join("\r\n", choice.Options);
                if (choice.Options.Last().Length == 0)
                {
                    // 最後の改行は無視するため、空の選択肢で終わる場合は改行を加える。
                    Options += "\r\n";
                }
            }
            else
            {
                Type = SettingType.Flag;
            }
        }

        /// <summary>編集を始めた時のキー。新しく追加した設定なら null。</summary>
        public string OriginalKey { get; private set; }

        public string Key { get; set; }

        public SettingType Type { get; set; }

        /// <summary>属するカテゴリ。なければ null。</summary>
        public CategoryDraft Category { get; set; }

        /// <summary>画面に表示する名前。空ならキーを使います。</summary>
        public string Label { get; set; }

        public string Description { get; set; }

        /// <summary>初期値を指定するかどうか。指定しなければ、種類ごとの初期値を使います。</summary>
        public bool HasInitialValue { get; set; }

        public string InitialValue { get; set; }

        public bool IsRequired { get; set; }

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
                    definition = new FlagDefinition(Key, label, Description, initialValue, IsRequired);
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
                        IsRequired);
                    break;
                case SettingType.Text:
                    definition = new TextDefinition(
                        Key, ParseInteger("最大文字数", MaxLength), label, Description, initialValue, IsRequired);
                    break;
                default:
                    definition = new ChoiceDefinition(
                        Key, SplitOptions(), label, Description, initialValue, IsRequired);
                    break;
            }
            string error = definition.Validate(definition.InitialValue);
            if (error != null)
            {
                throw new ArgumentException("初期値: " + error);
            }
            return definition;
        }

        private IEnumerable<string> SplitOptions()
        {
            string text = Options.Replace("\r\n", "\n");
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

        private static decimal? ParseNumber(string name, string text)
        {
            text = text.Trim();
            if (text.Length == 0)
            {
                return null;
            }
            decimal number;
            if (!NumberDefinition.TryParse(text, out number))
            {
                throw new ArgumentException(string.Format("{0}: 「{1}」は数字ではないか、桁数が多すぎます。", name, text));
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
                throw new ArgumentException(string.Format("{0}: 「{1}」は整数ではないか、大きすぎます。", name, text.Trim()));
            }
            return (int)number.Value;
        }
    }
}
