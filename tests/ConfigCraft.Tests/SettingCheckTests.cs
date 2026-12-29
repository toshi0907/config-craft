using System;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using ConfigCraft.Values;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    /// <summary>設定ごとの、設定ファイルに書くかどうかのチェックのテストです。</summary>
    [TestClass]
    public class SettingCheckTests
    {
        private const string Settings =
            @"{""categories"":[{""name"":""分類""}],
            ""settings"":[{""key"":""a"",""type"":""flag""},
            {""key"":""b"",""type"":""number"",""default"":5,""max"":10},
            {""key"":""c"",""type"":""text"",""checked"":false,""default"":""x""},
            {""key"":""d"",""type"":""text"",""category"":""分類""},
            {""key"":""e"",""type"":""text"",""category"":""分類"",""checked"":false},
            {""key"":""opt"",""type"":""fixed"",""value"":""1""}]}";

        private SettingValues _values;

        [TestMethod]
        public void 新しいファイルでは定義の初期状態にする()
        {
            Open("");
            AssertText("a=0,\r\nb=5,\r\nd=,\r\n");
            Assert.IsFalse(_values.IsModified);

            _values.SetSettingChecked("c", true);
            AssertText("a=0,\r\nb=5,\r\nc=x,\r\nd=,\r\n");
            Assert.IsTrue(_values.IsModified);
            _values.SetSettingChecked("c", false);
            Assert.IsFalse(_values.IsModified);
        }

        [TestMethod]
        public void 開いたファイルに行がある設定だけにチェックを付ける()
        {
            Open("b=3, # memo\r\nc=y,\r\n");
            AssertChecks("b", "c", "d", "opt=1");
            AssertText("b=3, # memo\r\nc=y,\r\n");
            Assert.IsFalse(_values.IsModified);

            // 外しても値を残し、付け直すと、元の行の位置と行内コメントに戻る。
            _values.SetSettingChecked("b", false);
            AssertText("c=y,\r\n");
            Assert.IsTrue(_values.IsModified);
            Assert.AreEqual("3", _values.GetValue("b"));
            _values.SetSettingChecked("b", true);
            AssertText("b=3, # memo\r\nc=y,\r\n");
            Assert.IsFalse(_values.IsModified);

            // 行が1つもないカテゴリは非表示で開き、チェックを付けると、定義の初期状態で現れる。
            _values.SetCategoryChecked("分類", true);
            AssertText("b=3, # memo\r\nc=y,\r\nd=,\r\n");

            // 行がある表示中のカテゴリでは、行がない設定のチェックを外す。
            Open("e=1,\r\n");
            AssertChecks("e", "opt=1");
        }

        [TestMethod]
        public void 保存した内容を開き直すと同じ内容になる()
        {
            Open("");
            _values.SetSettingChecked("a", false);
            AssertText("b=5,\r\nd=,\r\n");

            Open("b=5,\r\nd=,\r\n");
            AssertText("b=5,\r\nd=,\r\n");
            Assert.IsFalse(_values.IsSettingChecked("a"));
        }

        [TestMethod]
        public void 外した設定は値を検査せず必須ならエラーにするが保存できる()
        {
            Open(
                "b=99,\r\nd=1,\r\n",
                Settings.Replace("\"key\":\"d\",", "\"key\":\"d\",\"required\":true,"));
            Assert.IsFalse(_values.CanSave);

            _values.SetSettingChecked("b", false);
            Assert.IsTrue(_values.CanSave);
            Assert.IsNull(_values.GetState("b").Error);
            Assert.IsNull(_values.GetState("d").Error);

            _values.SetSettingChecked("d", false);
            Assert.IsNotNull(_values.GetState("d").Error);
            Assert.AreEqual(1, _values.GetErrorCount("分類"));
            Assert.IsTrue(_values.CanSave);
            AssertText("");

            _values.SetSettingChecked("b", true);
            Assert.IsFalse(_values.CanSave);
        }

        [TestMethod]
        public void 反映中に切り替えたチェックを失わない()
        {
            using (var group = new SettingInputGroup(
                SettingDefinitions.Parse(Settings), ConfigDocument.Parse("a=0,\r\nb=1,\r\nc=1,\r\n")))
            {
                group.Find("b");
                group.Find("c").Control.EnabledChanged += (sender, e) => group.SetSettingChecked("b", false);

                group.SetSettingChecked("c", false);

                Assert.IsFalse(group.IsSettingChecked("b"));
                Assert.IsFalse(group.Find("b").Control.Enabled);
                Assert.AreEqual("a=0,\r\n", group.CreateDocument().ToText());
            }
        }

        [TestMethod]
        public void 直接編集した内容にない行は加えない()
        {
            Open("a=1,\r\nc=1,\r\n");
            _values.SetSettingChecked("c", false);
            _values = _values.Edit(ConfigDocument.Parse("a=0,\r\nd=1,\r\n"));
            AssertText("a=0,\r\nd=1,\r\n");
            Assert.AreEqual("1", _values.GetValue("c"));

            _values = _values.Edit(ConfigDocument.Parse("a=0,\r\nc=2,\r\n"));
            AssertText("a=0,\r\nc=2,\r\n");

            // すべての行を取り除くと、新しいファイルと同じ状態にする。
            _values = _values.Edit(new ConfigDocument());
            AssertText("a=0,\r\nb=5,\r\nd=,\r\n");
        }

        [TestMethod]
        public void 定義を変えてもチェックを引き継ぐ()
        {
            Open("a=1,\r\nc=1,\r\n");
            _values.SetSettingChecked("c", false);
            _values.SetSettingChecked("b", true);
            Redefine(d => d.Settings.Single(s => s.Key == "b").Key = "bb");
            AssertText("a=1,\r\nbb=5,\r\n");
            Assert.IsTrue(_values.IsModified);

            // 書かれていない設定は、開いたファイルでは定義の初期状態にしない。
            Open("a=1,\r\n");
            Redefine(d =>
            {
                d.Settings.Single(s => s.Key == "c").IsCheckedInitially = true;
                d.AddSetting(null, null).Key = "added";
            });
            AssertText("a=1,\r\n");
            Assert.IsFalse(_values.IsModified);

            // 新しいファイルでは、切り替えていないチェックだけが新しい定義に従う。
            Open("");
            _values.SetSettingChecked("a", false);
            Redefine(d =>
            {
                d.Settings.Single(s => s.Key == "b").IsCheckedInitially = false;
                d.Settings.Single(s => s.Key == "c").IsCheckedInitially = true;
                d.AddSetting(null, null).Key = "added";
            });
            AssertText("c=x,\r\nd=,\r\nadded=,\r\n");
        }

        [TestMethod]
        public void 定義のcheckedを読み書きする()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(Settings);
            Assert.IsTrue(definitions.Find("a").IsCheckedInitially);
            Assert.IsFalse(definitions.Find("c").IsCheckedInitially);
            Assert.IsFalse(SettingDefinitions.Parse(definitions.ToJson()).Find("c").IsCheckedInitially);
            Assert.IsFalse(new DefinitionDraft(definitions).CreateDefinitions().Find("c").IsCheckedInitially);
            Assert.AreEqual(2, definitions.ToJson().Split(new[] { "\"checked\"" }, StringSplitOptions.None).Length - 1);
            try
            {
                SettingDefinitions.Parse(
                    @"{""settings"":[{""key"":""k"",""type"":""fixed"",""value"":1,""checked"":true}]}");
            }
            catch (SettingDefinitionException ex)
            {
                StringAssert.Contains(ex.Message, "checked");
                return;
            }
            Assert.Fail("SettingDefinitionException が発生しませんでした。");
        }

        [TestMethod]
        public void 固定値の設定のチェックは外せない()
        {
            Open("opt=1,\r\n");
            try
            {
                _values.SetSettingChecked("opt=1", false);
            }
            catch (ArgumentException)
            {
                return;
            }
            Assert.Fail("ArgumentException が発生しませんでした。");
        }

        private void Open(string config, string settings = Settings)
        {
            _values = new SettingValues(
                SettingDefinitions.Parse(settings), ConfigDocument.Parse(config));
        }

        private void Redefine(Action<DefinitionDraft> edit)
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Settings));
            edit(draft);
            _values = _values.Redefine(
                draft.CreateDefinitions(), draft.KeyChanges, draft.CategoryNameChanges);
        }

        private void AssertChecks(params string[] expected)
        {
            string[] keys = SettingDefinitions.Parse(Settings).Items.Select(d => d.Key).ToArray();
            CollectionAssert.AreEqual(expected, keys.Where(_values.IsSettingChecked).ToArray());
        }

        private void AssertText(string expected)
        {
            Assert.AreEqual(expected, _values.CreateDocument().ToText());
        }
    }
}
