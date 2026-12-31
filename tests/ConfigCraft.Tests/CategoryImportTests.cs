using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Definitions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class CategoryImportTests
    {
        private const string Secret = "S3cret-Value";

        private static readonly string Samples = Path.Combine(
            Path.GetDirectoryName(typeof(CategoryImportTests).Assembly.Location), "samples");

        [TestMethod]
        public void 一覧にある設定のカテゴリだけを置き換える()
        {
            DefinitionDraft draft = CreateDraft();

            CategoryImportResult result = Import(draft, "a,B\r\nc,新,A\r\nc,B\r\nx,新,A\r\n");

            AssertDraft(draft, "A B A1<A 新<A", "a:B b:B,A1 c:新,B x:新");
            Assert.AreEqual(3, result.SettingCount);
            Assert.AreEqual(1, result.AddedSettingCount);
            Assert.AreEqual(1, result.AddedCategoryCount);
            Assert.IsTrue(result.IsChanged);
            Assert.AreEqual(SettingType.Text, draft.Settings.Last().Type);
            SettingDefinitions definitions = SettingDefinitions.Parse(draft.CreateDefinitions().ToJson());
            CollectionAssert.AreEqual(
                new[] { "新", "B" }, definitions.GetPlaces("c").Select(p => p.Category.Name).ToArray());
        }

        [TestMethod]
        public void 既存のカテゴリを一覧の親に移す()
        {
            DefinitionDraft draft = CreateDraft();
            // A1 は空欄なので最上位へ、A は新しいカテゴリの下へ移る。B は親としてだけ書かれている。
            Import(draft, "a,A1,\r\nb,A,新\r\nc,C,B\r\n");
            AssertDraft(draft, "A<新 B A1 新 C<B", "a:A1 b:A c:C");

            // 親としてだけ書かれた既存のカテゴリの親は変えない。
            draft = CreateDraft();
            Import(draft, "c,C,A1\r\n");
            AssertDraft(draft, "A B A1<A C<A1", "a:A b:B,A1 c:C");
        }

        [TestMethod]
        public void 上位と下位を入れ替えられる()
        {
            DefinitionDraft draft = CreateDraft();
            Import(draft, "a,A,A1\r\nb,A1\r\n");
            AssertDraft(draft, "A<A1 B A1", "a:A b:A1 c:");
        }

        [TestMethod]
        public void 同じ内容なら変更なしにする()
        {
            DefinitionDraft draft = CreateDraft();
            CategoryImportResult result = Import(draft, "a,A\r\nb,B\r\nb,A1,A\r\n");
            Assert.IsFalse(result.IsChanged);
            Assert.AreEqual(2, result.SettingCount);
            AssertDraft(draft, "A B A1<A", "a:A b:B,A1 c:");
        }

        [TestMethod]
        public void 固定値の設定は同じキーのすべてに反映する()
        {
            var draft = new DefinitionDraft(new SettingDefinitions(new SettingDefinition[]
            {
                new FixedDefinition("opt", "1"), new TextDefinition("option"), new FixedDefinition("opt", "2")
            }));
            CategoryImportResult result = Import(draft, "opt,A\r\nopt,B\r\n");
            Assert.AreEqual(2, result.SettingCount);
            Assert.AreEqual(0, result.AddedSettingCount);
            AssertDraft(draft, "A B", "opt:A,B option: opt:A,B");
            draft.CreateDefinitions();
        }

        [TestMethod]
        public void 編集中のキーと名称に反映する()
        {
            DefinitionDraft draft = CreateDraft();
            draft.Settings[0].Key = " renamed ";
            draft.Categories[1].Name = " 改名 ";
            CategoryImportResult result = Import(draft, "renamed,改名\r\n");
            Assert.AreEqual(0, result.AddedSettingCount + result.AddedCategoryCount);
            Assert.AreSame(draft.Categories[1], draft.Settings[0].Categories.Single());
        }

        [TestMethod]
        public void 見出しと空行と囲みを読み取る()
        {
            foreach (string text in new[]
            {
                "key,カテゴリ,親カテゴリ\r\na,\"x, \"\"y\"\"\",P\r\n",
                "\n \"key\" , カテゴリ,\"親カテゴリ\"\n\n \t\n a , \" x, \"\"y\"\"\" ,\tP ",
                "a,\"x, \"\"y\"\"\",\"P\"\r"
            })
            {
                CategoryImport.Row row = CategoryImport.Parse(text).Rows.Single();
                Assert.AreEqual("a", row.Key);
                Assert.AreEqual("x, \"y\"", row.Category);
                Assert.AreEqual("P", row.Parent);
            }
            foreach (string header in new[] { "key,カテゴリ", "key,カテゴリ," })
            {
                Assert.AreEqual("a", CategoryImport.Parse(header + "\r\na,A\r\n").Rows.Single().Key);
            }
            Assert.AreEqual(2, CategoryImport.Parse("key,カテゴリ,A\r\na,A\r\n").Rows.Count);
            // 見出しは先頭だけを読み飛ばし、キーが key の設定も登録できる。
            Assert.AreEqual(2, CategoryImport.Parse("key,A\nkey,カテゴリ,親カテゴリ\n").Rows.Count);
            foreach (string text in new[] { "a,A", "a,A,", "a,A, ", "a,A,\"\"" })
            {
                Assert.IsNull(CategoryImport.Parse(text).Rows.Single().Parent);
            }
        }

        [TestMethod]
        public void 誤りは行番号と理由だけを示す()
        {
            foreach (string[] test in new[]
            {
                new[] { "S", "「key,カテゴリ,親カテゴリ」の形ではありません。" },
                new[] { "S=S,", "キーの先頭の「#」、キーの中の「=」と改行は使えません。" },
                new[] { "#S,A", "キーの先頭の「#」、キーの中の「=」と改行は使えません。" },
                new[] { " ,S", "キーが空です。" },
                new[] { "S,,S", "カテゴリが空です。" },
                new[] { "S,A,B,", "項目が多すぎます。「,」を含む名称は「\"」で囲んでください。" },
                new[] { "S,\"S", "「\"」が閉じられていません。名称に改行は使えません。" },
                new[] { "S,\"S\r\nS\"", "「\"」が閉じられていません。名称に改行は使えません。" },
                new[] { "S,\"S\"S", "「\"」の書き方が正しくありません。" },
                new[] { "S,S\"S\"", "「\"」の書き方が正しくありません。" },
                new[] { "S,S\tS", "タブなどの制御文字は使えません。" },
                new[] { "S,S\0S", "タブなどの制御文字は使えません。" },
                new[] { "b,P", "同じカテゴリの親カテゴリが、2行目と違います。" },
                new[] { "b,P,S", "同じカテゴリの親カテゴリが、2行目と違います。" },
                new[] { "a,P,Q", "同じ key とカテゴリの行が、前にもあります。" }
            })
            {
                string message = AssertError(
                    () => CategoryImport.Parse("\r\na,P,Q\r\n" + test[0].Replace("S", Secret) + "\r\n")).Message;
                StringAssert.StartsWith(message, "3行目: " + test[1]);
                Assert.IsFalse(message.Contains(Secret), message);
            }
            foreach (string text in new[] { "", "\r\n", "key,カテゴリ,親カテゴリ\r\n" })
            {
                Assert.AreEqual("読み込む行がありません。", AssertError(() => CategoryImport.Parse(text)).Message);
            }
        }

        [TestMethod]
        public void 循環する親カテゴリは行番号を示して何も変えない()
        {
            foreach (string[] test in new[]
            {
                new[] { "a,A,A", "1行目: 親カテゴリの指定が循環しています。" },
                new[] { "x,X\na,新1,新2\nb,新2,新3\nc,新3,新1\na,B,新1", "4行目: 親カテゴリの指定が循環しています。" },
                // 既存の A1 の親は A のままなので、A を A1 の下に移せない。
                new[] { "x,新\na,A,A1", "2行目: 親カテゴリの指定が、編集中のカテゴリの階層と合わせると循環します。" }
            })
            {
                DefinitionDraft draft = CreateDraft();
                Assert.AreEqual(test[1], AssertError(() => Import(draft, test[0])).Message);
                AssertDraft(draft, "A B A1<A", "a:A b:B,A1 c:");
            }
        }

        [TestMethod]
        public void 編集中のカテゴリの名称が重複していれば何も変えない()
        {
            DefinitionDraft draft = CreateDraft();
            draft.Categories[1].Name = "A";
            try
            {
                Import(draft, "x,新\r\nc,A\r\n");
                Assert.Fail("例外が発生しませんでした。");
            }
            catch (DefinitionDraftException ex)
            {
                Assert.AreSame(draft.Categories[1], ex.Item);
                StringAssert.StartsWith(ex.Message, "編集中のカテゴリに、同じ名称のものが");
            }
            AssertDraft(draft, "A A A1<A", "a:A b:A,A1 c:");
            // 使わない名称なら、重複していても読み込める。
            Import(draft, "c,新\r\n");
            AssertDraft(draft, "A A A1<A 新", "a:A b:A,A1 c:新");
        }

        [TestMethod]
        public void 多すぎる内容は読み込まない()
        {
            StringAssert.Contains(
                AssertError(() => CategoryImport.Parse(CreateRows(CategoryImport.MaxRowCount + 1, i => "k" + i + ",A"))).Message,
                "行が多すぎます。");
            StringAssert.Contains(
                AssertError(() => CategoryImport.Parse(
                    CreateRows(CategoryImport.MaxCategoryCount / 2 + 1, i => "k" + i + ",C" + i + ",P" + i))).Message,
                "カテゴリが多すぎます。");
            Assert.AreEqual(
                "101行目: 同じ key の行が多すぎます。100 行までにしてください。",
                AssertError(() => CategoryImport.Parse(CreateRows(101, i => "k,C" + i))).Message);
            StringAssert.Contains(
                AssertError(() => CategoryImport.Parse(new string(',', CategoryImport.MaxFileSize))).Message,
                "項目が多すぎます。");

            string longName = new string('a', CategoryImport.MaxNameLength);
            Assert.AreEqual(longName, CategoryImport.Parse("k," + longName).Rows.Single().Category);
            foreach (string text in new[] { "k," + longName + "a", longName + "a,A", "k,A," + longName + "a" })
            {
                Assert.AreEqual(
                    "1行目: 項目が長すぎます。200 文字までにしてください。",
                    AssertError(() => CategoryImport.Parse(text)).Message);
            }

            // 同じキーの固定値の設定と、カテゴリの数の積で増えることも防ぐ。
            var draft = new DefinitionDraft(new SettingDefinitions(
                Enumerable.Range(0, 3001).Select(i => new FixedDefinition("opt", i.ToString()))));
            StringAssert.Contains(
                AssertError(() => Import(draft, CreateRows(100, i => "opt,C" + i))).Message, "組が多すぎます。");
            StringAssert.Contains(
                AssertError(() => Import(draft, CreateRows(20, i => "opt," + i.ToString().PadLeft(200, 'x')))).Message, "全体で長すぎます。");
            Assert.AreEqual(0, draft.Categories.Count);
            Assert.IsTrue(draft.Settings.All(s => s.Categories.Count == 0));
        }

        [TestMethod]
        public void ファイルを読み込めない理由を示す()
        {
            string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "a.csv");
                Assert.AreEqual("ファイルがありません。", AssertError(() => CategoryImport.Load(path)).Message);

                File.WriteAllText(path, "a,通信\r\n", Encoding.GetEncoding(932));
                Assert.AreEqual("通信", CategoryImport.Load(path).Rows.Single().Category);

                foreach (bool hasBom in new[] { false, true })
                {
                    File.WriteAllText(path, "a,通信\r\n", new UTF8Encoding(hasBom));
                    StringAssert.Contains(
                        AssertError(() => CategoryImport.Load(path)).Message, "文字コードが Shift-JIS ではありません。");
                }

                using (var stream = new FileStream(path, FileMode.Create))
                {
                    stream.SetLength(CategoryImport.MaxFileSize + 1L);
                }
                Assert.AreEqual(
                    "ファイルが大きすぎます。20 MB までにしてください。",
                    AssertError(() => CategoryImport.Load(path)).Message);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        public void 設定が10万件でも待たせずに読み込む()
        {
            const int settingCount = 100000;
            const int categoryCount = 10000;
            var draft = new DefinitionDraft(new SettingDefinitions(
                Enumerable.Range(0, settingCount).Select(i => new TextDefinition("k" + i))));
            // 階層がとても深くても遅くならないように、カテゴリを1列につなぐ。
            string text = CreateRows(settingCount, i => string.Format(
                "k{0},C{1},{2}", i, i % categoryCount, i % categoryCount == 0 ? "" : "C" + (i % categoryCount - 1)));

            Stopwatch watch = Stopwatch.StartNew();
            CategoryImportResult result = Import(draft, text);
            Console.WriteLine("読み込み: {0} ミリ秒", watch.ElapsedMilliseconds);

            Assert.AreEqual(settingCount, result.SettingCount);
            Assert.AreEqual(categoryCount, result.AddedCategoryCount);
            // 遅い環境でも失敗しないように、余裕を持たせる。
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(10));
        }

        [TestMethod]
        public void サンプルを読み込める()
        {
            var draft = new DefinitionDraft(DefinitionFile.Load(Samples));

            CategoryImportResult result = draft.ImportCategories(CategoryImport.Load(Path.Combine(Samples, "categories.csv")));

            Assert.AreEqual(7, result.SettingCount);
            Assert.AreEqual(1, result.AddedSettingCount);
            Assert.AreEqual(1, result.AddedCategoryCount);
            SettingDefinitions definitions = draft.CreateDefinitions();
            Assert.AreEqual("下位カテゴリA", definitions.FindCategoryByName("下位カテゴリB").ParentName);
            CollectionAssert.AreEqual(
                new[] { "key_only", "imported_key" },
                definitions.FindCategoryByName("読み込んだカテゴリ, その1").SettingKeys.ToArray());
            CollectionAssert.AreEqual(
                new[] { "種類と入力の制限", "上位カテゴリ" },
                definitions.GetPlaces("flag_basic").Select(p => p.Category.Name).ToArray());

            Assert.AreEqual(
                "4行目: 同じカテゴリの親カテゴリが、2行目と違います。",
                AssertError(() => CategoryImport.Load(Path.Combine(Samples, "categories-invalid.csv"))).Message);
        }

        /// <summary>カテゴリが A、B、A1（A の下位）、設定が a（A）、b（B と A1）、c（なし）の定義を作成します。</summary>
        private static DefinitionDraft CreateDraft()
        {
            return new DefinitionDraft(new SettingDefinitions(
                new[] { "a", "b", "c" }.Select(k => new TextDefinition(k)),
                new[]
                {
                    new CategoryDefinition("A", new[] { "a" }),
                    new CategoryDefinition("B", new[] { "b" }),
                    new CategoryDefinition("A1", new[] { "b" }, true, "A")
                }));
        }

        private static CategoryImportResult Import(DefinitionDraft draft, string text)
        {
            return draft.ImportCategories(CategoryImport.Parse(text));
        }

        private static string CreateRows(int count, Func<int, string> createRow)
        {
            return string.Join("\r\n", Enumerable.Range(0, count).Select(createRow));
        }

        private static void AssertDraft(DefinitionDraft draft, string categories, string settings)
        {
            Assert.AreEqual(categories, string.Join(" ", draft.Categories.Select(
                c => c.Name + (c.Parent == null ? string.Empty : "<" + c.Parent.Name))));
            Assert.AreEqual(settings, string.Join(" ", draft.Settings.Select(
                s => s.Key + ":" + string.Join(",", s.Categories.Select(c => c.Name)))));
        }

        private static CategoryImportException AssertError(Action action)
        {
            try
            {
                action();
            }
            catch (CategoryImportException ex)
            {
                return ex;
            }
            Assert.Fail("例外が発生しませんでした。");
            return null;
        }
    }
}
