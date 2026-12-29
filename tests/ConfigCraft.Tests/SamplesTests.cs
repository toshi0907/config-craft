using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Values;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    /// <summary>
    /// samples フォルダーの実際のファイルを使い、README に書いたとおりに動作を確認できることを確かめます。
    /// ファイルは、ビルド時にテストの出力フォルダーへコピーされます。
    /// </summary>
    [TestClass]
    public class SamplesTests
    {
        private static readonly string Folder = Path.Combine(
            Path.GetDirectoryName(typeof(SamplesTests).Assembly.Location), "samples");

        private SettingDefinitions _definitions;

        [TestInitialize]
        public void 定義を読み込む()
        {
            _definitions = DefinitionFile.Load(Folder);
        }

        [TestMethod]
        public void すべての種類と指定できる項目を含む()
        {
            SettingDefinition[] items = _definitions.Items.ToArray();

            Assert.IsTrue(items.OfType<FlagDefinition>().Any());
            Assert.IsTrue(items.OfType<ChoiceDefinition>().Any());
            Assert.IsTrue(items.OfType<FixedDefinition>().GroupBy(d => d.EntryKey).Any(g => g.Count() > 1));
            Assert.IsTrue(items.OfType<TextDefinition>().Any(d => d.MaxLength != null));
            Assert.IsTrue(items.OfType<TextDefinition>().Any(d => d.MaxLength == null));
            Assert.IsTrue(items.OfType<NumberDefinition>().Any(
                d => d.Minimum != decimal.MinValue && d.Maximum != decimal.MaxValue));
            Assert.IsTrue(items.OfType<NumberDefinition>().Any(d => d.Step != 1 && d.DecimalPlaces > 0));
            Assert.IsTrue(items.Any(d => d.Label != d.Key && d.Description != null));
            Assert.IsTrue(items.Any(d => d.Label == d.Key && d.Description == null));
            Assert.IsTrue(items.Any(d => d.IsRequired));
            Assert.IsTrue(items.Any(d => !d.IsCheckedInitially));
            Assert.AreEqual("0.50", _definitions.Find("number_decimal").InitialValue);

            Assert.IsTrue(_definitions.Categories.Any(c => c.IsCheckedInitially));
            Assert.IsTrue(_definitions.Categories.Any(c => !c.IsCheckedInitially));
            Assert.IsTrue(items.Any(d => _definitions.FindCategory(d.Key) == null));
            Assert.IsTrue(_definitions.Categories.Any(
                c => _definitions.GetSelfAndAncestors(c).Count() == 3));
        }

        [TestMethod]
        public void 新規作成の状態では未入力の必須の設定だけがエラーになる()
        {
            var values = new SettingValues(_definitions, new ConfigDocument());

            CollectionAssert.AreEqual(new[] { "required_text" }, GetErrorKeys(values));
            Assert.IsTrue(values.CanSave);
            AssertCategories(values, true, false, true, true, true, true, true);
            Assert.IsFalse(values.IsSettingChecked("text_unchecked"));
        }

        [TestMethod]
        public void 正しい値のファイルは開いて保存しても変わらない()
        {
            string text = File.ReadAllText(GetPath("valid.txt"), Encoding.GetEncoding(932));
            ConfigDocument document = ConfigFile.Load(GetPath("valid.txt"));
            var values = new SettingValues(_definitions, document);

            Assert.AreEqual(0, GetErrorKeys(values).Length);
            AssertCategories(values, true, false, true, true, true, true, true);
            // 取得の方法によって改行が変わっていても比べられるようにする。
            Assert.AreEqual(text.Replace("\r\n", "\n"), values.CreateDocument().ToText().Replace("\r\n", "\n"));

            Assert.IsTrue(document.Lines.OfType<CommentLine>().Any());
            Assert.IsTrue(document.Lines.OfType<BlankLine>().Any());
            Assert.IsTrue(document.Entries.Any(e => e.Value.Contains("=") && e.Comment.Length > 0));
            Assert.IsTrue(document.Entries.Any(e => _definitions.Find(e.Key) == null));
        }

        [TestMethod]
        public void カテゴリのファイルは設定が書かれたカテゴリをオンにする()
        {
            SettingValues values = Open("category.txt");

            AssertCategories(values, false, true, true, true, true, true, false);
        }

        [TestMethod]
        public void 合わない値のファイルは直すまで保存できない()
        {
            SettingValues values = Open("invalid-values.txt");

            CollectionAssert.AreEqual(
                new[]
                {
                    "flag_basic", "flag_on", "number_basic", "number_range", "number_step", "number_decimal",
                    "number_min_only", "text_max_length", "choice_basic", "choice_default"
                },
                _definitions.Items.Select(d => d.Key)
                    .Where(k => values.GetState(k).PreventsSaving).ToArray());
            Assert.IsFalse(values.CanSave);

            // カテゴリのチェックを外すと検査しないため、保存できる。
            values.SetCategoryChecked("種類と入力の制限", false);
            Assert.IsTrue(values.CanSave);
            Assert.AreEqual("必須の項目が入力されていません。", values.GetState("required_text").Error);
        }

        [TestMethod]
        public void 未登録の設定のサンプルは種類の初期値がtextかfixedになる()
        {
            var settings = new UnregisteredSettings(
                _definitions, ConfigFile.Load(GetPath("unregistered.txt")));
            CollectionAssert.AreEqual(
                new[]
                {
                    "new_flag:Text", "new_number:Text", "new_decimal:Text", "new_text:Text", "new_zip_code:Text",
                    "new_empty:Text", "new_level_1:Text", "new_level_2:Text", "new_level_3:Text",
                    "new_option:Fixed", "new_option:Fixed"
                },
                settings.Items.Select(s => s.Key + ":" + s.Type).ToArray());
        }

        [TestMethod]
        public void 形式に誤りのあるファイルは行番号付きのエラーになる()
        {
            try
            {
                ConfigFile.Load(GetPath("invalid-format.txt"));
            }
            catch (ConfigFileException ex)
            {
                Assert.AreEqual(4, ((ConfigFormatException)ex.InnerException).LineNumber);
                return;
            }
            Assert.Fail("ConfigFileException が発生しませんでした。");
        }

        [TestMethod]
        public void カテゴリの切り替えで設定の追加と必須のエラーを確認できる()
        {
            var values = new SettingValues(_definitions, new ConfigDocument());

            values.SetCategoryChecked("最初はオフのカテゴリ", true);

            StringAssert.Contains(values.CreatePreviewText(), "hidden_flag=1,\r\n");
            CollectionAssert.AreEqual(new[] { "hidden_required", "required_text" }, GetErrorKeys(values));
        }

        [TestMethod]
        public void 上位カテゴリの切り替えで下位の設定の表示を確認できる()
        {
            var values = new SettingValues(_definitions, new ConfigDocument());
            var keys = new[] { "tree_top", "tree_a", "tree_a_child", "tree_b" };

            values.SetCategoryChecked("下位カテゴリB", false);
            values.SetCategoryChecked("上位カテゴリ", false);
            Assert.IsFalse(keys.Any(k => values.GetState(k).IsVisible));

            values.SetCategoryChecked("上位カテゴリ", true);
            CollectionAssert.AreEqual(
                new[] { "tree_top", "tree_a", "tree_a_child" },
                keys.Where(k => values.GetState(k).IsVisible).ToArray());
        }

        [TestMethod]
        public void 複数のカテゴリの設定で食い違いと記載済の行を確認できる()
        {
            var values = new SettingValues(_definitions, new ConfigDocument());
            IList<SettingPlace> places = _definitions.GetPlaces("tree_shared");
            Assert.AreEqual(2, places.Count);
            StringAssert.Contains(
                values.CreatePreviewText(),
                "tree_b=,\r\n# tree_shared=10, #（下位カテゴリB: 下位カテゴリAで記載済）\r\ntree_shared=10,\r\n");

            values.SetValue(places[1], "30");
            Assert.IsTrue(places.All(p => values.GetState(p).PreventsSaving));

            values.SetCategoryChecked("下位カテゴリA", false);
            Assert.IsTrue(values.CanSave);
            StringAssert.Contains(values.CreatePreviewText(), "tree_shared=30,\r\n");
            Assert.IsFalse(values.CreatePreviewText().Contains("記載済"));
        }

        private static string GetPath(string name)
        {
            return Path.Combine(Folder, name);
        }

        private SettingValues Open(string name)
        {
            return new SettingValues(_definitions, ConfigFile.Load(GetPath(name)));
        }

        private string[] GetErrorKeys(SettingValues values)
        {
            return _definitions.Items.Select(d => d.Key)
                .Where(k => values.GetState(k).Error != null).ToArray();
        }

        private void AssertCategories(SettingValues values, params bool[] expected)
        {
            CollectionAssert.AreEqual(
                expected,
                _definitions.Categories.Select(c => values.IsCategoryChecked(c.Name)).ToArray());
        }
    }
}
