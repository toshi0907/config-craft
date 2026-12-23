using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 依存関係ファイル（JSON）を読み込みます。
    /// </summary>
    public static class DependencyFile
    {
        // 不正なバイト列は文字化けさせず例外にする。
        private static readonly Encoding FileEncoding = new UTF8Encoding(false, true);

        /// <summary>UTF-8 のファイルを読み込みます。BOM の有無は問いません。</summary>
        /// <exception cref="DecoderFallbackException">UTF-8 として読み込めません。</exception>
        /// <exception cref="DependencyException">依存関係に誤りがあります。</exception>
        public static DependencyRuleSet Load(string path, SettingDefinitions definitions)
        {
            return Parse(File.ReadAllText(path, FileEncoding), definitions);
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

            try
            {
                PropertyReader reader = PropertyReader.Parse(json);
                object[] items = reader.RequiredArray("dependencies");
                reader.RejectUnread();
                List<DependencyRule> rules = items
                    .Select((item, index) => AtItem(index, () => ParseRule(new PropertyReader(item), definitions)))
                    .ToList();
                for (int i = 0; i < rules.Count; i++)
                {
                    DependencyRule rule = rules[i];
                    AtItem(i, () => CheckAssignedValue(rule, rules, definitions));
                }
                return new DependencyRuleSet(rules);
            }
            catch (ArgumentException ex)
            {
                throw new DependencyException(ex.Message, ex);
            }
        }

        /// <summary>誤りの理由に、何番目の依存関係かを付けます。</summary>
        private static T AtItem<T>(int index, Func<T> action)
        {
            try
            {
                return action();
            }
            catch (ArgumentException ex)
            {
                throw new DependencyException(string.Format("{0}番目の依存関係: {1}", index + 1, ex.Message), ex);
            }
        }

        private static DependencyRule ParseRule(PropertyReader reader, SettingDefinitions definitions)
        {
            SettingDefinition target = FindDefinition(reader.RequiredString("target"), definitions);
            DependencyCondition condition = ParseCondition(reader.RequiredObject("when"), definitions);
            var rule = new DependencyRule(
                target.Key,
                condition,
                reader.OptionalBoolean("disable"),
                reader.OptionalBoolean("require"),
                ParseDefinition(reader, target),
                reader.OptionalValue("value"));
            reader.RejectUnread();
            if (!rule.Disables && !rule.Requires && rule.Definition == null && rule.AssignedValue == null)
            {
                throw new ArgumentException("対象をどう変えるかが指定されていません。");
            }
            return rule;
        }

        // 種類に合わない「options」「min」「max」は読まずに残し、RejectUnread で誤りとして通知する。
        private static SettingDefinition ParseDefinition(PropertyReader reader, SettingDefinition target)
        {
            if (target is ChoiceDefinition && reader.Contains("options"))
            {
                return new ChoiceDefinition(target.Key, reader.RequiredStringArray("options"));
            }
            var number = target as NumberDefinition;
            if (number != null && (reader.Contains("min") || reader.Contains("max")))
            {
                return new NumberDefinition(
                    number.Key,
                    reader.OptionalNumber("min") ?? number.Minimum,
                    reader.OptionalNumber("max") ?? number.Maximum,
                    number.Step,
                    number.DecimalPlaces);
            }
            return null;
        }

        private static DependencyCondition ParseCondition(PropertyReader reader, SettingDefinitions definitions)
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
            var comparisons = new Dictionary<string, ComparisonOperator>
            {
                { "equals", ComparisonOperator.Equal },
                { "notEquals", ComparisonOperator.NotEqual },
                { "min", ComparisonOperator.AtLeast },
                { "max", ComparisonOperator.AtMost }
            };
            List<DependencyCondition> conditions = comparisons
                .Where(c => reader.Contains(c.Key))
                .Select(c => new ComparisonCondition(source, c.Value, reader.OptionalValue(c.Key)))
                .ToList<DependencyCondition>();
            if (conditions.Count == 0)
            {
                throw new ArgumentException(string.Format("「{0}」と比べる値が指定されていません。", source.Key));
            }
            return conditions.Count == 1
                ? conditions[0]
                : new CompositeCondition(ConditionCombination.All, conditions);
        }

        // 選択肢や範囲は依存関係で変わるため、対象がとり得る定義のどれかに合えばよいものとする。
        private static bool CheckAssignedValue(
            DependencyRule rule, IEnumerable<DependencyRule> rules, SettingDefinitions definitions)
        {
            if (rule.AssignedValue == null)
            {
                return true;
            }
            SettingDefinition definition = rule.Definition ?? definitions.Find(rule.TargetKey);
            string error = definition.Validate(rule.AssignedValue);
            bool isValid = error == null
                || definitions.Find(rule.TargetKey).Validate(rule.AssignedValue) == null
                || rules.Any(r => r.TargetKey == rule.TargetKey
                    && r.Definition != null
                    && r.Definition.Validate(rule.AssignedValue) == null);
            if (!isValid)
            {
                throw new ArgumentException("自動設定する値: " + error);
            }
            return true;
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
