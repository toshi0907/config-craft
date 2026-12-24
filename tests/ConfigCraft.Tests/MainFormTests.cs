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
        private SettingTreePanel _tree;
        private PreviewTextBox _preview;

        [TestInitialize]
        public void Initialize()
        {
            var definitions = new SettingDefinitions(
                new SettingDefinition[]
                {
                    new TextDefinition("host"),
                    new NumberDefinition("port", 1, 65535, 1, 0, null, null, "8080"),
                    new TextDefinition("name")
                },
                new[]
                {
                    new CategoryDefinition("通信", new[] { "host" }),
                    new CategoryDefinition("詳細", new[] { "port" }, false)
                });
            _form = new MainForm(new DependencyRuleSet(definitions, new DependencyRule[0]));
            SplitContainer split = _form.Controls.OfType<SplitContainer>().Single();
            _tree = split.Panel1.Controls.OfType<SettingTreePanel>().Single();
            _preview = split.Panel2.Controls.OfType<PreviewTextBox>().Single();
        }

        [TestCleanup]
        public void Cleanup()
        {
            _form.Dispose();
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
    }
}
