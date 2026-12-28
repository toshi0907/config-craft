using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    /// <summary>複数のカテゴリに登録した設定のテストです。</summary>
    [TestClass]
    public class SharedSettingTests
    {
        private const string Settings =
            @"{""categories"":[{""name"":""通信""},{""name"":""監視""},{""name"":""記録""}],
            ""settings"":[{""key"":""port"",""type"":""number"",""default"":80,""category"":[""通信"",""監視"",""記録""]},
            {""key"":""host"",""type"":""text"",""category"":""通信""},
            {""key"":""interval"",""type"":""number"",""category"":""監視""},
            {""key"":""path"",""type"":""text"",""category"":""記録""}]}";

        private DefinitionDraft _draft;
        private DependencyEvaluator _evaluator;

        [TestMethod]
        public void カテゴリを配列で指定し同じ内容で保存できる()
        {
            string json = "{\r\n  \"categories\": [\r\n    { \"name\": \"a\" },\r\n    { \"name\": \"b\" }\r\n  ],\r\n"
                + "  \"settings\": [\r\n    { \"key\": \"x\", \"type\": \"text\", \"category\": [\"b\", \"a\"] },\r\n"
                + "    { \"key\": \"y\", \"type\": \"fixed\", \"value\": 1, \"category\": [\"a\", \"b\"] },\r\n"
                + "    { \"key\": \"z\", \"type\": \"text\", \"category\": \"a\" }\r\n  ]\r\n}\r\n";
            SettingDefinitions definitions = SettingDefinitions.Parse(json);

            Assert.AreEqual(json.Replace("\"value\": 1", "\"value\": \"1\""), definitions.ToJson().Replace("\"value\": 1,", "\"value\": \"1\","));
            Assert.AreEqual(definitions.ToJson(), new DefinitionDraft(definitions).CreateDefinitions().ToJson());
            CollectionAssert.AreEqual(
                new[] { "b", "a" }, definitions.GetPlaces("x").Select(p => p.Category.Name).ToArray());
            CollectionAssert.AreEqual(
                new[] { "x", "y=1", "z" }, definitions.GetPlacesIn(definitions.Categories[0]).Select(p => p.Key).ToArray());
            // 1つだけの配列は、文字列で保存する。
            StringAssert.Contains(
                SettingDefinitions.Parse(json.Replace("\"category\": \"a\"", "\"category\": [\"a\"]")).ToJson(),
                "\"key\": \"z\", \"type\": \"text\", \"category\": \"a\"");
        }

        [TestMethod]
        public void カテゴリの配列の誤りを拒否する()
        {
            AssertCategoryError("[]", "配列が空");
            AssertCategoryError("[\"a\",\" a \"]", "カテゴリ「a」が重複");
            AssertCategoryError("[\"a\",1]", "文字列だけ");
            AssertCategoryError("1", "文字列か、文字列の配列");
            AssertCategoryError("[\"a\",\"c\"]", "カテゴリ「c」は定義されていません");
            AssertCategoryError("[\"a\",\"改\\n行\"]", "改行");
            // カテゴリが1つなら、「記載済」の行を書かないため使える。
            SettingDefinitions.Parse(CreateJson("\"改\\n行\""));
        }

        [TestMethod]
        public void カテゴリごとに別々の値を持ち食い違うとすべての箇所をエラーにする()
        {
            Open("");
            Assert.IsTrue(_evaluator.CanSave);

            _evaluator.SetValue(Place("port", 1), "90");

            Assert.AreEqual("80", _evaluator.GetValue(Place("port", 0)));
            Assert.AreEqual("90", _evaluator.GetValue(Place("port", 1)));
            Assert.IsFalse(_evaluator.CanSave);
            CollectionAssert.AreEqual(new[] { 1, 1, 1 }, GetErrorCounts());
            Assert.AreEqual(
                "カテゴリ「監視」と値が違います。同じ値にしてください。", _evaluator.GetState(Place("port", 0)).Error);
            Assert.AreEqual(
                "カテゴリ「通信」「記録」と値が違います。同じ値にしてください。", _evaluator.GetState(Place("port", 1)).Error);
            StringAssert.Contains(_evaluator.CreatePreviewText(), "port（カテゴリ「監視」）: カテゴリ「通信」「記録」と値が違います。");
            Assert.IsFalse(_evaluator.CreatePreviewText().Contains("90"));

            // カテゴリをオフにするか、設定のチェックを外すか、値をそろえると解消する。
            _evaluator.SetCategoryChecked("監視", false);
            Assert.IsTrue(_evaluator.CanSave);
            CollectionAssert.AreEqual(new[] { 0, 0, 0 }, GetErrorCounts());
            _evaluator.SetCategoryChecked("監視", true);
            Assert.IsFalse(_evaluator.CanSave);
            _evaluator.SetSettingChecked(Place("port", 1), false);
            Assert.IsTrue(_evaluator.CanSave);
            _evaluator.SetSettingChecked(Place("port", 1), true);
            Assert.IsFalse(_evaluator.CanSave);
            // 書き方だけが違う数字は、同じ値とする。
            _evaluator.SetValue(Place("port", 1), "080");
            Assert.IsTrue(_evaluator.CanSave);
            AssertText("port=80,\r\nhost=,\r\ninterval=0,\r\n# port=80, #（監視: 通信で記載済）\r\n"
                + "path=,\r\n# port=80, #（記録: 通信で記載済）\r\n");
        }

        [TestMethod]
        public void 合わない値の理由を食い違いより優先する()
        {
            Open("");
            _evaluator.SetValue(Place("port", 0), "x");
            StringAssert.Contains(_evaluator.GetState(Place("port", 0)).Error, "数字ではない");
            StringAssert.Contains(_evaluator.GetState(Place("port", 1)).Error, "カテゴリ「通信」と値が違います");
            // 未入力でも、ほかの箇所と食い違えば保存できない。
            _evaluator.SetValue(Place("port", 0), "");
            Assert.IsTrue(_evaluator.GetState(Place("port", 0)).PreventsSaving);
        }

        [TestMethod]
        public void 設定の行だった箇所が無効になると次の箇所を設定の行にする()
        {
            string text = "port=1,\r\nhost=a,\r\n# port=1, #（監視: 通信で記載済）\r\ninterval=2,\r\n";
            Open(text);
            AssertText(text);

            _evaluator.SetCategoryChecked("通信", false);
            AssertText("port=1,\r\ninterval=2,\r\n");
            _evaluator.SetCategoryChecked("記録", true);
            AssertText("port=1,\r\ninterval=2,\r\npath=,\r\n# port=1, #（記録: 監視で記載済）\r\n");
            _evaluator.SetCategoryChecked("記録", false);
            _evaluator.SetCategoryChecked("通信", true);
            AssertText(text);
        }

        [TestMethod]
        public void 書かれていた箇所を開き直しても判定できる()
        {
            foreach (bool[] checks in new[]
            {
                new[] { true, true, true }, new[] { true, true, false }, new[] { true, false, true }, new[] { false, true, true }
            })
            {
                Open("");
                SetCategoryChecks(checks);
                _evaluator.SetValue("port", "5");
                _evaluator.SetValue(Place("port", 1), "5");
                _evaluator.SetValue(Place("port", 2), "5");
                string text = _evaluator.CreateDocument().ToText();

                Open(text);

                CollectionAssert.AreEqual(checks, GetCategoryChecks());
                AssertText(text);
                Assert.IsFalse(_evaluator.IsModified);
                // 書かれていない箇所にも、同じ値が入る。
                Assert.IsTrue(_draft.CreateDefinitions().Items.Count > 0 && Enumerable.Range(0, 3)
                    .All(i => _evaluator.GetValue(Place("port", i)) == "5"));
            }
        }

        [TestMethod]
        public void 記載済の行がなければすべての箇所に書かれていると見なす()
        {
            Open("port=5,\r\n");

            CollectionAssert.AreEqual(new[] { true, true, true }, GetCategoryChecks());
            Assert.IsFalse(_evaluator.IsModified);
            // ほかの書かれていない設定は、チェックが外れる。
            Assert.IsFalse(_evaluator.IsSettingChecked("interval"));
            AssertText("port=5,\r\n# port=5, #（監視: 通信で記載済）\r\n# port=5, #（記録: 通信で記載済）\r\n");
        }

        [TestMethod]
        public void 記載済の行の値が違えば設定の行の値を使う()
        {
            Open("# port=1, #（監視: 通信で記載済）\r\nport=5,\r\ninterval=1,\r\n");

            CollectionAssert.AreEqual(new[] { true, true, false }, GetCategoryChecks());
            Assert.AreEqual("5", _evaluator.GetValue(Place("port", 1)));
            Assert.IsTrue(_evaluator.CanSave);
            AssertText("# port=5, #（監視: 通信で記載済）\r\nport=5,\r\ninterval=1,\r\n");
        }

        [TestMethod]
        public void 設定の行がない記載済の行は読み込まない()
        {
            Open("host=a,\r\n# port=5, #（監視: 通信で記載済）\r\n");

            CollectionAssert.AreEqual(new[] { true, false, false }, GetCategoryChecks());
            Assert.AreEqual("80", _evaluator.GetValue("port"));
            Assert.IsFalse(_evaluator.IsSettingChecked("port"));
            AssertText("host=a,\r\n");
        }

        [TestMethod]
        public void 利用者が書いたコメントを変えない()
        {
            string comments = "# port=5,\r\n# port=5, #（監視: 不明で記載済）\r\n# port=5, #（監視: 監視で記載済）\r\n"
                + "#port=5, #（監視: 通信で記載済）\r\n# host=5, #（監視: 通信で記載済）\r\n# port=5, #（監視: 通信で記載済） \r\n"
                + "# で記載済）\r\n#で記載済）\r\n# port=5,#（監視: 通信で記載済）\r\n# =5, #（監視: 通信で記載済）\r\n";
            Open(comments.Replace("） \r\n", "）。\r\n") + "port=5,\r\n");
            CollectionAssert.AreEqual(new[] { true, true, true }, GetCategoryChecks());
            _evaluator.SetCategoryChecked("監視", false);
            _evaluator.SetCategoryChecked("記録", false);
            AssertText(comments.Replace("） \r\n", "）。\r\n") + "port=5,\r\n");
        }

        [TestMethod]
        public void 保存と読み込みを繰り返しても行が増えず位置も変わらない()
        {
            Open("port=5,\r\n# メモ\r\ninterval=1,\r\n");
            _evaluator.SetCategoryChecked("記録", false);
            string text = _evaluator.CreateDocument().ToText();
            Assert.AreEqual("port=5,\r\n# メモ\r\ninterval=1,\r\n# port=5, #（監視: 通信で記載済）\r\n", text);
            _evaluator.MarkAsSaved();
            AssertText(text);
            for (int i = 0; i < 3; i++)
            {
                Open(text);
                AssertText(text);
                _evaluator.MarkAsSaved();
                Assert.IsFalse(_evaluator.IsModified);
                AssertText(text);
            }
            // 同じ箇所の行を写していても、1つにまとめる。
            Open(text + "# port=9, #（監視: 通信で記載済）\r\n");
            AssertText(text);
        }

        [TestMethod]
        public void 保存した記載済の行の位置はほかの設定を加えても変えない()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(
                @"{""categories"":[{""name"":""a""},{""name"":""b""}],
                ""settings"":[{""key"":""x"",""type"":""text"",""category"":[""a"",""b""]},
                {""key"":""y"",""type"":""text"",""category"":""b""},{""key"":""z"",""type"":""text"",""category"":""b""}]}");
            Open(definitions, "", "x=1,\r\ny=,\r\n");
            AssertText("x=1,\r\ny=,\r\n# x=1, #（b: aで記載済）\r\n");
            _evaluator.MarkAsSaved();

            _evaluator.SetSettingChecked("z", true);

            AssertText("x=1,\r\ny=,\r\n# x=1, #（b: aで記載済）\r\nz=,\r\n");
            // 保存した時に行がなくなった設定も、元の位置に戻せる。
            _evaluator.SetSettingChecked("y", false);
            _evaluator.MarkAsSaved();
            _evaluator.SetSettingChecked("y", true);
            AssertText("x=1,\r\ny=,\r\n# x=1, #（b: aで記載済）\r\nz=,\r\n");
        }

        [TestMethod]
        public void 記載済の行を同じカテゴリの設定がなければ末尾にまとめて加える()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(
                @"{""categories"":[{""name"":""a""},{""name"":""b""},{""name"":""c""}],
                ""settings"":[{""key"":""x"",""type"":""text"",""category"":[""a"",""b"",""c""]},
                {""key"":""y"",""type"":""text"",""category"":[""a"",""b"",""c""]},{""key"":""n"",""type"":""text""}]}");
            Open(definitions, "", "");
            AssertText("x=,\r\ny=,\r\nn=,\r\n# x=, #（b: aで記載済）\r\n# y=, #（b: aで記載済）\r\n"
                + "# x=, #（c: aで記載済）\r\n# y=, #（c: aで記載済）\r\n");
        }

        [TestMethod]
        public void 区切りと同じ文字を含む名称でも判定できる()
        {
            var names = new[] { "a: b", "c", "で記載済", "x: y: z", "名）で記載済" };
            var items = new[] { new TextDefinition("k") };
            foreach (string first in names)
            {
                foreach (string second in names.Where(n => n != first))
                {
                    var order = new[] { first, second }.Concat(names.Where(n => n != first && n != second)).ToArray();
                    var definitions = new SettingDefinitions(
                        items,
                        names.Select(n => new CategoryDefinition(n, new[] { "k" })),
                        new System.Collections.Generic.Dictionary<string, System.Collections.Generic.IList<string>>
                        {
                            { "k", order }
                        });
                    string text = string.Format("k=v,\r\n# k=v, #（{0}: {1}で記載済）\r\n", second, first);
                    Open(definitions, "", text);
                    CollectionAssert.AreEqual(
                        names.Select(n => n == first || n == second).ToArray(),
                        names.Select(_evaluator.IsCategoryChecked).ToArray());
                    AssertText(text);
                }
            }
        }

        [TestMethod]
        public void 記載済の行が2通りに読める名称の組み合わせを拒否する()
        {
            const string Json = @"{""categories"":[{""name"":""C""},{""name"":""B: C""},{""name"":""A""},{""name"":""A: B""}],
                ""settings"":[{""key"":""k"",""type"":""text"",""category"":[""C"",""B: C"",""A""CATEGORY]}]}";
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Json.Replace("CATEGORY", "")));
            try
            {
                SettingDefinitions.Parse(Json.Replace("CATEGORY", ",\"A: B\""));
                Assert.Fail("例外が発生しませんでした。");
            }
            catch (SettingDefinitionException ex)
            {
                StringAssert.Contains(ex.Message, "区別できません");
            }

            draft.Settings[0].Categories.Add(draft.Categories[3]);
            try
            {
                draft.CreateDefinitions();
                Assert.Fail("例外が発生しませんでした。");
            }
            catch (DefinitionDraftException ex)
            {
                Assert.AreSame(draft.Settings[0], ex.Item);
            }
        }

        [TestMethod]
        public void カテゴリが1つ以下の設定では記載済に似たコメントを変えない()
        {
            string text = "host=a,\r\n# host=b, #（監視: 通信で記載済）\r\nn=1,\r\n# n=1, #（監視: 通信で記載済）\r\n";
            Open(SettingDefinitions.Parse(Settings.Replace(
                "\"category\":\"記録\"}]}", "\"category\":\"記録\"},{\"key\":\"n\",\"type\":\"text\"}]}")), "", text);
            Assert.IsNull(Place("n", 0).Category);
            AssertText(text);
        }

        [TestMethod]
        public void 記載済の行の値が設定に使えない文字でも定義を差し替えられる()
        {
            Open("port=5,\r\n# port=#, #（監視: 通信で記載済）\r\ninterval=1,\r\n");
            Redefine();
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("port=5,\r\n# port=5, #（監視: 通信で記載済）\r\ninterval=1,\r\n");
        }

        [TestMethod]
        public void 固定値の設定も箇所ごとに切り替える()
        {
            SettingDefinitions definitions = SettingDefinitions.Parse(
                @"{""categories"":[{""name"":""a""},{""name"":""b""}],""settings"":[
                {""key"":""opt"",""type"":""fixed"",""value"":""1"",""category"":[""a"",""b""],""default"":1},
                {""key"":""opt"",""type"":""fixed"",""value"":""2"",""category"":[""b"",""a""]},
                {""key"":""x"",""type"":""text"",""category"":""a""},{""key"":""y"",""type"":""text"",""category"":""b""}]}");
            Open(definitions, "", "");
            AssertText("opt=1,\r\nx=,\r\ny=,\r\n# opt=1, #（b: aで記載済）\r\n");

            _evaluator.SetValue(definitions.GetPlaces("opt=2")[1], "1");
            Assert.IsFalse(_evaluator.CanSave);
            StringAssert.Contains(_evaluator.GetState("opt=2").Error, "カテゴリ「a」と値が違います");
            _evaluator.SetValue("opt=2", "1");
            string text = "opt=1,\r\nopt=2,\r\nx=,\r\n# opt=2, #（a: bで記載済）\r\ny=,\r\n# opt=1, #（b: aで記載済）\r\n";
            AssertText(text);

            Open(definitions, "", text);
            AssertText(text);
            _evaluator.SetValue(definitions.GetPlaces("opt=1")[0], "0");
            _evaluator.SetValue(definitions.GetPlaces("opt=1")[1], "0");
            AssertText("opt=2,\r\nx=,\r\n# opt=2, #（a: bで記載済）\r\ny=,\r\n");
        }

        [TestMethod]
        public void 依存関係の効果はすべての箇所に反映する()
        {
            Open(
                "{\"target\":\"port\",\"when\":{\"key\":\"host\",\"equals\":\"d\"},\"disable\":true},"
                    + "{\"target\":\"port\",\"when\":{\"key\":\"host\",\"equals\":\"v\"},\"value\":\"7\",\"checked\":true},"
                    + "{\"target\":\"port\",\"when\":{\"key\":\"host\",\"equals\":\"u\"},\"checked\":false,\"max\":10}",
                "");
            _evaluator.SetValue(Place("port", 1), "1");
            _evaluator.SetSettingChecked(Place("port", 2), false);

            _evaluator.SetValue("host", "v");
            Assert.IsTrue(Places("port").All(p => _evaluator.GetValue(p) == "7" && _evaluator.IsSettingChecked(p)));
            Assert.IsTrue(_evaluator.CanSave);
            _evaluator.SetValue("host", "u");
            Assert.IsTrue(Places("port").All(p => !_evaluator.IsSettingChecked(p)
                && ((NumberDefinition)_evaluator.GetState(p).Definition).Maximum == 10));
            _evaluator.SetValue("host", "d");
            Assert.IsTrue(Places("port").All(p => !_evaluator.GetState(p).IsEnabled));
            AssertText("host=d,\r\ninterval=0,\r\npath=,\r\n");
        }

        [TestMethod]
        public void 条件には有効な最初の箇所の値を使う()
        {
            Open(
                "{\"target\":\"host\",\"when\":{\"key\":\"port\",\"equals\":1},\"require\":true},"
                    + "{\"target\":\"path\",\"when\":{\"key\":\"port\",\"checked\":true},\"require\":true}",
                "");
            _evaluator.SetValue(Place("port", 1), "1");
            Assert.IsFalse(_evaluator.GetState("host").IsRequired);
            _evaluator.SetSettingChecked(Place("port", 0), false);
            Assert.IsTrue(_evaluator.GetState("host").IsRequired);
            _evaluator.SetSettingChecked(Place("port", 0), true);
            Assert.IsFalse(_evaluator.GetState("host").IsRequired);

            // どれか1つの箇所でも書けば、checked の条件を満たす。
            _evaluator.SetSettingChecked(Place("port", 0), false);
            _evaluator.SetSettingChecked(Place("port", 2), false);
            Assert.IsTrue(_evaluator.GetState("path").IsRequired);
            _evaluator.SetCategoryChecked("監視", false);
            Assert.IsFalse(_evaluator.GetState("path").IsRequired);
            Assert.IsFalse(_evaluator.GetState("host").IsRequired);
        }

        [TestMethod]
        public void 必須の設定はどれかの箇所で書けばよい()
        {
            Open(SettingDefinitions.Parse(CreateJson("[\"a\",\"b\"],\"required\":true")), "", "k=1,\r\n");
            SettingPlace[] places = Places("k");
            _evaluator.SetSettingChecked(places[0], false);
            Assert.IsNull(_evaluator.GetState(places[0]).Error);
            _evaluator.SetSettingChecked(places[1], false);
            Assert.IsNotNull(_evaluator.GetState(places[0]).Error);
            Assert.IsNotNull(_evaluator.GetState(places[1]).Error);
        }

        [TestMethod]
        public void 書く内容が変わった時だけ変更ありにする()
        {
            Open("port=5,\r\n# port=5, #（監視: 通信で記載済）\r\nhost=a,\r\ninterval=1,\r\n");
            _evaluator.SetSettingChecked(Place("port", 1), false);
            Assert.IsTrue(_evaluator.IsModified);
            _evaluator.SetSettingChecked(Place("port", 1), true);
            Assert.IsFalse(_evaluator.IsModified);

            _evaluator.SetSettingChecked(Place("port", 1), false);
            _evaluator.MarkAsSaved();
            string text = _evaluator.CreateDocument().ToText();
            _evaluator.SetSettingChecked(Place("port", 1), true);
            Assert.IsTrue(_evaluator.IsModified);
            // どの箇所のものでも、設定の行だけなら同じ内容になる。
            _evaluator.SetSettingChecked(Place("port", 0), false);
            AssertText(text);
            Assert.IsFalse(_evaluator.IsModified);
            _evaluator.SetValue(Place("port", 1), "6");
            Assert.IsTrue(_evaluator.IsModified);
        }

        [TestMethod]
        public void 直接編集で記載済の行を含む内容を適用できる()
        {
            Open("host=a,\r\n");
            string text = "host=a,\r\nport=5,\r\n# port=5, #（記録: 通信で記載済）\r\n";
            Assert.AreEqual(0, DuplicateEntry.Find(ConfigDocument.Parse(text), Definitions).Count);
            _evaluator = _evaluator.Edit(ConfigDocument.Parse(text));
            CollectionAssert.AreEqual(new[] { true, false, true }, GetCategoryChecks());
            AssertText(text);
            Assert.IsTrue(_evaluator.IsModified);

            // 設定の行の値だけを変えれば、記載済の行の値も変わる。
            _evaluator = _evaluator.Edit(ConfigDocument.Parse(text.Replace("port=5,\r\n#", "port=6,\r\n#")));
            AssertText(text.Replace("=5", "=6"));
            // 記載済の行を取り除くと、開いた時と同じく、すべての箇所に書かれていると見なす。
            _evaluator = _evaluator.Edit(ConfigDocument.Parse("host=a,\r\nport=6,\r\n"));
            CollectionAssert.AreEqual(new[] { true, true, true }, GetCategoryChecks());
        }

        [TestMethod]
        public void 直接編集で記載済の行の設定の行のカテゴリだけを変えても反映する()
        {
            string text = "port=5,\r\n# port=5, #（記録: 通信で記載済）\r\n";
            Open(text);
            CollectionAssert.AreEqual(new[] { true, false, true }, GetCategoryChecks());

            text = text.Replace("通信", "監視");
            _evaluator = _evaluator.Edit(ConfigDocument.Parse(text));

            CollectionAssert.AreEqual(new[] { false, true, true }, GetCategoryChecks());
            AssertText(text);
        }

        [TestMethod]
        public void 関係のない直接編集で有効な箇所と隠れた値を変えない()
        {
            Open("port=5,\r\nhost=a,\r\n");
            _evaluator.SetValue(Place("port", 2), "9");
            SetCategoryChecks(new[] { true, false, false });
            _evaluator.MarkAsSaved();
            AssertText("port=5,\r\nhost=a,\r\n");

            _evaluator = _evaluator.Edit(ConfigDocument.Parse("port=5,\r\nhost=b,\r\n"));
            CollectionAssert.AreEqual(new[] { true, false, false }, GetCategoryChecks());
            Assert.AreEqual("9", _evaluator.GetValue(Place("port", 2)));
            AssertText("port=5,\r\nhost=b,\r\n");

            // 値を変えれば、ほかの箇所にも同じ値を入れる。
            _evaluator = _evaluator.Edit(ConfigDocument.Parse("port=6,\r\nhost=b,\r\n"));
            CollectionAssert.AreEqual(new[] { true, false, false }, GetCategoryChecks());
            Assert.IsTrue(Places("port").All(p => _evaluator.GetValue(p) == "6"));

            // 行を取り除けば、すべての箇所を初期値に戻す。
            _evaluator = _evaluator.Edit(ConfigDocument.Parse("host=b,\r\n"));
            Assert.IsTrue(Places("port").All(p => _evaluator.GetValue(p) == "80"));
            Assert.IsFalse(_evaluator.IsSettingChecked("port"));
            AssertText("host=b,\r\n");
        }

        [TestMethod]
        public void カテゴリの名称と設定のキーの変更を記載済の行に反映する()
        {
            Open("port=5,\r\n# port=5, #（監視: 通信で記載済）\r\ninterval=1,\r\n");
            Redefine();
            Assert.IsFalse(_evaluator.IsModified);

            Redefine(d => d.Categories[0].Name = "接続");
            Assert.IsTrue(_evaluator.IsModified);
            AssertText("port=5,\r\n# port=5, #（監視: 接続で記載済）\r\ninterval=1,\r\n");
            Redefine(d =>
            {
                d.Categories[1].Name = "見張り";
                d.Settings[0].Key = "p";
            });
            AssertText("p=5,\r\n# p=5, #（見張り: 接続で記載済）\r\ninterval=1,\r\n");
            Assert.AreEqual("5", _evaluator.GetValue(Place("p", 2)));
        }

        [TestMethod]
        public void カテゴリの削除と変更で残った箇所の値を引き継ぐ()
        {
            string text = "port=5,\r\n# port=5, #（監視: 通信で記載済）\r\nhost=a,\r\ninterval=1,\r\n";
            Open(text);
            _evaluator.SetValue(Place("port", 1), "6");
            Redefine(d => d.Remove(d.Categories[0]));
            CollectionAssert.AreEqual(new[] { "監視", "記録" }, Places("port").Select(p => p.Category.Name).ToArray());
            Assert.AreEqual("6", _evaluator.GetValue(Place("port", 0)));
            AssertText("port=6,\r\nhost=a,\r\ninterval=1,\r\n");
            Assert.IsTrue(_evaluator.IsModified);

            // 1つだけになれば、普通の設定と同じになる。
            Open(text);
            Redefine(d => d.Settings[0].Categories.Clear());
            AssertText("port=5,\r\nhost=a,\r\ninterval=1,\r\n");
            Assert.IsTrue(_evaluator.IsModified);

            // 書いていた箇所がすべてなくなる時は、その値を残る箇所に引き継ぎ、保存で消えないようにする。
            Open("port=5,\r\nhost=a,\r\n");
            SetCategoryChecks(new[] { true, false, false });
            _evaluator.MarkAsSaved();
            _evaluator.SetValue(Place("port", 1), "6");
            Redefine(d => d.Settings[0].Categories.RemoveAt(0));
            CollectionAssert.AreEqual(new[] { true, true, false }, GetCategoryChecks());
            Assert.AreEqual("5", _evaluator.GetValue("port"));
            Assert.IsFalse(_evaluator.IsModified);
        }

        [TestMethod]
        public void 加えたカテゴリの箇所に元の箇所の値とチェックを入れる()
        {
            Open("host=a,\r\ninterval=1,\r\n");
            _evaluator.SetCategoryChecked("記録", false);
            _evaluator.MarkAsSaved();
            Redefine(d =>
            {
                d.Settings[1].Categories.Add(d.Categories[1]);
                d.Settings[1].Categories.Add(d.Categories[2]);
            });
            Assert.IsTrue(Places("host").All(p => _evaluator.GetValue(p) == "a" && _evaluator.IsSettingChecked(p)));
            CollectionAssert.AreEqual(new[] { true, true, false }, GetCategoryChecks());
            Assert.IsFalse(_evaluator.IsModified);
            AssertText("host=a,\r\ninterval=1,\r\n# host=a, #（監視: 通信で記載済）\r\n");

            // 順序を入れ替えると、設定の行にする箇所が変わる。
            _evaluator.MarkAsSaved();
            Redefine(d =>
            {
                CategoryDraft first = d.Settings[1].Categories[0];
                d.Settings[1].Categories.RemoveAt(0);
                d.Settings[1].Categories.Add(first);
            });
            Assert.IsTrue(_evaluator.IsModified);
            AssertText("host=a,\r\ninterval=1,\r\n# host=a, #（通信: 監視で記載済）\r\n");
        }

        [TestMethod]
        public void 削除した設定の記載済の行を取り除く()
        {
            Open("port=5,\r\n# port=5, #（監視: 通信で記載済）\r\n# メモ\r\n");
            Redefine(d => d.Remove(d.Settings[0]));
            AssertText("port=5,\r\n# メモ\r\n");
        }

        [TestMethod]
        public void 後から定義した設定にも記載済の行を使う()
        {
            SettingDefinitions full = SettingDefinitions.Parse(Settings);
            var draft = new DefinitionDraft(full);
            draft.Remove(draft.Settings[0]);
            Open(draft.CreateDefinitions(), "", "port=5,\r\n# port=5, #（監視: 通信で記載済）\r\n");

            _evaluator = _evaluator.Redefine(
                new DependencyRuleSet(full, new DependencyRule[0]), NameChanges.None, NameChanges.None);
            _draft = new DefinitionDraft(full);
            Definitions = full;

            CollectionAssert.AreEqual(new[] { true, true, false }, GetCategoryChecks());
            Assert.IsFalse(_evaluator.IsModified);
            Assert.IsTrue(Places("port").All(p => _evaluator.GetValue(p) == "5"));
            // 非表示だった設定は、カテゴリのチェックが付くと、定義の checked のとおりに加わる。
            AssertText("port=5,\r\n# port=5, #（監視: 通信で記載済）\r\nhost=,\r\ninterval=0,\r\n");
        }

        [TestMethod]
        public void 編集ではほかのカテゴリにも属する設定を削除したカテゴリから外す()
        {
            var draft = new DefinitionDraft(SettingDefinitions.Parse(Settings));
            CategoryDraft[] categories = draft.Categories.ToArray();
            draft.Remove(categories[1]);
            CollectionAssert.AreEqual(new[] { categories[0], categories[2] }, draft.Settings[0].Categories.ToArray());
            Assert.AreEqual(0, draft.Settings[2].Categories.Count);

            // 並べ替えは、選んだカテゴリの中で行う。
            Assert.IsFalse(draft.Move(draft.Settings[0], categories[0], false));
            Assert.IsTrue(draft.Move(draft.Settings[0], categories[2], true));
            CollectionAssert.AreEqual(
                new[] { "host", "interval", "path", "port" }, draft.Settings.Select(s => s.Key).ToArray());

            categories[2].Name = "改\n行";
            try
            {
                draft.CreateDefinitions();
                Assert.Fail("例外が発生しませんでした。");
            }
            catch (DefinitionDraftException ex)
            {
                Assert.AreSame(categories[2], ex.Item);
                StringAssert.Contains(ex.Message, "改行");
            }
        }

        [TestMethod]
        public void 設定が多くても値の変更とカテゴリの切り替えが遅くならない()
        {
            const int Count = 100000;
            var json = new StringBuilder("{\"categories\":[{\"name\":\"大\"},{\"name\":\"小\"},{\"name\":\"空\"}],\"settings\":[");
            for (int i = 0; i < Count; i++)
            {
                json.Append(i == 0 ? "" : ",").Append("{\"key\":\"k").Append(i)
                    .Append("\",\"type\":\"text\",\"category\":[\"大\",\"").Append(i < 100 ? "小" : "空").Append("\"]}");
            }
            Open(SettingDefinitions.Parse(json.Append("]}").ToString()), "", "");
            SettingPlace place = Definitions.GetPlaces("k0")[1];

            Stopwatch watch = Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++)
            {
                _evaluator.SetValue(place, i.ToString());
                _evaluator.SetCategoryChecked("小", i % 2 == 0);
            }
            // 全件を調べると、数十秒かかる。
            Assert.IsTrue(watch.ElapsedMilliseconds < 5000, watch.ElapsedMilliseconds.ToString());
        }

        private SettingDefinitions Definitions { get; set; }

        private void Open(string text)
        {
            Open("", text);
        }

        private void Open(string rules, string text)
        {
            Open(SettingDefinitions.Parse(Settings), rules, text);
        }

        private void Open(SettingDefinitions definitions, string rules, string text)
        {
            Definitions = definitions;
            _draft = new DefinitionDraft(definitions);
            _evaluator = new DependencyEvaluator(
                DependencyFile.Parse("{\"dependencies\":[" + rules + "]}", definitions), ConfigDocument.Parse(text));
        }

        private void Redefine(Action<DefinitionDraft> edit = null)
        {
            if (edit != null)
            {
                edit(_draft);
            }
            Definitions = _draft.CreateDefinitions();
            _evaluator = _evaluator.Redefine(
                new DependencyRuleSet(Definitions, new DependencyRule[0]), _draft.KeyChanges, _draft.CategoryNameChanges);
            _draft = new DefinitionDraft(Definitions);
        }

        private SettingPlace[] Places(string key)
        {
            return Definitions.GetPlaces(key).ToArray();
        }

        private SettingPlace Place(string key, int index)
        {
            return Definitions.GetPlaces(key)[index];
        }

        private bool[] GetCategoryChecks()
        {
            return Definitions.Categories.Select(c => _evaluator.IsCategoryChecked(c.Name)).ToArray();
        }

        private void SetCategoryChecks(bool[] checks)
        {
            for (int i = 0; i < checks.Length; i++)
            {
                _evaluator.SetCategoryChecked(Definitions.Categories[i].Name, checks[i]);
            }
        }

        private int[] GetErrorCounts()
        {
            return Definitions.Categories.Select(c => _evaluator.GetErrorCount(c.Name)).ToArray();
        }

        private void AssertText(string expected)
        {
            Assert.AreEqual(expected, _evaluator.CreateDocument().ToText());
        }

        private static string CreateJson(string category)
        {
            return "{\"categories\":[{\"name\":\"a\"},{\"name\":\"b\"},{\"name\":\"改\\n行\"}],"
                + "\"settings\":[{\"key\":\"k\",\"type\":\"text\",\"category\":" + category + "}]}";
        }

        private static void AssertCategoryError(string category, string message)
        {
            try
            {
                SettingDefinitions.Parse(CreateJson(category));
            }
            catch (SettingDefinitionException ex)
            {
                StringAssert.Contains(ex.Message, message);
                return;
            }
            Assert.Fail("例外が発生しませんでした。" + category);
        }
    }
}
