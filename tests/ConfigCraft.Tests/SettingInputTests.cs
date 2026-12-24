using System;
using System.Linq;
using System.Windows.Forms;
using ConfigCraft.Controls;
using ConfigCraft.Definitions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class SettingInputTests
    {
        [TestMethod]
        public void フラグをCheckBoxで入力できる()
        {
            var input = SettingInput.Create(new FlagDefinition("k"));
            var checkBox = (CheckBox)input.Control;

            Assert.IsFalse(checkBox.Checked);
            AssertChanges(input, "1", () => checkBox.CheckState = CheckState.Checked);
            AssertChanges(input, "0", () => checkBox.CheckState = CheckState.Unchecked);
            input.Value = "1";
            Assert.IsTrue(checkBox.Checked);
        }

        [TestMethod]
        public void 数字をNumericUpDownで入力できる()
        {
            var input = SettingInput.Create(new NumberDefinition("k", -1, 10, 0.5m, 1));
            var numeric = (NumericUpDown)input.Control;

            Assert.AreEqual(-1m, numeric.Minimum);
            Assert.AreEqual(10m, numeric.Maximum);
            Assert.AreEqual(1, numeric.DecimalPlaces);
            input.Value = "1.5";
            Assert.AreEqual(1.5m, numeric.Value);
            AssertChanges(input, "2.0", numeric.UpButton);
        }

        [TestMethod]
        public void 数字の入力途中の文字列も値に反映する()
        {
            var input = SettingInput.Create(new NumberDefinition("k", 0, 10));
            var numeric = (NumericUpDown)input.Control;

            AssertChanges(input, "9", () => Type(numeric, "9"));
            AssertChanges(input, "10", () => Type(numeric, "99"));
        }

        [TestMethod]
        public void 入力した数字を小数桁数に丸める()
        {
            var input = SettingInput.Create(new NumberDefinition("k"));
            var numeric = (NumericUpDown)input.Control;

            AssertChanges(input, "2", () => Type(numeric, 1.5m.ToString()));
            Assert.AreEqual(2m, numeric.Value);
            Assert.AreEqual("2", numeric.Text);
        }

        [TestMethod]
        public void 文字をTextBoxで入力できる()
        {
            var input = SettingInput.Create(new TextDefinition("k", 5));
            var textBox = (TextBox)input.Control;

            Assert.AreEqual(5, textBox.MaxLength);
            AssertChanges(input, "abc", () => textBox.Text = "abc");
            input.Value = "xyz";
            Assert.AreEqual("xyz", textBox.Text);
        }

        [TestMethod]
        public void 文字の前後の空白は入力中は残し値からは除く()
        {
            var input = SettingInput.Create(new TextDefinition("k", 5));
            var textBox = (TextBox)input.Control;

            AssertChanges(input, "a b", () =>
            {
                textBox.Text = "a b";
                textBox.Text = "a b ";
            });

            Assert.AreEqual("a b ", textBox.Text);
            Assert.AreEqual("a b", input.Value);
        }

        [TestMethod]
        public void 選択式をComboBoxで入力できる()
        {
            var input = SettingInput.Create(new ChoiceDefinition("k", new[] { "a", "b" }));
            var comboBox = (ComboBox)input.Control;

            Assert.AreEqual(ComboBoxStyle.DropDownList, comboBox.DropDownStyle);
            CollectionAssert.AreEqual(new[] { "a", "b" }, comboBox.Items);
            Assert.AreEqual("a", comboBox.SelectedItem);
            AssertChanges(input, "b", () => comboBox.SelectedIndex = 1);
            input.Value = "a";
            Assert.AreEqual(0, comboBox.SelectedIndex);
        }

        [TestMethod]
        public void 定義に合わない値を保持して理由を返す()
        {
            AssertKept(new FlagDefinition("k"), "true");
            AssertKept(new NumberDefinition("k", 1, 10), "100");
            AssertKept(new NumberDefinition("k", 1, 10), "0");
            AssertKept(new NumberDefinition("k"), "1.5");
            AssertKept(new NumberDefinition("k", 1, 10), "abc");
            AssertKept(new NumberDefinition("k"), "");
            AssertKept(new TextDefinition("k", 2), "abc");
            AssertKept(new ChoiceDefinition("k", new[] { "a" }), "z");
        }

        [TestMethod]
        public void 不確定のCheckBoxから入力できる()
        {
            var input = SettingInput.Create(new FlagDefinition("k"));
            var checkBox = (CheckBox)input.Control;
            input.Value = "true";

            Assert.AreEqual(CheckState.Indeterminate, checkBox.CheckState);
            AssertChanges(input, "1", () => checkBox.CheckState = CheckState.Checked);
        }

        [TestMethod]
        public void 範囲外の数字を表示し範囲内に戻ったら範囲を制限する()
        {
            var input = SettingInput.Create(new NumberDefinition("k", 0, 10));
            var numeric = (NumericUpDown)input.Control;

            input.Value = "12";
            Assert.AreEqual(12m, numeric.Value);
            AssertChanges(input, "10", () => Type(numeric, "10"));
            Assert.AreEqual(10m, numeric.Maximum);
            Assert.IsNull(input.Error);
        }

        [TestMethod]
        public void 数字でない値は空欄で表示し入力し直せる()
        {
            var input = SettingInput.Create(new NumberDefinition("k"));
            var numeric = (NumericUpDown)input.Control;
            input.Value = "abc";

            Assert.AreEqual("", numeric.Text);
            AssertChanges(input, "0", () => Type(numeric, "0"));
            Assert.AreEqual("0", numeric.Text);

            input.Value = "abc";
            input.Value = "0";
            Assert.AreEqual("0", numeric.Text);
        }

        [TestMethod]
        public void 空欄の時も範囲から外れた初期値で入力範囲を広げない()
        {
            SettingInput input = SettingInput.Create(new NumberDefinition("k", 0, 100, initialValue: "50"));
            var numeric = (NumericUpDown)input.Control;
            Assert.AreEqual("50", input.Value);

            input.Value = "";
            input.Definition = new NumberDefinition("k", 0, 100, initialValue: "50").WithRange(0, 10);

            Assert.AreEqual("", input.Value);
            Assert.AreEqual("", numeric.Text);
            Assert.AreEqual(10m, numeric.Maximum);
        }

        [TestMethod]
        public void 数字の元の書き方を残す()
        {
            var input = SettingInput.Create(new NumberDefinition("k"));
            input.Value = "007";
            Type((NumericUpDown)input.Control, "7");

            Assert.AreEqual("007", input.Value);
        }

        [TestMethod]
        public void 選択肢を差し替えても値を保つ()
        {
            var input = SettingInput.Create(new ChoiceDefinition("k", new[] { "a", "b" }));
            var comboBox = (ComboBox)input.Control;
            input.Value = "b";
            int changes = 0;
            input.ValueChanged += (sender, e) => changes++;

            input.Definition = new ChoiceDefinition("k", new[] { "c" });
            Assert.AreEqual("b", input.Value);
            Assert.AreEqual(-1, comboBox.SelectedIndex);
            Assert.IsNotNull(input.Error);

            input.Definition = new ChoiceDefinition("k", new[] { "c", "b" });
            Assert.AreEqual(1, comboBox.SelectedIndex);
            Assert.IsNull(input.Error);
            Assert.AreEqual(0, changes);
        }

        [TestMethod]
        public void 範囲を差し替えても値を保つ()
        {
            var input = SettingInput.Create(new NumberDefinition("k", 0, 10));
            var numeric = (NumericUpDown)input.Control;
            input.Value = "8";

            input.Definition = new NumberDefinition("k", 0, 5);
            Assert.AreEqual("8", input.Value);
            Assert.AreEqual(8m, numeric.Value);
            Assert.IsNotNull(input.Error);

            input.Value = "3";
            Assert.AreEqual(5m, numeric.Maximum);
            Assert.IsNull(input.Error);
        }

        [TestMethod]
        public void 変更通知の中で差し替えた定義で検査する()
        {
            var input = SettingInput.Create(new NumberDefinition("k", 0, 10));
            input.ValueChanged += (sender, e) => input.Definition = new NumberDefinition("k", 0, 5);

            Type((NumericUpDown)input.Control, "8");

            Assert.IsNotNull(input.Error);
        }

        [TestMethod]
        public void 別の項目の定義への差し替えを拒否する()
        {
            var input = SettingInput.Create(new FlagDefinition("k"));

            AssertArgumentError(() => input.Definition = new FlagDefinition("other"));
            AssertArgumentError(() => input.Definition = new TextDefinition("k"));
            AssertArgumentError(() => input.Definition = null);
        }

        [TestMethod]
        public void 改行を含む値を拒否する()
        {
            var input = SettingInput.Create(new TextDefinition("k"));

            AssertArgumentError(() => input.Value = "a\nb");
        }

        // 内部の TextBox を書き換えると、キー入力と同じく未確定の入力として扱われる。
        private static void Type(NumericUpDown numeric, string text)
        {
            numeric.Controls.OfType<TextBox>().Single().Text = text;
        }

        private static void AssertKept(SettingDefinition definition, string value)
        {
            var input = SettingInput.Create(definition);
            Assert.IsNull(input.Error);

            input.Value = value;

            Assert.AreEqual(value, input.Value);
            Assert.IsNotNull(input.Error);
        }

        private static void AssertChanges(SettingInput input, string expected, Action action)
        {
            int changes = 0;
            EventHandler handler = (sender, e) => changes++;
            input.ValueChanged += handler;
            action();
            Assert.AreEqual(expected, input.Value);
            Assert.AreEqual(1, changes);
            input.ValueChanged -= handler;
        }

        private static void AssertArgumentError(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException)
            {
                return;
            }
            Assert.Fail("ArgumentException が発生しませんでした。");
        }
    }
}
