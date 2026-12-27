using System;
using System.Linq;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class DependencyDraftTests
    {
        private static readonly SettingDefinitions Definitions = new SettingDefinitions(new SettingDefinition[]
        {
            new FlagDefinition("debug"),
            new NumberDefinition("port", 1, 65535),
            new TextDefinition("host"),
            new ChoiceDefinition("mode", new[] { "fast", "safe", "" }),
            new FixedDefinition("opt", "123")
        });

        [TestMethod]
        public void 編集しなければ同じ内容のJSONになる()
        {
            string json = CreateJson(
                @"{ ""target"": ""host"", ""when"": { ""key"": ""debug"", ""equals"": 1 }, ""disable"": true, ""require"": true }",
                @"{ ""target"": ""mode"", ""when"": { ""key"": ""host"", ""notEquals"": ""007"" }, ""options"": [""fast"", """"], ""value"": """" }",
                @"{ ""target"": ""port"", ""when"": { ""any"": [{ ""key"": ""opt=123"", ""equals"": 0 }, { ""all"": [{ ""key"": ""debug"", ""equals"": 1 }, { ""key"": ""mode"", ""equals"": ""safe"" }] }] }, ""max"": 100, ""value"": ""007"" }",
                @"{ ""target"": ""opt=123"", ""when"": { ""all"": [{ ""key"": ""port"", ""min"": 10 }, { ""key"": ""port"", ""max"": 20 }] }, ""value"": 1 }");
            Assert.AreEqual(json, DependencyDraft.Parse(json, Definitions).ToJson());
        }

        [TestMethod]
        public void まとめて書かれた比べ方は分けて同じ意味で書く()
        {
            const string Range = @"{ ""key"": ""port"", ""min"": 10, ""max"": 20 }";
            const string Split = @"{ ""all"": [{ ""key"": ""port"", ""min"": 10 }, { ""key"": ""port"", ""max"": 20 }] }";
            const string Debug = @"{ ""key"": ""debug"", ""equals"": 1 }";
            const string Format = @"{{ ""target"": ""host"", ""when"": {0}, ""disable"": true }}";

            Assert.AreEqual(
                CreateJson(string.Format(Format, Split)), Rewrite(CreateJson(string.Format(Format, Range))));
            Assert.AreEqual(
                CreateJson(string.Format(Format, @"{ ""any"": [" + Split + ", " + Debug + "] }")),
                Rewrite(CreateJson(string.Format(Format, @"{ ""any"": [" + Range + ", " + Debug + "] }"))));
            Assert.AreEqual(
                CreateJson(string.Format(Format, Split)),
                Rewrite(CreateJson(string.Format(Format, @"{ ""any"": [" + Range + "] }"))));
        }

        [TestMethod]
        public void 依存関係と条件を追加して並べ替えて削除できる()
        {
            var draft = new DependencyDraft(Definitions);
            DependencyRuleDraft first = draft.AddRule(null);
            DependencyRuleDraft last = draft.AddRule(null);
            DependencyRuleDraft middle = draft.AddRule(first);
            CollectionAssert.AreEqual(new[] { first, middle, last }, draft.Rules);
            Assert.IsFalse(draft.Move(first, false));
            Assert.IsTrue(draft.Move(first, true));
            Assert.IsFalse(draft.Move(last, true));
            CollectionAssert.AreEqual(new[] { middle, first, last }, draft.Rules);
            draft.Remove(middle);
            draft.Remove(last);

            ConditionDraft a = first.Condition.Children.Single();
            ConditionDraft c = draft.AddCondition(first.Condition, null);
            ConditionDraft b = draft.AddCondition(first.Condition, a);
            CollectionAssert.AreEqual(new[] { a, b, c }, first.Condition.Children);
            Assert.IsTrue(draft.Move(c, false));
            CollectionAssert.AreEqual(new[] { a, c, b }, first.Condition.Children);
            draft.Remove(c);
            draft.Remove(b);

            first.TargetKey = "port";
            first.Minimum = " 10 ";
            a.Key = "mode";
            a.Value = " safe ";
            Assert.AreEqual(
                CreateJson(@"{ ""target"": ""port"", ""when"": { ""key"": ""mode"", ""equals"": ""safe"" }, ""min"": 10 }"),
                draft.ToJson());
        }

        [TestMethod]
        public void 対象の種類に合わない効果は書かない()
        {
            var draft = new DependencyDraft(Definitions);
            DependencyRuleDraft rule = AddRule(draft, "opt=123");
            rule.Disables = true;
            rule.Requires = true;
            rule.HasOptions = true;
            rule.Options = "fast";
            rule.Minimum = "数字ではない";
            Assert.AreEqual(
                CreateJson(@"{ ""target"": ""opt=123"", ""when"": { ""key"": ""debug"", ""equals"": 1 }, ""disable"": true }"),
                draft.ToJson());

            // 対象を変えれば、保持していた内容を使う。
            rule.TargetKey = "mode";
            Assert.AreEqual(
                CreateJson(@"{ ""target"": ""mode"", ""when"": { ""key"": ""debug"", ""equals"": 1 }, ""disable"": true, ""require"": true, ""options"": [""fast""] }"),
                draft.ToJson());
        }

        [TestMethod]
        public void 誤りのある依存関係と理由を通知する()
        {
            AssertRuleError("対象の設定を選んでください", r => r.TargetKey = null);
            AssertRuleError("対象をどう変えるか", r => r.Disables = false);
            AssertRuleError("その設定自身は使えません", r => r.TargetKey = "debug");
            AssertRuleError("最小値: 数字ではない", r => { r.TargetKey = "port"; r.Minimum = "x"; });
            AssertRuleError("最小値が最大値を超えています", r => { r.TargetKey = "port"; r.Minimum = "5"; r.Maximum = "4"; });
            AssertRuleError("自動設定する値", r => { r.TargetKey = "port"; r.HasAssignedValue = true; r.AssignedValue = "0"; });
        }

        [TestMethod]
        public void 誤りのある条件と理由を通知する()
        {
            AssertConditionError("条件に使う設定を選んでください", c => c.Key = null);
            AssertConditionError("0 か 1", c => c.Value = "2");
            AssertConditionError("大小を比べられません", c => c.Comparison = ComparisonOperator.AtLeast);
            AssertConditionError("条件がありません", c => c.Kind = ConditionKind.Any);
        }

        [TestMethod]
        public void 設定ファイルに書けない文字を含む値を通知する()
        {
            foreach (string value in new[] { "a,b", "#" })
            {
                AssertRuleError(
                    "自動設定する値に「,」と「#」は使えません。",
                    r =>
                    {
                        r.HasAssignedValue = true;
                        r.AssignedValue = value;
                    });
                AssertRuleError(
                    "選択肢に「,」と「#」は使えません。",
                    r =>
                    {
                        r.TargetKey = "mode";
                        r.HasOptions = true;
                        r.Options = "fast\r\n" + value;
                    });
                AssertConditionError(
                    "比べる値に「,」と「#」は使えません。",
                    c =>
                    {
                        c.Key = "mode";
                        c.Value = value;
                    });
            }
        }

        [TestMethod]
        public void 条件をすべて削除した依存関係を通知する()
        {
            var draft = new DependencyDraft(Definitions);
            DependencyRuleDraft rule = AddRule(draft, "host");
            draft.Remove(rule.Condition.Children[0]);
            Assert.AreSame(rule, AssertError(draft, "1番目の依存関係: 条件がありません").Item);
        }

        [TestMethod]
        public void 循環する無効の依存関係を通知する()
        {
            var draft = new DependencyDraft(Definitions);
            AddRule(draft, "port").Minimum = "1";
            DependencyRuleDraft rule = AddRule(draft, "host");
            rule.Disables = true;
            rule.Condition.Children[0].Key = "mode";
            DependencyRuleDraft other = AddRule(draft, "mode");
            other.Disables = true;
            other.Condition.Children[0].Key = "host";
            Assert.AreSame(rule, AssertError(draft, "循環しています").Item);
        }

        [TestMethod]
        public void 循環に含まれる依存関係を通知する()
        {
            var draft = new DependencyDraft(Definitions);
            string[,] rules = { { "port", "debug" }, { "host", "debug" }, { "port", "host" }, { "host", "port" } };
            for (int i = 0; i < rules.GetLength(0); i++)
            {
                DependencyRuleDraft rule = AddRule(draft, rules[i, 0]);
                rule.Disables = true;
                rule.Condition.Children[0].Key = rules[i, 1];
            }
            object item = AssertError(draft, "循環しています").Item;
            CollectionAssert.Contains(draft.Rules.Skip(2).ToArray(), item);
        }

        [TestMethod]
        public void 選択肢の前後の改行は読み込む時と同じく無視する()
        {
            const string Format =
                @"{{ ""target"": ""mode"", ""when"": {{ ""key"": ""debug"", ""equals"": 1 }}, ""options"": [{0}] }}";
            Assert.AreEqual(
                CreateJson(string.Format(Format, @"""fast"", """"")),
                Rewrite(CreateJson(string.Format(Format, @"""\nfast"", ""\n\n"""))));
        }

        private static string Rewrite(string json)
        {
            return DependencyDraft.Parse(json, Definitions).ToJson();
        }

        private static string CreateJson(params string[] rules)
        {
            return "{\r\n  \"dependencies\": [\r\n"
                + string.Join(",\r\n", rules.Select(r => "    " + r)) + "\r\n  ]\r\n}\r\n";
        }

        /// <summary>debug が 1 であることを条件とする依存関係を加えます。</summary>
        private static DependencyRuleDraft AddRule(DependencyDraft draft, string target)
        {
            DependencyRuleDraft rule = draft.AddRule(null);
            rule.TargetKey = target;
            rule.Condition.Children[0].Key = "debug";
            rule.Condition.Children[0].Value = "1";
            return rule;
        }

        private static void AssertRuleError(string message, Action<DependencyRuleDraft> edit)
        {
            var draft = new DependencyDraft(Definitions);
            AddRule(draft, "host").Disables = true;
            DependencyRuleDraft rule = AddRule(draft, "host");
            rule.Disables = true;
            edit(rule);
            DefinitionDraftException error = AssertError(draft, message);
            StringAssert.StartsWith(error.Message, "2番目の依存関係: ");
            Assert.AreSame(rule, error.Item);
        }

        private static void AssertConditionError(string message, Action<ConditionDraft> edit)
        {
            var draft = new DependencyDraft(Definitions);
            DependencyRuleDraft rule = AddRule(draft, "host");
            rule.Disables = true;
            edit(rule.Condition.Children[0]);
            Assert.AreSame(rule.Condition.Children[0], AssertError(draft, message).Item);
        }

        private static DefinitionDraftException AssertError(DependencyDraft draft, string message)
        {
            try
            {
                draft.ToJson();
            }
            catch (DefinitionDraftException ex)
            {
                StringAssert.Contains(ex.Message, message);
                return ex;
            }
            Assert.Fail("例外が発生しませんでした。");
            return null;
        }
    }
}
