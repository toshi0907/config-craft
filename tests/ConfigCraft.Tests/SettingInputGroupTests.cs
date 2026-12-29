using System;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class SettingInputGroupTests
    {
        private SettingInputGroup _group;

        [TestCleanup]
        public void Cleanup()
        {
            _group.Dispose();
        }

        [TestMethod]
        public void 設定のチェックを切り替えるとControlの有効と無効が切り替わる()
        {
            Create("host=x,\ntls=0,");
            Control host = _group.Find("host").Control;
            Assert.IsTrue(host.Enabled);

            _group.SetSettingChecked("host", false);
            Assert.IsFalse(host.Enabled);
            Assert.AreEqual("x", host.Text);
            Assert.IsFalse(_group.CreateDocument().Entries.Any(e => e.Key == "host"));

            _group.SetSettingChecked("host", true);
            Assert.IsTrue(host.Enabled);
            Assert.AreEqual("x", host.Text);
        }

        [TestMethod]
        public void 反映中に別のControlを破棄しても反映を続ける()
        {
            Create("host=x,\ntls=0,");
            SettingInput host = _group.Find("host");
            SettingInput mode = _group.Find("mode");
            host.Control.EnabledChanged += (sender, e) =>
            {
                _group.Release(mode);
                _group.Release(host);
            };

            _group.SetSettingChecked("host", false);

            Assert.IsTrue(_group.CanSave);
            Assert.AreNotSame(mode, _group.Find("mode"));
            Assert.AreNotSame(host, _group.Find("host"));
            Assert.AreEqual("x", _group.Find("host").Value);
            Assert.IsFalse(_group.Find("host").Control.Enabled);
        }

        [TestMethod]
        public void 必須の設定は値を入力するとエラーが消える()
        {
            Create("");
            Assert.IsNotNull(_group.GetError("name"));
            Assert.IsTrue(_group.CanSave);

            _group.Find("name").Control.Text = "x";
            Assert.IsNull(_group.GetError("name"));
        }

        [TestMethod]
        public void ほかの値を変えても入力途中の数字を失わない()
        {
            Create("");
            NumberText("level").Text = "7";
            NumberText("size").Text = "8";

            ((CheckBox)_group.Find("tls").Control).CheckState = CheckState.Checked;
            Assert.AreEqual("7", _group.Find("level").Value);
            Assert.AreEqual("8", _group.Find("size").Value);

            NumberText("size").Text = "9";
            Assert.AreEqual("9", GetSavedValue("size"));
        }

        [TestMethod]
        public void 入力途中の数字が確定した通知の中でも新しい値を保存する()
        {
            Create("");
            string saved = null;
            _group.Find("level").ValueChanged += (sender, e) => saved = GetSavedValue("level");
            NumberText("level").Text = "7";

            Assert.IsTrue(_group.CanSave);

            Assert.AreEqual("7", saved);
        }

        [TestMethod]
        public void 変更の通知の中で代入された値を失わない()
        {
            Create("");
            _group.Find("level").ValueChanged += (sender, e) => _group.Find("size").Value = "9";

            _group.Find("level").Value = "4";

            Assert.AreEqual("4", GetSavedValue("level"));
            Assert.AreEqual("9", GetSavedValue("size"));
        }

        [TestMethod]
        public void 反映中に入力途中になった数字を失わない()
        {
            Create("");
            Control sizeText = NumberText("size");
            string saved = null;
            _group.Find("host").Control.EnabledChanged += (sender, e) =>
            {
                sizeText.Text = "9";
                saved = GetSavedValue("size");
            };

            _group.SetSettingChecked("host", false);

            Assert.AreEqual("9", saved);
            Assert.AreEqual("9", _group.Find("size").Value);
        }

        [TestMethod]
        public void 反映中に変えた値もプレビューにまとめて反映する()
        {
            Create("");
            _group.Find("host").Control.EnabledChanged += (sender, e) => _group.Find("size").Value = "9";
            using (var preview = new PreviewPanel { Source = _group })
            {
                int count = 0;
                preview.TextChanged += (sender, e) => count++;

                _group.SetSettingChecked("host", false);

                Assert.AreEqual(1, count);
                Assert.AreEqual(_group.CreateDocument().ToText(), preview.Text);
                StringAssert.Contains(preview.Text, "size=9,");
            }
        }

        [TestMethod]
        public void 反映中に例外が出ても残りのControlに反映する()
        {
            Create("host=x,\ntls=0,");
            Control host = _group.Find("host").Control;
            Control mode = _group.Find("mode").Control;
            bool isModeEnabled = mode.Enabled;
            host.EnabledChanged += (sender, e) =>
            {
                _group.SetSettingChecked("mode", !isModeEnabled);
                throw new NotSupportedException();
            };

            try
            {
                _group.SetSettingChecked("host", false);
                Assert.Fail("NotSupportedException が発生しませんでした。");
            }
            catch (NotSupportedException)
            {
            }

            Assert.IsFalse(host.Enabled);
            Assert.AreEqual(!isModeEnabled, mode.Enabled);
        }

        [TestMethod]
        public void 反映中にチェックを付け直しても表示が食い違わない()
        {
            Create("host=x,\ntls=0,");
            Control host = _group.Find("host").Control;
            host.EnabledChanged += (sender, e) => _group.SetSettingChecked("host", true);

            _group.SetSettingChecked("host", false);

            Assert.IsTrue(_group.IsSettingChecked("host"));
            Assert.IsTrue(host.Enabled);
        }

        [TestMethod]
        public void 反映するたびにチェックが変わり続けても終わる()
        {
            Create("host=x,\ntls=0,");
            Control host = _group.Find("host").Control;
            host.EnabledChanged += (sender, e) => _group.SetSettingChecked("host", !_group.IsSettingChecked("host"));

            try
            {
                _group.SetSettingChecked("host", false);
                Assert.Fail("InvalidOperationException が発生しませんでした。");
            }
            catch (InvalidOperationException)
            {
            }
        }

        [TestMethod]
        public void プレビューの更新で例外が出ても値の変更と残りのプレビューを妨げない()
        {
            Create("");
            using (var throwingPreview = new PreviewPanel { Source = _group })
            using (var preview = new PreviewPanel { Source = _group })
            {
                throwingPreview.TextChanged += (sender, e) => { throw new NotSupportedException(); };

                _group.Find("host").Value = "x";

                Assert.AreEqual("x", GetSavedValue("host"));
                StringAssert.Contains(preview.Text, "host=x,");
            }
        }

        [TestMethod]
        public void 入力中の文字の末尾の空白を消さない()
        {
            Create("");
            Control host = _group.Find("host").Control;

            host.Text = "a ";

            Assert.AreEqual("a ", host.Text);
        }

        private Control NumberText(string key)
        {
            return _group.Find(key).Control.Controls.OfType<TextBox>().Single();
        }

        private string GetSavedValue(string key)
        {
            return _group.CreateDocument().Entries.Single(e => e.Key == key).Value;
        }

        private void Create(string config)
        {
            var definitions = new SettingDefinitions(new SettingDefinition[]
            {
                new FlagDefinition("tls"),
                new TextDefinition("host"),
                new NumberDefinition("level", 0, 10),
                new NumberDefinition("size", 0, 10),
                new ChoiceDefinition("mode", new[] { "fast", "safe" }),
                new TextDefinition("name", isRequired: true)
            });
            _group = new SettingInputGroup(definitions, ConfigDocument.Parse(config));
        }
    }
}
