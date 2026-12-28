using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Config;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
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

        private DependencyRuleSet _ruleSet;

        [TestInitialize]
        public void 定義を読み込む()
        {
            _ruleSet = DefinitionFiles.Load(Folder);
        }

        [TestMethod]
        public void 設定の変更と削除を依存関係と照合できる()
        {
            SettingDefinitions before = DefinitionFiles.LoadSettings(Folder);

            var draft = new DefinitionDraft(before);
            draft.Remove(draft.Settings.Single(s => s.Key == "dep_mode"));
            DefinitionUpdate update = DefinitionFiles.PrepareUpdate(
                Folder, before, draft.CreateDefinitions(), draft.KeyChanges);
            Assert.AreEqual(5, update.RemovedDependencies.Count);

            draft = new DefinitionDraft(before);
            draft.Settings.Single(s => s.Key == "dep_level").Type = SettingType.Text;
            try
            {
                DefinitionFiles.PrepareUpdate(Folder, before, draft.CreateDefinitions(), draft.KeyChanges);
            }
            catch (DefinitionFileException ex)
            {
                StringAssert.Contains(ex.Message, "「dependencies.json」の内容と合いません。");
                return;
            }
            Assert.Fail("例外が発生しませんでした。");
        }

        [TestMethod]
        public void すべての種類と指定できる項目を含む()
        {
            SettingDefinition[] items = _ruleSet.Definitions.Items.ToArray();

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
            Assert.AreEqual("0.50", _ruleSet.Definitions.Find("number_decimal").InitialValue);

            Assert.IsTrue(_ruleSet.Definitions.Categories.Any(c => c.IsCheckedInitially));
            Assert.IsTrue(_ruleSet.Definitions.Categories.Any(c => !c.IsCheckedInitially));
            Assert.IsTrue(items.Any(d => _ruleSet.Definitions.FindCategory(d.Key) == null));
            Assert.IsTrue(_ruleSet.Definitions.Categories.Any(
                c => _ruleSet.Definitions.GetSelfAndAncestors(c).Count() == 3));
        }

        [TestMethod]
        public void すべての効果と条件を含む()
        {
            Assert.IsTrue(_ruleSet.Rules.Any(r => r.Disables));
            Assert.IsTrue(_ruleSet.Rules.Any(r => r.Requires));
            Assert.IsTrue(_ruleSet.Rules.Any(r => r.Definition is ChoiceDefinition));
            Assert.IsTrue(_ruleSet.Rules.Any(r => r.Definition is NumberDefinition));
            Assert.IsTrue(_ruleSet.Rules.Any(r => r.AssignedValue != null));
            Assert.IsTrue(_ruleSet.Rules.Any(r => r.AssignedChecked != null));

            DependencyCondition[] conditions = _ruleSet.Rules.SelectMany(r => Flatten(r.Condition)).ToArray();
            CollectionAssert.AreEquivalent(
                Enum.GetValues(typeof(ComparisonOperator)),
                conditions.OfType<ComparisonCondition>().Select(c => c.Comparison).Distinct().ToArray());
            CollectionAssert.AreEquivalent(
                new[] { false, true },
                conditions.OfType<CheckedCondition>().Select(c => c.IsChecked).Distinct().ToArray());
            CollectionAssert.AreEquivalent(
                Enum.GetValues(typeof(ConditionCombination)),
                conditions.OfType<CompositeCondition>().Select(c => c.Combination).Distinct().ToArray());
        }

        [TestMethod]
        public void 新規作成の状態では未入力の必須の設定だけがエラーになる()
        {
            var evaluator = new DependencyEvaluator(_ruleSet, new ConfigDocument());

            CollectionAssert.AreEqual(new[] { "required_text" }, GetErrorKeys(evaluator));
            Assert.IsTrue(evaluator.CanSave);
            AssertCategories(evaluator, true, true, false, true, true, true, true, true);
            Assert.IsFalse(evaluator.GetState("disable_target").IsEnabled);
            Assert.IsFalse(evaluator.GetState("disable_chain").IsEnabled);
        }

        [TestMethod]
        public void 正しい値のファイルは開いて保存しても変わらない()
        {
            string text = File.ReadAllText(GetPath("valid.txt"), Encoding.GetEncoding(932));
            ConfigDocument document = ConfigFile.Load(GetPath("valid.txt"));
            var evaluator = new DependencyEvaluator(_ruleSet, document);

            Assert.AreEqual(0, GetErrorKeys(evaluator).Length);
            AssertCategories(evaluator, true, true, false, true, true, true, true, true);
            // 取得の方法によって改行が変わっていても比べられるようにする。
            Assert.AreEqual(text.Replace("\r\n", "\n"), evaluator.CreateDocument().ToText().Replace("\r\n", "\n"));

            Assert.IsTrue(document.Lines.OfType<CommentLine>().Any());
            Assert.IsTrue(document.Lines.OfType<BlankLine>().Any());
            Assert.IsTrue(document.Entries.Any(e => e.Value.Contains("=") && e.Comment.Length > 0));
            Assert.IsTrue(document.Entries.Any(e => _ruleSet.Definitions.Find(e.Key) == null));
        }

        [TestMethod]
        public void カテゴリのファイルは設定が書かれたカテゴリをオンにする()
        {
            DependencyEvaluator evaluator = Open("category.txt");

            AssertCategories(evaluator, false, false, true, true, true, true, true, false);
            Assert.AreEqual("", evaluator.GetValue("category_value"));

            evaluator.SetValue("hidden_flag", "1");
            Assert.AreEqual("表示された", evaluator.GetValue("category_value"));
        }

        [TestMethod]
        public void 合わない値のファイルは直すまで保存できない()
        {
            DependencyEvaluator evaluator = Open("invalid-values.txt");

            CollectionAssert.AreEqual(
                new[]
                {
                    "flag_basic", "flag_on", "number_basic", "number_range", "number_step", "number_decimal",
                    "number_min_only", "text_max_length", "choice_basic", "choice_default",
                    "options_target", "range_target"
                },
                _ruleSet.Definitions.Items.Select(d => d.Key)
                    .Where(k => evaluator.GetState(k).PreventsSaving).ToArray());
            Assert.IsFalse(evaluator.CanSave);

            // カテゴリのチェックを外すと検査しないため、残りを直すだけで保存できる。
            evaluator.SetCategoryChecked("種類と入力の制限", false);
            evaluator.SetValue("options_target", "low");
            evaluator.SetValue("range_target", "100");
            Assert.IsTrue(evaluator.CanSave);
            Assert.AreEqual("必須の項目が入力されていません。", evaluator.GetState("required_text").Error);
        }

        [TestMethod]
        public void 未登録の設定のサンプルは種類の初期値がtextかfixedになる()
        {
            var settings = new UnregisteredSettings(
                _ruleSet.Definitions, ConfigFile.Load(GetPath("unregistered.txt")));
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
        public void スイッチで無効の切り替えと値の自動設定を確認できる()
        {
            var evaluator = new DependencyEvaluator(_ruleSet, new ConfigDocument());

            evaluator.SetValue("dep_switch", "1");

            Assert.IsTrue(evaluator.GetState("disable_target").IsEnabled);
            Assert.IsTrue(evaluator.GetState("disable_chain").IsEnabled);
            Assert.AreEqual("自動設定", evaluator.GetValue("value_target"));
            Assert.AreEqual("連鎖して設定", evaluator.GetValue("value_chain"));
            Assert.AreEqual("2番目の規則", evaluator.GetValue("priority_target"));

            evaluator.SetValue("disable_target", "");
            Assert.IsFalse(evaluator.GetState("disable_chain").IsEnabled);

            foreach (string level in new[] { "50", "70" })
            {
                evaluator.SetValue("dep_level", level);
                Assert.IsFalse(evaluator.GetState("all_target").IsEnabled);
            }
            evaluator.SetValue("dep_level", "80");
            Assert.IsTrue(evaluator.GetState("all_target").IsEnabled);

            Assert.IsFalse(evaluator.GetState("any_target").IsRequired);
            evaluator.SetValue("dep_name", "a");
            Assert.IsTrue(evaluator.GetState("any_target").IsRequired);
        }

        [TestMethod]
        public void 設定のチェックで無効の切り替えとチェックの自動設定を確認できる()
        {
            var evaluator = new DependencyEvaluator(_ruleSet, new ConfigDocument());
            Assert.IsFalse(evaluator.IsSettingChecked("text_unchecked"));
            Assert.IsFalse(evaluator.IsSettingChecked("check_target"));
            Assert.IsFalse(evaluator.GetState("check_disable").IsEnabled);

            evaluator.SetSettingChecked("check_source", true);

            Assert.IsTrue(evaluator.IsSettingChecked("check_target"));
            Assert.AreEqual("自動でオン", evaluator.GetValue("check_target"));
            Assert.IsTrue(evaluator.GetState("check_disable").CanInput);
        }

        [TestMethod]
        public void モードで必須と選択肢と規則の優先順位を確認できる()
        {
            var evaluator = new DependencyEvaluator(_ruleSet, new ConfigDocument());

            evaluator.SetValue("dep_mode", "fast");
            Assert.IsTrue(evaluator.GetState("require_target").IsRequired);
            Assert.IsTrue(evaluator.GetState("any_target").IsRequired);
            evaluator.SetValue("dep_switch", "1");
            Assert.AreEqual("1番目の規則", evaluator.GetValue("priority_target"));

            evaluator.SetValue("dep_mode", "safe");
            Assert.IsTrue(evaluator.GetState("require_target").IsRequired);
            Assert.IsFalse(evaluator.GetState("any_target").IsRequired);
            Assert.AreEqual("限定", evaluator.GetValue("combined_target"));
            Assert.IsTrue(evaluator.GetState("combined_target").IsRequired);
            Assert.AreEqual("high", evaluator.GetValue("options_target"));
            Assert.IsTrue(evaluator.GetState("options_target").PreventsSaving);
            evaluator.SetValue("options_target", "low");
            Assert.IsTrue(evaluator.CanSave);
        }

        [TestMethod]
        public void レベルで範囲の変更を確認できる()
        {
            var evaluator = new DependencyEvaluator(_ruleSet, new ConfigDocument());

            evaluator.SetValue("dep_level", "80");
            AssertRange(evaluator, 0, 100);
            Assert.IsFalse(evaluator.CanSave);

            evaluator.SetValue("dep_level", "20");
            AssertRange(evaluator, 600, 900);
            Assert.IsFalse(evaluator.CanSave);

            evaluator.SetValue("dep_level", "30");
            AssertRange(evaluator, 0, 1000);
            Assert.IsTrue(evaluator.CanSave);
        }

        [TestMethod]
        public void カテゴリの切り替えで値の自動設定と必須のエラーを確認できる()
        {
            var evaluator = new DependencyEvaluator(_ruleSet, new ConfigDocument());

            evaluator.SetCategoryChecked("最初はオフのカテゴリ", true);

            Assert.AreEqual("表示された", evaluator.GetValue("category_value"));
            CollectionAssert.AreEqual(new[] { "hidden_required", "required_text" }, GetErrorKeys(evaluator));
        }

        [TestMethod]
        public void 上位カテゴリの切り替えで下位の設定の表示を確認できる()
        {
            var evaluator = new DependencyEvaluator(_ruleSet, new ConfigDocument());
            var keys = new[] { "tree_top", "tree_a", "tree_a_child", "tree_b" };

            evaluator.SetCategoryChecked("下位カテゴリB", false);
            evaluator.SetCategoryChecked("上位カテゴリ", false);
            Assert.IsFalse(keys.Any(k => evaluator.GetState(k).IsVisible));

            evaluator.SetCategoryChecked("上位カテゴリ", true);
            CollectionAssert.AreEqual(
                new[] { "tree_top", "tree_a", "tree_a_child" },
                keys.Where(k => evaluator.GetState(k).IsVisible).ToArray());
        }

        [TestMethod]
        public void 複数のカテゴリの設定で食い違いと記載済の行を確認できる()
        {
            var evaluator = new DependencyEvaluator(_ruleSet, new ConfigDocument());
            IList<SettingPlace> places = _ruleSet.Definitions.GetPlaces("tree_shared");
            Assert.AreEqual(2, places.Count);
            StringAssert.Contains(
                evaluator.CreatePreviewText(),
                "tree_b=,\r\n# tree_shared=10, #（下位カテゴリB: 下位カテゴリAで記載済）\r\ntree_shared=10,\r\n");

            evaluator.SetValue(places[1], "30");
            Assert.IsTrue(places.All(p => evaluator.GetState(p).PreventsSaving));

            evaluator.SetCategoryChecked("下位カテゴリA", false);
            Assert.IsTrue(evaluator.CanSave);
            StringAssert.Contains(evaluator.CreatePreviewText(), "tree_shared=30,\r\n");
            Assert.IsFalse(evaluator.CreatePreviewText().Contains("記載済"));
        }

        private static string GetPath(string name)
        {
            return Path.Combine(Folder, name);
        }

        private DependencyEvaluator Open(string name)
        {
            return new DependencyEvaluator(_ruleSet, ConfigFile.Load(GetPath(name)));
        }

        private string[] GetErrorKeys(DependencyEvaluator evaluator)
        {
            return _ruleSet.Definitions.Items.Select(d => d.Key)
                .Where(k => evaluator.GetState(k).Error != null).ToArray();
        }

        private void AssertCategories(DependencyEvaluator evaluator, params bool[] expected)
        {
            CollectionAssert.AreEqual(
                expected,
                _ruleSet.Definitions.Categories.Select(c => evaluator.IsCategoryChecked(c.Name)).ToArray());
        }

        private static void AssertRange(DependencyEvaluator evaluator, decimal minimum, decimal maximum)
        {
            var definition = (NumberDefinition)evaluator.GetState("range_target").Definition;
            Assert.AreEqual(minimum, definition.Minimum);
            Assert.AreEqual(maximum, definition.Maximum);
        }

        private static IEnumerable<DependencyCondition> Flatten(DependencyCondition condition)
        {
            var composite = condition as CompositeCondition;
            return new[] { condition }.Concat(
                composite == null ? new DependencyCondition[0] : composite.Conditions.SelectMany(Flatten));
        }
    }
}
