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
        public void カテゴリを階層に並べてカテゴリのない設定の項目を最後に加える()
        {
            ShowTree();

            // 定義の順ではなく、階層の順に並ぶ。
            CollectionAssert.AreEqual(
                new[] { "0:親", "1:子1", "2:孫", "1:子2", "0:別", "0:（カテゴリなし）" },
                Tree.GetAllNodes().Select(n => n.Level + ":" + n.Text).ToArray());
            Assert.AreEqual(true, Node("親").IsChecked);
            Assert.IsNull(Node("（カテゴリなし）").IsChecked);
            Assert.AreSame(Node("親"), Tree.SelectedNode);
        }

        [TestMethod]
        public void 選んだカテゴリの設定に続けて下位のカテゴリの設定を字下げして並べる()
        {
            ShowTree();

            AssertRows("p", "[子1]", "c1", "[孫]", "g", "[子2]", "c2");
            int step = Check("c1").Left - Category("子1").Left;
            Assert.IsTrue(step > 0);
            Assert.AreEqual(Check("p").Left, Category("子1").Left);
            Assert.IsTrue(Name("p").Left >= Check("p").Right);
            Assert.AreEqual(Category("子1").Left, Category("子2").Left);
            Assert.AreEqual(Category("子1").Left + step, Category("孫").Left);
            Assert.AreEqual(Category("孫").Left + step, Check("g").Left);
            Assert.IsTrue(_group.Find("g").Control.Left > Name("g").Right);
            Assert.AreEqual(_group.Find("p").Control.Left, _group.Find("g").Control.Left);

            Select("子1");
            AssertRows("c1", "[孫]", "g");
            Select("別");
            AssertRows("o");
            Select("（カテゴリなし）");
            AssertRows("name");
        }

        [TestMethod]
        public void 設定は定義の順に表示名と入力欄を並べる()
        {
            Show("tls=1,\nlevel=1,");
            AssertRows("tls", "host");
            Assert.AreEqual("暗号化", Name("tls").Text);

            Select("（カテゴリなし）");
            AssertRows("name", "memo", "mode");
            Assert.AreEqual("名前 & 別名", Name("name").Text);
            Assert.IsFalse(Name("name").UseMnemonic);
            foreach (string key in new[] { "name", "memo", "mode" })
            {
                Control input = _group.Find(key).Control;
                Assert.IsTrue(input.Left > Name(key).Right, key);
                Assert.IsTrue(input.Right <= input.Parent.Width, key);
                Assert.IsTrue(input.Bottom <= input.Parent.Height, key);
            }

            Select("空");
            AssertRows();
        }

        [TestMethod]
        public void 一覧のチェックボックスを押すと設定の表示を切り替える()
        {
            Show("tls=1,\nlevel=1,");
            _panel.CreateControl();

            ClickCheckBox("通信");
            Assert.AreEqual(false, Node("通信").IsChecked);
            Assert.IsFalse(_group.GetState("tls").IsVisible);
            AssertRows();

            // 選んでいないカテゴリのチェックを切り替えても、選択は変えない。
            ClickCheckBox("詳細");
            Assert.IsFalse(_group.GetState("level").IsVisible);
            Assert.AreSame(Node("通信"), Tree.SelectedNode);

            ClickCheckBox("通信");
            Assert.AreEqual(true, Node("通信").IsChecked);
            AssertRows("tls", "host");
        }

        [TestMethod]
        public void 下位のカテゴリのチェックを外すと行を詰めて一覧にも反映する()
        {
            ShowTree();
            int top = Category("子2").Top;

            Category("子1").Checked = false;
            AssertRows("p", "[子1]", "[子2]", "c2");
            Assert.AreEqual(false, Node("子1").IsChecked);
            Assert.IsTrue(Category("子2").Top < top);

            _group.SetCategoryChecked("子1", true);
            Assert.IsTrue(Category("子1").Checked);
            AssertRows("p", "[子1]", "c1", "[孫]", "g", "[子2]", "c2");
            Assert.AreEqual(top, Category("子2").Top);
        }

        [TestMethod]
        public void CheckBoxのNameを変えても対応するカテゴリは変わらない()
        {
            ShowTree();
            CheckBox first = Category("子1");
            CheckBox second = Category("子2");
            first.Name = "子2.Category";
            second.Name = "子1.Category";

            first.Checked = false;

            Assert.IsFalse(_group.IsCategoryChecked("子1"));
            Assert.IsTrue(_group.IsCategoryChecked("子2"));
        }

        [TestMethod]
        public void 上位のチェックを外すと下位のカテゴリも隠し戻すと元のチェックで表示する()
        {
            ShowTree();
            _panel.CreateControl();
            _group.SetCategoryChecked("子1", false);
            Select("子2");

            ClickCheckBox("親");
            // 隠れたカテゴリの代わりに、上位のカテゴリを選ぶ。
            Assert.AreSame(Node("親"), Tree.SelectedNode);
            Assert.IsTrue(GetBounds("GetRowBounds", Node("子2")).IsEmpty);
            Assert.IsFalse(GetBounds("GetRowBounds", Node("別")).IsEmpty);
            AssertRows();

            ClickCheckBox("親");
            Assert.IsFalse(GetBounds("GetRowBounds", Node("子2")).IsEmpty);
            Assert.IsTrue(GetBounds("GetRowBounds", Node("孫")).IsEmpty);
            Assert.AreEqual(false, Node("子1").IsChecked);
            AssertRows("p", "[子1]", "[子2]", "c2");
        }

        [TestMethod]
        public void 選んでいないカテゴリのエラーの数を上位のカテゴリにも表示する()
        {
            ShowTree();
            Select("別");
            Assert.AreEqual("親", Node("親").Text);

            _group.Find("g").Value = "#";
            Assert.AreEqual("孫（エラー 1 件）", Node("孫").Text);
            Assert.AreEqual("子1（エラー 1 件）", Node("子1").Text);
            Assert.AreEqual("子2", Node("子2").Text);
            _group.Find("p").Value = "#";
            Assert.AreEqual("親（エラー 2 件）", Node("親").Text);

            _group.SetCategoryChecked("子1", false);
            Assert.AreEqual("子1", Node("子1").Text);
            Assert.AreEqual("親（エラー 1 件）", Node("親").Text);
            _group.Find("p").Value = "";
            Assert.AreEqual("親", Node("親").Text);
        }

        [TestMethod]
        public void 未入力の必須の設定もエラーとして数える()
        {
            Show("");
            Assert.AreEqual("（カテゴリなし）（エラー 1 件）", Tree.GetAllNodes().Last().Text);
            _group.Find("name").Value = "a";
            Assert.AreEqual("（カテゴリなし）", Tree.GetAllNodes().Last().Text);
        }

        [TestMethod]
        public void 設定を指定するとカテゴリを選んで見える位置までスクロールする()
        {
            ShowMany(1000);
            _panel.CreateControl();
            Select("（カテゴリなし）");

            _panel.SelectSetting(_panel.Source.Definitions.GetPlaces("k900")[0]);

            Assert.AreSame(Node("多い"), Tree.SelectedNode);
            Control input = _group.Find("k900").Control;
            Assert.IsNotNull(input.Parent);
            Assert.IsTrue(input.Top >= 0 && input.Bottom <= input.Parent.Height);

            _group.SetCategoryChecked("多い", false);
            Select("（カテゴリなし）");
            _panel.SelectSetting(_panel.Source.Definitions.GetPlaces("k900")[0]);
            Assert.AreSame(Node("（カテゴリなし）"), Tree.SelectedNode);
        }

        [TestMethod]
        public void 設定が多くても見えている行の入力欄だけを作る()
        {
            ShowMany(100000);
            _panel.CreateControl();
            VScrollBar scrollBar = ScrollBar;
            Assert.IsTrue(scrollBar.Visible);
            Assert.IsTrue(ShownKeys.Length < 30);
            Assert.AreEqual("k0", ShownKeys[0]);

            // 見えなくなった行の値は残る。
            Control first = _group.Find("k0").Control;
            first.Text = "a";
            scrollBar.Value = 50000;
            Assert.AreEqual("k50000", ShownKeys[0]);
            Assert.IsTrue(ShownKeys.Length < 30);
            Assert.IsTrue(first.IsDisposed);
            Assert.AreEqual("a", _group.CreateDocument().Entries.First().Value);

            // スクロールバーの端まで動かすと、最後の行がすべて見える。
            scrollBar.Value = scrollBar.Maximum - scrollBar.LargeChange + 1;
            Control last = _group.Find("k99999").Control;
            Assert.AreEqual("k99999", ShownKeys.Last());
            Assert.IsTrue(last.Bottom <= last.Parent.Height);

            scrollBar.Value = 0;
            Assert.AreEqual("a", _group.Find("k0").Control.Text);
            Assert.AreEqual("k0", ShownKeys[0]);
        }

        [TestMethod]
        public void 見えない行に移っても入力途中の数字を失わない()
        {
            var definitions = new SettingDefinitions(
                Enumerable.Range(0, 100).Select(i => new NumberDefinition("k" + i, 0, 1000)));
            _group = new SettingInputGroup(
                new DependencyRuleSet(definitions, new DependencyRule[0]), new ConfigDocument());
            _panel.Source = _group;
            _panel.CreateControl();
            _group.Find("k0").Control.Controls.OfType<TextBox>().Single().Text = "7";

            ScrollBar.Value = 50;

            Assert.AreEqual("7", _group.GetValue("k0"));
        }

        [TestMethod]
        public void 設定のチェックを外すと入力欄を無効にして書かない()
        {
            ShowTree();
            Select("子1");
            Control input = _group.Find("c1").Control;
            Assert.IsTrue(Check("c1").Checked);
            string text = _group.CreatePreviewText();
            StringAssert.Contains(text, "c1=");

            Check("c1").Checked = false;
            Assert.IsFalse(input.Enabled);
            Assert.IsTrue(Check("c1").Enabled);
            Assert.IsFalse(_group.CreatePreviewText().Contains("c1="));

            _group.SetSettingChecked("c1", true);
            Assert.IsTrue(Check("c1").Checked);
            Assert.IsTrue(input.Enabled);
            Assert.AreEqual(text, _group.CreatePreviewText());
        }

        [TestMethod]
        public void 無効な設定はチェックも操作できない()
        {
            ShowMany(60);
            _group.SetCategoryChecked("多い", true);
            _group.SetSettingChecked("k0", false);
            using (var form = new Form { ClientSize = new Size(500, 200) })
            {
                _panel.Dock = DockStyle.Fill;
                form.Controls.Add(_panel);
                form.Show();
                // 値を入力できない設定は、チェックボックスを選び、次に移る時は入力欄を飛ばす。
                _panel.SelectFirstInput();
                Assert.IsTrue(Check("k0").Focused);
                Assert.IsTrue(PressKey(Keys.Tab));
                Assert.IsTrue(Check("k1").Focused);
                Assert.IsTrue(PressKey(Keys.Tab | Keys.Shift));
                Assert.IsTrue(Check("k0").Focused);

                _panel.SelectSetting(_panel.Source.Definitions.GetPlaces("k51")[0]);
                Assert.IsTrue(Check("k51").Checked);
                Assert.IsFalse(Check("k51").Enabled);
                _group.SetSettingChecked("none", false);
                // チェックを外した設定の値は、条件の中では空のまま変わらない。
                Assert.IsFalse(Check("k51").Enabled);
                _group.SetSettingChecked("none", true);
                _group.Find("none").Value = "x";
                Assert.IsTrue(Check("k51").Enabled);
                form.Controls.Remove(_panel);
            }
        }

        [TestMethod]
        public void Tabキーで見えていない行の入力欄にも移る()
        {
            using (var form = new Form { ClientSize = new Size(500, 200) })
            {
                ShowMany(100);
                _group.SetCategoryChecked("多い", true);
                _panel.Dock = DockStyle.Fill;
                form.Controls.Add(_panel);
                form.Show();
                _panel.SelectFirstInput();
                Assert.AreEqual("k0", FocusedKey);

                for (int i = 1; i < 100; i++)
                {
                    // 行ごとに、チェックボックス、入力欄の順に移る。
                    Assert.IsTrue(PressKey(Keys.Tab));
                    Assert.IsTrue(Check("k" + (i == 51 ? 52 : i)).Focused);
                    Assert.IsTrue(PressKey(Keys.Tab));
                    // 無効な設定は飛ばす。
                    i += i == 51 ? 1 : 0;
                    Assert.AreEqual("k" + i, FocusedKey);
                    Control input = _group.Find("k" + i).Control;
                    Assert.IsTrue(input.Top >= 0 && input.Bottom <= input.Parent.Height, "k" + i);
                }
                for (int i = 98; i >= 0; i--)
                {
                    Assert.IsTrue(PressKey(Keys.Tab | Keys.Shift));
                    Assert.IsTrue(Check(FocusedKey).Focused);
                    Assert.IsTrue(PressKey(Keys.Tab | Keys.Shift));
                    i -= i == 51 ? 1 : 0;
                    Assert.AreEqual("k" + i, FocusedKey);
                }

                // 操作している入力欄は、スクロールして見えなくなっても残す。
                Control first = _group.Find("k0").Control;
                ScrollBar.Value = 60;
                Assert.IsFalse(first.IsDisposed);
                Assert.IsTrue(first.Focused);
                Assert.IsTrue(first.Bottom < 0);
                form.Controls.Remove(_panel);
            }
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
            _panel.Size = new Size(400, 4000);

            Assert.IsTrue(Viewport.HorizontalScroll.Visible);
            Control input = _group.Find("k").Control;
            Assert.IsTrue(input.Left > Name("k").Right);
            Assert.IsTrue(input.Right <= input.Parent.Width);
            Assert.IsTrue(Category("c99").Right <= input.Parent.Width);
        }

        [TestMethod]
        public void 必須かどうかが変わると印も変わる()
        {
            Show("tls=0,", @"{""target"":""host"",""require"":true,""when"":{""key"":""tls"",""equals"":1}}");
            Assert.IsFalse(IsMarked("host"));

            _group.Find("tls").Value = "1";
            Assert.IsTrue(IsMarked("host"));
            Assert.AreEqual("*", Mark("host").Text);
            Assert.AreEqual(Color.Red, Mark("host").ForeColor);
            Assert.AreEqual(Name("host").Top, Mark("host").Top);

            _group.Find("tls").Value = "0";
            Assert.IsFalse(IsMarked("host"));

            Select("（カテゴリなし）");
            Assert.IsTrue(IsMarked("name"));
            Assert.IsFalse(IsMarked("memo"));
        }

        [TestMethod]
        public void 無効な間は必須の印を表示しない()
        {
            Show("tls=0,\nlevel=1,", @"{""target"":""level"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}}");
            Select("詳細");
            Assert.IsTrue(IsMarked("level"));

            _group.Find("tls").Value = "1";
            Assert.IsFalse(IsMarked("level"));
            Assert.IsTrue(Name("level").Visible);
            Assert.IsFalse(_group.Find("level").Control.Enabled);

            _group.Find("tls").Value = "0";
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

            _panel.Width = 330;
            Assert.IsTrue(Viewport.HorizontalScroll.Visible);
            Assert.IsTrue(host.Width >= 50);
            Assert.IsTrue(host.Parent.Width > Viewport.ClientSize.Width);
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
        public void 表示名が画面より高くても入力欄が見える()
        {
            var definitions = new SettingDefinitions(new[]
            {
                new TextDefinition("tall", null, string.Join("\n", Enumerable.Repeat("行", 100)))
            });
            _group = new SettingInputGroup(
                new DependencyRuleSet(definitions, new DependencyRule[0]), new ConfigDocument());
            _panel.Source = _group;
            _panel.CreateControl();

            Control input = _group.Find("tall").Control;
            Assert.IsTrue(Name("tall").Height > input.Parent.Height * 2);
            Assert.IsTrue(input.Top >= 0 && input.Bottom <= input.Parent.Height);
        }

        [TestMethod]
        public void 高さが足りない時だけ縦にスクロールする()
        {
            Show("tls=1,\nlevel=1,");
            // スクロールバーは、ウィンドウを作るまで表示されない。
            _panel.CreateControl();
            Assert.IsFalse(ScrollBar.Visible);

            _panel.Height = 40;
            Assert.IsTrue(ScrollBar.Visible);
            Assert.IsTrue(_group.Find("tls").Control.Right <= Viewport.ClientSize.Width);
        }

        [TestMethod]
        public void 選択の入力欄でホイールを回すと一覧をスクロールする()
        {
            Show("tls=1,\nmode=b,");
            Select("（カテゴリなし）");
            _panel.CreateControl();
            Control mode = _group.Find("mode").Control;
            _panel.Height = 100;
            Assert.IsNotNull(mode.Parent);
            Assert.AreEqual(0, ScrollBar.Value);

            // 処理済みにすれば、Windows の ComboBox は選択を変えない。
            _panel.Height = 70;
            Assert.IsTrue(RollWheel("mode").Handled);

            Assert.AreEqual("b", _group.GetValue("mode"));
        }

        [TestMethod]
        public void 何もない所でホイールを回すと一覧をスクロールする()
        {
            ShowMany(100);
            _panel.CreateControl();

            Assert.IsTrue(RollWheel(Viewport, -120).Handled);
            Assert.IsTrue(ScrollBar.Value > 0);

            Assert.IsTrue(RollWheel(Viewport, 120).Handled);
            Assert.AreEqual(0, ScrollBar.Value);
        }

        [TestMethod]
        public void 数字の入力欄でホイールを回しても値を変えない()
        {
            Show("level=5,");
            Select("詳細");

            // 処理済みにしなければ、Windows が親の画面に渡してスクロールする。
            Assert.IsFalse(RollWheel("level").Handled);

            Assert.AreEqual("5", _group.Find("level").Value);
        }

        [TestMethod]
        public void 別の設定を指定すると並べ直して前のControlを破棄する()
        {
            Show("tls=1,\nname=old,");
            Select("（カテゴリなし）");
            SettingInputGroup previous = _group;
            Control input = previous.Find("name").Control;

            _group = CreateGroup("name=new,", "");
            _panel.Source = _group;

            // 選んでいたカテゴリは引き継ぐ。
            AssertRows("name", "memo", "mode");
            Assert.AreEqual("new", _group.Find("name").Control.Text);
            Assert.IsTrue(input.IsDisposed);
            previous.Dispose();

            Select("通信");
            AssertRows();
            _group.SetCategoryChecked("通信", true);
            AssertRows("tls", "host");
        }

        [TestMethod]
        public void 別の設定を指定すると先頭から表示する()
        {
            ShowMany(100);
            _panel.CreateControl();
            ScrollBar.Value = 50;
            SettingInputGroup previous = _group;

            ShowMany(100);
            previous.Dispose();

            Assert.AreEqual(0, ScrollBar.Value);
            Assert.AreEqual("k0", ShownKeys[0]);
        }

        [TestMethod]
        public void 設定にnullを指定すると何も表示しない()
        {
            Show("");

            _panel.Source = null;

            Assert.AreEqual(0, Tree.Nodes.Count);
            Assert.AreEqual(0, ShownKeys.Length);
        }

        [TestMethod]
        public void 設定が1つもない定義も表示できる()
        {
            _group = new SettingInputGroup(
                new DependencyRuleSet(new SettingDefinitions(new SettingDefinition[0]), new DependencyRule[0]),
                new ConfigDocument());

            _panel.Source = _group;

            Assert.AreEqual(0, Tree.Nodes.Count);
            Assert.AreEqual(0, ShownKeys.Length);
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

        /// <summary>カテゴリ「多い」に count 件の文字の設定 k0、k1、… を持ち、k51 だけが無効な状態を表示します。</summary>
        private void ShowMany(int count)
        {
            List<TextDefinition> items = Enumerable.Range(0, count).Select(i => new TextDefinition("k" + i)).ToList();
            var none = new TextDefinition("none");
            var rules = new List<DependencyRule>
            {
                new DependencyRule(
                    items[51], new ComparisonCondition(none, ComparisonOperator.Equal, string.Empty), true)
            };
            _group = new SettingInputGroup(
                new DependencyRuleSet(
                    new SettingDefinitions(
                        items.Concat(new[] { none }), new[] { new CategoryDefinition("多い", items.Select(d => d.Key)) }),
                    rules),
                new ConfigDocument());
            _panel.Source = _group;
        }

        private LargeTreeView Tree
        {
            get { return GetDescendants(_panel).OfType<LargeTreeView>().Single(); }
        }

        private Panel Viewport
        {
            get { return (Panel)List.Controls.OfType<ScrollableControl>().Single(); }
        }

        private VScrollBar ScrollBar
        {
            get { return List.Controls.OfType<VScrollBar>().Single(); }
        }

        private SettingListPanel List
        {
            get { return GetDescendants(_panel).OfType<SettingListPanel>().Single(); }
        }

        /// <summary>入力欄が見えている設定のキー。上から順に並びます。</summary>
        private string[] ShownKeys
        {
            get
            {
                return GetDescendants(List).OfType<Label>()
                    .Where(l => l.Name.EndsWith(".Label", StringComparison.Ordinal) && l.Top >= 0)
                    .OrderBy(l => l.Top).Select(l => l.Name.Substring(0, l.Name.Length - ".Label".Length)).ToArray();
            }
        }

        private string FocusedKey
        {
            get
            {
                return _group.Definitions.Items.Select(d => d.Key)
                    .Where(k => _panel.Controls.Find(k + ".Label", true).Length > 0)
                    .SingleOrDefault(k => _group.Find(k).Control.Focused || Check(k).Focused);
            }
        }

        private static IEnumerable<Control> GetDescendants(Control parent)
        {
            return parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(GetDescendants(c)));
        }

        private LargeTreeNode Node(string name)
        {
            return Tree.GetAllNodes().Single(n => n.Text == name || n.Text.StartsWith(name + "（エラー"));
        }

        private void Select(string name)
        {
            Tree.SelectedNode = Node(name);
        }

        private Rectangle GetBounds(string method, LargeTreeNode node)
        {
            return (Rectangle)typeof(LargeTreeView).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(Tree, new object[] { node });
        }

        private void ClickCheckBox(string name)
        {
            Rectangle bounds = GetBounds("GetCheckBoxBounds", Node(name));
            Assert.IsFalse(bounds.IsEmpty);
            typeof(Control).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(
                Tree,
                new object[] { new MouseEventArgs(MouseButtons.Left, 1, bounds.Left + 2, bounds.Top + 2, 0) });
        }

        private bool PressKey(Keys key)
        {
            string focusedKey = FocusedKey;
            Control focused = Check(focusedKey).Focused ? Check(focusedKey) : _group.Find(focusedKey).Control;
            return (bool)typeof(Control).GetMethod("ProcessDialogKey", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(focused, new object[] { key });
        }

        private HandledMouseEventArgs RollWheel(string key)
        {
            return RollWheel(_group.Find(key).Control, -120);
        }

        private static HandledMouseEventArgs RollWheel(Control control, int delta)
        {
            var e = new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, delta);
            typeof(Control).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(control, new object[] { e });
            return e;
        }

        private CheckBox Category(string name)
        {
            return (CheckBox)_panel.Controls.Find(name + ".Category", true).Single();
        }

        private CheckBox Check(string key)
        {
            return (CheckBox)_panel.Controls.Find(key + ".Check", true).Single();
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
            rows.AddRange(GetDescendants(List).OfType<CheckBox>()
                .Where(c => c.Name.EndsWith(".Category", StringComparison.Ordinal))
                .Select(c => new KeyValuePair<string, Control>("[" + c.Text + "]", c)));
            rows.AddRange(ShownKeys.Select(k => new KeyValuePair<string, Control>(k, _group.Find(k).Control)));
            rows = rows.OrderBy(r => r.Value.Top).ToList();

            CollectionAssert.AreEqual(expected, rows.Select(r => r.Key).ToArray());
            for (int i = 0; i < rows.Count; i++)
            {
                Assert.IsTrue(rows[i].Value.Visible, rows[i].Key);
                Assert.IsTrue(i == 0 || rows[i].Value.Top >= rows[i - 1].Value.Bottom, rows[i].Key);
            }
        }
    }
}
