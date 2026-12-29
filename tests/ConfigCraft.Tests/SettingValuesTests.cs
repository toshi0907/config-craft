using System;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Values;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class SettingValuesTests
    {
        private static readonly SettingDefinitions Definitions = new SettingDefinitions(new SettingDefinition[]
        {
            new TextDefinition("a"), new TextDefinition("b"),
            new ChoiceDefinition("mode", new[] { "x", "y" }), new NumberDefinition("level", 0, 10)
        });

        [TestMethod]
        public void 値に問題がある設定をカテゴリごとに数える()
        {
            var definitions = new SettingDefinitions(
                new SettingDefinition[]
                {
                    new NumberDefinition("a", 0, 9), new TextDefinition("b", isRequired: true), new NumberDefinition("c", 0, 9)
                },
                new[] { new CategoryDefinition("分類", new[] { "a", "b" }) });
            var values = new SettingValues(
                definitions, new ConfigDocument());
            Assert.AreEqual(1, values.GetErrorCount("分類"));
            Assert.AreEqual(0, values.GetErrorCount(null));
            Assert.IsNull(values.FindFirstBlockingPlace());

            values.SetValue("c", "10");
            values.SetValue("a", "10");
            Assert.AreEqual(2, values.GetErrorCount("分類"));
            Assert.AreEqual(1, values.GetErrorCount(null));
            Assert.AreEqual("a", values.FindFirstBlockingPlace().Key);

            // 非表示の設定は検査しない。
            values.SetCategoryChecked("分類", false);
            Assert.AreEqual(0, values.GetErrorCount("分類"));
            Assert.AreEqual("c", values.FindFirstBlockingPlace().Key);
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
            var values = new SettingValues(
                definitions,
                ConfigDocument.Parse("port=80,\nname=,"));

            Assert.AreEqual("80", values.GetValue("port"));
            Assert.AreEqual("", values.GetValue("name"));
            Assert.AreEqual("localhost", values.GetValue("host"));
            Assert.AreEqual("port=80,\r\nname=,\r\n", values.CreatePreviewText());
        }

        [TestMethod]
        public void 必須の未入力はエラーにするが保存できる()
        {
            var values = Create(
                new SettingDefinitions(new SettingDefinition[]
                {
                    new TextDefinition("a", isRequired: true), new TextDefinition("b")
                }),
                "a=,\nb=,");

            Assert.IsNotNull(values.GetState("a").Error);
            Assert.IsNull(values.GetState("b").Error);
            Assert.IsFalse(values.GetState("a").PreventsSaving);
            Assert.IsTrue(values.CanSave);
            Assert.AreEqual("a=,\r\nb=,\r\n", values.CreateDocument().ToText());

            values.SetValue("a", "x");
            Assert.IsNull(values.GetState("a").Error);
        }

        [TestMethod]
        public void 定義に合わない値は残して保存を禁止する()
        {
            var values = Create("a=0,mode=z,level=99");
            Assert.AreEqual("z", values.GetValue("mode"));
            Assert.AreEqual("99", values.GetValue("level"));
            Assert.IsNotNull(values.GetState("mode").Error);
            Assert.IsTrue(values.GetState("level").PreventsSaving);
            Assert.IsFalse(values.CanSave);
            AssertThrows<InvalidOperationException>(() => values.CreateDocument());

            values.SetValue("mode", "x");
            Assert.IsFalse(values.CanSave);
            values.SetValue("level", "5");
            Assert.IsTrue(values.CanSave);
        }

        [TestMethod]
        public void 定義で必須にした設定は値が空で書かれていればどの種類でもエラーになる()
        {
            var values = Create(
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
                Assert.IsNotNull(values.GetState(key).Error, key);
            }
            Assert.IsTrue(values.CanSave);
        }

        [TestMethod]
        public void 非表示の設定は必須でもエラーにしない()
        {
            var values = Create(
                new SettingDefinitions(
                    new[] { new TextDefinition("a", isRequired: true) },
                    new[] { new CategoryDefinition("分類", new[] { "a" }) }),
                "");
            Assert.IsNotNull(values.GetState("a").Error);

            values.SetCategoryChecked("分類", false);

            Assert.IsNull(values.GetState("a").Error);
        }

        [TestMethod]
        public void 非表示の設定とチェックを外した設定だけを除いて保存する()
        {
            var values = Create(
                new SettingDefinitions(
                    new SettingDefinition[]
                    {
                        new TextDefinition("a"), new NumberDefinition("b", 0, 5), new TextDefinition("c"), new TextDefinition("d")
                    },
                    new[] { new CategoryDefinition("分類", new[] { "b" }) }),
                "# 注釈\nb=99,\n\nother=z,\na=0,\nc=,\nd=,\n");
            Assert.IsFalse(values.CanSave);

            values.SetCategoryChecked("分類", false);
            values.SetSettingChecked("d", false);
            Assert.AreEqual("# 注釈\r\n\r\nother=z,\r\na=0,\r\nc=,\r\n", values.CreateDocument().ToText());

            // 作成した内容を書き換えても、次に作成する内容には影響しない。
            values.CreateDocument().Entries.Single(e => e.Key == "other").Value = "changed";

            values.SetCategoryChecked("分類", true);
            values.SetSettingChecked("d", true);
            values.SetValue("b", "3");
            Assert.AreEqual(
                "# 注釈\r\nb=3,\r\n\r\nother=z,\r\na=0,\r\nc=,\r\nd=,\r\n",
                values.CreateDocument().ToText());
        }

        [TestMethod]
        public void 値を元に戻すと変更なしに戻る()
        {
            var values = Create("a=0,level=1");
            Assert.IsFalse(values.IsModified);

            values.SetValue("a", "1");
            Assert.IsTrue(values.IsModified);
            values.SetValue("a", "0");
            Assert.IsFalse(values.IsModified);

            // 書き方だけが違う数字は、元の値と見なす。
            values.SetValue("level", "1.0");
            Assert.IsFalse(values.IsModified);
            values.SetValue("level", "");
            Assert.IsTrue(values.IsModified);

            values.MarkAsSaved();
            Assert.IsFalse(values.IsModified);
            values.SetValue("level", "1");
            Assert.IsTrue(values.IsModified);
        }

        [TestMethod]
        public void 保存できない値がある間も変更の有無を判定する()
        {
            var values = Create("a=0,level=99");
            Assert.IsFalse(values.CanSave);
            Assert.IsFalse(values.IsModified);

            values.SetValue("level", "98");
            Assert.IsTrue(values.IsModified);
            values.SetValue("level", "99");
            Assert.IsFalse(values.IsModified);

            values.SetValue("a", "1");
            Assert.IsTrue(values.IsModified);
        }

        [TestMethod]
        public void 保存の対象が変われば変更ありにし書かない設定の値は比べない()
        {
            var values = Create("a=0,b=x");

            values.SetSettingChecked("b", false);
            Assert.IsTrue(values.IsModified);
            values.MarkAsSaved();
            values.SetValue("b", "z");
            Assert.IsFalse(values.IsModified);

            // チェックを戻すと、保持していた値が保存の対象になる。
            values.SetSettingChecked("b", true);
            Assert.IsTrue(values.IsModified);
            Assert.AreEqual("a=0,\r\nb=z,\r\n", values.CreatePreviewText());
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
            var values = new SettingValues(
                definitions, ConfigDocument.Parse("k=1,"));
            Assert.IsTrue(values.GetState("k").IsVisible);

            values.SetCategoryChecked("c0", false);

            Assert.IsFalse(values.GetState("k").IsVisible);
            Assert.IsTrue(values.IsCategoryVisible("c0"));
            Assert.IsFalse(values.IsCategoryVisible("c1"));
            Assert.IsFalse(values.IsCategoryVisible("c" + (Depth - 1)));
            Assert.AreEqual(0, values.CreateDocument().Entries.Count());
        }

        private static SettingValues Create(string text)
        {
            return Create(Definitions, text.Replace(",", ",\n") + ",");
        }

        private static SettingValues Create(SettingDefinitions definitions, string config)
        {
            return new SettingValues(definitions, ConfigDocument.Parse(config));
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
