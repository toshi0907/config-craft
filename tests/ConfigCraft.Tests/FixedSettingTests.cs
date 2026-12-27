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
    /// <summary>同じキーを複数使える、固定値の設定（fixed）のテストです。</summary>
    [TestClass]
    public class FixedSettingTests
    {
        private const string Settings =
            @"{""categories"":[{""name"":""分類""}],""settings"":[
            {""key"":""opt"",""type"":""fixed"",""value"":123,""label"":""A"",""category"":""分類""},
            {""key"":""opt"",""type"":""fixed"",""value"":""234"",""default"":1},
            {""key"":""opt"",""type"":""fixed"",""value"":""x=1;y""},
            {""key"":""name"",""type"":""text""}]}";

        private DefinitionDraft _draft;
        private DependencyEvaluator _evaluator;

        [TestMethod]
        public void 同じキーの固定値を別の設定として定義できる()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(Settings);
            CollectionAssert.AreEqual(
                new[] { "opt=123", "opt=234", "opt=x=1;y", "name" }, definitions.Items.Select(d => d.Key).ToArray());
            Assert.AreEqual("分類", definitions.FindCategory("opt=123").Name);
            Assert.IsNull(definitions.FindCategory("opt=234"));
            Assert.AreEqual("opt=234", definitions.Find("opt=234").Label);
            Assert.AreEqual("opt=x=1;y", definitions.FindForEntry(new EntryLine("opt", "x=1;y")).Key);
            Assert.AreEqual("name", definitions.FindForEntry(new EntryLine("name", "a")).Key);
            Assert.IsNull(definitions.FindForEntry(new EntryLine("opt", "999")));

            string json = definitions.ToJson();
            Assert.AreEqual(json, SettingDefinitions.Parse(json).ToJson());
            Assert.AreEqual(json, new DefinitionDraft(definitions).CreateDefinitions().ToJson());
            StringAssert.Contains(json, @"{ ""key"": ""opt"", ""type"": ""fixed"", ""value"": ""234"", ""default"": 1 }");
        }

        [TestMethod]
        public void 誤った定義を拒否する()
        {
            AssertDefinitionError(@"{""key"":""a"",""type"":""fixed""}", "「value」を指定してください");
            AssertDefinitionError(@"{""key"":""a"",""type"":""text"",""value"":1}", "「value」は指定できません");
            AssertDefinitionError(
                @"{""key"":""a"",""type"":""fixed"",""value"":1,""required"":true}", "「required」は指定できません");
            AssertDefinitionError(@"{""key"":""a"",""type"":""fixed"",""value"":1,""default"":2}", "0 か 1 ではありません");
            AssertDefinitionError(
                @"{""key"":""a"",""type"":""fixed"",""value"":1},{""key"":""a"",""type"":""fixed"",""value"":""1 ""}",
                "「a=1」が重複");
            AssertDefinitionError(
                @"{""key"":""a"",""type"":""fixed"",""value"":1},{""key"":""a"",""type"":""text""}", "fixed とほかの種類");
            AssertDefinitionError(
                @"{""key"":""a"",""type"":""text""},{""key"":""a"",""type"":""fixed"",""value"":1}", "fixed とほかの種類");
        }

        [TestMethod]
        public void ファイルに行があるものだけをオンにする()
        {
            Open("opt=123,\r\nopt=999,\r\n");
            AssertValues("1", "0", "0");
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("opt=123,\r\nopt=999,\r\nname=,\r\n");

            // 設定が1つもないファイルでは初期値にする。
            Open("# c\r\n");
            AssertValues("0", "1", "0");
            AssertText("# c\r\nopt=234,\r\nname=,\r\n");
        }

        [TestMethod]
        public void 切り替えると行を加えるか取り除く()
        {
            Open("opt=123,\r\n# c\r\nopt=999,\r\nname=n,\r\n");
            _evaluator.SetValue("opt=234", "1");
            _evaluator.SetValue("opt=x=1;y", "1");
            AssertText("opt=123,\r\n# c\r\nopt=999,\r\nopt=234,\r\nopt=x=1;y,\r\nname=n,\r\n");
            Assert.IsTrue(_evaluator.IsModified);

            _evaluator.SetValue("opt=123", "0");
            AssertText("# c\r\nopt=999,\r\nopt=234,\r\nopt=x=1;y,\r\nname=n,\r\n");
            _evaluator.MarkAsSaved();
            Assert.IsFalse(_evaluator.IsModified);

            // 書かない設定を隠しても、保存する内容は変わらない。
            _evaluator.SetCategoryChecked("分類", false);
            Assert.IsFalse(_evaluator.IsModified);
            _evaluator.SetCategoryChecked("分類", true);

            _evaluator.SetValue("opt=123", "1");
            Assert.IsTrue(_evaluator.IsModified);
            AssertText("opt=123,\r\n# c\r\nopt=999,\r\nopt=234,\r\nopt=x=1;y,\r\nname=n,\r\n");
            _evaluator.SetValue("opt=123", "0");
            Assert.IsFalse(_evaluator.IsModified);
        }

        [TestMethod]
        public void 切り替えても行内コメントを維持する()
        {
            Open("opt=123, # a\r\nopt=234,\r\nopt=999,# c\r\nname=n,\r\n");
            _evaluator.SetValue("opt=123", "0");
            AssertText("opt=234,\r\nopt=999,# c\r\nname=n,\r\n");
            _evaluator.SetValue("opt=123", "1");
            Redefine(d => d.Settings[0].FixedValue = "456");
            AssertText("opt=456, # a\r\nopt=234,\r\nopt=999,# c\r\nname=n,\r\n");
        }

        [TestMethod]
        public void 依存関係の対象と条件に使える()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(Settings);
            DependencyRuleSet ruleSet = DependencyFile.Parse(
                @"{""dependencies"":[
                {""target"":""opt=234"",""when"":{""key"":""opt=123"",""equals"":1},""disable"":true},
                {""target"":""opt=x=1;y"",""when"":{""key"":""name"",""equals"":""a""},""value"":1}]}",
                definitions);
            _evaluator = new DependencyEvaluator(ruleSet, ConfigDocument.Parse("opt=234,\r\n"));
            // 行が1つもないカテゴリは、オフで開く。
            _evaluator.SetCategoryChecked("分類", true);
            _evaluator.SetValue("opt=123", "1");
            _evaluator.SetValue("name", "a");
            AssertText("opt=123,\r\nopt=x=1;y,\r\nname=a,\r\n");

            foreach (string effect in new[] { @"""require"":true", @"""options"":[""1""]", @"""min"":1", @"""value"":2" })
            {
                try
                {
                    DependencyFile.Parse(
                        @"{""dependencies"":[{""target"":""opt=234"",""when"":{""key"":""name"",""equals"":""a""},"
                            + effect + "}]}",
                        definitions);
                }
                catch (DependencyException)
                {
                    continue;
                }
                Assert.Fail(effect);
            }
        }

        [TestMethod]
        public void CheckBoxで切り替える()
        {
            using (var group = new SettingInputGroup(
                new DependencyRuleSet(SettingDefinitions.Parse(Settings), new DependencyRule[0]),
                ConfigDocument.Parse("opt=123,\r\n")))
            {
                Assert.IsTrue(((CheckBox)group.Find("opt=123").Control).Checked);
                var checkBox = (CheckBox)group.Find("opt=234").Control;
                Assert.IsFalse(checkBox.Checked);
                checkBox.CheckState = CheckState.Checked;
                Assert.AreEqual("opt=123,\r\nopt=234,\r\nname=,\r\n", group.CreateDocument().ToText());
            }
        }

        [TestMethod]
        public void 定義を変えても切り替えた状態と行の位置を引き継ぐ()
        {
            Open("opt=123,\r\nname=n,\r\n");
            Redefine();
            AssertValues("1", "0", "0");
            Assert.IsFalse(_evaluator.IsModified);

            // 既存のファイルに加えた設定は、初期値が 1 でもオフにする。
            Redefine(d =>
            {
                SettingDraft added = d.AddSetting(null, null);
                added.Key = "opt";
                added.Type = SettingType.Fixed;
                added.FixedValue = "new";
                added.HasInitialValue = true;
                added.InitialValue = "1";
            });
            Assert.AreEqual("0", _evaluator.GetValue("opt=new"));
            Assert.IsFalse(_evaluator.IsModified);

            // 初期値と同じオンにした場合も、変更を失わない。
            _evaluator.SetValue("opt=234", "1");
            Redefine(d => d.Settings[0].FixedValue = "1234");
            AssertText("opt=1234,\r\nopt=234,\r\nname=n,\r\n");
            Assert.IsTrue(_evaluator.IsModified);

            // 保存で加わった行は、保存した位置のまま引き継ぐ。
            _evaluator.MarkAsSaved();
            Redefine();
            AssertText("opt=1234,\r\nopt=234,\r\nname=n,\r\n");
            Assert.IsFalse(_evaluator.IsModified);

            // 定義から削除しても、書かれている行は残す。
            Redefine(d => d.Remove(d.Settings[1]));
            AssertText("opt=1234,\r\nopt=234,\r\nname=n,\r\n");
            Assert.IsFalse(_evaluator.IsModified);
        }

        [TestMethod]
        public void ほかの種類から変えると重複した行をそれぞれオンにする()
        {
            const string Text = "opt=123,\r\nname=n,\r\nopt=234,\r\nopt=999,\r\n";
            Open(Text, @"{""settings"":[{""key"":""opt"",""type"":""text""},{""key"":""name"",""type"":""text""}]}");
            // 種類を変える前にほかの設定を変えても、それぞれの行の値を失わない。
            Redefine(d => d.Settings[1].Label = "名前");
            Redefine(d =>
            {
                d.Settings[0].Type = SettingType.Fixed;
                d.Settings[0].FixedValue = "123";
                SettingDraft added = d.AddSetting(null, d.Settings[0]);
                added.Key = "opt";
                added.Type = SettingType.Fixed;
                added.FixedValue = "234";
            });
            Assert.AreEqual("1", _evaluator.GetValue("opt=123"));
            Assert.AreEqual("1", _evaluator.GetValue("opt=234"));
            AssertText(Text);
            Assert.IsFalse(_evaluator.IsModified);

            // 戻すと、ほかの種類の設定と同じく最後の値を使う。
            Redefine(d =>
            {
                d.Settings[0].Type = SettingType.Text;
                d.Remove(d.Settings[1]);
            });
            Assert.AreEqual("999", _evaluator.GetValue("opt"));
            Assert.IsFalse(_evaluator.IsModified);
        }

        [TestMethod]
        public void 編集した値を戻した後で定義を変えても古い値を残さない()
        {
            const string Json = @"{""settings"":[{""key"":""name"",""type"":""text""}]}";
            Open("name=a,\r\n", Json);
            _evaluator.SetValue("name", "b");
            Redefine();
            _evaluator.SetValue("name", "a");
            Redefine(d => d.Remove(d.Settings[0]));
            AssertText("name=a,\r\n");

            Open("name=a,\r\n", Json);
            _evaluator.SetValue("name", "b");
            _evaluator.MarkAsSaved();
            Redefine(d => d.Remove(d.Settings[0]));
            AssertText("name=b,\r\n");
        }

        [TestMethod]
        public void 未登録の行を固定値の設定として登録できる()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(Settings);
            var settings = new UnregisteredSettings(
                definitions, ConfigDocument.Parse("opt=123,\r\nopt=999,\r\na=1,\r\na=2,\r\n"));
            CollectionAssert.AreEqual(
                new[] { "opt=999:Fixed", "a=1:Fixed", "a=2:Fixed" },
                settings.Items.Select(s => s.Key + "=" + s.Value + ":" + s.Type).ToArray());
            Assert.IsTrue(settings.Items.All(s => s.Validate() == null));
            CollectionAssert.AreEqual(
                new[] { "opt=999", "a=1", "a=2" },
                settings.CreateDefinitions(settings.Items).Items.Skip(4).Select(d => d.Key).ToArray());

            // 片方だけをほかの種類にすると、どちらの行か決められない。
            settings.Items[2].Type = SettingType.Number;
            try
            {
                settings.CreateDefinitions(settings.Items);
            }
            catch (DefinitionDraftException ex)
            {
                Assert.AreSame(settings.Items[2], ex.Item);
                StringAssert.Contains(ex.Message, "キー「a」");
                Assert.IsTrue(settings.CreateDefinitions(new[] { settings.Items[2] }).Find("a") is NumberDefinition);
                return;
            }
            Assert.Fail("例外が発生しませんでした。");
        }

        private static void AssertDefinitionError(string settings, string expected)
        {
            try
            {
                SettingDefinitions.Parse(@"{""settings"":[" + settings + "]}");
            }
            catch (SettingDefinitionException ex)
            {
                StringAssert.Contains(ex.Message, expected);
                return;
            }
            Assert.Fail(settings);
        }

        private void AssertValues(params string[] expected)
        {
            CollectionAssert.AreEqual(
                expected,
                new[] { "opt=123", "opt=234", "opt=x=1;y" }.Select(k => _evaluator.GetValue(k)).ToArray());
        }

        private void AssertText(string expected)
        {
            Assert.AreEqual(expected, _evaluator.CreateDocument().ToText());
        }

        private void Open(string text, string settings = Settings)
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(settings);
            _draft = new DefinitionDraft(definitions);
            _evaluator = new DependencyEvaluator(
                new DependencyRuleSet(definitions, new DependencyRule[0]), ConfigDocument.Parse(text));
        }

        private void Redefine(Action<DefinitionDraft> edit = null)
        {
            if (edit != null)
            {
                edit(_draft);
            }
            SettingDefinitions definitions = _draft.CreateDefinitions();
            _evaluator = _evaluator.Redefine(
                new DependencyRuleSet(definitions, new DependencyRule[0]),
                _draft.KeyChanges,
                _draft.CategoryNameChanges);
            _draft = new DefinitionDraft(definitions);
        }
    }
}
