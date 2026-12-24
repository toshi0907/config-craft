using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class MainFormTests
    {
        private MainForm _form;
        private FakeDialogs _dialogs;
        private string _folder;
        private SettingTreePanel _tree;
        private PreviewTextBox _preview;

        [TestInitialize]
        public void Initialize()
        {
            _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
            _dialogs = new FakeDialogs();
            var definitions = new SettingDefinitions(
                new SettingDefinition[]
                {
                    new TextDefinition("host"),
                    new NumberDefinition("port", 1, 65535, 1, 0, "ポート番号", null, "8080"),
                    new TextDefinition("name")
                },
                new[]
                {
                    new CategoryDefinition("通信", new[] { "host" }),
                    new CategoryDefinition("詳細", new[] { "port" }, false)
                });
            _form = new MainForm(new DependencyRuleSet(definitions, new DependencyRule[0]), _dialogs);
            SplitContainer split = _form.Controls.OfType<SplitContainer>().Single();
            _tree = split.Panel1.Controls.OfType<SettingTreePanel>().Single();
            _preview = split.Panel2.Controls.OfType<PreviewTextBox>().Single();
        }

        [TestCleanup]
        public void Cleanup()
        {
            _form.Dispose();
            Directory.Delete(_folder, true);
        }

        [TestMethod]
        public void 起動時は新しい設定ファイルの状態で表示する()
        {
            CollectionAssert.AreEqual(
                new[] { true, false }, _tree.Source.CategoryCheckBoxes.Select(c => c.Checked).ToArray());
            Assert.AreEqual("host=,\r\nname=,\r\n", _preview.Text);
        }

        [TestMethod]
        public void 値の変更とカテゴリの切り替えをプレビューに反映する()
        {
            _tree.Source.Find("host").Control.Text = "a";
            Assert.AreEqual("host=a,\r\nname=,\r\n", _preview.Text);

            _tree.Source.CategoryCheckBoxes[1].Checked = true;
            Assert.AreEqual("host=a,\r\nport=8080,\r\nname=,\r\n", _preview.Text);

            _tree.Source.CategoryCheckBoxes[0].Checked = false;
            Assert.AreEqual("port=8080,\r\nname=,\r\n", _preview.Text);
        }

        [TestMethod]
        public void 新規作成するとすべての設定を初期値に戻す()
        {
            Open("app.txt", "# 説明\r\nhost=a,\r\nport=1,\r\nname=b,\r\n");

            _form.CreateNewFile();

            Assert.AreEqual("無題 - ConfigCraft", _form.Text);
            Assert.AreEqual("host=,\r\nname=,\r\n", _preview.Text);
            Assert.AreEqual("8080", _tree.Source.Find("port").Value);
            // 開いていたファイルには上書きしない。
            Assert.IsFalse(_form.SaveFile());
            Assert.AreEqual(1, _dialogs.SaveCount);
            Assert.IsNull(_dialogs.CurrentPath);
        }

        [TestMethod]
        public void 開いたファイルの値とファイル名を表示する()
        {
            string text = "# 説明\r\nport=1,\r\nname=b,\r\n";
            Open("app.txt", text);

            Assert.AreEqual("app.txt - ConfigCraft", _form.Text);
            Assert.AreEqual("1", _tree.Source.Find("port").Control.Text);
            Assert.AreEqual("b", _tree.Source.Find("name").Control.Text);
            CollectionAssert.AreEqual(
                new[] { false, true }, _tree.Source.CategoryCheckBoxes.Select(c => c.Checked).ToArray());
            Assert.AreEqual(text, _preview.Text);
        }

        [TestMethod]
        public void 開くファイルの選択を取り消すと何も変えない()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.PathToOpen = null;

            _form.OpenFile();

            AssertEditing("app.txt", "name=c,\r\n");
            Assert.AreEqual(0, _dialogs.Errors.Count);
        }

        [TestMethod]
        public void 読み込みに失敗すると理由を表示して編集中の内容を残す()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";

            Open("broken.txt", "name=x,\r\nhost\r\n");

            StringAssert.Contains(_dialogs.Errors.Single(), "「broken.txt」");
            StringAssert.Contains(_dialogs.Errors.Single(), "2行目");
            AssertEditing("app.txt", "name=c,\r\n");
            // 保存先も元のファイルのままにする。
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("name=c,\r\n", Read("app.txt"));
        }

        [TestMethod]
        public void 開いているファイルに上書き保存する()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";

            Assert.IsTrue(_form.SaveFile());

            Assert.AreEqual("name=c,\r\n", Read("app.txt"));
            Assert.AreEqual(0, _dialogs.SaveCount);
            AssertEditing("app.txt", "name=c,\r\n");
        }

        [TestMethod]
        public void ファイルがない状態の上書き保存は保存先を選ぶ()
        {
            _dialogs.PathToSave = GetPath("new.txt");

            Assert.IsTrue(_form.SaveFile());
            _tree.Source.Find("name").Control.Text = "c";
            Assert.IsTrue(_form.SaveFile());

            // 2回目は、選んだファイルに上書きする。
            Assert.AreEqual(1, _dialogs.SaveCount);
            Assert.AreEqual("host=,\r\nname=c,\r\n", Read("new.txt"));
            Assert.AreEqual("new.txt - ConfigCraft", _form.Text);
        }

        [TestMethod]
        public void 名前を付けて保存すると以後はそのファイルに保存する()
        {
            Open("app.txt", "name=b,\r\n");
            _dialogs.PathToSave = GetPath("copy.txt");

            Assert.IsTrue(_form.SaveFileAs());
            _tree.Source.Find("name").Control.Text = "c";
            Assert.IsTrue(_form.SaveFile());

            Assert.AreEqual(GetPath("app.txt"), _dialogs.CurrentPath);
            Assert.AreEqual("name=b,\r\n", Read("app.txt"));
            Assert.AreEqual("name=c,\r\n", Read("copy.txt"));
            Assert.AreEqual("copy.txt - ConfigCraft", _form.Text);
        }

        [TestMethod]
        public void 保存先の選択を取り消すと保存せず失敗を返す()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";

            Assert.IsFalse(_form.SaveFileAs());

            Assert.AreEqual("name=b,\r\n", Read("app.txt"));
            Assert.AreEqual(0, _dialogs.Errors.Count);
            AssertEditing("app.txt", "name=c,\r\n");
        }

        [TestMethod]
        public void 定義に合わない値があれば対象と理由を表示して保存しない()
        {
            Open("app.txt", "port=70000,\r\nname=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";

            Assert.IsFalse(_form.SaveFile());
            Assert.IsFalse(_form.SaveFileAs());

            Assert.AreEqual(2, _dialogs.Errors.Count);
            foreach (string error in _dialogs.Errors)
            {
                StringAssert.Contains(error, "ポート番号（port）: 「70000」は最大値 65535 を超えています。");
            }
            Assert.AreEqual(0, _dialogs.SaveCount);
            Assert.AreEqual("port=70000,\r\nname=b,\r\n", Read("app.txt"));
            Assert.AreEqual("c", _tree.Source.Find("name").Value);
        }

        [TestMethod]
        public void 保存できない設定が多ければ件数を示して省く()
        {
            var definitions = new SettingDefinitions(
                Enumerable.Range(1, 12).Select(i => new FlagDefinition("f" + i)), new CategoryDefinition[0]);
            using (var form = new MainForm(new DependencyRuleSet(definitions, new DependencyRule[0]), _dialogs))
            {
                _dialogs.PathToOpen = GetPath("app.txt");
                File.WriteAllText(
                    _dialogs.PathToOpen, string.Concat(Enumerable.Range(1, 12).Select(i => "f" + i + "=2,\r\n")));
                form.OpenFile();

                Assert.IsFalse(form.SaveFile());
            }

            string error = _dialogs.Errors.Single();
            StringAssert.Contains(error, "f10: ");
            Assert.IsFalse(error.Contains("f11: "));
            StringAssert.Contains(error, "ほか 2 件");
        }

        [TestMethod]
        public void 書き込みに失敗すると理由を表示して編集中の内容を残す()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.PathToSave = Path.Combine(GetPath("none"), "copy.txt");

            Assert.IsFalse(_form.SaveFileAs());

            StringAssert.Contains(_dialogs.Errors.Single(), "「copy.txt」を保存できません。");
            AssertEditing("app.txt", "name=c,\r\n");
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("name=c,\r\n", Read("app.txt"));
        }

        [TestMethod]
        public void 入力途中の数字を確定してから保存する()
        {
            Open("app.txt", "port=1,\r\n");
            _tree.Source.Find("port").Control.Controls.OfType<TextBox>().Single().Text = "25";

            Assert.IsTrue(_form.SaveFile());

            StringAssert.Contains(Read("app.txt"), "port=25,\r\n");
        }

        [TestMethod]
        public void 入力途中の数字は新しい内容に影響しない()
        {
            Open("app.txt", "port=1,\r\n");
            _tree.Source.Find("port").Control.Controls.OfType<TextBox>().Single().Text = "25";

            Open("other.txt", "port=2,\r\n");

            Assert.AreEqual("2", _tree.Source.Find("port").Value);
            Assert.AreEqual("port=2,\r\nname=,\r\n", _preview.Text);
        }

        [TestMethod]
        public void ファイルのメニューから操作できる()
        {
            var file = (ToolStripMenuItem)_form.MainMenuStrip.Items.Cast<ToolStripItem>().Single();
            ToolStripMenuItem[] items = file.DropDownItems.Cast<ToolStripMenuItem>().ToArray();
            CollectionAssert.AreEqual(
                new[] { Keys.Control | Keys.N, Keys.Control | Keys.O, Keys.Control | Keys.S,
                    Keys.Control | Keys.Shift | Keys.S },
                items.Select(i => i.ShortcutKeys).ToArray());

            _dialogs.PathToOpen = GetPath("app.txt");
            File.WriteAllText(_dialogs.PathToOpen, "name=b,\r\n");
            items[1].PerformClick();
            Assert.AreEqual("app.txt - ConfigCraft", _form.Text);

            _tree.Source.Find("name").Control.Text = "c";
            items[2].PerformClick();
            Assert.AreEqual("name=c,\r\n", Read("app.txt"));

            _dialogs.PathToSave = GetPath("copy.txt");
            items[3].PerformClick();
            Assert.AreEqual("copy.txt - ConfigCraft", _form.Text);

            items[0].PerformClick();
            Assert.AreEqual("無題 - ConfigCraft", _form.Text);
        }

        private string GetPath(string name)
        {
            return Path.Combine(_folder, name);
        }

        private string Read(string name)
        {
            return File.ReadAllText(GetPath(name));
        }

        private void Open(string name, string text)
        {
            File.WriteAllText(GetPath(name), text);
            _dialogs.PathToOpen = GetPath(name);
            _form.OpenFile();
        }

        private void AssertEditing(string fileName, string text)
        {
            Assert.AreEqual(fileName + " - ConfigCraft", _form.Text);
            Assert.AreEqual(text, _preview.Text);
        }

        /// <summary>画面を表示せず、決めておいた結果を返します。</summary>
        private sealed class FakeDialogs : IFileDialogs
        {
            public FakeDialogs()
            {
                Errors = new List<string>();
            }

            /// <summary>選んだことにするファイル。null なら取り消したことにします。</summary>
            public string PathToOpen { get; set; }

            /// <summary>選んだことにする保存先。null なら取り消したことにします。</summary>
            public string PathToSave { get; set; }

            public int SaveCount { get; private set; }

            /// <summary>最後に保存先を選んだ時に渡された、開いているファイル。</summary>
            public string CurrentPath { get; private set; }

            public List<string> Errors { get; private set; }

            public string SelectFileToOpen(IWin32Window owner)
            {
                return PathToOpen;
            }

            public string SelectFileToSave(IWin32Window owner, string currentPath)
            {
                SaveCount++;
                CurrentPath = currentPath;
                return PathToSave;
            }

            public void ShowError(IWin32Window owner, string message)
            {
                Errors.Add(message);
            }
        }
    }
}
