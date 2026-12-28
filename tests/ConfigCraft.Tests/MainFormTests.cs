using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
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
        private PreviewPanel _preview;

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
            _form = new MainForm(new DependencyRuleSet(definitions, new DependencyRule[0]), _folder, _dialogs);
            SplitContainer split = _form.Controls.OfType<SplitContainer>().Single();
            _tree = split.Panel1.Controls.OfType<SettingTreePanel>().Single();
            _preview = split.Panel2.Controls.OfType<PreviewPanel>().Single();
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
                new[] { true, false }, GetCategoryChecks());
            Assert.AreEqual("host=,\r\nname=,\r\n", _preview.Text);
        }

        [TestMethod]
        public void 値の変更とカテゴリの切り替えをプレビューに反映する()
        {
            _tree.Source.Find("host").Control.Text = "a";
            Assert.AreEqual("host=a,\r\nname=,\r\n", _preview.Text);

            _tree.Source.SetCategoryChecked("詳細", true);
            Assert.AreEqual("host=a,\r\nport=8080,\r\nname=,\r\n", _preview.Text);

            _tree.Source.SetCategoryChecked("通信", false);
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
                new[] { false, true }, GetCategoryChecks());
            Assert.AreEqual(text, _preview.Text);
        }

        [TestMethod]
        public void 開くファイルの選択を取り消すと何も変えない()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.PathToOpen = null;

            _form.OpenFile();

            AssertEditing("app.txt*", "name=c,\r\n");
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
            AssertEditing("app.txt*", "name=c,\r\n");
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
        public void 値にカンマかシャープを入力すると直すまで保存できない()
        {
            const string text = "name=b, # 名前\r\n";
            Open("app.txt", text);
            Control name = _tree.Source.Find("name").Control;
            foreach (string value in new[] { "a,b", "a,", "#", "a, # b" })
            {
                _dialogs.Errors.Clear();
                name.Text = value;

                // 入力した文字は消さずに、理由を表示する。
                Assert.AreEqual(value, name.Text);
                StringAssert.Contains(_preview.Text, "name: 「,」と「#」は使えません。");
                Assert.IsFalse(_form.SaveFile());
                StringAssert.Contains(_dialogs.Errors.Single(), "「,」と「#」は使えません。");
                Assert.AreEqual(text, Read("app.txt"));
            }

            name.Text = "a=c";
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("name=a=c, # 名前\r\n", Read("app.txt"));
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
            AssertEditing("app.txt*", "name=c,\r\n");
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
                StringAssert.Contains(error, "ポート番号（port）: 最大値 65535 を超えています。");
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
            using (var form = new MainForm(new DependencyRuleSet(definitions, new DependencyRule[0]), _folder, _dialogs))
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
            AssertEditing("app.txt*", "name=c,\r\n");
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
            Assert.AreEqual("port=2,\r\n", _preview.Text);
        }

        [TestMethod]
        public void ファイルのメニューから操作できる()
        {
            var file = (ToolStripMenuItem)_form.MainMenuStrip.Items[0];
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

        [TestMethod]
        public void 開いた時の文字コードのまま保存する()
        {
            foreach (int codePage in new[] { 932, 51932 })
            {
                Encoding encoding = Encoding.GetEncoding(codePage);
                Open("app.txt", "name=日本語,\r\n", encoding);
                Assert.AreEqual("日本語", _tree.Source.Find("name").Value);

                _tree.Source.Find("name").Control.Text = "設定";
                Assert.IsTrue(_form.SaveFile());
                Assert.AreEqual("name=設定,\r\n", Read("app.txt", encoding));

                // 別名で保存した後も変えない。
                _dialogs.PathToSave = GetPath("copy.txt");
                Assert.IsTrue(_form.SaveFileAs());
                Assert.AreEqual("name=設定,\r\n", Read("copy.txt", encoding));
                _tree.Source.Find("name").Control.Text = "変更";
                Assert.IsTrue(_form.SaveFile());
                Assert.AreEqual("name=変更,\r\n", Read("copy.txt", encoding));
            }
        }

        [TestMethod]
        public void 前に開いたファイルの文字コードを引き継がない()
        {
            Encoding shiftJis = Encoding.GetEncoding(932);
            Open("app.txt", "name=日本語,\r\n", shiftJis);
            _form.CreateNewFile();
            _tree.Source.Find("name").Control.Text = "新規";
            _dialogs.PathToSave = GetPath("new.txt");
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("host=,\r\nname=新規,\r\n", Read("new.txt", new UTF8Encoding(false, true)));

            Open("app.txt", "name=日本語,\r\n", shiftJis);
            Open("other.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "別";
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("name=別,\r\n", Read("other.txt", new UTF8Encoding(false, true)));

            // 開けなかったファイルの文字コードにも変えない。
            Open("broken.txt", "日本語\r\n", shiftJis);
            Assert.AreEqual(1, _dialogs.Errors.Count);
            _tree.Source.Find("name").Control.Text = "続き";
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("name=続き,\r\n", Read("other.txt", new UTF8Encoding(false, true)));
        }

        [TestMethod]
        public void 文字コードで表せない文字があれば直すまで保存しない()
        {
            Encoding shiftJis = Encoding.GetEncoding(932);
            Open("app.txt", "name=日本語,\r\n", shiftJis);
            _tree.Source.Find("name").Control.Text = "caf\u00E9";

            Assert.IsFalse(_form.SaveFile());

            StringAssert.Contains(_dialogs.Errors.Single(), "「name」に、ファイルの文字コード（Shift-JIS）で保存できない文字");
            Assert.AreEqual("name=日本語,\r\n", Read("app.txt", shiftJis));
            AssertEditing("app.txt*", "name=caf\u00E9,\r\n");

            _tree.Source.Find("name").Control.Text = "喫茶";
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("name=喫茶,\r\n", Read("app.txt", shiftJis));
        }

        [TestMethod]
        public void 設定定義ファイルを編集しても文字コードを維持する()
        {
            WriteSettings();
            Encoding shiftJis = Encoding.GetEncoding(932);
            Open("app.txt", "name=日本語,\r\n", shiftJis);
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "name");
                GetInput<TextBox>(editor, "_keyTextBox").Text = "title";
                Assert.IsTrue(editor.SaveDefinitions());
            };
            _form.EditDefinitions();

            Assert.IsTrue(_form.SaveFile());

            Assert.AreEqual("title=日本語,\r\n", Read("app.txt", shiftJis));
        }

        [TestMethod]
        public void 保存できない時は選んでいないカテゴリの設定の入力欄を選ぶ()
        {
            _tree.Source.SetCategoryChecked("詳細", true);
            _tree.Source.Find("port").Value = "70000";
            LargeTreeView categories = GetDescendants(_tree).OfType<LargeTreeView>().Single();
            Assert.AreEqual("通信", categories.SelectedNode.Text);
            Assert.IsNull(_tree.Source.Find("port").Control.Parent);

            Assert.IsFalse(_form.SaveFile());

            StringAssert.Contains(_dialogs.Errors.Single(), "ポート番号");
            Assert.AreEqual("詳細（エラー 1 件）", categories.SelectedNode.Text);
            Assert.IsNotNull(_tree.Source.Find("port").Control.Parent);
        }

        [TestMethod]
        public void 変更がある間だけタイトルに印を付ける()
        {
            Assert.AreEqual("無題 - ConfigCraft", _form.Text);
            _tree.Source.Find("name").Control.Text = "a";
            Assert.AreEqual("無題* - ConfigCraft", _form.Text);

            // ファイルにない設定は加えず、変更ありにもしない。
            Open("app.txt", "port=1,\r\n");
            Assert.AreEqual("port=1,\r\n", _preview.Text);
            Assert.AreEqual("app.txt - ConfigCraft", _form.Text);

            _tree.Source.SetSettingChecked("name", true);
            Assert.AreEqual("port=1,\r\nname=,\r\n", _preview.Text);
            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
            _tree.Source.SetSettingChecked("name", false);
            Assert.AreEqual("app.txt - ConfigCraft", _form.Text);

            _tree.Source.SetCategoryChecked("通信", true);
            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("app.txt - ConfigCraft", _form.Text);
            // 保存した後は、保存した時の状態と比べる。
            _tree.Source.SetCategoryChecked("通信", false);
            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
        }

        [TestMethod]
        public void 保存に失敗すると変更ありのままにする()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.PathToSave = Path.Combine(GetPath("none"), "copy.txt");

            Assert.IsFalse(_form.SaveFileAs());

            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
        }

        [TestMethod]
        public void 変更がなければ確認しない()
        {
            _form.CreateNewFile();
            Open("app.txt", "port=70000,\r\n");
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            Assert.IsTrue(_form.SaveFile());
            _form.CreateNewFile();
            Assert.IsTrue(Close());

            Assert.AreEqual(0, _dialogs.ConfirmedNames.Count);
        }

        [TestMethod]
        public void 確認を取り消すと元の操作を中止する()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.Answer = DialogResult.Cancel;

            _form.CreateNewFile();
            Open("other.txt", "name=x,\r\n");
            Assert.IsFalse(Close());

            CollectionAssert.AreEqual(new[] { "app.txt", "app.txt", "app.txt" }, _dialogs.ConfirmedNames);
            AssertEditing("app.txt*", "name=c,\r\n");
            Assert.AreEqual("name=b,\r\n", Read("app.txt"));
        }

        [TestMethod]
        public void 保存しないを選ぶと変更を捨てて元の操作を続ける()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.Answer = DialogResult.No;

            Open("other.txt", "name=x,\r\n");
            AssertEditing("other.txt", "name=x,\r\n");

            _tree.Source.Find("name").Control.Text = "c";
            _form.CreateNewFile();
            AssertEditing("無題", "host=,\r\nname=,\r\n");

            _tree.Source.Find("name").Control.Text = "c";
            Assert.IsTrue(Close());

            CollectionAssert.AreEqual(new[] { "app.txt", "other.txt", "無題" }, _dialogs.ConfirmedNames);
            Assert.AreEqual("name=b,\r\n", Read("app.txt"));
            Assert.AreEqual("name=x,\r\n", Read("other.txt"));
        }

        [TestMethod]
        public void 保存するを選ぶと保存してから元の操作を続ける()
        {
            Open("app.txt", "name=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.Answer = DialogResult.Yes;

            Open("other.txt", "name=x,\r\n");
            Assert.AreEqual("name=c,\r\n", Read("app.txt"));
            AssertEditing("other.txt", "name=x,\r\n");

            _tree.Source.Find("name").Control.Text = "y";
            _form.CreateNewFile();
            Assert.AreEqual("name=y,\r\n", Read("other.txt"));
            AssertEditing("無題", "host=,\r\nname=,\r\n");

            _tree.Source.Find("name").Control.Text = "z";
            _dialogs.PathToSave = GetPath("new.txt");
            Assert.IsTrue(Close());
            Assert.AreEqual("host=,\r\nname=z,\r\n", Read("new.txt"));
        }

        [TestMethod]
        public void 保存先の選択を取り消すと元の操作を中止する()
        {
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.Answer = DialogResult.Yes;

            _form.CreateNewFile();
            Open("other.txt", "name=x,\r\n");
            Assert.IsFalse(Close());

            Assert.AreEqual(3, _dialogs.SaveCount);
            AssertEditing("無題*", "host=,\r\nname=c,\r\n");
        }

        [TestMethod]
        public void 保存できない値があっても確認し保存できなければ元の操作を中止する()
        {
            Open("app.txt", "port=70000,\r\nname=b,\r\n");
            _tree.Source.Find("name").Control.Text = "c";
            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
            _dialogs.Answer = DialogResult.Yes;

            _form.CreateNewFile();
            Open("other.txt", "name=x,\r\n");
            Assert.IsFalse(Close());

            Assert.AreEqual(3, _dialogs.Errors.Count);
            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
            Assert.AreEqual("c", _tree.Source.Find("name").Value);

            // 元の値に戻せば、保存できない値が残っていても確認しない。
            _tree.Source.Find("name").Control.Text = "b";
            Assert.IsTrue(Close());
            Assert.AreEqual(3, _dialogs.ConfirmedNames.Count);
        }

        [TestMethod]
        public void 入力途中の数字も変更として確認する()
        {
            Open("app.txt", "port=1,\r\n");
            _tree.Source.Find("port").Control.Controls.OfType<TextBox>().Single().Text = "25";
            _dialogs.Answer = DialogResult.Cancel;

            Assert.IsFalse(Close());

            Assert.AreEqual(1, _dialogs.ConfirmedNames.Count);
            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
        }

        [TestMethod]
        public void Windowsの終了で閉じる時も確認する()
        {
            _tree.Source.Find("name").Control.Text = "c";
            _dialogs.Answer = DialogResult.Cancel;
            Assert.IsTrue(RaiseFormClosing(false).Cancel);
            _dialogs.Answer = DialogResult.No;
            Assert.IsFalse(RaiseFormClosing(false).Cancel);
            Assert.AreEqual(2, _dialogs.ConfirmedNames.Count);

            // ほかの処理がすでに取り消していれば、尋ねない。
            Assert.IsTrue(RaiseFormClosing(true).Cancel);
            Assert.AreEqual(2, _dialogs.ConfirmedNames.Count);
        }

        [TestMethod]
        public void 確認の画面のボタンと結果()
        {
            using (var form = new SaveConfirmationForm("a&b.txt"))
            {
                List<Control> controls = GetDescendants(form).ToList();
                CollectionAssert.AreEqual(
                    new[] { "保存する(&S)", "保存しない(&N)", "キャンセル" },
                    controls.OfType<Button>().Select(b => b.Text).ToArray());
                CollectionAssert.AreEqual(
                    new[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel },
                    controls.OfType<Button>().Select(b => b.DialogResult).ToArray());
                Label label = controls.OfType<Label>().Single();
                Assert.AreEqual("「a&b.txt」への変更を保存しますか？", label.Text);
                Assert.IsFalse(label.UseMnemonic);
            }
        }

        [TestMethod]
        public void メニューから設定定義ファイルを編集し保存した定義を反映する()
        {
            WriteSettings();
            Open("app.txt", "host=a,\r\nport=1,\r\n");
            _tree.Source.Find("host").Control.Text = "b";
            _tree.Source.Find("port").Control.Controls.OfType<TextBox>().Single().Text = "25";
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "host");
                GetInput<TextBox>(editor, "_keyTextBox").Text = "server";
                GetInput<Button>(editor, "_addSettingButton").PerformClick();
                GetInput<TextBox>(editor, "_keyTextBox").Text = "added";
                GetInput<CheckBox>(editor, "_initialValueCheckBox").Checked = true;
                GetInput<TextBox>(editor, "_initialValueTextBox").Text = "x";
                GetInput<Button>(editor, "_saveButton").PerformClick();
                Assert.IsNotNull(editor.SavedRuleSet);
            };

            MenuStrip menu = _form.Controls.OfType<MenuStrip>().Single();
            ((ToolStripMenuItem)menu.Items[1]).DropDownItems[0].PerformClick();

            Assert.AreEqual(0, _dialogs.Errors.Count);
            Assert.AreEqual(0, _dialogs.ConfirmedNames.Count);
            // ファイルに書かれていない設定は、加えたものも、チェックが外れた状態にする。
            AssertEditing("app.txt*", "server=b,\r\nport=25,\r\n");
            Assert.AreEqual("x", _tree.Source.GetValue("added"));
            Assert.IsFalse(_tree.Source.IsSettingChecked("added"));
            Assert.AreEqual("b", _tree.Source.Find("server").Control.Text);

            // 以後に作る設定ファイルも、新しい定義で表示する。
            _dialogs.Answer = DialogResult.No;
            _form.CreateNewFile();
            Assert.AreEqual("server=,\r\nadded=x,\r\nname=,\r\n", _preview.Text);
        }

        [TestMethod]
        public void 設定定義ファイルを保存しなければ何も変えない()
        {
            WriteSettings();
            string settings = Read("settings.json");
            SettingInputGroup source = _tree.Source;
            foreach (DialogResult answer in new[] { DialogResult.Cancel, DialogResult.No })
            {
                _dialogs.Answer = answer;
                _dialogs.EditSettings = editor =>
                {
                    Select(editor, "host");
                    GetInput<TextBox>(editor, "_keyTextBox").Text = "x";
                    Assert.AreEqual(answer != DialogResult.Cancel, CloseEditor(editor));
                };
                _form.EditDefinitions();
            }
            CollectionAssert.AreEqual(new[] { "settings.json", "settings.json" }, _dialogs.ConfirmedNames);
            Assert.AreEqual(settings, Read("settings.json"));
            Assert.AreSame(source, _tree.Source);

            // 変えていなければ尋ねない。表示する項目を選んだだけでは、変更にしない。
            _dialogs.EditSettings = editor =>
            {
                foreach (string key in new[] { "host", "port", "name" })
                {
                    Select(editor, key);
                }
                Assert.IsTrue(CloseEditor(editor));
            };
            _form.EditDefinitions();
            Assert.AreEqual(2, _dialogs.ConfirmedNames.Count);
        }

        [TestMethod]
        public void 設定定義ファイルを閉じる時の確認からも保存できる()
        {
            WriteSettings();
            _dialogs.Answer = DialogResult.Yes;
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "name");
                GetInput<TextBox>(editor, "_keyTextBox").Text = "host";
                Assert.IsFalse(CloseEditor(editor));
                StringAssert.Contains(_dialogs.Errors.Single(), "キー「host」が重複");
                GetInput<TextBox>(editor, "_keyTextBox").Text = "title";
                Assert.IsTrue(CloseEditor(editor));
            };

            _form.EditDefinitions();

            Assert.IsNotNull(_tree.Source.Find("title"));
        }

        [TestMethod]
        public void 削除した設定の依存関係を取り除く前に確認する()
        {
            WriteSettings();
            string dependencies =
                @"{""dependencies"":[{""target"":""name"",""when"":{""key"":""host"",""equals"":""a""},""disable"":true}]}";
            File.WriteAllText(GetPath("dependencies.json"), dependencies);
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "host");
                GetInput<Button>(editor, "_removeButton").PerformClick();
                Assert.IsFalse(editor.SaveDefinitions());
                StringAssert.Contains(_dialogs.Confirmations.Single(), "1番目");
                Assert.AreEqual(dependencies, Read("dependencies.json"));
                _dialogs.IsConfirmed = true;
                Assert.IsTrue(editor.SaveDefinitions());
            };

            _form.EditDefinitions();

            Assert.AreEqual("{\r\n  \"dependencies\": []\r\n}\r\n", Read("dependencies.json"));
            Assert.AreEqual("name=,\r\n", _preview.Text);
        }

        [TestMethod]
        public void 設定定義ファイルを読み込めなければ編集する画面を開かない()
        {
            _form.EditDefinitions();
            StringAssert.Contains(_dialogs.Errors.Single(), "「settings.json」を読み込めません。");
        }

        [TestMethod]
        public void 設定定義ファイルのカテゴリと並び順を画面で編集できる()
        {
            WriteSettings();
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "name");
                CollectionAssert.AreEqual(new[] { "通信", "詳細" }, GetCategoryTexts(editor));
                ClickCategory(editor, 0);
                Assert.IsFalse(GetInput<Button>(editor, "_moveDownButton").Enabled);
                GetInput<Button>(editor, "_moveUpButton").PerformClick();
                GetInput<ComboBox>(editor, "_typeComboBox").SelectedIndex = 3;
                GetInput<TextBox>(editor, "_optionsTextBox").Text = "a\r\nb";

                // 通信のカテゴリ。
                GetInput<LargeTreeView>(editor, "_treeView").SelectedNode = GetInput<LargeTreeView>(editor, "_treeView").Nodes[0];
                GetInput<TextBox>(editor, "_categoryNameTextBox").Text = "接続";
                GetInput<ComboBox>(editor, "_parentComboBox").SelectedIndex = 1;
                Assert.IsTrue(editor.SaveDefinitions());
            };

            _form.EditDefinitions();

            SettingDefinitions definitions = SettingDefinitions.Parse(Read("settings.json"));
            Assert.AreEqual("詳細", definitions.Categories[0].ParentName);
            CollectionAssert.AreEqual(new[] { "name", "host" }, definitions.Categories[0].SettingKeys.ToArray());
            CollectionAssert.AreEqual(new[] { "a", "b" }, ((ChoiceDefinition)definitions.Find("name")).Options.ToArray());
        }

        [TestMethod]
        public void 設定のカテゴリを画面で複数選べる()
        {
            WriteSettings();
            Open("app.txt", "host=a,\r\nport=1,\r\n");
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "host");
                var tree = GetInput<LargeTreeView>(editor, "_treeView");
                ClickCategory(editor, 1);
                CollectionAssert.AreEqual(new[] { "通信（1番目）", "詳細（2番目）" }, GetCategoryTexts(editor));
                // 属するすべてのカテゴリの下に並べ、どこで選んでも同じ設定を編集する。
                List<LargeTreeNode> nodes = tree.GetAllNodes().Where(n => n.Text == "host").ToList();
                CollectionAssert.AreEqual(new[] { "【通信】", "【詳細】" }, nodes.Select(n => n.Parent.Text).ToArray());
                Assert.AreSame(nodes[0], tree.SelectedNode);
                tree.SelectedNode = nodes[1];
                GetInput<TextBox>(editor, "_labelTextBox").Text = "接続先";
                Assert.AreEqual("接続先（host）", nodes[0].Text);
                // 並べ替えと追加は、選んだ場所のカテゴリで行う。
                Assert.IsTrue(GetInput<Button>(editor, "_moveDownButton").Enabled);
                GetInput<Button>(editor, "_moveDownButton").PerformClick();
                Assert.AreEqual("【詳細】", tree.SelectedNode.Parent.Text);
                Assert.IsNull(tree.SelectedNode.NextNode);
                // 選び直すと、順序が後ろになる。
                ClickCategory(editor, 0);
                Assert.AreEqual("【詳細】", tree.SelectedNode.Parent.Text);
                CollectionAssert.AreEqual(new[] { "通信", "詳細" }, GetCategoryTexts(editor));
                ClickCategory(editor, 0);
                CollectionAssert.AreEqual(new[] { "通信（2番目）", "詳細（1番目）" }, GetCategoryTexts(editor));
                Assert.IsTrue(editor.SaveDefinitions());
            };

            _form.EditDefinitions();

            SettingDefinitions definitions = SettingDefinitions.Parse(Read("settings.json"));
            CollectionAssert.AreEqual(
                new[] { "詳細", "通信" }, definitions.GetPlaces("host").Select(p => p.Category.Name).ToArray());
            Assert.AreEqual("host=a,\r\nport=1,\r\n# host=a, #（通信: 詳細で記載済）\r\n", _preview.Text);
        }

        [TestMethod]
        public void 複数のカテゴリの値が食い違うと保存できずその箇所を選ぶ()
        {
            WriteSettings();
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "name");
                ClickCategory(editor, 0);
                ClickCategory(editor, 1);
                Assert.IsTrue(editor.SaveDefinitions());
            };
            Open("app.txt", "host=a,\r\nport=1,\r\nname=b,\r\n");
            _form.EditDefinitions();
            IList<SettingPlace> places = _tree.Source.Definitions.GetPlaces("name");
            Assert.AreNotSame(_tree.Source.Find(places[0]), _tree.Source.Find(places[1]));

            _tree.Source.Find(places[1]).Control.Text = "secret";
            Assert.AreEqual("b", _tree.Source.Find(places[0]).Control.Text);
            Assert.IsFalse(_form.SaveFile());
            string error = _dialogs.Errors.Single();
            StringAssert.Contains(error, "name（カテゴリ「通信」）: カテゴリ「詳細」と値が違います。");
            StringAssert.Contains(error, "name（カテゴリ「詳細」）: カテゴリ「通信」と値が違います。");
            Assert.IsFalse(error.Contains("secret"));

            _tree.Source.Find(places[0]).Control.Text = "secret";
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual(
                "host=a,\r\nport=1,\r\n# name=secret, #（詳細: 通信で記載済）\r\nname=secret,\r\n", Read("app.txt"));

            // プレビューの編集では、記載済の行を重複にしない。
            EditPreview(_preview.Text.Replace("host=a", "host=z"));
            Assert.IsTrue(_form.ApplyPreviewEdit());
            Assert.AreEqual("z", _tree.Source.GetValue("host"));
        }

        [TestMethod]
        public void 記載済の行に保存できない文字があれば行を知らせる()
        {
            WriteSettings();
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "name");
                ClickCategory(editor, 0);
                ClickCategory(editor, 1);
                var tree = GetInput<LargeTreeView>(editor, "_treeView");
                tree.SelectedNode = tree.Nodes[0];
                GetInput<TextBox>(editor, "_categoryNameTextBox").Text = "通信\u2764";
                Assert.IsTrue(editor.SaveDefinitions());
            };
            Open("app.txt", "# 説明のコメント\r\nport=1,\r\nname=日本語の値,\r\n", Encoding.GetEncoding(932));
            _form.EditDefinitions();

            Assert.IsFalse(_form.SaveFile());
            StringAssert.Contains(_dialogs.Errors.Single(), "3行目のコメントに、ファイルの文字コード（Shift-JIS）で保存できない");
        }

        [TestMethod]
        public void 依存関係を画面で追加して入力欄に反映できる()
        {
            WriteSettings();
            Open("app.txt", "host=a,\r\nname=b,\r\n");
            _dialogs.EditDependencies = editor =>
            {
                editor.Show();
                Assert.IsFalse(GetInput<Button>(editor, "_addConditionButton").Enabled);
                GetInput<Button>(editor, "_addRuleButton").PerformClick();
                Assert.IsFalse(editor.SaveDependencies());
                StringAssert.Contains(_dialogs.Errors.Single(), "対象の設定を選んでください");
                Assert.IsFalse(File.Exists(GetPath("dependencies.json")));
                SelectSetting(editor, "_targetComboBox", "name");
                GetInput<CheckBox>(editor, "_disablesCheckBox").Checked = true;
                Assert.IsFalse(editor.SaveDependencies());

                // 誤りのある条件を選ぶため、続けて直せる。
                SelectSetting(editor, "_sourceComboBox", "host");
                GetInput<ComboBox>(editor, "_valueComboBox").Text = "a";
                LargeTreeNode rule = GetInput<LargeTreeView>(editor, "_treeView").Nodes[0];
                StringAssert.EndsWith(rule.Text, "：無効");
                StringAssert.EndsWith(rule.Nodes[0].Text, " ＝ a");
                Assert.IsTrue(editor.SaveDependencies());
            };

            _form.EditDependencies();

            StringAssert.Contains(
                Read("dependencies.json"),
                @"{ ""target"": ""name"", ""when"": { ""key"": ""host"", ""equals"": ""a"" }, ""disable"": true }");
            Assert.IsFalse(_tree.Source.GetState("name").IsEnabled);
            Assert.AreEqual("host=a,\r\n", _preview.Text);
            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
        }

        [TestMethod]
        public void 依存関係の条件を画面で組み合わせて並べ替えられる()
        {
            WriteSettings();
            const string Name = @"{ ""key"": ""name"", ""equals"": ""a"" }";
            File.WriteAllText(
                GetPath("dependencies.json"),
                @"{""dependencies"":[{""target"":""host"",""when"":" + Name + @",""require"":true}]}");
            _dialogs.EditDependencies = editor =>
            {
                editor.Show();
                LargeTreeView tree = GetInput<LargeTreeView>(editor, "_treeView");
                GetInput<ComboBox>(editor, "_combinationComboBox").SelectedIndex = 1;
                GetInput<Button>(editor, "_addConditionButton").PerformClick();
                GetInput<ComboBox>(editor, "_kindComboBox").SelectedIndex = (int)ConditionKind.All;
                Assert.IsFalse(GetInput<Button>(editor, "_moveDownButton").Enabled);
                GetInput<Button>(editor, "_moveUpButton").PerformClick();
                Assert.AreEqual("【すべて満たす】", tree.Nodes[0].Nodes[0].Text);

                // 組み合わせを選んでいればその中に、値を比べる条件を選んでいればすぐ後ろに加わる。
                GetInput<Button>(editor, "_addConditionButton").PerformClick();
                SelectSetting(editor, "_sourceComboBox", "name");
                GetInput<ComboBox>(editor, "_comparisonComboBox").SelectedIndex = (int)ComparisonOperator.NotEqual;
                GetInput<Button>(editor, "_addConditionButton").PerformClick();
                Assert.AreEqual(2, tree.Nodes[0].Nodes[0].Nodes.Count);
                GetInput<Button>(editor, "_removeButton").PerformClick();
                Assert.AreSame(tree.Nodes[0].Nodes[0].Nodes[0], tree.SelectedNode);
                Assert.IsTrue(editor.SaveDependencies());
            };

            _form.EditDependencies();

            StringAssert.Contains(
                Read("dependencies.json"),
                @"""when"": { ""any"": [{ ""all"": [{ ""key"": ""name"", ""notEquals"": """" }] }, " + Name + "] }");
        }

        [TestMethod]
        public void 依存関係の編集を保存せずに閉じる前に確認する()
        {
            WriteSettings();
            string dependencies =
                @"{""dependencies"":[{""target"":""host"",""when"":{""key"":""name"",""equals"":""a""},""disable"":true}]}";
            File.WriteAllText(GetPath("dependencies.json"), dependencies);
            _dialogs.EditDependencies = editor =>
            {
                editor.Show();
                // 選んで表示しただけでは、変更したことにならない。
                LargeTreeView tree = GetInput<LargeTreeView>(editor, "_treeView");
                tree.SelectedNode = tree.Nodes[0].Nodes[0];
                editor.Close();
                Assert.IsFalse(editor.Visible);
            };
            _form.EditDependencies();
            Assert.AreEqual(0, _dialogs.ConfirmedNames.Count);

            _dialogs.EditDependencies = editor =>
            {
                editor.Show();
                GetInput<CheckBox>(editor, "_requiresCheckBox").Checked = true;
                _dialogs.Answer = DialogResult.Cancel;
                editor.Close();
                Assert.IsTrue(editor.Visible);
                _dialogs.Answer = DialogResult.No;
                editor.Close();
                Assert.IsFalse(editor.Visible);
            };
            _form.EditDependencies();
            CollectionAssert.AreEqual(
                new[] { "dependencies.json", "dependencies.json" }, _dialogs.ConfirmedNames);
            Assert.AreEqual(dependencies, Read("dependencies.json"));
        }

        [TestMethod]
        public void 編集中にほかで変えられた定義ファイルを上書きしない()
        {
            WriteSettings();
            const string Rule =
                @"{""dependencies"":[{""target"":""host"",""when"":{""key"":""name"",""equals"":""a""},""disable"":true}]}";
            string settings = Read("settings.json");
            _dialogs.EditDependencies = editor =>
            {
                // 開いた時にはなかったファイルが作られた場合。
                File.WriteAllText(GetPath("dependencies.json"), Rule);
                Assert.IsFalse(editor.SaveDependencies());
                StringAssert.Contains(_dialogs.Errors.Last(), "「dependencies.json」がほかで変えられた");
                Assert.AreEqual(Rule, Read("dependencies.json"));
                File.Delete(GetPath("dependencies.json"));

                File.WriteAllText(GetPath("settings.json"), settings.Replace("\"name\", \"type\"", "\"x\", \"type\""));
                Assert.AreNotEqual(settings, Read("settings.json"));
                Assert.IsFalse(editor.SaveDependencies());
                StringAssert.Contains(_dialogs.Errors.Last(), "「settings.json」がほかで変えられた");
                Assert.IsFalse(File.Exists(GetPath("dependencies.json")));

                File.WriteAllText(GetPath("settings.json"), settings);
                Assert.IsTrue(editor.SaveDependencies());
                Assert.IsTrue(editor.SaveDependencies());
            };
            _form.EditDependencies();
            Assert.AreEqual(2, _dialogs.Errors.Count);
        }

        [TestMethod]
        public void ほかで取り除かれた設定の入力を失う前に確認する()
        {
            WriteSettings();
            File.WriteAllText(
                GetPath("settings.json"),
                Read("settings.json").Replace("\"name\", \"type\"", "\"x\", \"type\""));
            int count = 0;
            _dialogs.EditDependencies = editor =>
            {
                count++;
                Assert.IsTrue(editor.SaveDependencies());
            };
            _tree.Source.Find("name").Control.Text = "入力した値";

            _form.EditDependencies();
            StringAssert.Contains(_dialogs.Confirmations.Single(), "name");
            Assert.AreEqual(0, count);
            Assert.AreEqual("入力した値", _tree.Source.Find("name").Value);

            _dialogs.IsConfirmed = true;
            _form.EditDependencies();
            Assert.AreEqual(1, count);
            Assert.IsNotNull(_tree.Source.Find("x"));
        }

        [TestMethod]
        public void 依存関係ファイルに誤りがあれば編集する画面を開かない()
        {
            WriteSettings();
            File.WriteAllText(GetPath("dependencies.json"), "{");
            _form.EditDependencies();
            StringAssert.Contains(_dialogs.Errors.Single(), "「dependencies.json」を読み込めません。");
        }

        [TestMethod]
        public void 定義にない設定が100件あってもまとめて登録できる()
        {
            WriteSettings();
            string text = "# 説明\r\nname=b,\r\n"
                + string.Concat(Enumerable.Range(1, 100).Select(i => string.Format("k{0}={1},\r\n", i, i % 3)));
            _dialogs.Register = form =>
            {
                form.Show();
                ListView list = GetInput<ListView>(form, "_listView");
                Assert.AreEqual(100, list.CheckedItems.Count);
                GetInput<Button>(form, "_selectAllButton").PerformClick();
                Assert.AreEqual(100, list.SelectedItems.Count);
                ComboBox type = GetInput<ComboBox>(form, "_typeComboBox");
                Assert.AreEqual((int)SettingType.Text, type.SelectedIndex);
                // 1 行だけ種類を変えると、共通の種類はなくなる。
                SelectRows(form, "k1");
                type.SelectedIndex = (int)SettingType.Flag;
                GetInput<Button>(form, "_selectAllButton").PerformClick();
                Assert.AreEqual(-1, type.SelectedIndex);
                type.SelectedIndex = (int)SettingType.Number;
                GetInput<ComboBox>(form, "_categoryComboBox").SelectedIndex = 2;
                Assert.IsTrue(form.Register());
            };

            Open("app.txt", text);

            SettingDefinitions definitions = SettingDefinitions.Parse(Read("settings.json"));
            Assert.AreEqual(103, definitions.Items.Count);
            Assert.AreEqual(100, definitions.Items.Skip(3).Count(
                d => d is NumberDefinition && definitions.FindCategory(d.Key).Name == "詳細"));
            Assert.AreEqual("1", _tree.Source.Find("k100").Value);
            // 登録しただけでは、開いたファイルは変更ありにならない。
            Assert.AreEqual("app.txt - ConfigCraft", _form.Text);
            StringAssert.StartsWith(_preview.Text, text);

            // 登録した設定は、もう表示しない。
            _dialogs.Register = null;
            Open("app.txt", text);
            Assert.AreEqual(1, _dialogs.RegistrationCount);
        }

        [TestMethod]
        public void 登録する画面を表示すると例外を発生させずにすべての行を数える()
        {
            WriteSettings();
            var exceptions = new List<Exception>();
            ThreadExceptionEventHandler handler = (sender, e) => exceptions.Add(e.Exception);
            _dialogs.Register = form =>
            {
                // 一覧が行を追加する途中の例外は、Show の呼び出し元には伝わらない。
                Application.ThreadException += handler;
                try
                {
                    form.Show();
                }
                finally
                {
                    Application.ThreadException -= handler;
                }
                CollectionAssert.AreEqual(new Exception[0], exceptions);
                Assert.AreEqual(
                    "全 3 件　登録する: 3 件　選んだ行: 0 件", GetInput<Label>(form, "_countLabel").Text);
                Assert.IsTrue(GetInput<Button>(form, "_registerButton").Enabled);
            };
            Open("app.txt", "a=1,\r\nb=2,\r\nc=x,\r\n");
            Assert.AreEqual(1, _dialogs.RegistrationCount);
        }

        [TestMethod]
        public void 登録しない設定はファイルに残して次に開いた時に表示する()
        {
            WriteSettings();
            string text = "a=1,\r\nb=2,\r\nc=x,\r\nname=n,\r\n";
            _dialogs.Register = form =>
            {
                form.Show();
                SelectRows(form, "a", "c");
                CheckBox register = GetInput<CheckBox>(form, "_registerCheckBox");
                Assert.AreEqual(CheckState.Checked, register.CheckState);
                register.CheckState = CheckState.Unchecked;
                CollectionAssert.AreEqual(new[] { "b" }, GetCheckedKeys(form));
                SelectRows(form, "a", "b");
                Assert.AreEqual(CheckState.Indeterminate, register.CheckState);
                Assert.IsTrue(form.Register());
            };
            Open("app.txt", text);
            Assert.IsNotNull(_tree.Source.Find("b"));
            Assert.IsNull(_tree.Source.Find("a"));
            AssertEditing("app.txt", text);

            string settings = Read("settings.json");
            _dialogs.Register = form =>
            {
                CollectionAssert.AreEqual(new[] { "a", "c" }, GetCheckedKeys(form));
                form.Close();
            };
            Open("app.txt", text);
            Assert.AreEqual(2, _dialogs.RegistrationCount);
            Assert.AreEqual(settings, Read("settings.json"));
            AssertEditing("app.txt", text);
        }

        [TestMethod]
        public void 混在したチェックをまとめて外せる()
        {
            WriteSettings();
            _dialogs.Register = form =>
            {
                form.Show();
                ListView list = GetInput<ListView>(form, "_listView");
                list.Items[0].Checked = false;
                SelectRows(form, "a", "b");
                CheckBox register = GetInput<CheckBox>(form, "_registerCheckBox");
                Assert.AreEqual(CheckState.Indeterminate, register.CheckState);
                register.CheckState = CheckState.Unchecked;
                Assert.AreEqual(0, list.CheckedItems.Count);
                Assert.IsFalse(GetInput<Button>(form, "_registerButton").Enabled);
                Assert.IsFalse(form.Register());
                register.CheckState = CheckState.Checked;
                Assert.AreEqual(2, list.CheckedItems.Count);
                Assert.IsTrue(GetInput<Button>(form, "_registerButton").Enabled);
            };
            Open("app.txt", "a=1,\r\nb=2,\r\n");
            Assert.IsNull(_tree.Source.Find("a"));
        }

        [TestMethod]
        public void 同じキーの行を固定値の設定として別々に登録できる()
        {
            WriteSettings();
            string settings = Read("settings.json");
            const string Text = "opt=123,\r\nopt=234,\r\nname=n,\r\n";
            _dialogs.Register = form =>
            {
                form.Show();
                ListView list = GetInput<ListView>(form, "_listView");
                list.Items[0].Selected = false;
                list.Items[1].Selected = true;
                GetInput<ComboBox>(form, "_typeComboBox").SelectedIndex = (int)SettingType.Number;
                Assert.IsFalse(form.Register());
                StringAssert.Contains(_dialogs.Errors.Single(), "キー「opt」");
                Assert.AreEqual(settings, Read("settings.json"));
                Assert.IsTrue(list.Items[1].Selected);
                GetInput<ComboBox>(form, "_typeComboBox").SelectedIndex = (int)SettingType.Fixed;
                Assert.IsTrue(form.Register());
            };
            Open("app.txt", Text);
            Assert.AreEqual("1", _tree.Source.Find("opt=123").Value);
            Assert.AreEqual("1", _tree.Source.Find("opt=234").Value);
            AssertEditing("app.txt", Text);
        }

        [TestMethod]
        public void 種類に合わない値があれば理由を表示して何も登録しない()
        {
            WriteSettings();
            string settings = Read("settings.json");
            _dialogs.Register = form =>
            {
                form.Show();
                GetInput<Button>(form, "_selectAllButton").PerformClick();
                GetInput<ComboBox>(form, "_typeComboBox").SelectedIndex = (int)SettingType.Flag;
                Assert.IsFalse(form.Register());
                StringAssert.Contains(_dialogs.Errors.Single(), "k2: ");
                StringAssert.Contains(_dialogs.Errors.Single(), "ほか 2 件");
                Assert.AreEqual(settings, Read("settings.json"));

                // 合わない行を選ぶため、続けて直せる。
                Assert.AreEqual(12, GetInput<ListView>(form, "_listView").SelectedItems.Count);
                GetInput<ComboBox>(form, "_typeComboBox").SelectedIndex = (int)SettingType.Text;
                Assert.IsTrue(form.Register());
            };
            Open("app.txt", "k1=1,\r\n"
                + string.Concat(Enumerable.Range(2, 12).Select(i => string.Format("k{0}={0},\r\n", i))));
            Assert.IsTrue(_tree.Source.Find("k1").Definition is FlagDefinition);
            Assert.IsTrue(_tree.Source.Find("k13").Definition is TextDefinition);
        }

        [TestMethod]
        public void 設定定義ファイルを読み込めなければ理由を表示してファイルは開く()
        {
            Open("app.txt", "a=1,\r\nname=b,\r\n");
            StringAssert.Contains(_dialogs.Errors.Single(), "「settings.json」を読み込めません。");
            Assert.AreEqual(0, _dialogs.RegistrationCount);
            AssertEditing("app.txt", "a=1,\r\nname=b,\r\n");
        }

        [TestMethod]
        public void プレビューに貼り付けた設定を適用すると入力欄に反映する()
        {
            Open("app.txt", "name=b,\r\n");
            EditPreview("name=b,\r\nhost=x,\r\n");
            Assert.AreEqual("app.txt* - ConfigCraft", _form.Text);
            Assert.IsFalse(_tree.Enabled);

            Assert.IsTrue(_form.ApplyPreviewEdit());

            Assert.IsFalse(_preview.IsEditing);
            Assert.IsTrue(_tree.Enabled);
            Assert.AreEqual("x", _tree.Source.Find("host").Value);
            CollectionAssert.AreEqual(new[] { true, false }, GetCategoryChecks());
            AssertEditing("app.txt*", "name=b,\r\nhost=x,\r\n");
            Assert.AreEqual(0, _dialogs.RegistrationCount);
            Assert.AreEqual(0, _dialogs.Errors.Count);
        }

        [TestMethod]
        public void 直接の編集に誤りか重複があれば理由を表示して編集を続ける()
        {
            Open("app.txt", "name=b,\r\n");
            foreach (string[] test in new[]
            {
                new[] { "name=b,\r\nhost\r\n", "2行目: " },
                new[] { "name=b,\r\n\r\nname=S3cret,\r\n", "1行目と3行目: name" }
            })
            {
                _dialogs.Errors.Clear();
                EditPreview(test[0]);

                Assert.IsFalse(_form.ApplyPreviewEdit());
                Assert.IsFalse(_form.SaveFile());

                StringAssert.Contains(_dialogs.Errors.First(), test[1]);
                Assert.IsFalse(_dialogs.Errors.First().Contains("S3cret"));
                Assert.AreEqual(2, _dialogs.Errors.Count);
                Assert.IsTrue(_preview.IsEditing);
                Assert.AreEqual(test[0], _preview.EditedText);
                Assert.AreEqual("b", _tree.Source.GetValue("name"));
                Assert.AreEqual("name=b,\r\n", Read("app.txt"));
            }
        }

        [TestMethod]
        public void 直接の編集を適用せずに保存すると反映してから保存する()
        {
            Open("app.txt", "name=b,\r\n");
            EditPreview("# 説明\r\nname=c,\r\n");
            Assert.IsTrue(_form.SaveFile());
            Assert.AreEqual("# 説明\r\nname=c,\r\n", Read("app.txt"));
            AssertEditing("app.txt", "# 説明\r\nname=c,\r\n");
        }

        [TestMethod]
        public void 適用していない直接の編集を失う前に確認する()
        {
            Open("app.txt", "name=b,\r\n");
            EditPreview("name=c,\r\n");
            _dialogs.Answer = DialogResult.Cancel;
            _form.CreateNewFile();
            Assert.IsTrue(_preview.IsEditing);

            _dialogs.Answer = DialogResult.No;
            _form.CreateNewFile();
            Assert.IsFalse(_preview.IsEditing);
            Assert.IsTrue(_tree.Enabled);
            AssertEditing("無題", "host=,\r\nname=,\r\n");
            Assert.AreEqual(2, _dialogs.ConfirmedNames.Count);
            Assert.AreEqual("name=b,\r\n", Read("app.txt"));
        }

        [TestMethod]
        public void 直接の編集で加えた定義にない設定だけを登録できる()
        {
            WriteSettings();
            _dialogs.Register = form => { };
            Open("app.txt", "name=b,\r\nold=1,\r\n");
            Assert.AreEqual(1, _dialogs.RegistrationCount);

            // 前に登録しなかった設定は、尋ね直さない。
            EditPreview("name=c,\r\nold=1,\r\n");
            Assert.IsTrue(_form.ApplyPreviewEdit());
            Assert.AreEqual(1, _dialogs.RegistrationCount);

            _dialogs.Register = form =>
            {
                CollectionAssert.AreEqual(new[] { "added" }, GetCheckedKeys(form));
                Assert.IsTrue(form.Register());
            };
            EditPreview("added=x,\r\nname=c,\r\nold=1,\r\n");
            Assert.IsTrue(_form.ApplyPreviewEdit());
            Assert.AreEqual(2, _dialogs.RegistrationCount);
            Assert.AreEqual("x", _tree.Source.Find("added").Value);
            Assert.IsNull(_tree.Source.Find("old"));
            AssertEditing("app.txt*", "added=x,\r\nname=c,\r\nold=1,\r\n");
        }

        [TestMethod]
        public void 登録する画面は正規表現に一致したカテゴリを選んだ状態で開く()
        {
            WritePatterns("^net_");
            _dialogs.Register = form =>
            {
                SelectRows(form, "net_a");
                ComboBox categories = GetInput<ComboBox>(form, "_categoryComboBox");
                Assert.AreEqual("詳細", categories.Text);
                SelectRows(form, "other");
                Assert.AreEqual("（なし）", categories.Text);
                SelectRows(form, "net_b");
                categories.SelectedIndex = 0;
                Assert.IsTrue(form.Register());
            };
            Open("app.txt", "net_a=1,\r\nnet_b=1,\r\nother=1,\r\n");

            Assert.AreEqual(1, _dialogs.RegistrationCount);
            Assert.AreEqual(0, _dialogs.Errors.Count);
            SettingDefinitions definitions = SettingDefinitions.Parse(Read("settings.json"));
            Assert.AreEqual("詳細", definitions.FindCategory("net_a").Name);
            Assert.IsNull(definitions.FindCategory("net_b"));
            Assert.IsNull(definitions.FindCategory("other"));
            Assert.AreEqual("^net_", definitions.FindCategoryByName("詳細").Patterns.Single());

            // プレビューの直接編集から開いた時も同じ。
            _dialogs.Register = form => Assert.IsTrue(form.Register());
            EditPreview("net_c=1,\r\n");
            Assert.IsTrue(_form.ApplyPreviewEdit());
            Assert.AreEqual(
                "詳細", SettingDefinitions.Parse(Read("settings.json")).FindCategory("net_c").Name);
        }

        [TestMethod]
        public void 照合に時間がかかりすぎても理由を表示して登録を続けられる()
        {
            WritePatterns("^net_", "^(a+)+$");
            string slowKey = new string('a', 40) + "b";
            _dialogs.Register = form =>
            {
                Assert.AreEqual(1, _dialogs.Errors.Count);
                SelectRows(form, "net_a", slowKey);
                Assert.AreEqual("（なし）", GetInput<ComboBox>(form, "_categoryComboBox").Text);
                Assert.IsTrue(form.Register());
            };
            Open("app.txt", "net_a=1,\r\n" + slowKey + "=1,\r\n");

            StringAssert.Contains(_dialogs.Errors.Single(), "カテゴリ「詳細」: 2番目の正規表現の照合が");
            Assert.IsNotNull(_tree.Source.Definitions.Find(slowKey));
        }

        [TestMethod]
        public void 正規表現を画面で編集してカテゴリのない設定を振り分けられる()
        {
            WriteSettings();
            string original = Read("settings.json");
            _dialogs.EditSettings = editor =>
            {
                Select(editor, "name");
                var tree = GetInput<LargeTreeView>(editor, "_treeView");
                Button assign = GetInput<Button>(editor, "_assignCategoriesButton");
                TextBox patterns = GetInput<TextBox>(editor, "_patternsTextBox");
                assign.PerformClick();
                StringAssert.Contains(_dialogs.Messages.Single(), "ありませんでした");

                // 詳細のカテゴリ。
                tree.SelectedNode = tree.Nodes[1];
                Assert.AreEqual(string.Empty, patterns.Text);
                patterns.Text = "x\r\n[";
                tree.SelectedNode = tree.Nodes[0];
                assign.PerformClick();
                Assert.AreSame(tree.Nodes[1], tree.SelectedNode);
                tree.SelectedNode = tree.Nodes[0];
                Assert.IsFalse(editor.SaveDefinitions());
                Assert.AreSame(tree.Nodes[1], tree.SelectedNode);
                Assert.AreEqual(2, _dialogs.Errors.Count);
                Assert.IsTrue(_dialogs.Errors.All(
                    e => e == "カテゴリ「詳細」: 2番目の正規表現の書き方が正しくありません。"));
                Assert.AreEqual(1, _dialogs.Messages.Count);

                patterns.Text = "^na\r\n\r\n^host$";
                assign.PerformClick();
                Assert.AreEqual("1 件の設定をカテゴリに振り分けました。", _dialogs.Messages.Last());
                Assert.AreEqual(2, tree.Nodes.Count);
                Assert.AreEqual(original, Read("settings.json"));
                if (_dialogs.IsConfirmed)
                {
                    Assert.IsTrue(editor.SaveDefinitions());
                }
                else
                {
                    // 「キャンセル」で破棄できる。
                    Assert.IsTrue(CloseEditor(editor));
                    Assert.AreEqual(1, _dialogs.ConfirmedNames.Count);
                }
            };

            _form.EditDefinitions();
            Assert.AreEqual(original, Read("settings.json"));

            _dialogs.Errors.Clear();
            _dialogs.Messages.Clear();
            _dialogs.IsConfirmed = true;
            _form.EditDefinitions();
            SettingDefinitions definitions = SettingDefinitions.Parse(Read("settings.json"));
            Assert.AreEqual("詳細", definitions.FindCategory("name").Name);
            Assert.AreEqual("通信", definitions.FindCategory("host").Name);
            CollectionAssert.AreEqual(
                new[] { "^na", "^host$" }, definitions.FindCategoryByName("詳細").Patterns.ToArray());
        }

        /// <summary>「詳細」のカテゴリに正規表現を加えた設定定義ファイルを書きます。</summary>
        private void WritePatterns(params string[] patterns)
        {
            var draft = new DefinitionDraft(_tree.Source.Definitions);
            draft.Categories[1].Patterns = string.Join("\r\n", patterns);
            File.WriteAllText(GetPath("settings.json"), draft.CreateDefinitions().ToJson());
        }

        private void EditPreview(string text)
        {
            _preview.BeginEdit();
            Assert.IsTrue(_preview.IsEditing);
            _preview.Controls.OfType<TextBox>().Single().Text = text;
        }

        private static void SelectRows(RegistrationForm form, params string[] keys)
        {
            foreach (ListViewItem row in GetInput<ListView>(form, "_listView").Items)
            {
                row.Selected = keys.Contains(row.Text);
            }
        }

        private static string[] GetCheckedKeys(RegistrationForm form)
        {
            return GetInput<ListView>(form, "_listView").Items.Cast<ListViewItem>()
                .Where(r => r.Checked).Select(r => r.Text).ToArray();
        }

        private void WriteSettings()
        {
            File.WriteAllText(GetPath("settings.json"), _tree.Source.Definitions.ToJson());
        }

        private static T GetInput<T>(Form editor, string name) where T : Control
        {
            // ウィンドウを作成していないと、選択の変化などが通知されない。
            T input = GetDescendants(editor).OfType<T>().Single(c => c.Name == name);
            Assert.AreNotEqual(IntPtr.Zero, input.Handle);
            return input;
        }

        private static void SelectSetting(DependencyEditorForm editor, string inputName, string key)
        {
            var input = GetInput<ComboBox>(editor, inputName);
            input.SelectedItem = input.Items.Cast<object>()
                .Single(i => i.ToString() == key || i.ToString().EndsWith("（" + key + "）"));
        }

        private static void Select(SettingsEditorForm editor, string key)
        {
            // 表示していない画面のボタンは押せない。
            editor.Show();
            var tree = GetInput<LargeTreeView>(editor, "_treeView");
            tree.SelectedNode = tree.GetAllNodes().Single(n => n.Text == key || n.Text.EndsWith("（" + key + "）"));
        }

        private static string[] GetCategoryTexts(SettingsEditorForm editor)
        {
            return GetInput<LargeTreeView>(editor, "_categoryTree").GetAllNodes().Select(n => n.Text).ToArray();
        }

        /// <summary>選んでいる設定の「カテゴリ」のチェックボックスを押します。</summary>
        private static void ClickCategory(SettingsEditorForm editor, int index)
        {
            var tree = GetInput<LargeTreeView>(editor, "_categoryTree");
            LargeTreeNode node = tree.GetAllNodes().ElementAt(index);
            bool isChecked = node.IsChecked.Value;
            typeof(LargeTreeView).GetMethod("ClickCheckBox", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(tree, new object[] { node });
            Assert.AreEqual(!isChecked, node.IsChecked);
        }

        private bool[] GetCategoryChecks()
        {
            return _tree.Source.Definitions.Categories.Select(c => _tree.Source.IsCategoryChecked(c.Name)).ToArray();
        }

        private static bool CloseEditor(SettingsEditorForm editor)
        {
            editor.Close();
            return !editor.Visible;
        }

        /// <summary>画面を閉じます。</summary>
        /// <returns>閉じれば true。取り消されれば false。</returns>
        private bool Close()
        {
            bool closed = false;
            _form.FormClosed += (sender, e) => closed = true;
            // ウィンドウを作成していないと、閉じる処理が行われずに破棄される。
            Assert.AreNotEqual(IntPtr.Zero, _form.Handle);
            _form.Close();
            return closed;
        }

        private FormClosingEventArgs RaiseFormClosing(bool cancel)
        {
            var e = new FormClosingEventArgs(CloseReason.WindowsShutDown, cancel);
            typeof(MainForm).GetMethod("OnFormClosing", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_form, new object[] { e });
            return e;
        }

        private static IEnumerable<Control> GetDescendants(Control parent)
        {
            return parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(GetDescendants(c)));
        }

        private string GetPath(string name)
        {
            return Path.Combine(_folder, name);
        }

        private string Read(string name)
        {
            return File.ReadAllText(GetPath(name));
        }

        private string Read(string name, Encoding encoding)
        {
            return File.ReadAllText(GetPath(name), encoding);
        }

        private void Open(string name, string text)
        {
            Open(name, text, new UTF8Encoding(false));
        }

        private void Open(string name, string text, Encoding encoding)
        {
            File.WriteAllText(GetPath(name), text, encoding);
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
                Messages = new List<string>();
                Confirmations = new List<string>();
                ConfirmedNames = new List<string>();
                Answer = DialogResult.No;
            }

            /// <summary>選んだことにするファイル。null なら取り消したことにします。</summary>
            public string PathToOpen { get; set; }

            /// <summary>選んだことにする保存先。null なら取り消したことにします。</summary>
            public string PathToSave { get; set; }

            public int SaveCount { get; private set; }

            /// <summary>最後に保存先を選んだ時に渡された、開いているファイル。</summary>
            public string CurrentPath { get; private set; }

            public List<string> Errors { get; private set; }

            /// <summary>操作の結果として表示したメッセージ。</summary>
            public List<string> Messages { get; private set; }

            /// <summary>設定定義ファイルを編集する画面を表示した時に行う操作。</summary>
            public Action<SettingsEditorForm> EditSettings { get; set; }

            /// <summary>依存関係ファイルを編集する画面を表示した時に行う操作。</summary>
            public Action<DependencyEditorForm> EditDependencies { get; set; }

            /// <summary>設定定義ファイルにない設定を登録する画面を表示した時に行う操作。</summary>
            public Action<RegistrationForm> Register { get; set; }

            public int RegistrationCount { get; private set; }

            /// <summary>操作を続けてよいかどうかの確認に答えたことにする結果。</summary>
            public bool IsConfirmed { get; set; }

            /// <summary>操作を続けてよいかどうかを尋ねた時のメッセージ。</summary>
            public List<string> Confirmations { get; private set; }

            /// <summary>未保存の変更の確認に答えたことにする結果。</summary>
            public DialogResult Answer { get; set; }

            /// <summary>未保存の変更を確認した時に渡された、ファイルの名前。</summary>
            public List<string> ConfirmedNames { get; private set; }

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

            public DialogResult ConfirmSave(IWin32Window owner, string fileName)
            {
                ConfirmedNames.Add(fileName);
                return Answer;
            }

            public bool Confirm(IWin32Window owner, string message)
            {
                Confirmations.Add(message);
                return IsConfirmed;
            }

            public void ShowSettingsEditor(IWin32Window owner, SettingsEditorForm editor)
            {
                EditSettings(editor);
            }

            public void ShowDependencyEditor(IWin32Window owner, DependencyEditorForm editor)
            {
                EditDependencies(editor);
            }

            public void ShowRegistration(IWin32Window owner, RegistrationForm form)
            {
                RegistrationCount++;
                Register(form);
            }

            public void ShowInformation(IWin32Window owner, string message)
            {
                Messages.Add(message);
            }

            public void ShowError(IWin32Window owner, string message)
            {
                Errors.Add(message);
            }
        }
    }
}
