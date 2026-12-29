using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    /// <summary>カテゴリの正規表現による、設定の自動の振り分けのテスト。</summary>
    [TestClass]
    public class CategoryPatternTests
    {
        // 一致しないと分かるまでに、とても長い時間がかかる正規表現とキー。
        private const string SlowPattern = "^(a+)+$";
        private static readonly string SlowKey = new string('a', 40) + "b";

        [TestMethod]
        public void 正規表現を読み込んで保存しても変わらない()
        {
            const string categories = "  \"categories\": [\r\n"
                + "    { \"name\": \"通信\", \"patterns\": [\"^net_\", \" _port$ \"] },\r\n"
                + "    { \"name\": \"詳細\", \"parent\": \"通信\", \"checked\": false, \"patterns\": [\"(?x) \\\\d # 数字\\n a\"] },\r\n"
                + "    { \"name\": \"その他\" }\r\n"
                + "  ],\r\n";
            const string json = "{\r\n" + categories
                + "  \"settings\": [\r\n    { \"key\": \"net_a\", \"type\": \"text\" }\r\n  ]\r\n}\r\n";

            SettingDefinitions definitions = SettingDefinitions.Parse(json);

            CollectionAssert.AreEqual(new[] { "^net_", " _port$ " }, definitions.Categories[0].Patterns.ToArray());
            Assert.AreEqual(json, definitions.ToJson());
            Assert.AreEqual(json, new DefinitionDraft(definitions).CreateDefinitions().ToJson());
            // 読み込んだだけでは振り分けない。
            Assert.IsNull(definitions.FindCategory("net_a"));
        }

        [TestMethod]
        public void 正規表現がなければ保存する時に書かない()
        {
            foreach (string patterns in new[] { "", ",\"patterns\":[]" })
            {
                SettingDefinitions definitions = SettingDefinitions.Parse(
                    "{\"categories\":[{\"name\":\"通信\"" + patterns + "}],\"settings\":[]}");
                Assert.AreEqual(0, definitions.Categories[0].Patterns.Count);
                Assert.IsFalse(definitions.ToJson().Contains("patterns"));
                Assert.IsFalse(new DefinitionDraft(definitions).CreateDefinitions().ToJson().Contains("patterns"));
            }
        }

        [TestMethod]
        public void 正しくない正規表現はカテゴリと何番目かを示すエラーになる()
        {
            foreach (string[] test in new[]
            {
                new[] { "[\"a\",\"S3cret(\"]", "2番目のカテゴリ: 2番目の正規表現の書き方が正しくありません。" },
                new[] { "[\"\"]", "2番目のカテゴリ: 1番目の正規表現が空です。" },
                new[] { "[\"a\",\"b\",\" \\t\"]", "2番目のカテゴリ: 3番目の正規表現が空です。" },
                new[] { "[\"a\",1]", "2番目のカテゴリ: 2番目の正規表現に文字列を指定してください。" },
                new[] { "[null]", "2番目のカテゴリ: 1番目の正規表現に文字列を指定してください。" },
                new[] { "\"a\"", "2番目のカテゴリ: 「patterns」に配列を指定してください。" },
                new[] { "null", "2番目のカテゴリ: 「patterns」に配列を指定してください。" }
            })
            {
                try
                {
                    SettingDefinitions.Parse(
                        "{\"categories\":[{\"name\":\"A\"},{\"name\":\"B\",\"patterns\":" + test[0] + "}],\"settings\":[]}");
                }
                catch (SettingDefinitionException ex)
                {
                    Assert.AreEqual(test[1], ex.Message);
                    Assert.IsFalse(ex.ToString().Contains("S3cret"));
                    continue;
                }
                Assert.Fail("例外が発生しませんでした: " + test[0]);
            }
        }

        [TestMethod]
        public void 未登録の設定をキーが一致したカテゴリに振り分ける()
        {
            UnregisteredSettings settings = CreateUnregistered(
                "net_host=x,\r\nweb_port=1,\r\nNET_a=1,\r\nDebug_level=1,\r\nother=net_,\r\nopt=100,\r\nopt=200,\r\n",
                new CategoryDefinition("通信", new string[0], true, null, new[] { "^net_", "_port$" }),
                new CategoryDefinition("詳細", new string[0], true, null, new[] { "(?i)debug" }),
                new CategoryDefinition("なし", new string[0]),
                new CategoryDefinition("固定", new string[0], true, null, new[] { "^opt$" }));

            Assert.IsTrue(settings.Items.All(s => s.Category == null));
            settings.AssignCategories();

            // 値は照合せず、大文字と小文字を区別する。
            CollectionAssert.AreEqual(
                new[] { "通信", "通信", null, "詳細", null, "固定", "固定" }, GetCategoryNames(settings));
        }

        [TestMethod]
        public void 複数のカテゴリに一致した設定は書いた順で最初のカテゴリにする()
        {
            // 階層の深さは考慮しない。
            UnregisteredSettings settings = CreateUnregistered(
                "a_1=x,\r\na_2=x,\r\n",
                new CategoryDefinition("子", new string[0], true, "親", new[] { "z", "1$" }),
                new CategoryDefinition("親", new string[0], true, null, new[] { "^a" }),
                new CategoryDefinition("孫", new string[0], true, "子", new[] { "2$" }));
            settings.AssignCategories();
            CollectionAssert.AreEqual(new[] { "子", "親" }, GetCategoryNames(settings));
        }

        [TestMethod]
        public void 登録しても正規表現が残り選び直したカテゴリを変えない()
        {
            UnregisteredSettings settings = CreateUnregistered(
                "net_a=x,\r\nnet_b=x,\r\n",
                new CategoryDefinition("通信", new string[0], true, null, new[] { "^net_", "_port$" }));
            settings.AssignCategories();
            settings.Items[1].Category = null;

            SettingDefinitions definitions = settings.CreateDefinitions(settings.Items);

            Assert.AreEqual("通信", definitions.FindCategory("net_a").Name);
            Assert.IsNull(definitions.FindCategory("net_b"));
            CollectionAssert.AreEqual(new[] { "^net_", "_port$" }, definitions.Categories[0].Patterns.ToArray());
        }

        [TestMethod]
        public void 編集中の定義でカテゴリのない設定だけを振り分ける()
        {
            var draft = new DefinitionDraft(new SettingDefinitions(
                new SettingDefinition[]
                {
                    new TextDefinition("net_a"),
                    new TextDefinition("net_b"),
                    new FixedDefinition("opt", "100"),
                    new TextDefinition("other")
                },
                new[]
                {
                    new CategoryDefinition("詳細", new[] { "net_a" }),
                    new CategoryDefinition("通信", new string[0], true, null, new[] { "^net_" })
                }));
            Assert.AreEqual(1, draft.AssignCategories());
            Assert.AreEqual(0, draft.AssignCategories());
            CollectionAssert.AreEqual(new[] { "詳細", "通信", null, null }, GetCategoryNames(draft));

            // 編集中の正規表現、キー、カテゴリの順を使う。
            draft.Settings[3].Key = " net_c ";
            draft.Categories[0].Patterns = "\r\n \r\n^opt$\r\n^net_c$";
            Assert.AreEqual(2, draft.AssignCategories());
            CollectionAssert.AreEqual(new[] { "詳細", "通信", "詳細", "詳細" }, GetCategoryNames(draft));

            draft.Settings[3].Categories.Clear();
            draft.Move(draft.Categories[0], true);
            draft.AssignCategories();
            Assert.AreEqual("通信", draft.Settings[3].Categories.Single().Name);
        }

        [TestMethod]
        public void 編集中の正規表現はカテゴリと一緒に動き削除すると消える()
        {
            var draft = new DefinitionDraft(new SettingDefinitions(
                new SettingDefinition[0],
                new[]
                {
                    new CategoryDefinition("A", new string[0], true, null, new[] { "a" }),
                    new CategoryDefinition("B", new string[0], true, "A", new[] { "b" }),
                    new CategoryDefinition("C", new string[0])
                }));
            Assert.AreEqual(string.Empty, draft.AddCategory(null).Patterns);
            draft.Categories[0].Name = "A2";
            draft.Move(draft.Categories[0], true);
            draft.Categories.Single(c => c.Name == "C").Patterns = " c \n\n\r\nd\r\n";

            CategoryDefinition[] categories = draft.CreateDefinitions().Categories.ToArray();
            CollectionAssert.AreEqual(
                new[] { "A2:a", "B:b", "C: c |d", "新しいカテゴリ:" },
                categories.OrderBy(c => c.Name, StringComparer.Ordinal)
                    .Select(c => c.Name + ":" + string.Join("|", c.Patterns)).ToArray());

            draft.Remove(draft.Categories.Single(c => c.Name == "B"));
            draft.Categories.Single(c => c.Name == "C").Patterns = " \r\n";
            CollectionAssert.AreEqual(
                new[] { "a" }, draft.CreateDefinitions().Categories.SelectMany(c => c.Patterns).ToArray());
        }

        [TestMethod]
        public void 編集中の正しくない正規表現はカテゴリと何番目かを示し何も変えない()
        {
            var draft = new DefinitionDraft(new SettingDefinitions(
                new[] { new TextDefinition("a") },
                new[]
                {
                    new CategoryDefinition("A", new string[0], true, null, new[] { "a" }),
                    new CategoryDefinition("B", new string[0])
                }));
            draft.Categories[1].Patterns = "a\r\n\r\nS3cret[";

            foreach (Action action in new Action[] { () => draft.CreateDefinitions(), () => draft.AssignCategories() })
            {
                DefinitionDraftException error = AssertError(action);
                Assert.AreSame(draft.Categories[1], error.Item);
                Assert.AreEqual("カテゴリ「B」: 2番目の正規表現の書き方が正しくありません。", error.Message);
                Assert.IsFalse(error.ToString().Contains("S3cret"));
            }
            Assert.AreEqual(0, draft.Settings[0].Categories.Count);
        }

        [TestMethod]
        public void 照合に時間がかかりすぎると理由を示して何も変えない()
        {
            var category = new CategoryDefinition("遅い", new string[0], true, null, new[] { "^x", SlowPattern });
            UnregisteredSettings settings = CreateUnregistered("x=1,\r\n" + SlowKey + "=1,\r\n", category);
            var draft = new DefinitionDraft(new SettingDefinitions(
                new[] { new TextDefinition("x"), new TextDefinition(SlowKey) }, new[] { category }));

            foreach (Action action in new Action[] { settings.AssignCategories, () => draft.AssignCategories() })
            {
                Stopwatch watch = Stopwatch.StartNew();
                DefinitionDraftException error = AssertError(action);
                Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(10));
                Assert.AreEqual("カテゴリ「遅い」: 2番目の正規表現の照合が 1 秒以内に終わりませんでした。", error.Message);
                Assert.AreEqual("遅い", ((CategoryDraft)error.Item).Name);
                Assert.IsNull(error.InnerException);
            }
            Assert.IsTrue(settings.Items.All(s => s.Category == null));
            Assert.IsTrue(draft.Settings.All(s => s.Categories.Count == 0));
        }

        [TestMethod]
        public void 少しずつ時間がかかる照合が重なっても全体の制限時間でやめる()
        {
            // 1回では制限時間を超えない照合を、多くの設定と行う。
            string slowKey = new string('a', 18) + "b";
            var draft = new DefinitionDraft(new SettingDefinitions(
                new[] { "x" }.Concat(Enumerable.Range(0, 20000).Select(i => slowKey + i)).Select(k => new TextDefinition(k)),
                new[]
                {
                    new CategoryDefinition("遅い", new string[0], true, null, new[] { "^x", SlowPattern }),
                    new CategoryDefinition("速い", new string[0], true, null, new[] { "^y" })
                }));

            Stopwatch watch = Stopwatch.StartNew();
            DefinitionDraftException error = AssertError(() => draft.AssignCategories());

            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(15));
            Assert.AreEqual(
                "カテゴリ「遅い」: 振り分けが全体で 5 秒以内に終わりませんでした。2番目の正規表現の照合に最も時間がかかっています。",
                error.Message);
            Assert.AreSame(draft.Categories[0], error.Item);
            Assert.IsTrue(draft.Settings.All(s => s.Categories.Count == 0));
        }

        [TestMethod]
        public void 設定が10万件でも待たせずに振り分ける()
        {
            const int count = 100000;
            // 正規表現のないカテゴリが多くても遅くならない。
            List<CategoryDefinition> categories = Enumerable.Range(0, 10000)
                .Select(i => new CategoryDefinition("空" + i, new string[0])).ToList();
            categories.AddRange(Enumerable.Range(0, 10).Select(i => new CategoryDefinition(
                "C" + i, new string[0], true, null, new[] { "^net" + i + "_", "(?i)_port" + i + "$" })));
            var draft = new DefinitionDraft(new SettingDefinitions(
                Enumerable.Range(0, count).Select(i => new TextDefinition("net" + (i % 20) + "_key" + i)), categories));

            Stopwatch watch = Stopwatch.StartNew();
            Assert.AreEqual(count / 2, draft.AssignCategories());
            Console.WriteLine("振り分け: {0} ミリ秒", watch.ElapsedMilliseconds);
            // 遅い環境でも失敗しないように、余裕を持たせる。
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(10));
        }

        [TestMethod]
        public void サンプルの未登録の設定を振り分ける()
        {
            string folder = Path.Combine(
                Path.GetDirectoryName(typeof(CategoryPatternTests).Assembly.Location), "samples");
            var settings = new UnregisteredSettings(
                SettingDefinitions.Load(Path.Combine(folder, "settings.json")),
                ConfigFile.Load(Path.Combine(folder, "unregistered.txt")));
            settings.AssignCategories();
            CollectionAssert.AreEqual(
                new[]
                {
                    "new_level_1:設定のないカテゴリ", "new_level_2:設定のないカテゴリ", "new_level_3:設定のないカテゴリ",
                    "new_option:種類と入力の制限", "new_option:種類と入力の制限"
                },
                settings.Items.Where(s => s.Category != null).Select(s => s.Key + ":" + s.Category.Name).ToArray());
        }

        private static UnregisteredSettings CreateUnregistered(string text, params CategoryDefinition[] categories)
        {
            return new UnregisteredSettings(
                new SettingDefinitions(new SettingDefinition[0], categories), ConfigDocument.Parse(text));
        }

        private static string[] GetCategoryNames(UnregisteredSettings settings)
        {
            return settings.Items.Select(s => s.Category == null ? null : s.Category.Name).ToArray();
        }

        private static string[] GetCategoryNames(DefinitionDraft draft)
        {
            return draft.Settings.Select(s => s.Categories.Select(c => c.Name).SingleOrDefault()).ToArray();
        }

        private static DefinitionDraftException AssertError(Action action)
        {
            try
            {
                action();
            }
            catch (DefinitionDraftException ex)
            {
                return ex;
            }
            Assert.Fail("例外が発生しませんでした。");
            return null;
        }
    }
}
