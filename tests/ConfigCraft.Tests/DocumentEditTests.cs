using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    /// <summary>保存する内容を直接編集した結果の反映を確かめます。</summary>
    [TestClass]
    public class DocumentEditTests
    {
        private static readonly SettingDefinitions Definitions = new SettingDefinitions(
            new SettingDefinition[]
            {
                new FlagDefinition("tls"),
                new TextDefinition("host", null, null, null, "h0"),
                new NumberDefinition("level", 0, 10),
                new FixedDefinition("opt", "1"),
                new FixedDefinition("opt", "2"),
                new TextDefinition("a"),
                new TextDefinition("b")
            },
            new[]
            {
                new CategoryDefinition("親", new[] { "a" }),
                new CategoryDefinition("子", new[] { "b" }, true, "親")
            });

        [TestMethod]
        public void 加えた行と変えた行を反映する()
        {
            DependencyEvaluator edited = Edit(
                "tls=0,\nhost=x,\nlevel=1,\n",
                "# 説明\ntls=1, # 有効\nlevel=5,\n\nopt=2,\nhost=y,\nother=z,\n");

            Assert.AreEqual(
                "# 説明\r\ntls=1, # 有効\r\nlevel=5,\r\n\r\nopt=2,\r\nhost=y,\r\nother=z,\r\n",
                edited.CreatePreviewText());
            Assert.AreEqual("0", edited.GetValue("opt=1"));
            Assert.AreEqual("1", edited.GetValue("opt=2"));
            Assert.IsTrue(edited.IsModified);
        }

        [TestMethod]
        public void 取り除いた行の設定はファイルにない時の値になる()
        {
            DependencyEvaluator edited = Edit("host=x,\nopt=1,\ntls=1,\nlevel=1,\n", "tls=1,\nlevel=1,\n");

            Assert.AreEqual("tls=1,\r\nlevel=1,\r\n", edited.CreatePreviewText());
            Assert.IsTrue(edited.IsModified);
            Assert.IsFalse(edited.IsSettingChecked("host"));
            Assert.AreEqual("h0", edited.GetValue("host"));
        }

        [TestMethod]
        public void カテゴリのチェックを行の有無に合わせる()
        {
            const string common = "tls=0,\nhost=x,\nlevel=1,\n";
            DependencyEvaluator edited = Edit(common, common + "b=1,\n");
            Assert.IsTrue(edited.IsCategoryChecked("親"));
            Assert.IsTrue(edited.IsCategoryChecked("子"));

            edited = Edit(common + "a=1,\nb=1,\n", common + "a=1,\n");
            Assert.IsTrue(edited.IsCategoryChecked("親"));
            Assert.IsFalse(edited.IsCategoryChecked("子"));
        }

        [TestMethod]
        public void 編集する内容になかった無効な設定の値を引き継ぐ()
        {
            var evaluator = new DependencyEvaluator(
                DependencyFile.Parse(
                    @"{""dependencies"":[{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}}]}",
                    Definitions),
                ConfigDocument.Parse("tls=0,\nhost=x,\nlevel=1,\na=c,\n"));
            evaluator.SetValue("tls", "1");
            evaluator.SetCategoryChecked("親", false);

            DependencyEvaluator edited = evaluator.Edit(ConfigDocument.Parse("tls=1,\nlevel=2,\n"));
            Assert.AreEqual("tls=1,\r\nlevel=2,\r\n", edited.CreatePreviewText());
            Assert.IsFalse(edited.IsCategoryChecked("親"));

            edited.SetValue("tls", "0");
            edited.SetCategoryChecked("親", true);
            StringAssert.Contains(edited.CreatePreviewText(), "host=x,\r\n");
            StringAssert.Contains(edited.CreatePreviewText(), "a=c,\r\n");
        }

        [TestMethod]
        public void 値だけの編集は元に戻すと変更なしになる()
        {
            const string text = "tls=0,\nhost=x,\nlevel=1,\n";
            DependencyEvaluator edited = Edit(text, text.Replace("host=x", "host=y"));
            Assert.IsTrue(edited.IsModified);
            edited.SetValue("host", "x");
            Assert.IsFalse(edited.IsModified);
        }

        [TestMethod]
        public void コメントと並び順と定義にない設定だけの編集も変更になる()
        {
            const string text = "tls=0,\nhost=x,\nlevel=1,\n";
            foreach (string changed in new[]
            {
                "# 説明\n" + text, text + "other=1,\n", "host=x,\ntls=0,\nlevel=1,\n", "tls=0, # 説明\nhost=x,\nlevel=1,\n"
            })
            {
                DependencyEvaluator edited = Edit(text, changed);
                Assert.IsTrue(edited.IsModified, changed);
                edited.MarkAsSaved();
                Assert.IsFalse(edited.IsModified, changed);
            }
            Assert.IsFalse(Edit(text, text).IsModified);
        }

        [TestMethod]
        public void 無効で保存されない行を加えても変更にならない()
        {
            const string text = "tls=1,\nlevel=1,\n";
            var evaluator = new DependencyEvaluator(
                DependencyFile.Parse(
                    @"{""dependencies"":[{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}}]}",
                    Definitions),
                ConfigDocument.Parse(text));

            DependencyEvaluator edited = evaluator.Edit(ConfigDocument.Parse(text + "host=y,\n"));
            Assert.AreEqual(evaluator.CreatePreviewText(), edited.CreatePreviewText());
            Assert.IsFalse(edited.IsModified);

            edited.SetValue("tls", "0");
            StringAssert.Contains(edited.CreatePreviewText(), "host=y,\r\n");
            Assert.IsTrue(edited.IsModified);
        }

        [TestMethod]
        public void すべての行を取り除くと新しいファイルの状態になる()
        {
            string expected = new DependencyEvaluator(CreateRules(), new ConfigDocument()).CreatePreviewText();
            var evaluator = new DependencyEvaluator(
                CreateRules(), ConfigDocument.Parse("tls=1,\nhost=x,\nlevel=1,\na=c,\n"));
            // 隠れていて編集に現れない値も、初期値に戻す。
            evaluator.SetCategoryChecked("親", false);

            Assert.AreEqual(expected, evaluator.Edit(new ConfigDocument()).CreatePreviewText());
        }

        [TestMethod]
        public void 定義に合わない値は直すまで保存できない()
        {
            DependencyEvaluator edited = Edit("tls=0,\nlevel=1,\nhost=x,\n", "tls=0,\nlevel=99,\nhost=x,\n");
            Assert.IsFalse(edited.CanSave);
            Assert.AreEqual("level", edited.FindFirstBlockingPlace().Key);
        }

        [TestMethod]
        public void 重複する行を番号で示す()
        {
            var duplicates = DuplicateEntry.Find(
                ConfigDocument.Parse("host=a,\n# 説明\nopt=1,\nopt=2,\nhost=b,\nother=1,\nother=2,\nopt=1,\n"),
                Definitions);
            CollectionAssert.AreEqual(
                new[] { "host 1 5", "opt 3 8" },
                duplicates.Select(d => d.Key + " " + d.FirstLineNumber + " " + d.LineNumber).ToArray());
        }

        private static DependencyRuleSet CreateRules()
        {
            return new DependencyRuleSet(Definitions, new DependencyRule[0]);
        }

        private static DependencyEvaluator Edit(string before, string after)
        {
            return new DependencyEvaluator(CreateRules(), ConfigDocument.Parse(before)).Edit(ConfigDocument.Parse(after));
        }
    }
}
