using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class DependencyEvaluatorTests
    {
        [TestMethod]
        public void 条件を満たす間だけ無効になり値は保持する()
        {
            var evaluator = Create("a=0,b=x", new DependencyRule("b", Equal("a", "1")) { Disables = true });
            Assert.IsTrue(evaluator.GetState("b").IsEnabled);

            evaluator.SetValue("a", "1");
            Assert.IsFalse(evaluator.GetState("b").IsEnabled);
            Assert.AreEqual("x", evaluator.GetValue("b"));

            evaluator.SetValue("a", "0");
            Assert.IsTrue(evaluator.GetState("b").IsEnabled);
        }

        [TestMethod]
        public void 条件を満たす間だけ必須になる()
        {
            var evaluator = Create("a=0", new DependencyRule("b", Equal("a", "1")) { Requires = true });
            Assert.IsFalse(evaluator.GetState("b").IsRequired);

            evaluator.SetValue("a", "1");

            Assert.IsTrue(evaluator.GetState("b").IsRequired);
        }

        [TestMethod]
        public void 選択肢と範囲は先に書いた依存関係を優先する()
        {
            var evaluator = Create(
                "a=1",
                new DependencyRule("b", Equal("a", "0")) { Choices = List("p") },
                new DependencyRule("b", Equal("a", "1")) { Choices = List("q", "r") },
                new DependencyRule("b", Equal("a", "1")) { Choices = List("s"), Range = new NumberRange(1, null) },
                new DependencyRule("b", Equal("a", "1")) { Range = new NumberRange(2, 3) });

            SettingState state = evaluator.GetState("b");

            CollectionAssert.AreEqual(new[] { "q", "r" }, state.Choices.ToArray());
            Assert.AreEqual(1m, state.Range.Minimum);
            Assert.IsNull(state.Range.Maximum);
            Assert.IsNull(evaluator.GetState("a").Choices);
        }

        [TestMethod]
        public void 条件を満たした時だけ値を自動設定し後から変更できる()
        {
            var evaluator = Create("a=0,b=x", new DependencyRule("b", Equal("a", "1")) { AssignedValue = "y" });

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
        public void 最初から条件を満たしていても読み込んだ値は変えない()
        {
            var evaluator = Create("a=1,b=x", new DependencyRule("b", Equal("a", "1")) { AssignedValue = "y" });

            Assert.AreEqual("x", evaluator.GetValue("b"));
        }

        [TestMethod]
        public void 自動設定は連鎖し互いに設定し合っても終わる()
        {
            var chained = Create(
                "a=0,b=0,c=0",
                new DependencyRule("c", Equal("b", "1")) { AssignedValue = "1" },
                new DependencyRule("b", Equal("a", "1")) { AssignedValue = "1" });
            chained.SetValue("a", "1");
            Assert.AreEqual("1", chained.GetValue("c"));

            var circular = Create(
                "a=0,b=0",
                new DependencyRule("b", Equal("a", "1")) { AssignedValue = "1" },
                new DependencyRule("a", Equal("b", "1")) { AssignedValue = "0" },
                new DependencyRule("b", Equal("a", "0")) { AssignedValue = "0" },
                new DependencyRule("a", Equal("b", "0")) { AssignedValue = "1" });
            circular.SetValue("a", "1");
        }

        [TestMethod]
        public void 無効な設定は条件の中で空として扱う()
        {
            var evaluator = Create(
                "protocol=tcp,tls=1",
                new DependencyRule("certificate", Equal("tls", "1")) { Requires = true },
                new DependencyRule("tls", Equal("protocol", "udp")) { Disables = true });
            Assert.IsTrue(evaluator.GetState("certificate").IsRequired);

            evaluator.SetValue("protocol", "udp");

            Assert.IsFalse(evaluator.GetState("certificate").IsRequired);
        }

        [TestMethod]
        public void 値の一致と大小で条件を書ける()
        {
            AssertCondition(ComparisonOperator.Equal, "tcp", "tcp", true);
            AssertCondition(ComparisonOperator.Equal, "tcp", "TCP", false);
            AssertCondition(ComparisonOperator.NotEqual, "tcp", "udp", true);
            AssertCondition(ComparisonOperator.NotEqual, "tcp", "tcp", false);
            AssertCondition(ComparisonOperator.AtLeast, "10", "10", true);
            AssertCondition(ComparisonOperator.AtLeast, "10", "9.5", false);
            AssertCondition(ComparisonOperator.AtMost, "-1", "-1", true);
            AssertCondition(ComparisonOperator.AtMost, "10", "11", false);
            AssertCondition(ComparisonOperator.AtMost, "10", "", false);
            AssertCondition(ComparisonOperator.AtLeast, "10", "abc", false);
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
            CollectionAssert.AreEqual(new[] { "a", "b" }, all.ReferencedKeys.ToArray());
        }

        [TestMethod]
        public void 誤った依存関係は作れない()
        {
            AssertArgumentError(() => new DependencyRule("a", Equal("a", "1")));
            AssertArgumentError(() => new ComparisonCondition("a", ComparisonOperator.AtLeast, "x"));
            AssertArgumentError(() => new CompositeCondition(ConditionCombination.All, new DependencyCondition[0]));
            AssertArgumentError(() => new NumberRange(2, 1));
            AssertArgumentError(() => new DependencyRuleSet(new[]
            {
                new DependencyRule("a", Equal("b", "1")) { Disables = true },
                new DependencyRule("b", Equal("c", "1")) { Disables = true },
                new DependencyRule("c", Equal("a", "1")) { Disables = true }
            }));
        }

        private static DependencyEvaluator Create(string values, params DependencyRule[] rules)
        {
            return new DependencyEvaluator(
                new DependencyRuleSet(rules),
                values.Split(',').Select(v => v.Split('=')).ToDictionary(v => v[0], v => v[1]));
        }

        private static DependencyCondition Equal(string key, string value)
        {
            return new ComparisonCondition(key, ComparisonOperator.Equal, value);
        }

        private static ReadOnlyCollection<string> List(params string[] values)
        {
            return new ReadOnlyCollection<string>(values);
        }

        private static void AssertCondition(ComparisonOperator comparison, string value, string actual, bool expected)
        {
            var condition = new ComparisonCondition("a", comparison, value);
            Assert.AreEqual(expected, condition.IsSatisfied(key => actual), comparison + " " + value + " / " + actual);
        }

        private static void AssertArgumentError(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException)
            {
                return;
            }
            Assert.Fail("ArgumentException が発生しませんでした。");
        }
    }
}
