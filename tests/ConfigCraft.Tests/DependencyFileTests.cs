using System;
using System.IO;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class DependencyFileTests
    {
        private static readonly SettingDefinitions Definitions = new SettingDefinitions(new SettingDefinition[]
        {
            new FlagDefinition("tls"),
            new NumberDefinition("level", 0, 10, 0.5m, 1),
            new TextDefinition("host"),
            new ChoiceDefinition("mode", new[] { "fast", "safe" })
        });

        [TestMethod]
        public void すべての効果を読み込める()
        {
            var evaluator = CreateEvaluator(
                "tls=0,",
                @"{""target"":""host"",""when"":{""key"":""tls"",""equals"":1},""disable"":true},
                  {""target"":""level"",""when"":{""key"":""tls"",""equals"":""1""},""max"":5,""require"":true,""value"":2.5},
                  {""target"":""mode"",""when"":{""key"":""tls"",""equals"":""1""},""options"":[""off""],""value"":""off""}");

            evaluator.SetValue("tls", "1");

            Assert.IsFalse(evaluator.GetState("host").IsEnabled);
            SettingState level = evaluator.GetState("level");
            Assert.IsTrue(level.IsRequired);
            Assert.AreEqual(0m, ((NumberDefinition)level.Definition).Minimum);
            Assert.AreEqual(5m, ((NumberDefinition)level.Definition).Maximum);
            Assert.AreEqual(0.5m, ((NumberDefinition)level.Definition).Step);
            Assert.AreEqual("2.5", evaluator.GetValue("level"));
            Assert.AreEqual("off", evaluator.GetValue("mode"));
            Assert.IsTrue(evaluator.CanSave);
        }

        [TestMethod]
        public void 範囲や選択肢が変わっても表示名と説明を維持する()
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new FlagDefinition("tls"),
                new NumberDefinition("level", 0, 10, label: "段階", description: "圧縮の強さ"),
                new ChoiceDefinition("mode", new[] { "fast", "safe" }, "動作", "動き方")
            });
            DependencyRuleSet ruleSet = DependencyFile.Parse(
                @"{""dependencies"":[
                    {""target"":""level"",""when"":{""key"":""tls"",""equals"":1},""max"":5},
                    {""target"":""mode"",""when"":{""key"":""tls"",""equals"":1},""options"":[""safe""]}]}",
                definitions);
            var evaluator = new DependencyEvaluator(ruleSet, ConfigDocument.Parse("tls=1,"));

            var level = (NumberDefinition)evaluator.GetState("level").Definition;
            Assert.AreEqual(5m, level.Maximum);
            Assert.AreEqual("段階", level.Label);
            Assert.AreEqual("圧縮の強さ", level.Description);
            var mode = (ChoiceDefinition)evaluator.GetState("mode").Definition;
            CollectionAssert.AreEqual(new[] { "safe" }, mode.Options);
            Assert.AreEqual("動作", mode.Label);
            Assert.AreEqual("動き方", mode.Description);
        }

        [TestMethod]
        public void 範囲や選択肢が変わって合わなくなっても初期値を維持する()
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new FlagDefinition("debug"),
                new NumberDefinition("level", 0, 10, initialValue: "8"),
                new ChoiceDefinition("mode", new[] { "x", "y" }, initialValue: "y")
            });

            DependencyRuleSet ruleSet = DependencyFile.Parse(@"{ ""dependencies"": [
                { ""target"": ""level"", ""when"": { ""key"": ""debug"", ""equals"": 0 }, ""max"": 5 },
                { ""target"": ""mode"", ""when"": { ""key"": ""debug"", ""equals"": 0 }, ""options"": [""x""] }
            ] }", definitions);
            var evaluator = new DependencyEvaluator(ruleSet, ConfigDocument.Parse(""));

            Assert.AreEqual("8", ruleSet.Rules[0].Definition.InitialValue);
            Assert.AreEqual("y", ruleSet.Rules[1].Definition.InitialValue);
            Assert.AreEqual("8", evaluator.GetValue("level"));
            Assert.AreEqual("y", evaluator.GetValue("mode"));
            Assert.IsNotNull(evaluator.GetState("level").Error);
            Assert.IsNotNull(evaluator.GetState("mode").Error);
        }

        [TestMethod]
        public void 範囲や選択肢が変わっても定義で必須にした設定は必須のままになる()
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new FlagDefinition("tls"),
                new NumberDefinition("level", 0, 10, isRequired: true),
                new ChoiceDefinition("mode", new[] { "fast", "safe" }, isRequired: true)
            });
            DependencyRuleSet ruleSet = DependencyFile.Parse(
                @"{""dependencies"":[
                    {""target"":""level"",""when"":{""key"":""tls"",""equals"":1},""max"":5},
                    {""target"":""mode"",""when"":{""key"":""tls"",""equals"":1},""options"":[""safe""]}]}",
                definitions);
            var evaluator = new DependencyEvaluator(
                ruleSet, ConfigDocument.Parse("tls=1,\nlevel=,\nmode=,"));

            foreach (string key in new[] { "level", "mode" })
            {
                SettingState state = evaluator.GetState(key);
                Assert.AreNotSame(definitions.Find(key), state.Definition, key);
                Assert.IsTrue(state.Definition.IsRequired, key);
                Assert.IsTrue(state.IsRequired, key);
                Assert.IsNotNull(state.Error, key);
            }
        }

        [TestMethod]
        public void 条件を組み合わせて読み込める()
        {
            var evaluator = CreateEvaluator(
                "level=3,\nmode=fast,\ntls=0,",
                @"{""target"":""host"",""disable"":true,""when"":{""any"":[
                    {""key"":""mode"",""notEquals"":""fast""},
                    {""all"":[{""key"":""tls"",""equals"":1},{""key"":""level"",""min"":2,""max"":4}]}]}}");
            Assert.IsTrue(evaluator.GetState("host").IsEnabled);

            evaluator.SetValue("tls", "1");
            Assert.IsFalse(evaluator.GetState("host").IsEnabled);

            evaluator.SetValue("level", "5");
            Assert.IsTrue(evaluator.GetState("host").IsEnabled);

            evaluator.SetValue("mode", "safe");
            Assert.IsFalse(evaluator.GetState("host").IsEnabled);
        }

        [TestMethod]
        public void ファイルから読み込める()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path, @"{""dependencies"":[]}");
                Assert.AreEqual(0, DependencyFile.Load(path, Definitions).Rules.Count);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void 誤りを通知する()
        {
            AssertError("{");
            AssertError("{}");
            AssertError(@"{""dependencies"":""\uZZZZ""}");
            AssertError(@"{""dependencies"":[],""other"":1}");
            AssertError(@"{""dependencies"":[1]}");

            const string when = @"""when"":{""key"":""tls"",""equals"":1}";
            AssertItemError(when + @",""disable"":true");
            AssertItemError(@"""target"":""host"",""disable"":true");
            AssertItemError(@"""target"":""none"",""disable"":true," + when);
            AssertItemError(@"""target"":""host""," + when);
            AssertItemError(@"""target"":""host"",""disable"":false," + when);
            AssertItemError(@"""target"":""host"",""disable"":""true""," + when);
            AssertItemError(@"""target"":""tls"",""disable"":true," + when);
            AssertItemError(@"""target"":""host"",""options"":[""a""]," + when);
            AssertItemError(@"""target"":""mode"",""max"":1," + when);
            AssertItemError(@"""target"":""mode"",""options"":[]," + when);
            AssertItemError(@"""target"":""level"",""min"":11," + when);
            AssertItemError(@"""target"":""level"",""value"":11," + when);
            AssertItemError(@"""target"":""mode"",""value"":""none""," + when);
            AssertItemError(@"""target"":""host"",""value"":null," + when);

            AssertConditionError(@"""key"":""none"",""equals"":1");
            AssertConditionError(@"""key"":""tls""");
            AssertConditionError(@"""key"":""tls"",""equals"":true");
            AssertConditionError(@"""key"":""tls"",""min"":1");
            AssertConditionError(@"""key"":""level"",""equals"":""x""");
            AssertConditionError(@"""key"":""level"",""equals"":""1.00000000000000000000000000001""");
            AssertConditionError(@"""key"":""tls"",""equals"":1,""other"":1");
            AssertConditionError(@"""all"":[]");
            AssertConditionError(@"""all"":[{""key"":""tls"",""equals"":1}],""any"":[]");
        }

        [TestMethod]
        public void 誤りのある依存関係の番号を示す()
        {
            const string valid = @"{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}}";

            StringAssert.StartsWith(
                AssertError(@"{""dependencies"":[" + valid + @",{""target"":""none""}]}"), "2番目の依存関係:");
        }

        [TestMethod]
        public void 正確に表せない桁数の数値を誤りとして通知する()
        {
            const string item = @"{{""dependencies"":[{{""target"":""host"",""value"":{0},
                ""when"":{{""key"":""level"",""equals"":{1}}}}}]}}";
            const string longNumber = "1.00000000000000000000000000001";

            StringAssert.Contains(AssertError(string.Format(item, "0", longNumber)), "2行目の数値は桁数が多すぎます。");
            foreach (string newLine in new[] { "\n", "\r\n", "\r" })
            {
                StringAssert.Contains(
                    AssertError("{" + newLine + "\"dependencies\":" + newLine + longNumber + "}"), "3行目の数値は");
            }
            // 文字列の中の数字は対象にしない。
            DependencyFile.Parse(string.Format(item, @"""\""" + longNumber + @"""", "-1.50"), Definitions);
        }

        [TestMethod]
        public void 循環する無効化を誤りとして通知する()
        {
            StringAssert.Contains(
                AssertError(@"{""dependencies"":[
                    {""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}},
                    {""target"":""tls"",""disable"":true,""when"":{""key"":""host"",""equals"":""a""}}]}"),
                "host → tls → host");
        }

        [TestMethod]
        public void 設定ファイルに書けない文字を含む値を拒否する()
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new TextDefinition("a"), new ChoiceDefinition("b", new[] { "x" }), new FixedDefinition("c", "1")
            });
            const string When = @"""when"":{""key"":""c=1"",""equals"":1}";
            foreach (string value in new[] { "x,y", "#x" })
            {
                foreach (string rule in new[]
                {
                    @"""target"":""a"",""value"":""" + value + @"""," + When,
                    @"""target"":""b"",""options"":[""x"",""" + value + @"""]," + When,
                    @"""target"":""b"",""disable"":true,""when"":{""key"":""a"",""equals"":""" + value + @"""}",
                    @"""target"":""b"",""disable"":true,""when"":{""key"":""a"",""notEquals"":""" + value + @"""}"
                })
                {
                    try
                    {
                        DependencyFile.Parse(@"{""dependencies"":[{" + rule + "}]}", definitions);
                    }
                    catch (DependencyException ex)
                    {
                        StringAssert.Contains(ex.Message, "「,」と「#」は使えません。");
                        continue;
                    }
                    Assert.Fail(rule);
                }
            }
        }

        private static DependencyEvaluator CreateEvaluator(string config, string items)
        {
            return new DependencyEvaluator(
                DependencyFile.Parse(@"{""dependencies"":[" + items + "]}", Definitions),
                ConfigDocument.Parse(config));
        }

        private static void AssertConditionError(string properties)
        {
            AssertItemError(@"""target"":""host"",""disable"":true,""when"":{" + properties + "}");
        }

        private static void AssertItemError(string properties)
        {
            StringAssert.StartsWith(
                AssertError(@"{""dependencies"":[{" + properties + "}]}"), "1番目の依存関係:");
        }

        private static string AssertError(string json)
        {
            try
            {
                DependencyFile.Parse(json, Definitions);
            }
            catch (DependencyException ex)
            {
                return ex.Message;
            }
            Assert.Fail("DependencyException が発生しませんでした: " + json);
            return null;
        }
    }
}
