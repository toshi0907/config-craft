using System;
using System.IO;
using System.Linq;
using ConfigCraft.Definitions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class DefinitionDraftTests
    {
        private const string Tree =
            @"{""categories"":[{""name"":""A""},{""name"":""A1"",""parent"":""A"",""checked"":false},{""name"":""B""},{""name"":""A2"",""parent"":""A""}],
            ""settings"":[{""key"":""a"",""type"":""text"",""category"":""A""},{""key"":""a1"",""type"":""text"",""category"":""A1""},
            {""key"":""n"",""type"":""text""},{""key"":""a1b"",""type"":""text"",""category"":""A1""}]}";

        [TestMethod]
        public void 定義をJSONに書き出せる()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(
                @"{""categories"":[{""name"":""通信"",""checked"":true},{""name"":""詳細"",""parent"":""通信"",""checked"":false}],
                ""settings"":[{""key"":""port"",""type"":""number"",""min"":1,""max"":65535,""step"":1,""default"":""8080"",""label"":""ポート"",""category"":""詳細""},
                {""key"":""rate"",""type"":""number"",""min"":-1.50,""step"":0.25,""decimalPlaces"":2,""default"":""007"",""required"":true},
                {""key"":""t"",""type"":""text"",""label"":""t"",""maxLength"":10,""default"":5,""description"":""a\""\\\n\t\u0001<b>""},
                {""key"":""c"",""type"":""choice"",""options"":["""",""1""]},{""key"":""f"",""type"":""flag"",""default"":""1""}]}");

            string expected = string.Join("\r\n", new[]
            {
                "{",
                "  \"categories\": [",
                "    { \"name\": \"通信\" },",
                "    { \"name\": \"詳細\", \"parent\": \"通信\", \"checked\": false }",
                "  ],",
                "  \"settings\": [",
                "    { \"key\": \"port\", \"type\": \"number\", \"category\": \"詳細\", \"label\": \"ポート\", \"min\": 1, \"max\": 65535, \"default\": 8080 },",
                "    { \"key\": \"rate\", \"type\": \"number\", \"min\": -1.50, \"step\": 0.25, \"decimalPlaces\": 2, \"default\": \"007\", \"required\": true },",
                "    { \"key\": \"t\", \"type\": \"text\", \"description\": \"a\\\"\\\\\\n\\t\\u0001<b>\", \"maxLength\": 10, \"default\": \"5\" },",
                "    { \"key\": \"c\", \"type\": \"choice\", \"options\": [\"\", \"1\"] },",
                "    { \"key\": \"f\", \"type\": \"flag\", \"default\": 1 }",
                "  ]",
                "}",
                string.Empty
            });
            Assert.AreEqual(expected, definitions.ToJson());
            Assert.AreEqual(expected, SettingDefinitions.Parse(expected).ToJson());
            Assert.AreEqual("a\"\\\n\t\u0001<b>", SettingDefinitions.Parse(expected).Find("t").Description);
            Assert.AreEqual("{\r\n  \"settings\": []\r\n}\r\n", new SettingDefinitions(new SettingDefinition[0]).ToJson());
        }

        [TestMethod]
        public void 数値の初期値は書き方を変えずに書き出す()
        {
            foreach (string value in new[] { "0.50", "+5", "-0", "79228162514264337593543950335", "3000000000", ".5" })
            {
                var definitions = new SettingDefinitions(
                    new[] { new NumberDefinition("n", decimalPlaces: 2, initialValue: value) });
                Assert.AreEqual(value, SettingDefinitions.Parse(definitions.ToJson()).Find("n").InitialValue);
            }
        }

        [TestMethod]
        public void サンプルを変更せずに作成すると同じ定義になる()
        {
            SettingDefinitions definitions = SettingDefinitions.Load(Path.Combine(
                Path.GetDirectoryName(typeof(DefinitionDraftTests).Assembly.Location), "samples", "settings.json"));
            var draft = new DefinitionDraft(definitions);

            Assert.AreEqual(definitions.ToJson(), draft.CreateDefinitions().ToJson());
            Assert.AreEqual(definitions.ToJson(), SettingDefinitions.Parse(definitions.ToJson()).ToJson());
        }

        [TestMethod]
        public void 空の選択肢を保つ()
        {
            foreach (string[] options in new[] { new[] { "a", "" }, new[] { "", "a" }, new[] { "" } })
            {
                var draft = new DefinitionDraft(new SettingDefinitions(new[] { new ChoiceDefinition("c", options) }));
                CollectionAssert.AreEqual(
                    options, ((ChoiceDefinition)draft.CreateDefinitions().Items[0]).Options.ToArray());
            }
        }

        [TestMethod]
        public void カテゴリの名称を変えると下位のカテゴリと設定の指定も変わる()
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Tree));
            draft.Categories[0].Name = " X ";

            SettingDefinitions definitions = draft.CreateDefinitions();

            Assert.AreEqual("X", definitions.Categories[1].ParentName);
            Assert.AreEqual("X", definitions.FindCategory("a").Name);
            Assert.AreEqual("A", draft.CategoryNameChanges.GetOriginalName("X"));
            Assert.AreEqual("B", draft.CategoryNameChanges.GetOriginalName("B"));
        }

        [TestMethod]
        public void カテゴリを削除すると中身を1つ上の階層へ移す()
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Tree));
            draft.Remove(draft.Categories[1]);
            SettingDefinitions definitions = draft.CreateDefinitions();
            CollectionAssert.AreEqual(new[] { "a", "a1", "a1b" }, definitions.Categories[0].SettingKeys.ToArray());

            draft = new DefinitionDraft(SettingDefinitions.Parse(Tree));
            draft.Remove(draft.Categories[0]);
            definitions = draft.CreateDefinitions();
            CollectionAssert.AreEqual(
                new[] { "A1", "A2", "B" }, definitions.GetChildCategories(null).Select(c => c.Name).ToArray());
            Assert.IsNull(definitions.FindCategory("a"));
            Assert.AreEqual("A1", definitions.FindCategory("a1").Name);
            Assert.AreEqual(4, definitions.Items.Count);
        }

        [TestMethod]
        public void 同じ階層と同じカテゴリの中で並べ替える()
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Tree));

            Assert.IsTrue(draft.Move(draft.Categories[1], true));
            CollectionAssert.AreEqual(new[] { "A", "B", "A2", "A1" }, draft.Categories.Select(c => c.Name).ToArray());
            Assert.IsTrue(draft.Move(draft.Categories[3], false));
            CollectionAssert.AreEqual(new[] { "A", "B", "A1", "A2" }, draft.Categories.Select(c => c.Name).ToArray());
            Assert.IsFalse(draft.Move(draft.Categories[2], false));

            Assert.IsTrue(draft.Move(draft.Settings[3], draft.Settings[3].Categories.FirstOrDefault(), false));
            CollectionAssert.AreEqual(new[] { "a", "a1b", "a1", "n" }, draft.Settings.Select(s => s.Key).ToArray());
            Assert.IsFalse(draft.Move(draft.Settings[2], draft.Settings[2].Categories.FirstOrDefault(), true));
            Assert.IsFalse(draft.Move(draft.Settings[3], draft.Settings[3].Categories.FirstOrDefault(), false));
        }

        [TestMethod]
        public void 追加した項目は重複しない名前で選んだ項目の後ろに並ぶ()
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Tree));
            draft.AddCategory(draft.Categories[1]);
            draft.AddCategory(null);
            draft.AddSetting(draft.Categories[0], draft.Settings[0]);
            draft.AddSetting(null, null);

            SettingDefinitions definitions = draft.CreateDefinitions();

            CollectionAssert.AreEqual(
                new[] { "A", "A1", "新しいカテゴリ", "B", "A2", "新しいカテゴリ2" },
                definitions.Categories.Select(c => c.Name).ToArray());
            Assert.AreEqual("A", definitions.Categories[2].ParentName);
            CollectionAssert.AreEqual(
                new[] { "a", "new_setting", "a1", "n", "a1b", "new_setting2" },
                definitions.Items.Select(d => d.Key).ToArray());
            Assert.AreEqual("A", definitions.FindCategory("new_setting").Name);
        }

        [TestMethod]
        public void 上位カテゴリに自身と下位は選べない()
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Tree));
            CollectionAssert.AreEqual(
                new[] { "B" }, draft.GetPossibleParents(draft.Categories[0]).Select(c => c.Name).ToArray());
        }

        [TestMethod]
        public void 誤りのある項目と理由を通知する()
        {
            AssertError(d => d.Categories[1].Name = " ", d => d.Categories[1], "名称が空");
            AssertError(d => d.Categories[2].Name = "A ", d => d.Categories[2], "カテゴリ「A」が重複");
            AssertError(d => d.Settings[1].Key = "", d => d.Settings[1], "キーが空");
            AssertError(d => d.Settings[1].Key = " a", d => d.Settings[1], "キー「a」が重複");
            AssertError(d => d.Settings[0].MaxLength = "x", d => d.Settings[0], "最大文字数");
            AssertError(
                d =>
                {
                    d.Settings[0].HasInitialValue = true;
                    d.Settings[0].InitialValue = "a,b";
                },
                d => d.Settings[0],
                "初期値に「,」と「#」は使えません。");
            AssertError(
                d =>
                {
                    d.Settings[0].Type = SettingType.Choice;
                    d.Settings[0].Options = "a\r\n#b";
                },
                d => d.Settings[0],
                "選択肢に「,」と「#」は使えません。");
            AssertError(
                d =>
                {
                    d.Settings[0].Type = SettingType.Fixed;
                    d.Settings[0].FixedValue = "#";
                },
                d => d.Settings[0],
                "固定値に「,」と「#」は使えません。");
            AssertError(d => d.Settings[0].Type = SettingType.Choice, d => d.Settings[0], "選択肢がありません");
            AssertError(
                d =>
                {
                    d.Settings[2].Type = SettingType.Number;
                    d.Settings[2].HasInitialValue = true;
                    d.Settings[2].InitialValue = "11";
                    d.Settings[2].Maximum = "10";
                },
                d => d.Settings[2],
                "初期値: 最大値 10 を超えています。");
        }

        private static void AssertError(
            Action<DefinitionDraft> edit, Func<DefinitionDraft, object> getItem, string message)
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Tree));
            object item = getItem(draft);
            edit(draft);
            try
            {
                draft.CreateDefinitions();
            }
            catch (DefinitionDraftException ex)
            {
                Assert.AreSame(item, ex.Item);
                StringAssert.Contains(ex.Message, message);
                return;
            }
            Assert.Fail("例外が発生しませんでした。");
        }
    }
}
