using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft.Dependencies
{
    /// <summary>編集中の依存関係ファイル全体を表します。並び順は優先順位を兼ね、先にあるものを優先します。</summary>
    public sealed class DependencyDraft
    {
        private readonly List<DependencyRuleDraft> _rules = new List<DependencyRuleDraft>();

        /// <summary>依存関係が1つもないものを作成します。</summary>
        /// <param name="definitions">依存関係の対象と条件に使う設定の定義。</param>
        public DependencyDraft(SettingDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            Definitions = definitions;
            Rules = _rules.AsReadOnly();
        }

        /// <summary>依存関係の対象と条件に使う設定の定義。</summary>
        public SettingDefinitions Definitions { get; private set; }

        /// <summary>すべての依存関係。ファイルに書く順序で並びます。</summary>
        public ReadOnlyCollection<DependencyRuleDraft> Rules { get; private set; }

        /// <summary>
        /// 編集を始めた時か、最後に保存した時の、依存関係ファイルの内容。ファイルがなければ null。
        /// 編集している間に、ほかで変えられたかどうかを確かめるために使います。
        /// </summary>
        internal string SourceJson { get; set; }

        /// <summary>依存関係ファイルの JSON の文字列から作成します。</summary>
        /// <exception cref="DependencyException">依存関係に誤りがあります。</exception>
        public static DependencyDraft Parse(string json, SettingDefinitions definitions)
        {
            if (json == null)
            {
                throw new ArgumentNullException("json");
            }
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            // 誤りがないことを先に確かめるため、以後は型や必須の項目の誤りは起こらない。
            object root = null;
            DependencyFile.Read(() => root = PropertyReader.ParseObject(json), definitions);
            var draft = new DependencyDraft(definitions) { SourceJson = json };
            draft._rules.AddRange(new PropertyReader(root).RequiredArray("dependencies").Select(ReadRule));
            return draft;
        }

        /// <summary>条件を1つ持つ依存関係を追加します。対象と、条件の設定は選ばれていません。</summary>
        /// <param name="previous">この依存関係のすぐ後ろに追加します。null なら末尾に追加します。</param>
        public DependencyRuleDraft AddRule(DependencyRuleDraft previous)
        {
            var rule = new DependencyRuleDraft();
            AddCondition(rule.Condition, null);
            _rules.Insert(previous == null ? _rules.Count : _rules.IndexOf(previous) + 1, rule);
            return rule;
        }

        /// <summary>条件を追加します。</summary>
        /// <param name="parent">追加する条件を含める条件。</param>
        /// <param name="previous">この条件のすぐ後ろに追加します。null なら末尾に追加します。</param>
        public ConditionDraft AddCondition(ConditionDraft parent, ConditionDraft previous)
        {
            var condition = new ConditionDraft(ConditionKind.Comparison);
            parent.Insert(previous == null ? parent.Items.Count : parent.Items.IndexOf(previous) + 1, condition);
            return condition;
        }

        public void Remove(DependencyRuleDraft rule)
        {
            _rules.Remove(rule);
        }

        /// <summary>条件を、その中の条件も含めて削除します。</summary>
        public void Remove(ConditionDraft condition)
        {
            condition.Parent.Items.Remove(condition);
        }

        /// <summary>1つ前か後ろへ動かします。端にあれば何もしません。</summary>
        /// <returns>動かせば true。</returns>
        public bool Move(DependencyRuleDraft rule, bool forward)
        {
            return Move(_rules, rule, forward);
        }

        /// <summary>同じ条件の中で、1つ前か後ろへ動かします。端にあれば何もしません。</summary>
        /// <returns>動かせば true。</returns>
        public bool Move(ConditionDraft condition, bool forward)
        {
            return Move(condition.Parent.Items, condition, forward);
        }

        /// <summary>
        /// 依存関係ファイルに書く JSON の文字列を作成します。対象の種類に合わない効果は書きません。
        /// </summary>
        /// <exception cref="DefinitionDraftException">内容に誤りがあります。</exception>
        public string ToJson()
        {
            DependencyRuleSet ruleSet;
            return ToJson(out ruleSet);
        }

        /// <param name="ruleSet">作成した JSON の文字列と同じ内容の依存関係。</param>
        internal string ToJson(out DependencyRuleSet ruleSet)
        {
            List<KeyValuePair<Dictionary<string, object>, DependencyRule>> items =
                LargeList.Convert(_rules, CreateRule);
            try
            {
                ruleSet = new DependencyRuleSet(Definitions, items.Select(i => i.Value));
            }
            catch (DependencyRuleException ex)
            {
                throw new DefinitionDraftException(_rules[ex.RuleIndex], ex.Message, ex);
            }
            return JsonText.WriteFile(new Dictionary<string, object> { { "dependencies", items.Select(i => i.Key) } });
        }

        private static bool Move<T>(List<T> items, T item, bool forward)
        {
            int index = items.IndexOf(item);
            int target = index + (forward ? 1 : -1);
            if (target < 0 || target >= items.Count)
            {
                return false;
            }
            items.RemoveAt(index);
            items.Insert(target, item);
            return true;
        }

        private static DependencyRuleDraft ReadRule(object item)
        {
            var reader = new PropertyReader(item);
            var rule = new DependencyRuleDraft
            {
                TargetKey = reader.RequiredString("target").Trim(),
                Disables = reader.OptionalBoolean("disable"),
                Requires = reader.OptionalBoolean("require"),
                HasOptions = reader.Contains("options"),
                Minimum = ToText(reader.OptionalNumber("min")),
                Maximum = ToText(reader.OptionalNumber("max")),
                HasAssignedValue = reader.Contains("value"),
                AssignedValue = reader.OptionalValue("value") ?? string.Empty,
                HasAssignedChecked = reader.Contains("checked"),
                AssignedChecked = reader.OptionalBoolean("checked", true)
            };
            if (rule.HasOptions)
            {
                rule.Options = SettingDraft.JoinOptions(
                    reader.RequiredStringArray("options").Select(o => EntryLine.NormalizeValue(o)).ToArray());
            }

            PropertyReader condition = reader.RequiredObject("when");
            if (condition.Contains("all") || condition.Contains("any"))
            {
                ReadGroup(condition, rule.Condition);
            }
            else
            {
                ReadCondition(condition, rule.Condition);
            }
            return rule;
        }

        private static void ReadGroup(PropertyReader reader, ConditionDraft group)
        {
            group.Kind = reader.Contains("all") ? ConditionKind.All : ConditionKind.Any;
            foreach (object item in reader.RequiredArray(group.Kind == ConditionKind.All ? "all" : "any"))
            {
                ReadCondition(new PropertyReader(item), group);
            }
        }

        /// <summary>条件を読み取り、parent の末尾に加えます。</summary>
        private static void ReadCondition(PropertyReader reader, ConditionDraft parent)
        {
            if (reader.Contains("all") || reader.Contains("any"))
            {
                var group = new ConditionDraft(ConditionKind.All);
                parent.Insert(parent.Items.Count, group);
                ReadGroup(reader, group);
                return;
            }

            string key = reader.RequiredString("key").Trim();
            List<ConditionDraft> comparisons = DependencyFile.ComparisonNames
                .Where(c => reader.Contains(c.Value))
                .Select(c => new ConditionDraft(ConditionKind.Comparison)
                {
                    Key = key,
                    Comparison = c.Key,
                    Value = reader.OptionalValue(c.Value)
                })
                .ToList();
            if (reader.Contains("checked"))
            {
                comparisons.Add(new ConditionDraft(ConditionKind.Checked)
                {
                    Key = key, IsChecked = reader.OptionalBoolean("checked")
                });
            }
            // 1つにまとめて書かれた「min」と「max」などは、すべて満たす条件として分ける。
            if (comparisons.Count > 1 && parent.Kind != ConditionKind.All)
            {
                var group = new ConditionDraft(ConditionKind.All);
                parent.Insert(parent.Items.Count, group);
                parent = group;
            }
            foreach (ConditionDraft comparison in comparisons)
            {
                parent.Insert(parent.Items.Count, comparison);
            }
        }

        /// <summary>
        /// 1つの依存関係を、JSON に書く形にします。ほかの依存関係との関係は検査しません。
        /// 読み込んだ時と同じ依存関係も作成し、一緒に返します。
        /// </summary>
        private KeyValuePair<Dictionary<string, object>, DependencyRule> CreateRule(DependencyRuleDraft rule, int index)
        {
            try
            {
                SettingDefinition target = rule.TargetKey == null ? null : Definitions.Find(rule.TargetKey);
                if (target == null)
                {
                    throw new ArgumentException("対象の設定を選んでください。");
                }
                var properties = new Dictionary<string, object>
                {
                    { "target", target.Key },
                    // 条件が1つだけなら、組み合わせずにそのまま書く。
                    { "when", CreateConditionProperties(
                        rule.Condition.Children.Count == 1 ? rule.Condition.Children[0] : rule.Condition) }
                };
                if (rule.Disables)
                {
                    properties.Add("disable", true);
                }
                if (rule.Requires && !(target is FixedDefinition))
                {
                    properties.Add("require", true);
                }
                if (rule.HasOptions && target is ChoiceDefinition)
                {
                    properties.Add("options", SettingDraft.SplitOptions(rule.Options).ToArray<object>());
                }
                if (target is NumberDefinition)
                {
                    AddNumber(properties, "min", SettingDraft.ParseNumber("最小値", rule.Minimum));
                    AddNumber(properties, "max", SettingDraft.ParseNumber("最大値", rule.Maximum));
                }
                if (rule.HasAssignedValue)
                {
                    properties.Add("value", CreateValue(target, rule.AssignedValue));
                }
                if (rule.HasAssignedChecked && !(target is FixedDefinition))
                {
                    properties.Add("checked", rule.AssignedChecked);
                }
                return new KeyValuePair<Dictionary<string, object>, DependencyRule>(
                    properties, DependencyFile.ParseRule(new PropertyReader(properties), Definitions));
            }
            catch (DefinitionDraftException ex)
            {
                // 一番外側の条件は、依存関係の一部として表示する。
                throw CreateException(ex.Item == rule.Condition ? rule : ex.Item, index, ex);
            }
            catch (ArgumentException ex)
            {
                throw CreateException(rule, index, ex);
            }
        }

        private static DefinitionDraftException CreateException(object item, int index, Exception ex)
        {
            return new DefinitionDraftException(
                item, string.Format("{0}番目の依存関係: {1}", index + 1, ex.Message), ex);
        }

        private Dictionary<string, object> CreateConditionProperties(ConditionDraft condition)
        {
            if (condition.IsGroup)
            {
                if (condition.Children.Count == 0)
                {
                    throw new DefinitionDraftException(condition, "条件がありません。条件を追加してください。");
                }
                return new Dictionary<string, object>
                {
                    {
                        condition.Kind == ConditionKind.All ? "all" : "any",
                        condition.Children.Select(CreateConditionProperties).ToArray<object>()
                    }
                };
            }

            SettingDefinition definition = condition.Key == null ? null : Definitions.Find(condition.Key);
            if (definition == null)
            {
                throw new DefinitionDraftException(condition, "条件に使う設定を選んでください。");
            }
            var properties = new Dictionary<string, object> { { "key", definition.Key } };
            if (condition.Kind == ConditionKind.Checked)
            {
                properties.Add("checked", condition.IsChecked);
            }
            else
            {
                properties.Add(
                    DependencyFile.ComparisonNames[condition.Comparison], CreateValue(definition, condition.Value));
            }
            try
            {
                DependencyFile.ParseCondition(new PropertyReader(properties), Definitions);
            }
            catch (ArgumentException ex)
            {
                throw new DefinitionDraftException(condition, ex.Message, ex);
            }
            return properties;
        }

        private static void AddNumber(Dictionary<string, object> properties, string name, decimal? number)
        {
            if (number != null)
            {
                properties.Add(name, number.Value);
            }
        }

        private static object CreateValue(SettingDefinition definition, string value)
        {
            value = value.Trim();
            return definition is TextDefinition || definition is ChoiceDefinition ? value : JsonText.ToNumberIfSame(value);
        }

        private static string ToText(decimal? number)
        {
            return number == null ? string.Empty : number.Value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
