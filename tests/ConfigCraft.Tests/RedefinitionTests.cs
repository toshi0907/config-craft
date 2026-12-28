using System;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    /// <summary>編集中の値を引き継いで定義を差し替える処理のテストです。</summary>
    [TestClass]
    public class RedefinitionTests
    {
        private const string Settings =
            @"{""categories"":[{""name"":""通信""},{""name"":""詳細"",""checked"":false}],
            ""settings"":[{""key"":""host"",""type"":""text"",""category"":""通信""},
            {""key"":""port"",""type"":""number"",""default"":80,""category"":""詳細""},
            {""key"":""name"",""type"":""text"",""default"":""n""}]}";

        private DefinitionDraft _draft;
        private DependencyEvaluator _evaluator;

        [TestMethod]
        public void 変更がなければ値と変更の有無を引き継ぐ()
        {
            Open("# c\r\nhost=a,\r\nother=1,\r\nname=x,\r\n");
            Redefine();
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("# c\r\nhost=a,\r\nother=1,\r\nname=x,\r\n");

            _evaluator.SetValue("host", "b");
            Redefine();
            Assert.IsTrue(_evaluator.IsModified);
            AssertText("# c\r\nhost=b,\r\nother=1,\r\nname=x,\r\n");
            _evaluator.SetValue("host", "a");
            Assert.IsFalse(_evaluator.IsModified);
        }

        [TestMethod]
        public void 初期値の変更は書かれておらず編集もしていない設定だけに反映する()
        {
            Open("host=a,\r\n");
            Redefine(d => d.Settings[2].InitialValue = "m");
            Assert.AreEqual("m", _evaluator.GetValue("name"));
            Assert.IsFalse(_evaluator.IsModified);

            _evaluator.SetSettingChecked("name", true);
            _evaluator.SetValue("name", "edited");
            Redefine(d => d.Settings[2].InitialValue = "z");
            Assert.AreEqual("edited", _evaluator.GetValue("name"));
            Assert.IsTrue(_evaluator.IsModified);

            // 初期値と同じでも、ファイルに書かれていれば変えない。
            Open("name=n,\r\n");
            Redefine(d => d.Settings[2].InitialValue = "m");
            Assert.AreEqual("n", _evaluator.GetValue("name"));

            // 保存すると、初期値のままの設定も書かれているものとして扱う。
            Open("");
            _evaluator.MarkAsSaved();
            Redefine(d => d.Settings[2].InitialValue = "m");
            Assert.AreEqual("n", _evaluator.GetValue("name"));
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("host=,\r\nname=n,\r\n");
        }

        [TestMethod]
        public void キーを変えると値を引き継ぎ行の場所も保つ()
        {
            Open("host=a,\r\n# c\r\nname=x,\r\n");
            _evaluator.SetValue("host", "b");
            Redefine(d => d.Settings[0].Key = "server");
            AssertText("server=b,\r\n# c\r\nname=x,\r\n");
            Assert.IsTrue(_evaluator.IsModified);
            _evaluator.SetValue("server", "a");
            // ファイルのキーは元のままなので、値を戻しても変更ありとする。
            Assert.IsTrue(_evaluator.IsModified);
            _evaluator.MarkAsSaved();
            Assert.IsFalse(_evaluator.IsModified);

            // 入れ替えても、混ざらない。
            Open("host=a,\r\nname=x,\r\n");
            Redefine(d =>
            {
                d.Settings[0].Key = "name";
                d.Settings[2].Key = "host";
            });
            AssertText("name=a,\r\nhost=x,\r\n");

            // 書かれていない設定のキーを変えても、変更ありにはしない。
            Open("host=a,\r\n");
            Redefine(d => d.Settings[2].Key = "title");
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("host=a,\r\n");
        }

        [TestMethod]
        public void ファイルにある未定義の設定を定義するとその値を使う()
        {
            Open("host=a,\r\nother=1,\r\n");
            Redefine(d => d.AddSetting(d.Categories[1], null).Key = "other");
            Assert.AreEqual("1", _evaluator.GetValue("other"));
            Assert.IsTrue(_evaluator.IsCategoryChecked("詳細"));
            Assert.IsFalse(_evaluator.IsModified);

            // 書き間違えていたキーを直した場合。
            Open("other=1,\r\n");
            Redefine(d => d.Settings[0].Key = "other");
            Assert.AreEqual("1", _evaluator.GetValue("other"));

            // 引き継ぐ値があれば、キーが重複しないように片方だけを残す。
            Open("other=1,\r\nhost=a,\r\n");
            Redefine(d => d.Settings[0].Key = "other");
            AssertText("other=a,\r\n");
            Assert.IsTrue(_evaluator.IsModified);
        }

        [TestMethod]
        public void 削除した設定はファイルに書かれていれば定義にない設定として残す()
        {
            Open("host=a,\r\nname=x,\r\n");
            Redefine(d => d.Remove(d.Settings[2]));
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("host=a,\r\nname=x,\r\n");

            Open("host=a,\r\nname=x,\r\n");
            _evaluator.SetValue("name", "y");
            Redefine(d => d.Remove(d.Settings[2]));
            Assert.IsTrue(_evaluator.IsModified);
            AssertText("host=a,\r\nname=y,\r\n");

            // 開いた後の保存で加わった設定も残す。
            Open("host=a,\r\n");
            _evaluator.SetSettingChecked("name", true);
            _evaluator.MarkAsSaved();
            Redefine(d => d.Remove(d.Settings[2]));
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("host=a,\r\nname=n,\r\n");

            // 非表示にして保存の対象から外していた設定は、削除で復活させない。
            Open("host=a,\r\nname=x,\r\n");
            _evaluator.SetCategoryChecked("通信", false);
            Redefine(d => d.Remove(d.Settings[0]));
            Assert.IsTrue(_evaluator.IsModified);
            AssertText("name=x,\r\n");

            // 書かれていない設定は残さない。
            Open("");
            Redefine(d => d.Remove(d.Settings[2]));
            AssertText("host=,\r\n");
            Assert.IsFalse(_evaluator.IsModified);

            // 削除した設定のキーをほかの設定に付けた場合。
            Open("host=a,\r\nname=x,\r\n");
            Redefine(d =>
            {
                d.Remove(d.Settings[2]);
                d.Settings[0].Key = "name";
            });
            AssertText("name=a,\r\n");
            Assert.IsTrue(_evaluator.IsModified);
        }

        [TestMethod]
        public void 行内コメントを引き継ぐ()
        {
            Open("host=a, # h\r\nother=1,# o\r\nname=x, # n\r\n");
            _evaluator.SetValue("host", "b");
            _evaluator.SetValue("name", "y");
            Redefine(d =>
            {
                d.Settings[0].Key = "server";
                d.Remove(d.Settings[2]);
            });
            AssertText("server=b, # h\r\nother=1,# o\r\nname=y, # n\r\n");
        }

        [TestMethod]
        public void ファイルに書けない値を入力中でも定義を変えられる()
        {
            Open("host=a, # h\r\nname=x,\r\n");
            _evaluator.SetValue("host", "b,c");
            Redefine(d => d.Settings[0].Key = "server");
            Assert.AreEqual("b,c", _evaluator.GetValue("server"));
            Assert.IsFalse(_evaluator.CanSave);
            _evaluator.SetValue("server", "b");
            AssertText("server=b, # h\r\nname=x,\r\n");

            // 削除すると直せなくなるため、最後に保存した値を残す。
            Open("host=a, # h\r\nname=x,\r\n");
            _evaluator.SetValue("host", "b");
            _evaluator.MarkAsSaved();
            _evaluator.SetValue("host", "#");
            Redefine(d => d.Remove(d.Settings[0]));
            AssertText("host=b, # h\r\nname=x,\r\n");

            // 開いた後の保存で加わり、元の行がない場合。
            Open("host=a,\r\n");
            _evaluator.SetSettingChecked("name", true);
            _evaluator.MarkAsSaved();
            _evaluator.SetValue("name", "b,c");
            Redefine(d => d.Remove(d.Settings[2]));
            AssertText("host=a,\r\nname=n,\r\n");

            // 非表示で保存の対象ではなく、元の行だけがある場合。
            Open("host=a,\r\nname=x,\r\n");
            _evaluator.SetCategoryChecked("通信", false);
            _evaluator.MarkAsSaved();
            _evaluator.SetValue("host", "b,c");
            _evaluator.SetCategoryChecked("通信", true);
            Redefine(d => d.Remove(d.Settings[0]));
            AssertText("host=a,\r\nname=x,\r\n");
        }

        [TestMethod]
        public void カテゴリのチェックを引き継ぐ()
        {
            Open("host=a,\r\nname=x,\r\n");
            _evaluator.SetCategoryChecked("通信", false);
            _evaluator.SetCategoryChecked("詳細", true);
            Redefine(d =>
            {
                d.Categories[0].Name = "接続";
                d.AddCategory(null);
                d.AddCategory(null).IsCheckedInitially = false;
            });
            CollectionAssert.AreEqual(new[] { false, true, true, false }, GetChecks());

            // 新しいファイルで切り替えていないチェックは、新しい初期状態に従う。
            Open("");
            Redefine(d => d.Categories[1].IsCheckedInitially = true);
            CollectionAssert.AreEqual(new[] { true, true }, GetChecks());
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("host=,\r\nport=80,\r\nname=n,\r\n");
        }

        [TestMethod]
        public void カテゴリの表示の切り替えによる変更ありを引き継ぐ()
        {
            Open("");
            _evaluator.SetCategoryChecked("詳細", true);
            Assert.IsTrue(_evaluator.IsModified);
            Redefine(d => d.Settings[1].InitialValue = "90");
            Assert.IsTrue(_evaluator.IsModified);
            AssertText("host=,\r\nport=90,\r\nname=n,\r\n");
            _evaluator.SetCategoryChecked("詳細", false);
            Assert.IsFalse(_evaluator.IsModified);
        }

        [TestMethod]
        public void 表示中の値がカテゴリの変更で非表示にならないようにする()
        {
            Open("host=a,\r\nname=x,\r\n");
            Redefine(d => d.Settings[2].Categories.Add(d.Categories[1]));
            CollectionAssert.AreEqual(new[] { true, true }, GetChecks());

            Open("host=a,\r\nname=x,\r\n");
            Redefine(d => d.Categories[0].Parent = d.Categories[1]);
            CollectionAssert.AreEqual(new[] { true, true }, GetChecks());

            // 編集していない設定は、移した先のカテゴリに従う。
            Open("");
            Redefine(d => d.Settings[2].Categories.Add(d.Categories[1]));
            CollectionAssert.AreEqual(new[] { true, false }, GetChecks());
            Assert.IsFalse(_evaluator.IsModified);
        }

        [TestMethod]
        public void 合わなくなった値も残しエラーにする()
        {
            Open("host=a,\r\n");
            Redefine(d => d.Settings[0].Type = SettingType.Number);
            Assert.AreEqual("a", _evaluator.GetValue("host"));
            Assert.IsFalse(_evaluator.CanSave);

            Open("");
            Redefine(d => d.Settings[0].Type = SettingType.Number);
            Assert.AreEqual("0", _evaluator.GetValue("host"));
            Assert.IsTrue(_evaluator.CanSave);
        }

        [TestMethod]
        public void 条件を満たしていても値の自動設定は行わない()
        {
            Open("host=a,\r\n");
            SettingDefinitions definitions = SettingDefinitions.Parse(Settings);
            _evaluator = _evaluator.Redefine(
                DependencyFile.Parse(
                    @"{""dependencies"":[{""target"":""name"",""when"":{""key"":""host"",""equals"":""a""},""value"":""auto""},
                    {""target"":""name"",""when"":{""key"":""host"",""equals"":""b""},""disable"":true}]}", definitions),
                NameChanges.None,
                NameChanges.None);
            Assert.AreEqual("n", _evaluator.GetValue("name"));
            _evaluator.SetValue("host", "b");
            AssertText("host=b,\r\n");
        }

        private void Open(string text)
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(Settings);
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

        private bool[] GetChecks()
        {
            return _draft.Categories.Select(c => _evaluator.IsCategoryChecked(c.Name)).ToArray();
        }

        private void AssertText(string expected)
        {
            Assert.AreEqual(expected, _evaluator.CreateDocument().ToText());
        }
    }
}
