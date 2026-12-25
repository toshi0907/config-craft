using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class SettingTreePanelTests
    {
        private SettingTreePanel _panel;
        private SettingInputGroup _group;

        [TestInitialize]
        public void Initialize()
        {
            _panel = new SettingTreePanel { Size = new Size(500, 400) };
        }

        [TestCleanup]
        public void Cleanup()
        {
            _panel.Dispose();
            if (_group != null)
            {
                _group.Dispose();
            }
        }

        [TestMethod]
        public void カテゴリの下に属する設定を並べてカテゴリのない設定を最後に並べる()
        {
            Show("tls=1,\nlevel=1,");

            AssertRows("[通信]", "tls", "host", "[詳細]", "level", "[空]", "name", "memo", "mode");
            int root = Category("通信").Left;
            Assert.AreEqual(root, Category("詳細").Left);
            Assert.AreEqual(root, Category("空").Left);
            Assert.AreEqual(root, Name("name").Left);
            Assert.AreEqual(root, Name("memo").Left);
            Assert.IsTrue(Name("tls").Left > root);
            Assert.AreEqual(Name("tls").Left, Name("host").Left);
            Assert.AreEqual(Name("tls").Left, Name("level").Left);
        }

        [TestMethod]
        public void すべての設定に表示名と入力欄を表示する()
        {
            Show("tls=1,\nlevel=1,");

            CollectionAssert.AreEqual(
                new[] { "名前 & 別名", "暗号化", "host", "レベル", "memo", "mode" },
                _group.Inputs.Select(i => Name(i.Key).Text).ToArray());
            Assert.IsFalse(Name("name").UseMnemonic);
            foreach (SettingInput input in _group.Inputs)
            {
                Assert.IsTrue(input.Control.Visible, input.Key);
                Assert.IsTrue(Name(input.Key).Visible, input.Key);
                Assert.IsTrue(input.Control.Left > Name(input.Key).Right, input.Key);
                Assert.IsTrue(input.Control.Right <= input.Control.Parent.Width, input.Key);
                Assert.IsTrue(input.Control.Bottom <= input.Control.Parent.Height, input.Key);
            }
        }

        [TestMethod]
        public void カテゴリのチェックを外すと表示名と入力欄を隠して行を詰める()
        {
            Show("tls=1,\nlevel=1,");
            int top = Category("詳細").Top;

            Category("通信").Checked = false;

            AssertRows("[通信]", "[詳細]", "level", "[空]", "name", "memo", "mode");
            Assert.IsFalse(Name("host").Visible);
            Assert.IsTrue(Category("通信").Visible);
            Assert.IsTrue(Category("詳細").Top < top);

            Category("通信").Checked = true;

            AssertRows("[通信]", "tls", "host", "[詳細]", "level", "[空]", "name", "memo", "mode");
            Assert.AreEqual(top, Category("詳細").Top);
        }

        [TestMethod]
        public void 下位のカテゴリを属する設定の下に字下げして並べる()
        {
            ShowTree();

            // 定義の順ではなく、階層の順に並ぶ。
            AssertRows("[親]", "p", "[子1]", "c1", "[孫]", "g", "[子2]", "c2", "[別]", "o", "name");
            int step = Name("p").Left - Category("親").Left;
            Assert.IsTrue(step > 0);
            Assert.AreEqual(Category("親").Left, Category("別").Left);
            Assert.AreEqual(Category("親").Left + step, Category("子1").Left);
            Assert.AreEqual(Category("子1").Left, Category("子2").Left);
            Assert.AreEqual(Category("子1").Left + step, Name("c1").Left);
            Assert.AreEqual(Category("子1").Left + step, Category("孫").Left);
            Assert.AreEqual(Category("孫").Left + step, Name("g").Left);
            Assert.IsTrue(_group.Find("g").Control.Left > Name("g").Right);
            Assert.AreEqual(_group.Find("p").Control.Left, _group.Find("g").Control.Left);
        }

        [TestMethod]
        public void 上位のチェックを外すと下位のカテゴリも隠して行を詰める()
        {
            ShowTree();
            int top = Category("別").Top;

            Category("子1").Checked = false;
            AssertRows("[親]", "p", "[子1]", "[子2]", "c2", "[別]", "o", "name");

            Category("親").Checked = false;
            AssertRows("[親]", "[別]", "o", "name");
            Assert.IsFalse(Name("g").Visible);
            Assert.IsTrue(Category("別").Top < Category("親").Bottom + Category("親").Height);

            Category("親").Checked = true;
            AssertRows("[親]", "p", "[子1]", "[子2]", "c2", "[別]", "o", "name");

            Category("子1").Checked = true;
            AssertRows("[親]", "p", "[子1]", "c1", "[孫]", "g", "[子2]", "c2", "[別]", "o", "name");
            Assert.AreEqual(top, Category("別").Top);
        }

        [TestMethod]
        public void 階層が深くて幅が足りない時は横にスクロールする()
        {
            CategoryDefinition[] categories = Enumerable.Range(0, 100)
                .Select(i => new CategoryDefinition(
                    "c" + i, i == 99 ? new[] { "k" } : new string[0], true, i == 0 ? null : "c" + (i - 1)))
                .ToArray();
            _group = new SettingInputGroup(
                new DependencyRuleSet(
                    new SettingDefinitions(new[] { new TextDefinition("k") }, categories), new DependencyRule[0]),
                new ConfigDocument());
            _panel.Source = _group;
            // スクロールバーは、ウィンドウを作るまで表示されない。
            _panel.CreateControl();
            _panel.Width = 400;

            Assert.IsTrue(_panel.HorizontalScroll.Visible);
            Control input = _group.Find("k").Control;
            Assert.IsTrue(input.Left > Name("k").Right);
            Assert.IsTrue(input.Right <= input.Parent.Width);
            Assert.IsTrue(Category("c99").Right <= input.Parent.Width);
        }

        [TestMethod]
        public void 必須かどうかが変わると印も変わる()
        {
            Show("", @"{""target"":""host"",""require"":true,""when"":{""key"":""tls"",""equals"":1}}");
            Assert.IsTrue(IsMarked("name"));
            Assert.IsFalse(IsMarked("memo"));
            Assert.IsFalse(IsMarked("host"));

            _group.Find("tls").Value = "1";
            Assert.IsTrue(IsMarked("host"));
            Assert.AreEqual("*", Mark("host").Text);
            Assert.AreEqual(Color.Red, Mark("host").ForeColor);
            Assert.AreEqual(Name("host").Top, Mark("host").Top);

            _group.Find("tls").Value = "0";
            Assert.IsFalse(IsMarked("host"));
        }

        [TestMethod]
        public void 無効な間と非表示の間は必須の印を表示しない()
        {
            Show("tls=0,\nlevel=1,", @"{""target"":""level"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}}");
            Assert.IsTrue(IsMarked("level"));

            _group.Find("tls").Value = "1";
            Assert.IsFalse(IsMarked("level"));
            Assert.IsTrue(Name("level").Visible);

            _group.Find("tls").Value = "0";
            Category("詳細").Checked = false;
            Assert.IsFalse(IsMarked("level"));

            Category("詳細").Checked = true;
            Assert.IsTrue(IsMarked("level"));
        }

        [TestMethod]
        public void 幅を変えると入力欄の幅も変わり狭い時は横にスクロールする()
        {
            Show("tls=1,\nlevel=1,");
            // スクロールバーは、ウィンドウを作るまで表示されない。
            _panel.CreateControl();
            Control host = _group.Find("host").Control;
            int width = host.Width;

            _panel.Width += 100;
            Assert.AreEqual(width + 100, host.Width);

            _panel.Width = 100;
            Assert.IsTrue(_panel.HorizontalScroll.Visible);
            Assert.IsTrue(host.Width >= 50);
            Assert.IsTrue(host.Parent.Width > _panel.ClientSize.Width);
        }

        [TestMethod]
        public void 長い表示名は折り返す()
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new TextDefinition("long", null, string.Concat(Enumerable.Repeat("長い表示名 ", 20))),
                new TextDefinition("short")
            });
            _group = new SettingInputGroup(
                new DependencyRuleSet(definitions, new DependencyRule[0]), new ConfigDocument());
            _panel.Source = _group;

            Assert.IsTrue(Name("long").Height >= Name("short").Height * 2);
            Assert.IsTrue(Name("long").Right < _group.Find("long").Control.Left);
            Assert.IsTrue(Name("short").Top >= Name("long").Bottom);
        }

        [TestMethod]
        public void 高さが足りない時だけ縦にスクロールする()
        {
            Show("tls=1,\nlevel=1,");
            // スクロールバーは、ウィンドウを作るまで表示されない。
            _panel.CreateControl();
            Assert.IsFalse(_panel.VerticalScroll.Visible);

            _panel.Height = 60;
            Assert.IsTrue(_panel.VerticalScroll.Visible);
            Assert.IsTrue(_group.Find("host").Control.Right <= _panel.ClientSize.Width);
        }

        [TestMethod]
        public void 選択の入力欄でホイールを回すと一覧をスクロールする()
        {
            Show("tls=1,\nmode=b,");
            _panel.CreateControl();
            _panel.Height = 60;

            // 処理済みにすれば、Windows の ComboBox は選択を変えない。
            Assert.IsTrue(RollWheel("mode").Handled);

            Assert.IsTrue(_panel.AutoScrollPosition.Y < 0);
        }

        [TestMethod]
        public void 数字の入力欄でホイールを回しても値を変えない()
        {
            Show("level=5,");

            // 処理済みにしなければ、Windows が親の画面に渡してスクロールする。
            Assert.IsFalse(RollWheel("level").Handled);

            Assert.AreEqual("5", _group.Find("level").Value);
        }

        [TestMethod]
        public void 別の設定を指定すると並べ直して前のControlを破棄する()
        {
            Show("tls=1,\nlevel=1,");
            SettingInputGroup previous = _group;

            _group = CreateGroup("name=new,", "");
            _panel.Source = _group;

            AssertRows("[通信]", "[詳細]", "[空]", "name", "memo", "mode");
            Assert.AreEqual("new", _group.Find("name").Control.Text);
            Assert.IsTrue(previous.Inputs.All(i => i.Control.IsDisposed));
            Assert.IsTrue(previous.CategoryCheckBoxes.All(c => c.IsDisposed));
            previous.Dispose();

            Category("通信").Checked = true;
            AssertRows("[通信]", "tls", "host", "[詳細]", "[空]", "name", "memo", "mode");
        }

        [TestMethod]
        public void 別の設定を指定すると先頭から表示する()
        {
            Show("tls=1,\nlevel=1,");
            _panel.CreateControl();
            _panel.Height = 60;
            _panel.AutoScrollPosition = new Point(0, 50);
            Assert.AreEqual(-50, _panel.AutoScrollPosition.Y);
            SettingInputGroup previous = _group;

            _group = CreateGroup("tls=1,\nlevel=1,", "");
            _panel.Source = _group;
            previous.Dispose();

            Assert.AreEqual(0, _panel.AutoScrollPosition.Y);
            Assert.AreEqual(0, _panel.Controls[0].Top);
        }

        [TestMethod]
        public void 設定にnullを指定すると何も表示しない()
        {
            Show("");

            _panel.Source = null;

            Assert.AreEqual(0, _panel.Controls.Count);
        }

        [TestMethod]
        public void 設定が1つもない定義も表示できる()
        {
            _group = new SettingInputGroup(
                new DependencyRuleSet(new SettingDefinitions(new SettingDefinition[0]), new DependencyRule[0]),
                new ConfigDocument());

            _panel.Source = _group;

            Assert.AreEqual(0, _panel.Controls[0].Controls.Count);
        }

        private void Show(string config, string dependencies = "")
        {
            _group = CreateGroup(config, dependencies);
            _panel.Source = _group;
        }

        private void ShowTree()
        {
            var definitions = new SettingDefinitions(
                new[] { "name", "g", "c2", "c1", "p", "o" }.Select(k => new TextDefinition(k)),
                new[]
                {
                    new CategoryDefinition("孫", new[] { "g" }, true, "子1"),
                    new CategoryDefinition("親", new[] { "p" }),
                    new CategoryDefinition("別", new[] { "o" }),
                    new CategoryDefinition("子1", new[] { "c1" }, true, "親"),
                    new CategoryDefinition("子2", new[] { "c2" }, true, "親")
                });
            _group = new SettingInputGroup(
                new DependencyRuleSet(definitions, new DependencyRule[0]), new ConfigDocument());
            _panel.Source = _group;
        }

        private static SettingInputGroup CreateGroup(string config, string dependencies)
        {
            var definitions = new SettingDefinitions(
                new SettingDefinition[]
                {
                    new TextDefinition("name", null, "名前 & 別名", "説明", null, true),
                    new FlagDefinition("tls", "暗号化"),
                    new TextDefinition("host"),
                    new NumberDefinition("level", 0, 10, 1, 0, "レベル", "説明", null, true),
                    new TextDefinition("memo"),
                    new ChoiceDefinition("mode", new[] { "a", "b" })
                },
                new[]
                {
                    // 設定は、カテゴリに指定した順ではなく、設定の定義の順に並ぶ。
                    new CategoryDefinition("通信", new[] { "host", "tls" }),
                    new CategoryDefinition("詳細", new[] { "level" }, false),
                    new CategoryDefinition("空", new string[0])
                });
            return new SettingInputGroup(
                DependencyFile.Parse(@"{""dependencies"":[" + dependencies + "]}", definitions),
                ConfigDocument.Parse(config));
        }

        private HandledMouseEventArgs RollWheel(string key)
        {
            var e = new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, -120);
            typeof(Control).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_group.Find(key).Control, new object[] { e });
            return e;
        }

        private CheckBox Category(string name)
        {
            return _group.CategoryCheckBoxes.Single(c => c.Text == name);
        }

        private Label Name(string key)
        {
            return (Label)_panel.Controls.Find(key + ".Label", true).Single();
        }

        private Label Mark(string key)
        {
            return (Label)_panel.Controls.Find(key + ".RequiredMark", true).Single();
        }

        private bool IsMarked(string key)
        {
            return Mark(key).Visible;
        }

        /// <summary>表示している行を上から順に確かめます。カテゴリは [名称]、設定はキーで表します。</summary>
        private void AssertRows(params string[] expected)
        {
            var rows = new List<KeyValuePair<string, Control>>();
            rows.AddRange(_group.CategoryCheckBoxes.Where(c => c.Visible)
                .Select(c => new KeyValuePair<string, Control>("[" + c.Text + "]", c)));
            rows.AddRange(_group.Inputs.Where(i => i.Control.Visible)
                .Select(i => new KeyValuePair<string, Control>(i.Key, i.Control)));
            rows = rows.OrderBy(r => r.Value.Top).ToList();

            CollectionAssert.AreEqual(expected, rows.Select(r => r.Key).ToArray());
            for (int i = 1; i < rows.Count; i++)
            {
                Assert.IsTrue(rows[i].Value.Top >= rows[i - 1].Value.Bottom, rows[i].Key);
            }
        }
    }
}
