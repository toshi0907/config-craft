using System;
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
    public class PreviewPanelTests
    {
        private const string Config = "# 接続先\nhost=a,\n\ntls=0,\nlevel=2,\nother=z,";

        private SettingInputGroup _group;
        private PreviewPanel _preview;

        [TestInitialize]
        public void Initialize()
        {
            _preview = new PreviewPanel();
        }

        [TestCleanup]
        public void Cleanup()
        {
            _preview.Dispose();
            if (_group != null)
            {
                _group.Dispose();
            }
        }

        [TestMethod]
        public void 複数行を表示する読み取り専用の欄になる()
        {
            TextBox textBox = _preview.Controls.OfType<TextBox>().Single();
            Assert.IsTrue(textBox.Multiline);
            Assert.IsTrue(textBox.ReadOnly);
            Assert.AreEqual("", _preview.Text);
        }

        [TestMethod]
        public void 保存する内容と同じ文字列を表示する()
        {
            Create("");

            Assert.AreEqual("# 接続先\r\nhost=a,\r\n\r\ntls=0,\r\nlevel=2,\r\nother=z,\r\n", _preview.Text);
            Assert.AreEqual(_group.CreateDocument().ToText(), _preview.Text);
            Assert.AreEqual(_preview.Text, _preview.Controls.OfType<TextBox>().Single().Text);
        }

        [TestMethod]
        public void 内容が多い時は値が変わらなくなってから更新する()
        {
            var definitions = new SettingDefinitions(
                Enumerable.Range(0, 3000).Select(i => new TextDefinition("k" + i)));
            _group = new SettingInputGroup(
                new DependencyRuleSet(definitions, new DependencyRule[0]), new ConfigDocument());
            _preview.Source = _group;
            LargeTextView view = _preview.Controls.OfType<LargeTextView>().Single();
            view.SelectAll();
            Assert.AreEqual(_group.CreateDocument().ToText(), view.SelectedText);
            Assert.AreEqual(string.Empty, _preview.Controls.OfType<TextBox>().Single().Text);
            int count = 0;
            _preview.TextChanged += (sender, e) => count++;

            string before = _preview.Text;
            _group.Find("k0").Value = "a";
            _group.Find("k0").Value = "ab";
            Assert.IsTrue(_preview.IsUpdatePending);
            Assert.AreEqual(before, _preview.Text);

            DateTime limit = DateTime.Now.AddSeconds(10);
            while (_preview.IsUpdatePending && DateTime.Now < limit)
            {
                Application.DoEvents();
            }
            StringAssert.StartsWith(_preview.Text, "k0=ab,\r\nk1=,\r\n");
            Assert.AreEqual(1, count);
        }

        [TestMethod]
        public void 内容が多くても直接編集できる()
        {
            var definitions = new SettingDefinitions(
                Enumerable.Range(0, 3000).Select(i => new TextDefinition("k" + i)));
            _group = new SettingInputGroup(
                new DependencyRuleSet(definitions, new DependencyRule[0]), new ConfigDocument());
            _preview.Source = _group;
            // まだ表示していない変更も、編集する内容に含める。
            _group.Find("k2999").Value = "a";
            Assert.IsTrue(_preview.IsUpdatePending);

            _preview.BeginEdit();

            TextBox textBox = _preview.Controls.OfType<TextBox>().Single();
            Assert.IsTrue(_preview.IsEditing);
            Assert.AreEqual(_group.CreateDocument().ToText(), textBox.Text);
            Assert.AreEqual(0, textBox.MaxLength);
            _preview.EndEdit();
            Assert.AreEqual(string.Empty, textBox.Text);
        }

        [TestMethod]
        public void 直接の編集を取り消すと元の表示に戻る()
        {
            Create("");
            string before = _preview.Text;
            TextBox textBox = _preview.Controls.OfType<TextBox>().Single();
            _preview.BeginEdit();
            Assert.IsFalse(textBox.ReadOnly);
            Assert.IsFalse(_preview.HasEdits);

            textBox.Text = "host=b,";
            Assert.IsTrue(_preview.HasEdits);
            Assert.AreEqual("host=b,", _preview.EditedText);
            _preview.EndEdit();

            Assert.IsFalse(_preview.IsEditing);
            Assert.IsTrue(textBox.ReadOnly);
            Assert.AreEqual(before, textBox.Text);
            Assert.AreEqual(before, _group.CreatePreviewText());
        }

        [TestMethod]
        public void 保存できない間は直接編集できない()
        {
            Create(@"{""target"":""level"",""min"":3,""when"":{""key"":""tls"",""equals"":0}}");
            _preview.BeginEdit();
            Assert.IsFalse(_preview.IsEditing);
        }

        [TestMethod]
        public void 内容が多くても選んだ文字を取り出せる()
        {
            using (var view = new LargeTextView { Size = new Size(300, 200) })
            {
                view.SetText(string.Concat(Enumerable.Range(0, 100000).Select(i => i + "\r\n")), false);
                Press(view, Keys.Down);
                Press(view, Keys.Right);
                Press(view, Keys.Right);
                Press(view, Keys.Down | Keys.Shift);
                Press(view, Keys.End | Keys.Shift);
                // 1 の行の次の行の先頭から、その次の行の終わりまで。
                Assert.AreEqual("2\r\n3", view.SelectedText);

                Press(view, Keys.End | Keys.Control);
                Assert.AreEqual(string.Empty, view.SelectedText);
                Assert.IsTrue(view.TopLine > 99900);
                Press(view, Keys.Up | Keys.Shift);
                Assert.AreEqual("99999\r\n", view.SelectedText);

                // 見ていた行を保って置き換えても、行が減れば最後の行までに収める。
                view.SetText("a\r\nb", true);
                Assert.AreEqual(0, view.TopLine);
                view.SelectAll();
                Assert.AreEqual("a\r\nb", view.SelectedText);
            }
        }

        [TestMethod]
        public void 文字は1文字ごとに反映する()
        {
            Create("");
            Control host = _group.Find("host").Control;

            host.Text = "ab";
            StringAssert.Contains(_preview.Text, "host=ab,\r\n");

            host.Text = "abc";
            StringAssert.Contains(_preview.Text, "host=abc,\r\n");
        }

        [TestMethod]
        public void 数字は確定した時に反映する()
        {
            Create("");
            Control level = _group.Find("level").Control;
            Control levelText = level.Controls.OfType<TextBox>().Single();

            levelText.Text = "3";
            StringAssert.Contains(_group.CreatePreviewText(), "level=2,");
            StringAssert.Contains(_preview.Text, "level=2,");

            decimal committed = ((NumericUpDown)level).Value;
            Assert.AreEqual(3m, committed);
            StringAssert.Contains(_preview.Text, "level=3,");
        }

        [TestMethod]
        public void 依存関係による変更をまとめて反映する()
        {
            Create(@"{""target"":""host"",""disable"":true,""when"":{""key"":""tls"",""equals"":1}},
                  {""target"":""level"",""value"":4,""when"":{""key"":""tls"",""equals"":1}}");
            int count = 0;
            _preview.TextChanged += (sender, e) => count++;

            CheckTls(true);

            Assert.AreEqual("# 接続先\r\n\r\ntls=1,\r\nlevel=4,\r\nother=z,\r\n", _preview.Text);
            Assert.AreEqual(1, count);
        }

        [TestMethod]
        public void カテゴリのチェックを切り替えると反映する()
        {
            Create(@"{""target"":""level"",""value"":4,""when"":{""key"":""tls"",""notEquals"":0}}", "tls", "host");
            string before = _preview.Text;
            int count = 0;
            _preview.TextChanged += (sender, e) => count++;

            _group.SetCategoryChecked("分類", false);
            Assert.AreEqual("# 接続先\r\n\r\nlevel=4,\r\nother=z,\r\n", _preview.Text);
            Assert.AreEqual(1, count);

            _group.SetCategoryChecked("分類", true);
            Assert.AreEqual(before.Replace("level=2", "level=4"), _preview.Text);
            Assert.AreEqual(2, count);
        }

        [TestMethod]
        public void 保存できない値を非表示にすると保存する内容を表示する()
        {
            Create(@"{""target"":""level"",""min"":3,""when"":{""key"":""tls"",""equals"":0}}", "level");
            StringAssert.StartsWith(_preview.Text, "次の設定を直すまで");

            _group.SetCategoryChecked("分類", false);

            Assert.AreEqual("# 接続先\r\nhost=a,\r\n\r\ntls=0,\r\nother=z,\r\n", _preview.Text);
        }

        [TestMethod]
        public void 保存できない間は設定と理由を表示する()
        {
            Create(@"{""target"":""level"",""min"":3,""when"":{""key"":""tls"",""equals"":1}}");
            string before = _preview.Text;

            CheckTls(true);
            Assert.AreEqual(
                "次の設定を直すまで保存できません。\r\nlevel: 最小値 3 を下回っています。\r\n",
                _preview.Text);

            CheckTls(false);
            Assert.AreEqual(before, _preview.Text);
        }

        [TestMethod]
        public void 必須の設定が未入力でも保存する内容を表示する()
        {
            Create(@"{""target"":""host"",""require"":true,""when"":{""key"":""tls"",""equals"":0}}");

            _group.Find("host").Control.Text = "";

            Assert.IsNotNull(_group.GetError("host"));
            StringAssert.Contains(_preview.Text, "host=,\r\n");
        }

        [TestMethod]
        public void プレビューの更新中に変えた値も反映する()
        {
            Create("");
            _preview.TextChanged += (sender, e) => _group.Find("level").Value = "5";

            _group.Find("host").Value = "b";

            StringAssert.Contains(_preview.Text, "host=b,");
            StringAssert.Contains(_preview.Text, "level=5,");
        }

        [TestMethod]
        public void プレビューの更新中に値が変わり続ける間は表示できないことを知らせる()
        {
            Create("");
            SettingInput host = _group.Find("host");
            bool edits = true;
            _preview.TextChanged += (sender, e) =>
            {
                if (edits)
                {
                    host.Value = host.Value == "b" ? "c" : "b";
                }
            };

            host.Value = "d";
            StringAssert.StartsWith(_preview.Text, "プレビューの更新中に値が変わり続けた");

            edits = false;
            Assert.IsTrue(_group.CanSave);
            Assert.AreEqual(_group.CreateDocument().ToText(), _preview.Text);
        }

        [TestMethod]
        public void 表示する設定を外すと空欄になり更新しない()
        {
            Create("");

            _preview.Source = null;
            Assert.AreEqual("", _preview.Text);

            _group.Find("host").Value = "b";
            Assert.AreEqual("", _preview.Text);
        }

        [TestMethod]
        public void 破棄した後に値を変えても例外にならない()
        {
            Create("");

            _preview.Dispose();
            _group.Find("host").Value = "b";

            Assert.IsNull(_preview.Source);
        }

        private static void Press(Control control, Keys key)
        {
            typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(control, new object[] { new KeyEventArgs(key) });
        }

        private void CheckTls(bool isChecked)
        {
            ((CheckBox)_group.Find("tls").Control).CheckState =
                isChecked ? CheckState.Checked : CheckState.Unchecked;
        }

        private void Create(string dependencies, params string[] categoryKeys)
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new FlagDefinition("tls"),
                new TextDefinition("host"),
                new NumberDefinition("level", 0, 10)
            }, categoryKeys.Length == 0 ? null : new[] { new CategoryDefinition("分類", categoryKeys) });
            _group = new SettingInputGroup(
                DependencyFile.Parse(@"{""dependencies"":[" + dependencies + "]}", definitions),
                ConfigDocument.Parse(Config));
            _preview.Source = _group;
        }
    }
}
