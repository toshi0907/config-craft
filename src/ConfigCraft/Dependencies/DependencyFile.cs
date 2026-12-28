using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 依存関係ファイル（JSON）を読み込みます。
    /// </summary>
    public static class DependencyFile
    {
        /// <summary>比べ方と、JSON の中の名前との対応。</summary>
        internal static readonly Dictionary<ComparisonOperator, string> ComparisonNames =
            new Dictionary<ComparisonOperator, string>
            {
                { ComparisonOperator.Equal, "equals" },
                { ComparisonOperator.NotEqual, "notEquals" },
                { ComparisonOperator.AtLeast, "min" },
                { ComparisonOperator.AtMost, "max" }
            };

        /// <summary>UTF-8 のファイルを読み込みます。BOM の有無は問いません。</summary>
        /// <exception cref="DecoderFallbackException">UTF-8 として読み込めません。</exception>
        /// <exception cref="DependencyException">依存関係に誤りがあります。</exception>
        public static DependencyRuleSet Load(string path, SettingDefinitions definitions)
        {
            return Parse(Utf8File.ReadAllText(path), definitions);
        }

        /// <summary>JSON の文字列を解析します。</summary>
        /// <param name="json">JSON の文字列。</param>
        /// <param name="definitions">依存関係の対象と条件に使う設定の定義。</param>
        /// <exception cref="DependencyException">依存関係に誤りがあります。</exception>
        public static DependencyRuleSet Parse(string json, SettingDefinitions definitions)
        {
            if (json == null)
            {
                throw new ArgumentNullException("json");
            }
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }

            return Read(() => PropertyReader.ParseObject(json), definitions);
        }

        /// <summary>解析した JSON から依存関係を読み取ります。解析した内容は変えません。</summary>
        /// <param name="parse">JSON を解析し、一番外側のオブジェクトを返す関数。</param>
        /// <param name="definitions">依存関係の対象と条件に使う設定の定義。</param>
        /// <exception cref="DependencyException">依存関係に誤りがあります。</exception>
        internal static DependencyRuleSet Read(Func<object> parse, SettingDefinitions definitions)
        {
            try
            {
                var reader = new PropertyReader(parse());
                object[] items = reader.RequiredArray("dependencies");
                reader.RejectUnread();
                List<DependencyRule> rules = LargeList.Convert(
                    items, (item, index) => ParseItem(item, index, definitions));
                return new DependencyRuleSet(definitions, rules);
            }
            catch (DecoderFallbackException)
            {
                // ファイルの読み込みも兼ねて解析する時の、文字コードの誤り。ArgumentException の一種だが、内容の誤りとは分ける。
                throw;
            }
            catch (ArgumentException ex)
            {
                throw new DependencyException(ex.Message, ex);
            }
        }

        private static DependencyRule ParseItem(object item, int index, SettingDefinitions definitions)
        {
            try
            {
                return ParseRule(new PropertyReader(item), definitions);
            }
            catch (ArgumentException ex)
            {
                throw new DependencyException(string.Format("{0}番目の依存関係: {1}", index + 1, ex.Message), ex);
            }
        }

        /// <summary>1つの依存関係を読み取ります。</summary>
        /// <exception cref="ArgumentException">依存関係に誤りがあります。</exception>
        internal static DependencyRule ParseRule(PropertyReader reader, SettingDefinitions definitions)
        {
            SettingDefinition target = FindDefinition(reader.RequiredString("target"), definitions);
            DependencyCondition condition = ParseCondition(reader.RequiredObject("when"), definitions);
            var rule = new DependencyRule(
                target,
                condition,
                reader.OptionalBoolean("disable"),
                // 固定値の設定に未入力はないため、読まずに残し、RejectUnread で誤りとして通知する。
                !(target is FixedDefinition) && reader.OptionalBoolean("require"),
                ParseDefinition(reader, target),
                reader.OptionalValue("value"),
                // 固定値の設定のチェックは「value」で変えるため、同じく読まずに残す。
                !(target is FixedDefinition) && reader.Contains("checked")
                    ? reader.OptionalBoolean("checked")
                    : (bool?)null);
            reader.RejectUnread();
            if (!rule.Disables && !rule.Requires && rule.Definition == null
                && rule.AssignedValue == null && rule.AssignedChecked == null)
            {
                throw new ArgumentException("対象をどう変えるかが指定されていません。");
            }
            return rule;
        }

        // 種類に合わない「options」「min」「max」は読まずに残し、RejectUnread で誤りとして通知する。
        private static SettingDefinition ParseDefinition(PropertyReader reader, SettingDefinition target)
        {
            var choice = target as ChoiceDefinition;
            if (choice != null && reader.Contains("options"))
            {
                return choice.WithOptions(reader.RequiredStringArray("options"));
            }
            var number = target as NumberDefinition;
            if (number != null && (reader.Contains("min") || reader.Contains("max")))
            {
                return number.WithRange(
                    reader.OptionalNumber("min") ?? number.Minimum,
                    reader.OptionalNumber("max") ?? number.Maximum);
            }
            return null;
        }

        /// <summary>条件を読み取ります。</summary>
        /// <exception cref="ArgumentException">条件に誤りがあります。</exception>
        internal static DependencyCondition ParseCondition(PropertyReader reader, SettingDefinitions definitions)
        {
            DependencyCondition condition;
            if (reader.Contains("all"))
            {
                condition = ParseComposite(reader, "all", ConditionCombination.All, definitions);
            }
            else if (reader.Contains("any"))
            {
                condition = ParseComposite(reader, "any", ConditionCombination.Any, definitions);
            }
            else
            {
                condition = ParseComparison(reader, definitions);
            }
            reader.RejectUnread();
            return condition;
        }

        private static DependencyCondition ParseComposite(
            PropertyReader reader, string name, ConditionCombination combination, SettingDefinitions definitions)
        {
            return new CompositeCondition(
                combination,
                reader.RequiredArray(name).Select(item => ParseCondition(new PropertyReader(item), definitions)));
        }

        private static DependencyCondition ParseComparison(PropertyReader reader, SettingDefinitions definitions)
        {
            SettingDefinition source = FindDefinition(reader.RequiredString("key"), definitions);
            var conditions = new List<DependencyCondition>(1);
            foreach (KeyValuePair<ComparisonOperator, string> comparison in ComparisonNames)
            {
                if (reader.Contains(comparison.Value))
                {
                    conditions.Add(new ComparisonCondition(
                        source, comparison.Key, reader.OptionalValue(comparison.Value)));
                }
            }
            if (reader.Contains("checked"))
            {
                conditions.Add(new CheckedCondition(source, reader.OptionalBoolean("checked")));
            }
            if (conditions.Count == 0)
            {
                throw new ArgumentException(string.Format("「{0}」と比べる値が指定されていません。", source.Key));
            }
            return conditions.Count == 1
                ? conditions[0]
                : new CompositeCondition(ConditionCombination.All, conditions);
        }

        private static SettingDefinition FindDefinition(string key, SettingDefinitions definitions)
        {
            SettingDefinition definition = definitions.Find(key.Trim());
            if (definition == null)
            {
                throw new ArgumentException(string.Format("キー「{0}」の設定は定義されていません。", key));
            }
            return definition;
        }
    }
}
