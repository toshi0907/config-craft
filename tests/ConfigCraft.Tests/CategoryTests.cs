using System;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class CategoryTests
    {
        private SettingInputGroup _group;

        [TestCleanup]
        public void Cleanup()
        {
            _group.Dispose();
        }

        [TestMethod]
        public void 最初のカテゴリのチェックに合わせて設定を表示する()
        {
            Create("", "");

            Assert.IsTrue(_group.IsCategoryChecked("通信"));
            Assert.IsFalse(_group.IsCategoryChecked("詳細&他"));
            AssertVisible("tls", "host", "name");
        }

        [TestMethod]
        public void チェックを切り替えると紐づく設定だけ表示が切り替わる()
        {
            Create("", "");

            _group.SetCategoryChecked("通信", false);
            AssertVisible("name");

            _group.SetCategoryChecked("詳細&他", true);
            AssertVisible("level", "size", "name");

            _group.SetCategoryChecked("通信", true);
            AssertVisible("tls", "host", "level", "size", "name");
        }

        [TestMethod]
        public void 非表示の設定は値を保持するが保存しない()
        {
            Create("# c\nhost=x,\nother=1,\nname=n,", "");

            _group.SetCategoryChecked("通信", false);
            Assert.AreEqual("x", _group.Find("host").Value);
            AssertSavedKeys("other", "name");

            _group.SetCategoryChecked("通信", true);
            Assert.AreEqual("x", _group.Find("host").Control.Text);
            AssertSavedKeys("host", "other", "name");
        }

        [TestMethod]
        public void 非表示の設定の誤った値は保存を妨げない()
        {
            Create("level=99,", "");
            Assert.IsFalse(_group.CanSave);

            _group.SetCategoryChecked("詳細&他", false);
            Assert.IsNull(_group.GetError("level"));
            Assert.IsTrue(_group.CanSave);

            _group.SetCategoryChecked("詳細&他", true);
            Assert.IsNotNull(_group.GetError("level"));
            Assert.IsFalse(_group.CanSave);
        }

        [TestMethod]
        public void 初期状態がオフでもファイルに設定があればオンにする()
        {
            Create("tls=0,\nsize=3,", "");

            Assert.IsTrue(_group.IsCategoryChecked("詳細&他"));
            AssertVisible("tls", "host", "level", "size", "name");
        }

        [TestMethod]
        public void 初期状態がオンでもファイルに設定がなければオフにする()
        {
            Create("name=n,", "");

            Assert.IsFalse(_group.IsCategoryChecked("通信"));
            AssertVisible("name");
        }

        [TestMethod]
        public void 設定が1つもないファイルでは初期状態にする()
        {
            Create("# c\n", "");

            Assert.IsTrue(_group.IsCategoryChecked("通信"));
            Assert.IsFalse(_group.IsCategoryChecked("詳細&他"));
        }

        [TestMethod]
        public void 非表示にして保存した内容は開き直して保存しても変わらない()
        {
            const string Dependencies = @"{""target"":""name"",""disable"":true,""when"":{""key"":""tls"",""equals"":0}}";
            Create("tls=1,\nname=n,", Dependencies);
            _group.SetCategoryChecked("通信", false);
            string saved = _group.CreateDocument().ToText();
            _group.Dispose();

            Create(saved, Dependencies);

            Assert.IsFalse(_group.IsCategoryChecked("通信"));
            AssertSavedKeys("name");
        }

        [TestMethod]
        public void 非表示の設定は条件の中で空として扱う()
        {
            Create("tls=1,", @"{""target"":""name"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}}");
            Control name = _group.Find("name").Control;
            Assert.IsFalse(name.Enabled);

            _group.SetCategoryChecked("通信", false);
            Assert.IsTrue(name.Enabled);

            _group.SetCategoryChecked("通信", true);
            Assert.IsFalse(name.Enabled);
        }

        [TestMethod]
        public void 依存関係で無効な設定は再び表示しても無効のままにする()
        {
            Create("tls=1,", @"{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}}");

            _group.SetCategoryChecked("通信", false);
            _group.SetCategoryChecked("通信", true);

            AssertVisible("tls", "host", "name");
            Assert.IsFalse(_group.Find("host").Control.Enabled);
        }

        [TestMethod]
        public void 表示の切り替えで条件を満たすと値を自動設定する()
        {
            Create("tls=1,\nname=n,", @"{""target"":""name"",""value"":""auto"",""when"":{""key"":""tls"",""equals"":1}}");
            Assert.AreEqual("n", _group.Find("name").Value);

            _group.SetCategoryChecked("通信", false);
            Assert.AreEqual("n", _group.Find("name").Value);

            _group.SetCategoryChecked("通信", true);
            Assert.AreEqual("auto", _group.Find("name").Value);
        }

        [TestMethod]
        public void 入力途中の数字は非表示にしても失わない()
        {
            Create("tls=0,\nsize=3,", "");
            _group.Find("size").Control.Controls.OfType<TextBox>().Single().Text = "8";

            _group.SetCategoryChecked("詳細&他", false);
            _group.SetCategoryChecked("詳細&他", true);

            Assert.AreEqual("8", _group.Find("size").Value);
        }

        [TestMethod]
        public void 自動設定の反映中に切り替えたチェックを失わない()
        {
            Create("tls=0,\nhost=,\nsize=3,\nname=,", @"{""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}}");
            _group.Find("level").ValueChanged += (sender, e) => _group.SetCategoryChecked("詳細&他", false);

            ((CheckBox)_group.Find("tls").Control).CheckState = CheckState.Checked;

            AssertVisible("tls", "host", "name");
            Assert.AreEqual("4", _group.Find("level").Value);
            AssertSavedKeys("tls", "host", "name");
        }

        [TestMethod]
        public void 反映中に切り替えた直後の通知の中でも新しいチェックで保存する()
        {
            Create("tls=0,\nsize=3,", @"{""target"":""name"",""value"":""auto"",""when"":{""key"":""tls"",""equals"":1}}");
            _group.SetCategoryChecked("詳細&他", false);
            ConfigDocument saved = null;
            _group.Find("size").ValueChanged += (sender, e) => saved = _group.CreateDocument();
            _group.Find("name").ValueChanged += (sender, e) =>
            {
                _group.Find("size").Control.Controls.OfType<TextBox>().Single().Text = "8";
                _group.SetCategoryChecked("詳細&他", true);
            };

            ((CheckBox)_group.Find("tls").Control).CheckState = CheckState.Checked;

            Assert.AreEqual("8", saved.Entries.Single(e => e.Key == "size").Value);
            AssertVisible("tls", "host", "level", "size", "name");
        }

        [TestMethod]
        public void 上位のチェックを外すと下位のカテゴリと設定をすべて非表示にして保存しない()
        {
            CreateTree("");
            AssertVisibleCategories("親", "子1", "孫", "子2");
            AssertVisible("p", "c1", "g", "c2", "name");

            _group.SetCategoryChecked("親", false);

            AssertVisibleCategories("親");
            AssertVisible("name");
            AssertSavedKeys("name");
        }

        [TestMethod]
        public void 上位のチェックを戻すと下位は元のチェックに戻る()
        {
            CreateTree("");
            _group.SetCategoryChecked("子1", false);
            AssertVisibleCategories("親", "子1", "子2");
            AssertVisible("p", "c2", "name");

            _group.SetCategoryChecked("親", false);
            Assert.IsFalse(_group.IsCategoryChecked("子1"));
            Assert.IsTrue(_group.IsCategoryChecked("孫"));
            Assert.IsTrue(_group.IsCategoryChecked("子2"));

            _group.SetCategoryChecked("親", true);
            AssertVisibleCategories("親", "子1", "子2");
            AssertVisible("p", "c2", "name");
            Assert.IsFalse(_group.IsCategoryChecked("子1"));

            _group.SetCategoryChecked("子1", true);
            AssertVisibleCategories("親", "子1", "孫", "子2");
            AssertVisible("p", "c1", "g", "c2", "name");
        }

        [TestMethod]
        public void 上位が無効な間は下位の設定の値を検査せず条件の中で空として扱う()
        {
            CreateTree("g=99,\nname=n,", @"{""target"":""name"",""disable"":true,""when"":{""key"":""g"",""equals"":99}}");
            Assert.IsFalse(_group.CanSave);
            Assert.IsFalse(_group.Find("name").Control.Enabled);

            _group.SetCategoryChecked("親", false);
            Assert.IsTrue(_group.CanSave);
            Assert.IsTrue(_group.Find("name").Control.Enabled);

            _group.SetCategoryChecked("親", true);
            Assert.AreEqual("99", _group.Find("g").Value);
            Assert.IsFalse(_group.CanSave);
        }

        [TestMethod]
        public void 上位の表示の切り替えで条件を満たすと値を自動設定する()
        {
            CreateTree("g=1,\nname=n,", @"{""target"":""name"",""value"":""auto"",""when"":{""key"":""g"",""equals"":1}}");

            _group.SetCategoryChecked("親", false);
            Assert.AreEqual("n", _group.Find("name").Value);

            _group.SetCategoryChecked("親", true);
            Assert.AreEqual("auto", _group.Find("name").Value);
        }

        [TestMethod]
        public void 下位の設定がファイルにあれば上位のカテゴリもすべてオンにする()
        {
            CreateTree("g=1,");

            Assert.IsTrue(_group.IsCategoryChecked("親"));
            Assert.IsTrue(_group.IsCategoryChecked("子1"));
            Assert.IsTrue(_group.IsCategoryChecked("孫"));
            Assert.IsFalse(_group.IsCategoryChecked("子2"));
            AssertVisible("p", "c1", "g", "name");
        }

        [TestMethod]
        public void 上位の設定だけがファイルにあれば下位のカテゴリはオフにする()
        {
            CreateTree("p=1,");

            AssertVisibleCategories("親", "子1", "子2");
            AssertVisible("p", "name");
        }

        [TestMethod]
        public void 設定のない上位のカテゴリは初期状態がオフでも下位の設定がファイルにあればオンにする()
        {
            var categories = new[]
            {
                new CategoryDefinition("親", new string[0], false),
                new CategoryDefinition("子", new[] { "k" }, true, "親")
            };
            var definitions = new SettingDefinitions(new[] { new TextDefinition("k"), new TextDefinition("n") }, categories);
            _group = new SettingInputGroup(
                new DependencyRuleSet(definitions, new DependencyRule[0]), ConfigDocument.Parse("k=1,"));
            AssertVisible("k", "n");
            _group.Dispose();

            _group = new SettingInputGroup(
                new DependencyRuleSet(definitions, new DependencyRule[0]), ConfigDocument.Parse("n=1,"));
            AssertVisibleCategories("親");
            AssertVisible("n");
        }

        [TestMethod]
        public void 定義のないカテゴリは指定できない()
        {
            Create("", "");
            var evaluator = new DependencyEvaluator(
                new DependencyRuleSet(new SettingDefinitions(new SettingDefinition[0]), new DependencyRule[0]),
                new ConfigDocument());
            try
            {
                evaluator.SetCategoryChecked("none", true);
            }
            catch (ArgumentException)
            {
                return;
            }
            Assert.Fail("ArgumentException が発生しませんでした。");
        }

        private void AssertVisible(params string[] keys)
        {
            CollectionAssert.AreEqual(
                keys,
                _group.Definitions.Items.Select(d => d.Key).Where(k => _group.Find(k).Control.Visible).ToArray());
        }

        private void AssertSavedKeys(params string[] keys)
        {
            CollectionAssert.AreEqual(keys, _group.CreateDocument().Entries.Select(e => e.Key).ToArray());
        }

        private void AssertVisibleCategories(params string[] names)
        {
            CollectionAssert.AreEqual(
                names, _group.Definitions.Categories.Select(c => c.Name).Where(_group.IsCategoryVisible).ToArray());
        }

        private void CreateTree(string config, string dependencies = "")
        {
            var definitions = new SettingDefinitions(
                new SettingDefinition[]
                {
                    new TextDefinition("p"),
                    new TextDefinition("c1"),
                    new NumberDefinition("g", 0, 10),
                    new TextDefinition("c2"),
                    new TextDefinition("name")
                },
                new[]
                {
                    new CategoryDefinition("親", new[] { "p" }),
                    new CategoryDefinition("子1", new[] { "c1" }, true, "親"),
                    new CategoryDefinition("孫", new[] { "g" }, true, "子1"),
                    new CategoryDefinition("子2", new[] { "c2" }, true, "親")
                });
            _group = new SettingInputGroup(
                DependencyFile.Parse(@"{""dependencies"":[" + dependencies + "]}", definitions),
                ConfigDocument.Parse(config));
        }

        private void Create(string config, string dependencies)
        {
            var definitions = new SettingDefinitions(
                new SettingDefinition[]
                {
                    new FlagDefinition("tls"),
                    new TextDefinition("host"),
                    new NumberDefinition("level", 0, 10),
                    new NumberDefinition("size", 0, 10),
                    new TextDefinition("name")
                },
                new[]
                {
                    new CategoryDefinition("通信", new[] { "tls", "host" }),
                    new CategoryDefinition("詳細&他", new[] { "level", "size" }, false)
                });
            _group = new SettingInputGroup(
                DependencyFile.Parse(@"{""dependencies"":[" + dependencies + "]}", definitions),
                ConfigDocument.Parse(config));
        }
    }
}
