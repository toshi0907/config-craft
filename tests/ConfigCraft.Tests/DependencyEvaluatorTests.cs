using System;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class DependencyEvaluatorTests
    {
        [TestMethod]
        public void 無効にする依存関係が長く連なっていても評価できる()
        {
            // k0 が 1 なら k1 は無効、k1 が無効（空）なら k2 は有効、というように、後の設定まで交互に変わる。
            FlagDefinition[] flags = Enumerable.Range(0, 20001)
                .Select(i => new FlagDefinition("k" + i, null, null, "1")).ToArray();
            var rules = Enumerable.Range(1, 20000).Select(i => new DependencyRule(
                flags[i], new ComparisonCondition(flags[i - 1], ComparisonOperator.Equal, "1"), true));
            var evaluator = new DependencyEvaluator(
                new DependencyRuleSet(new SettingDefinitions(flags), rules), new ConfigDocument());
            Assert.IsFalse(evaluator.GetState("k1").IsEnabled);
            Assert.IsTrue(evaluator.GetState("k20000").IsEnabled);

            evaluator.SetValue("k0", "0");
            Assert.IsTrue(evaluator.GetState("k1").IsEnabled);
            Assert.IsFalse(evaluator.GetState("k20000").IsEnabled);
            Assert.IsTrue(evaluator.IsModified);

            evaluator.SetValue("k0", "1");
            Assert.IsTrue(evaluator.GetState("k20000").IsEnabled);
            Assert.IsFalse(evaluator.IsModified);
        }

        [TestMethod]
        public void 値に問題がある設定をカテゴリごとに数える()
        {
            var definitions = new SettingDefinitions(
                new SettingDefinition[]
                {
                    new NumberDefinition("a", 0, 9), new TextDefinition("b", isRequired: true), new NumberDefinition("c", 0, 9)
                },
                new[] { new CategoryDefinition("分類", new[] { "a", "b" }) });
            var evaluator = new DependencyEvaluator(
                new DependencyRuleSet(definitions, new DependencyRule[0]), new ConfigDocument());
            Assert.AreEqual(1, evaluator.GetErrorCount("分類"));
            Assert.AreEqual(0, evaluator.GetErrorCount(null));
            Assert.IsNull(evaluator.FindFirstBlockingPlace());

            evaluator.SetValue("c", "10");
            evaluator.SetValue("a", "10");
            Assert.AreEqual(2, evaluator.GetErrorCount("分類"));
            Assert.AreEqual(1, evaluator.GetErrorCount(null));
            Assert.AreEqual("a", evaluator.FindFirstBlockingPlace().Key);

            // 非表示の設定は検査しない。
            evaluator.SetCategoryChecked("分類", false);
            Assert.AreEqual(0, evaluator.GetErrorCount("分類"));
            Assert.AreEqual("c", evaluator.FindFirstBlockingPlace().Key);
        }

        private static readonly SettingDefinitions Definitions = new SettingDefinitions(new SettingDefinition[]
        {
            new TextDefinition("a"), new TextDefinition("b"), new TextDefinition("c"),
            new TextDefinition("protocol"), new TextDefinition("tls"), new TextDefinition("certificate"),
            Choice("x", "y"), new NumberDefinition("level", 0, 10)
        });

        [TestMethod]
        public void 条件を満たす間だけ無効になり値は保持する()
        {
            var evaluator = Create("a=0,b=x", new DependencyRule(Find("b"), Equal("a", "1"), disables: true));
            Assert.IsTrue(evaluator.GetState("b").IsEnabled);

            evaluator.SetValue("a", "1");
            Assert.IsFalse(evaluator.GetState("b").IsEnabled);
            Assert.AreEqual("x", evaluator.GetValue("b"));

            evaluator.SetValue("a", "0");
            Assert.IsTrue(evaluator.GetState("b").IsEnabled);
        }

        [TestMethod]
        public void 指定した初期値はファイルにない設定だけに使う()
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new NumberDefinition("port", initialValue: "8080"),
                new TextDefinition("host", initialValue: "localhost"),
                new TextDefinition("name", initialValue: "test")
            });
            var evaluator = new DependencyEvaluator(
                new DependencyRuleSet(definitions, new DependencyRule[0]),
                ConfigDocument.Parse("port=80,\nname=,"));

            Assert.AreEqual("80", evaluator.GetValue("port"));
            Assert.AreEqual("", evaluator.GetValue("name"));
            Assert.AreEqual("localhost", evaluator.GetValue("host"));
            Assert.AreEqual("port=80,\r\nname=,\r\n", evaluator.CreatePreviewText());
        }

        [TestMethod]
        public void 条件を満たす間だけ必須になる()
        {
            var evaluator = Create("a=0", new DependencyRule(Find("b"), Equal("a", "1"), requires: true));
            Assert.IsFalse(evaluator.GetState("b").IsRequired);

            evaluator.SetValue("a", "1");

            Assert.IsTrue(evaluator.GetState("b").IsRequired);
        }

        [TestMethod]
        public void 定義で必須にした設定は未入力なら依存関係の必須と同じエラーになり保存できる()
        {
            var a = new TextDefinition("a", isRequired: true);
            var b = new TextDefinition("b");
            var c = new TextDefinition("c");
            var evaluator = Create(
                new SettingDefinitions(new SettingDefinition[] { a, b, c }),
                "a=,\nb=,\nc=1,",
                new DependencyRule(
                    b, new ComparisonCondition(c, ComparisonOperator.Equal, "1"), requires: true));

            SettingState state = evaluator.GetState("a");
            Assert.IsTrue(state.IsRequired);
            Assert.IsNotNull(state.Error);
            Assert.AreEqual(evaluator.GetState("b").Error, state.Error);
            Assert.IsFalse(state.PreventsSaving);
            Assert.IsTrue(evaluator.CanSave);
            Assert.AreEqual("a=,\r\nb=,\r\nc=1,\r\n", evaluator.CreateDocument().ToText());

            evaluator.SetValue("a", "x");
            Assert.IsTrue(evaluator.GetState("a").IsRequired);
            Assert.IsNull(evaluator.GetState("a").Error);
        }

        [TestMethod]
        public void 定義で必須にした設定は値が空で書かれていればどの種類でもエラーになる()
        {
            var evaluator = Create(
                new SettingDefinitions(new SettingDefinition[]
                {
                    new FlagDefinition("flag", isRequired: true),
                    new NumberDefinition("number", isRequired: true),
                    new TextDefinition("text", initialValue: "x", isRequired: true),
                    new ChoiceDefinition("choice", new[] { "x" }, isRequired: true)
                }),
                "flag=,\nnumber=,\ntext=,\nchoice=,");

            foreach (string key in new[] { "flag", "number", "text", "choice" })
            {
                Assert.IsNotNull(evaluator.GetState(key).Error, key);
            }
            Assert.IsTrue(evaluator.CanSave);
        }

        [TestMethod]
        public void 無効な設定は定義で必須でもエラーにしない()
        {
            var a = new TextDefinition("a");
            var b = new TextDefinition("b", isRequired: true);
            var c = new TextDefinition("c", isRequired: true);
            var evaluator = Create(
                new SettingDefinitions(
                    new SettingDefinition[] { a, b, c },
                    new[] { new CategoryDefinition("分類", new[] { "c" }) }),
                "",
                new DependencyRule(
                    b, new ComparisonCondition(a, ComparisonOperator.Equal, "1"), disables: true));
            Assert.IsNotNull(evaluator.GetState("b").Error);
            Assert.IsNotNull(evaluator.GetState("c").Error);

            evaluator.SetValue("a", "1");
            evaluator.SetCategoryChecked("分類", false);

            Assert.IsNull(evaluator.GetState("b").Error);
            Assert.IsNull(evaluator.GetState("c").Error);
        }

        [TestMethod]
        public void 選択肢は先に書いた依存関係を優先する()
        {
            var evaluator = Create(
                "a=1",
                new DependencyRule(Find("mode"), Equal("a", "0"), definition: Choice("p")),
                new DependencyRule(Find("mode"), Equal("a", "1"), definition: Choice("q", "r")),
                new DependencyRule(Find("mode"), Equal("a", "1"), definition: Choice("s")));

            CollectionAssert.AreEqual(new[] { "q", "r" }, GetOptions(evaluator));

            evaluator.SetValue("a", "2");
            CollectionAssert.AreEqual(new[] { "x", "y" }, GetOptions(evaluator));
        }

        [TestMethod]
        public void 選択肢や範囲から外れた値は残して保存を禁止する()
        {
            var evaluator = Create(
                "a=0,mode=x,level=8",
                new DependencyRule(Find("mode"), Equal("a", "1"), definition: Choice("y")),
                new DependencyRule(Find("level"), Equal("a", "2"), definition: new NumberDefinition("level", 0, 5)));
            Assert.IsTrue(evaluator.CanSave);

            evaluator.SetValue("a", "1");
            Assert.AreEqual("x", evaluator.GetValue("mode"));
            Assert.IsNotNull(evaluator.GetState("mode").Error);
            Assert.IsFalse(evaluator.CanSave);
            AssertThrows<InvalidOperationException>(() => evaluator.CreateDocument());

            evaluator.SetValue("a", "2");
            Assert.IsNull(evaluator.GetState("mode").Error);
            Assert.AreEqual("8", evaluator.GetValue("level"));
            Assert.IsFalse(evaluator.CanSave);

            evaluator.SetValue("level", "5");
            Assert.IsTrue(evaluator.CanSave);
        }

        [TestMethod]
        public void 必須の未入力はエラーにするが保存できる()
        {
            var evaluator = Create(
                "a=0",
                new DependencyRule(Find("b"), Equal("a", "1"), requires: true),
                new DependencyRule(Find("level"), Equal("a", "1"), requires: true));
            evaluator.SetValue("level", "");
            Assert.IsNull(evaluator.GetState("b").Error);
            Assert.IsNull(evaluator.GetState("level").Error);

            evaluator.SetValue("a", "1");

            Assert.IsNotNull(evaluator.GetState("b").Error);
            Assert.IsNotNull(evaluator.GetState("level").Error);
            Assert.IsTrue(evaluator.CanSave);
        }

        [TestMethod]
        public void 無効な設定だけを除いて保存する()
        {
            var a = new TextDefinition("a");
            var b = new NumberDefinition("b", 0, 5);
            var d = new TextDefinition("d");
            var disabling = new ComparisonCondition(a, ComparisonOperator.Equal, "1");
            var evaluator = new DependencyEvaluator(
                new DependencyRuleSet(
                    new SettingDefinitions(new SettingDefinition[] { a, b, new TextDefinition("c"), d }),
                    new[]
                    {
                        new DependencyRule(b, disabling, disables: true),
                        new DependencyRule(d, disabling, disables: true)
                    }),
                ConfigDocument.Parse("# 注釈\nb=99,\n\nother=z,\na=0,\nc=,\nd=,\n"));
            Assert.IsFalse(evaluator.CanSave);

            evaluator.SetValue("a", "1");
            Assert.AreEqual("# 注釈\r\n\r\nother=z,\r\na=1,\r\nc=,\r\n", evaluator.CreateDocument().ToText());

            // 作成した内容を書き換えても、次に作成する内容には影響しない。
            evaluator.CreateDocument().Entries.Single(e => e.Key == "other").Value = "changed";

            evaluator.SetValue("a", "0");
            evaluator.SetValue("b", "3");
            Assert.AreEqual(
                "# 注釈\r\nb=3,\r\n\r\nother=z,\r\na=0,\r\nc=,\r\nd=,\r\n",
                evaluator.CreateDocument().ToText());
        }

        [TestMethod]
        public void 条件を満たした時だけ値を自動設定し後から変更できる()
        {
            var evaluator = Create("a=0,b=x", new DependencyRule(Find("b"), Equal("a", "1"), assignedValue: "y"));

            evaluator.SetValue("a", "1");
            Assert.AreEqual("y", evaluator.GetValue("b"));

            evaluator.SetValue("b", "z");
            evaluator.SetValue("a", "1");
            Assert.AreEqual("z", evaluator.GetValue("b"));

            evaluator.SetValue("a", "0");
            evaluator.SetValue("a", "1");
            Assert.AreEqual("y", evaluator.GetValue("b"));
        }

        [TestMethod]
        public void 自動設定は成立中の先に書いた依存関係を優先する()
        {
            var evaluator = Create(
                "a=0,c=0",
                new DependencyRule(Find("b"), Equal("a", "1"), assignedValue: "x"),
                new DependencyRule(Find("b"), Equal("c", "1"), assignedValue: "y"));

            evaluator.SetValue("a", "1");
            evaluator.SetValue("c", "1");
            Assert.AreEqual("x", evaluator.GetValue("b"));

            evaluator.SetValue("a", "0");
            evaluator.SetValue("c", "0");
            evaluator.SetValue("c", "1");
            Assert.AreEqual("y", evaluator.GetValue("b"));
        }

        [TestMethod]
        public void 最初から条件を満たしていても読み込んだ値は変えない()
        {
            var evaluator = Create("a=1,b=x", new DependencyRule(Find("b"), Equal("a", "1"), assignedValue: "y"));

            Assert.AreEqual("x", evaluator.GetValue("b"));
        }

        [TestMethod]
        public void 自動設定は連鎖し互いに設定し合っても終わる()
        {
            var chained = Create(
                "a=0,b=0,c=0",
                new DependencyRule(Find("c"), Equal("b", "1"), assignedValue: "1"),
                new DependencyRule(Find("b"), Equal("a", "1"), assignedValue: "1"));
            chained.SetValue("a", "1");
            Assert.AreEqual("1", chained.GetValue("c"));

            var circular = Create(
                "a=0,b=0",
                new DependencyRule(Find("b"), Equal("a", "1"), assignedValue: "1"),
                new DependencyRule(Find("a"), Equal("b", "1"), assignedValue: "0"),
                new DependencyRule(Find("b"), Equal("a", "0"), assignedValue: "0"),
                new DependencyRule(Find("a"), Equal("b", "0"), assignedValue: "1"));
            circular.SetValue("a", "1");
        }

        [TestMethod]
        public void 無効な設定は条件の中で空として扱う()
        {
            var evaluator = Create(
                "protocol=tcp,tls=1",
                new DependencyRule(Find("certificate"), Equal("tls", "1"), requires: true),
                new DependencyRule(Find("tls"), Equal("protocol", "udp"), disables: true));
            Assert.IsTrue(evaluator.GetState("certificate").IsRequired);

            evaluator.SetValue("protocol", "udp");

            Assert.IsFalse(evaluator.GetState("certificate").IsRequired);
        }

        [TestMethod]
        public void 値の一致と大小で条件を書ける()
        {
            var text = new TextDefinition("k");
            AssertCondition(text, ComparisonOperator.Equal, "tcp", "tcp", true);
            AssertCondition(text, ComparisonOperator.Equal, "tcp", "TCP", false);
            AssertCondition(text, ComparisonOperator.Equal, "7", "007", false);
            AssertCondition(text, ComparisonOperator.NotEqual, "tcp", "udp", true);
            AssertCondition(text, ComparisonOperator.NotEqual, "tcp", "tcp", false);

            var number = new NumberDefinition("k");
            AssertCondition(number, ComparisonOperator.Equal, "7", "007", true);
            AssertCondition(number, ComparisonOperator.Equal, "0", "", false);
            AssertCondition(number, ComparisonOperator.NotEqual, "7", "7.0", false);
            AssertCondition(number, ComparisonOperator.NotEqual, "0", "", true);
            AssertCondition(number, ComparisonOperator.AtLeast, "10", "10", true);
            AssertCondition(number, ComparisonOperator.AtLeast, "10", "9.5", false);
            AssertCondition(number, ComparisonOperator.AtMost, "-1", "-1", true);
            AssertCondition(number, ComparisonOperator.AtMost, "10", "11", false);
            AssertCondition(number, ComparisonOperator.AtMost, "10", "", false);
            AssertCondition(number, ComparisonOperator.AtLeast, "10", "abc", false);
        }

        [TestMethod]
        public void 複数の条件を組み合わせられる()
        {
            var conditions = new[] { Equal("a", "1"), Equal("b", "1") };
            var all = new CompositeCondition(ConditionCombination.All, conditions);
            var any = new CompositeCondition(ConditionCombination.Any, conditions);
            Func<string, string> onlyA = key => key == "a" ? "1" : "";

            Assert.IsFalse(all.IsSatisfied(onlyA));
            Assert.IsTrue(any.IsSatisfied(onlyA));
            Assert.IsTrue(all.IsSatisfied(key => "1"));
            Assert.IsFalse(any.IsSatisfied(key => "0"));
            CollectionAssert.AreEqual(new[] { Find("a"), Find("b") }, all.ReferencedDefinitions.ToArray());
        }

        [TestMethod]
        public void 別の定義から作った依存関係を拒否する()
        {
            var other = new TextDefinition("b");
            AssertThrows<ArgumentException>(
                () => Create("a=0", new DependencyRule(other, Equal("a", "1"), disables: true)));
            AssertThrows<ArgumentException>(() => Create(
                "a=0",
                new DependencyRule(
                    Find("a"),
                    new CompositeCondition(
                        ConditionCombination.All,
                        new[] { Equal("c", "1"), new ComparisonCondition(other, ComparisonOperator.Equal, "1") }),
                    disables: true)));
        }

        [TestMethod]
        public void 対象に合わない自動設定の値を拒否する()
        {
            AssertThrows<ArgumentException>(
                () => Create("a=0", new DependencyRule(Find("mode"), Equal("a", "1"), assignedValue: "z")));

            // ほかの依存関係で選べるようになる値は使える。
            Create(
                "a=0",
                new DependencyRule(Find("mode"), Equal("a", "1"), assignedValue: "z"),
                new DependencyRule(Find("mode"), Equal("b", "1"), definition: Choice("z")));
        }

        [TestMethod]
        public void 値を元に戻すと変更なしに戻る()
        {
            var evaluator = Create("a=0,level=1");
            Assert.IsFalse(evaluator.IsModified);

            evaluator.SetValue("a", "1");
            Assert.IsTrue(evaluator.IsModified);
            evaluator.SetValue("a", "0");
            Assert.IsFalse(evaluator.IsModified);

            // 書き方だけが違う数字は、元の値と見なす。
            evaluator.SetValue("level", "1.0");
            Assert.IsFalse(evaluator.IsModified);
            evaluator.SetValue("level", "");
            Assert.IsTrue(evaluator.IsModified);

            evaluator.MarkAsSaved();
            Assert.IsFalse(evaluator.IsModified);
            evaluator.SetValue("level", "1");
            Assert.IsTrue(evaluator.IsModified);
        }

        [TestMethod]
        public void 保存できない値がある間も変更の有無を判定する()
        {
            var evaluator = Create("a=0,level=99");
            Assert.IsFalse(evaluator.CanSave);
            Assert.IsFalse(evaluator.IsModified);

            evaluator.SetValue("level", "98");
            Assert.IsTrue(evaluator.IsModified);
            evaluator.SetValue("level", "99");
            Assert.IsFalse(evaluator.IsModified);

            evaluator.SetValue("a", "1");
            Assert.IsTrue(evaluator.IsModified);
        }

        [TestMethod]
        public void 保存の対象が変われば変更ありにし無効な設定の値は比べない()
        {
            var evaluator = Create(
                "a=0,b=x",
                new DependencyRule(Find("b"), Equal("a", "1"), disables: true),
                new DependencyRule(Find("b"), Equal("a", "1"), assignedValue: "y"));

            evaluator.SetValue("a", "1");
            Assert.IsTrue(evaluator.IsModified);
            evaluator.MarkAsSaved();
            evaluator.SetValue("b", "z");
            Assert.IsFalse(evaluator.IsModified);

            // 有効に戻ると、保持していた値が保存の対象になる。
            evaluator.SetValue("a", "0");
            evaluator.MarkAsSaved();
            Assert.IsFalse(evaluator.IsModified);
            evaluator.SetValue("a", "1");
            evaluator.SetValue("a", "0");
            // 自動設定された値は、条件を元に戻しても残る。
            Assert.AreEqual("y", evaluator.GetValue("b"));
            Assert.IsTrue(evaluator.IsModified);
        }

        [TestMethod]
        public void 誤った依存関係は作れない()
        {
            AssertThrows<ArgumentException>(() => new DependencyRule(Find("a"), Equal("a", "1")));
            AssertThrows<ArgumentException>(() => new DependencyRule(Find("a"), Equal("b", "1"), definition: new FlagDefinition("a")));
            AssertThrows<ArgumentException>(
                () => new ComparisonCondition(new NumberDefinition("k"), ComparisonOperator.Equal, "x"));
            AssertThrows<ArgumentException>(
                () => new ComparisonCondition(new TextDefinition("k"), ComparisonOperator.AtLeast, "1"));
            AssertThrows<ArgumentException>(
                () => new ComparisonCondition(new FlagDefinition("k"), ComparisonOperator.Equal, "true"));
            AssertThrows<ArgumentException>(
                () => new CompositeCondition(ConditionCombination.All, new DependencyCondition[0]));
            AssertThrows<ArgumentException>(() => new DependencyRuleSet(Definitions, new[]
            {
                new DependencyRule(Find("a"), Equal("b", "1"), disables: true),
                new DependencyRule(Find("b"), Equal("c", "1"), disables: true),
                new DependencyRule(Find("c"), Equal("a", "1"), disables: true)
            }));
        }

        [TestMethod]
        public void 階層がとても深くても扱える()
        {
            const int Depth = 2000;
            // 下位から順に書いても扱えることも確かめる。
            CategoryDefinition[] categories = Enumerable.Range(0, Depth).Reverse()
                .Select(i => new CategoryDefinition(
                    "c" + i, i == Depth - 1 ? new[] { "k" } : new string[0], true, i == 0 ? null : "c" + (i - 1)))
                .ToArray();
            var definitions = new SettingDefinitions(new[] { new TextDefinition("k") }, categories);
            var evaluator = new DependencyEvaluator(
                new DependencyRuleSet(definitions, new DependencyRule[0]), ConfigDocument.Parse("k=1,"));
            Assert.IsTrue(evaluator.GetState("k").IsVisible);

            evaluator.SetCategoryChecked("c0", false);

            Assert.IsFalse(evaluator.GetState("k").IsVisible);
            Assert.IsTrue(evaluator.IsCategoryVisible("c0"));
            Assert.IsFalse(evaluator.IsCategoryVisible("c1"));
            Assert.IsFalse(evaluator.IsCategoryVisible("c" + (Depth - 1)));
            Assert.AreEqual(0, evaluator.CreateDocument().Entries.Count());
        }

        private static DependencyEvaluator Create(string values, params DependencyRule[] rules)
        {
            return new DependencyEvaluator(
                new DependencyRuleSet(Definitions, rules),
                ConfigDocument.Parse(values.Replace(",", ",\n") + ","));
        }

        private static SettingDefinition Find(string key)
        {
            return Definitions.Find(key);
        }

        private static DependencyEvaluator Create(
            SettingDefinitions definitions, string config, params DependencyRule[] rules)
        {
            return new DependencyEvaluator(
                new DependencyRuleSet(definitions, rules), ConfigDocument.Parse(config));
        }

        private static DependencyCondition Equal(string key, string value)
        {
            return new ComparisonCondition(Find(key), ComparisonOperator.Equal, value);
        }

        private static ChoiceDefinition Choice(params string[] options)
        {
            return new ChoiceDefinition("mode", options);
        }

        private static string[] GetOptions(DependencyEvaluator evaluator)
        {
            return ((ChoiceDefinition)evaluator.GetState("mode").Definition).Options.ToArray();
        }

        private static void AssertCondition(
            SettingDefinition definition, ComparisonOperator comparison, string value, string actual, bool expected)
        {
            var condition = new ComparisonCondition(definition, comparison, value);
            Assert.AreEqual(expected, condition.IsSatisfied(key => actual), comparison + " " + value + " / " + actual);
        }

        private static void AssertThrows<T>(Action action) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }
            Assert.Fail(typeof(T).Name + " が発生しませんでした。");
        }
    }
}
