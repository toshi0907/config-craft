using System;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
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

        private DependencyEvaluator _evaluator;

        [TestMethod]
        public void 新しいファイルでは定義の初期状態にする()
        {
            Open("");
            AssertText("a=0,\r\nb=5,\r\nd=,\r\n");
            Assert.IsFalse(_evaluator.IsModified);

            _evaluator.SetSettingChecked("c", true);
            AssertText("a=0,\r\nb=5,\r\nc=x,\r\nd=,\r\n");
            Assert.IsTrue(_evaluator.IsModified);
            _evaluator.SetSettingChecked("c", false);
            Assert.IsFalse(_evaluator.IsModified);
        }

        [TestMethod]
        public void 開いたファイルに行がある設定だけにチェックを付ける()
        {
            Open("b=3, # memo\r\nc=y,\r\n");
            AssertChecks("b", "c", "d", "opt=1");
            AssertText("b=3, # memo\r\nc=y,\r\n");
            Assert.IsFalse(_evaluator.IsModified);

            // 外しても値を残し、付け直すと、元の行の位置と行内コメントに戻る。
            _evaluator.SetSettingChecked("b", false);
            AssertText("c=y,\r\n");
            Assert.IsTrue(_evaluator.IsModified);
            Assert.AreEqual("3", _evaluator.GetValue("b"));
            _evaluator.SetSettingChecked("b", true);
            AssertText("b=3, # memo\r\nc=y,\r\n");
            Assert.IsFalse(_evaluator.IsModified);

            // 行が1つもないカテゴリは非表示で開き、チェックを付けると、定義の初期状態で現れる。
            _evaluator.SetCategoryChecked("分類", true);
            AssertText("b=3, # memo\r\nc=y,\r\nd=,\r\n");

            // 行がある表示中のカテゴリでは、行がない設定のチェックを外す。
            Open("e=1,\r\n");
            AssertChecks("e", "opt=1");
        }

        [TestMethod]
        public void 保存した内容を開き直すと同じ内容になる()
        {
            const string Dependencies =
                @"{""target"":""b"",""disable"":true,""when"":{""key"":""a"",""checked"":false}},
                {""target"":""c"",""disable"":true,""when"":{""key"":""b"",""checked"":false}}";
            Open("", Dependencies);
            _evaluator.SetSettingChecked("a", false);
            AssertText("d=,\r\n");

            Open("d=,\r\n", Dependencies);
            AssertText("d=,\r\n");
            // 依存関係で無効なため行がなかった設定は、有効になると、定義の初期状態で現れる。
            _evaluator.SetSettingChecked("a", true);
            AssertText("d=,\r\na=0,\r\nb=5,\r\n");
        }

        [TestMethod]
        public void 外した設定は値を検査せず必須ならエラーにするが保存できる()
        {
            Open("b=99,\r\nd=1,\r\n", @"{""target"":""d"",""require"":true,""when"":{""key"":""b"",""checked"":false}}");
            Assert.IsFalse(_evaluator.CanSave);

            _evaluator.SetSettingChecked("b", false);
            Assert.IsTrue(_evaluator.CanSave);
            Assert.IsNull(_evaluator.GetState("b").Error);
            Assert.IsNull(_evaluator.GetState("d").Error);

            _evaluator.SetSettingChecked("d", false);
            Assert.IsNotNull(_evaluator.GetState("d").Error);
            Assert.AreEqual(1, _evaluator.GetErrorCount("分類"));
            Assert.IsTrue(_evaluator.CanSave);
            AssertText("");

            _evaluator.SetSettingChecked("b", true);
            Assert.IsNull(_evaluator.GetState("d").Error);
            Assert.IsFalse(_evaluator.CanSave);
        }

        [TestMethod]
        public void 外した設定は条件の中で空として扱う()
        {
            Open("a=1,\r\nb=1,\r\nc=1,\r\n",
                @"{""target"":""b"",""disable"":true,""when"":{""key"":""a"",""notEquals"":1}},
                {""target"":""c"",""disable"":true,""when"":{""key"":""a"",""equals"":0}}");
            _evaluator.SetSettingChecked("a", false);
            Assert.IsFalse(_evaluator.GetState("b").IsEnabled);
            Assert.IsTrue(_evaluator.GetState("c").IsEnabled);
        }

        [TestMethod]
        public void 条件のcheckedは無効と非表示の設定も書かないものとして扱う()
        {
            Open("a=1,\r\nb=1,\r\nc=1,\r\nd=1,\r\n",
                @"{""target"":""b"",""disable"":true,""when"":{""key"":""a"",""equals"":0}},
                {""target"":""c"",""disable"":true,""when"":{""key"":""b"",""checked"":false}},
                {""target"":""b"",""require"":true,""when"":{""key"":""d"",""checked"":true}}");
            Assert.IsTrue(_evaluator.GetState("c").IsEnabled);
            Assert.IsTrue(_evaluator.GetState("b").IsRequired);

            _evaluator.SetValue("a", "0");
            Assert.IsFalse(_evaluator.GetState("c").IsEnabled);
            Assert.IsTrue(_evaluator.IsSettingChecked("b"));
            _evaluator.SetCategoryChecked("分類", false);
            Assert.IsFalse(_evaluator.GetState("b").IsRequired);

            // 値が空でも、書くなら true として扱う。
            _evaluator.SetValue("d", "");
            _evaluator.SetCategoryChecked("分類", true);
            Assert.IsTrue(_evaluator.GetState("b").IsRequired);
        }

        [TestMethod]
        public void 効果のcheckedは条件を満たした時に1度だけ変える()
        {
            const string Dependencies =
                @"{""target"":""b"",""checked"":true,""value"":7,""when"":{""key"":""a"",""checked"":true}},
                {""target"":""b"",""checked"":false,""when"":{""key"":""c"",""checked"":true}},
                {""target"":""d"",""checked"":false,""when"":{""key"":""b"",""equals"":7}},
                {""target"":""c"",""value"":""z"",""when"":{""key"":""a"",""checked"":true}}";
            // 開いた時には変えない。
            Open("a=1,\r\nd=1,\r\n", Dependencies);
            Assert.IsFalse(_evaluator.IsSettingChecked("b"));

            _evaluator.SetSettingChecked("a", false);
            _evaluator.SetSettingChecked("a", true);
            // 連鎖して変える。値だけの効果では、チェックは変えない。
            AssertText("a=1,\r\nb=7,\r\n");
            Assert.AreEqual("z", _evaluator.GetValue("c"));

            // その後は手動で変えられ、条件を外れても戻さない。
            _evaluator.SetSettingChecked("d", true);
            _evaluator.SetSettingChecked("a", false);
            AssertText("d=1,\r\nb=7,\r\n");

            // 重なれば、先に書いた方を優先する。
            _evaluator.SetSettingChecked("a", true);
            _evaluator.SetSettingChecked("c", true);
            Assert.IsTrue(_evaluator.IsSettingChecked("b"));
            _evaluator.SetSettingChecked("a", false);
            _evaluator.SetSettingChecked("c", false);
            _evaluator.SetSettingChecked("c", true);
            Assert.IsFalse(_evaluator.IsSettingChecked("b"));
        }

        [TestMethod]
        public void 互いにチェックを変え合っても終わる()
        {
            Open("a=1,\r\nb=1,\r\n",
                @"{""target"":""b"",""checked"":false,""when"":{""key"":""a"",""checked"":true}},
                {""target"":""a"",""checked"":false,""when"":{""key"":""b"",""checked"":false}},
                {""target"":""b"",""checked"":true,""when"":{""key"":""a"",""checked"":false}},
                {""target"":""a"",""checked"":true,""when"":{""key"":""b"",""checked"":true}}");
            _evaluator.SetSettingChecked("a", false);
            _evaluator.SetSettingChecked("b", false);
        }

        [TestMethod]
        public void 反映中に切り替えたチェックは次の評価で依存関係の変更を戻さない()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(Settings);
            using (var group = new SettingInputGroup(
                ParseRules(definitions, @"{""target"":""b"",""checked"":true,""when"":{""key"":""a"",""equals"":1}}"),
                ConfigDocument.Parse("a=0,\r\nb=1,\r\nc=1,\r\n")))
            {
                bool done = false;
                group.Find("c").Control.EnabledChanged += (sender, e) =>
                {
                    if (!done)
                    {
                        done = true;
                        group.SetSettingChecked("b", false);
                    }
                };
                group.SetSettingChecked("c", false);
                Assert.IsTrue(done);
                Assert.IsFalse(group.IsSettingChecked("b"));

                group.Find("a").Value = "1";
                Assert.IsTrue(group.IsSettingChecked("b"));
                group.CommitPendingInputs();
                Assert.AreEqual("a=1,\r\nb=1,\r\n", group.CreateDocument().ToText());
            }
        }

        [TestMethod]
        public void 直接編集した内容にない行は加えない()
        {
            const string Dependencies = @"{""target"":""b"",""disable"":true,""when"":{""key"":""a"",""equals"":1}}";
            Open("a=1,\r\nc=1,\r\n", Dependencies);
            _evaluator.SetSettingChecked("c", false);
            _evaluator = _evaluator.Edit(ConfigDocument.Parse("a=0,\r\nd=1,\r\n"));
            AssertText("a=0,\r\nd=1,\r\n");
            Assert.AreEqual("1", _evaluator.GetValue("c"));

            _evaluator = _evaluator.Edit(ConfigDocument.Parse("a=0,\r\nc=2,\r\n"));
            AssertText("a=0,\r\nc=2,\r\n");

            // すべての行を取り除くと、新しいファイルと同じ状態にする。
            _evaluator = _evaluator.Edit(new ConfigDocument());
            AssertText("a=0,\r\nb=5,\r\nd=,\r\n");
        }

        [TestMethod]
        public void 定義を変えてもチェックを引き継ぐ()
        {
            Open("a=1,\r\nc=1,\r\n");
            _evaluator.SetSettingChecked("c", false);
            _evaluator.SetSettingChecked("b", true);
            Redefine(d => d.Settings.Single(s => s.Key == "b").Key = "bb");
            AssertText("a=1,\r\nbb=5,\r\n");
            Assert.IsTrue(_evaluator.IsModified);

            // 書かれていない設定は、開いたファイルでは定義の初期状態にしない。
            Open("a=1,\r\n");
            Redefine(d =>
            {
                d.Settings.Single(s => s.Key == "c").IsCheckedInitially = true;
                d.AddSetting(null, null).Key = "added";
            });
            AssertText("a=1,\r\n");
            Assert.IsFalse(_evaluator.IsModified);

            // 新しいファイルでは、切り替えていないチェックだけが新しい定義に従う。
            Open("");
            _evaluator.SetSettingChecked("a", false);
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
            Assert.IsFalse(((NumberDefinition)SettingDefinitions.Parse(
                @"{""settings"":[{""key"":""n"",""type"":""number"",""checked"":false}]}").Items[0])
                .WithRange(0, 1).IsCheckedInitially);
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
        public void 依存関係のcheckedを編集して保存できる()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(Settings);
            DependencyDraft draft = DependencyDraft.Parse(
                @"{""dependencies"":[
                {""target"":""a"",""checked"":false,""when"":{""key"":""b"",""checked"":true}},
                {""target"":""b"",""checked"":true,""when"":{""key"":""c"",""equals"":""x"",""checked"":false}}]}",
                definitions);
            Assert.IsTrue(draft.Rules[0].HasAssignedChecked);
            Assert.IsFalse(draft.Rules[0].AssignedChecked);
            Assert.AreEqual(ConditionKind.Checked, draft.Rules[0].Condition.Children[0].Kind);
            // 値を比べる条件と一緒に書かれていれば、分ける。
            Assert.AreEqual(2, draft.Rules[1].Condition.Children.Count);
            Assert.IsFalse(draft.Rules[1].Condition.Children[1].IsChecked);

            draft.Rules[0].Condition.Children[0].IsChecked = false;
            draft.Rules[0].AssignedChecked = true;
            DependencyRuleSet ruleSet = DependencyFile.Parse(draft.ToJson(), definitions);
            Assert.AreEqual(true, ruleSet.Rules[0].AssignedChecked);
            Assert.IsFalse(((CheckedCondition)ruleSet.Rules[0].Condition).IsChecked);
            Assert.AreEqual(2, ((CompositeCondition)ruleSet.Rules[1].Condition).Conditions.Count);
        }

        [TestMethod]
        public void 固定値の設定と真偽値以外にはcheckedを使えない()
        {
            foreach (string rule in new[]
            {
                @"{""target"":""opt=1"",""checked"":true,""when"":{""key"":""a"",""equals"":1}}",
                @"{""target"":""a"",""disable"":true,""when"":{""key"":""opt=1"",""checked"":true}}",
                @"{""target"":""a"",""checked"":1,""when"":{""key"":""b"",""equals"":1}}",
                @"{""target"":""a"",""disable"":true,""when"":{""key"":""b"",""checked"":""true""}}"
            })
            {
                try
                {
                    ParseRules(SettingDefinitions.Parse(Settings), rule);
                }
                catch (DependencyException)
                {
                    continue;
                }
                Assert.Fail(rule);
            }

            Open("opt=1,\r\n");
            try
            {
                _evaluator.SetSettingChecked("opt=1", false);
            }
            catch (ArgumentException)
            {
                return;
            }
            Assert.Fail("ArgumentException が発生しませんでした。");
        }

        private static DependencyRuleSet ParseRules(SettingDefinitions definitions, string dependencies)
        {
            return DependencyFile.Parse(@"{""dependencies"":[" + dependencies + "]}", definitions);
        }

        private void Open(string config, string dependencies = "")
        {
            _evaluator = new DependencyEvaluator(
                ParseRules(SettingDefinitions.Parse(Settings), dependencies), ConfigDocument.Parse(config));
        }

        private void Redefine(Action<DefinitionDraft> edit)
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Settings));
            edit(draft);
            _evaluator = _evaluator.Redefine(
                ParseRules(draft.CreateDefinitions(), ""), draft.KeyChanges, draft.CategoryNameChanges);
        }

        private void AssertChecks(params string[] expected)
        {
            string[] keys = SettingDefinitions.Parse(Settings).Items.Select(d => d.Key).ToArray();
            CollectionAssert.AreEqual(expected, keys.Where(_evaluator.IsSettingChecked).ToArray());
        }

        private void AssertText(string expected)
        {
            Assert.AreEqual(expected, _evaluator.CreateDocument().ToText());
        }
    }
}
