using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using ConfigCraft.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    /// <summary>項目が多い時に使う、一覧と選択の欄を確かめます。</summary>
    [TestClass]
    public class LargeControlTests
    {
        [TestMethod]
        public void 一覧をキーで選んで開閉できる()
        {
            using (LargeTreeView tree = CreateTree(3, 2))
            {
                int count = 0;
                tree.AfterSelect += (sender, e) => count++;
                Press(tree, Keys.Down);
                Assert.AreEqual("0", tree.SelectedNode.Text);
                Press(tree, Keys.Right);
                Assert.AreEqual("0-0", tree.SelectedNode.Text);
                Press(tree, Keys.Left);
                Press(tree, Keys.Left);
                Assert.IsFalse(tree.Nodes[0].IsExpanded);
                Press(tree, Keys.Down);
                Assert.AreEqual("1", tree.SelectedNode.Text);
                Press(tree, Keys.End);
                Assert.AreEqual("2-1", tree.SelectedNode.Text);
                Press(tree, Keys.Home);
                Assert.AreEqual("0", tree.SelectedNode.Text);
                Assert.AreEqual(6, count);

                // 閉じている階層の項目を選ぶと、見えるように開く。
                tree.SelectedNode = tree.Nodes[0].Nodes[1];
                Assert.IsTrue(tree.Nodes[0].IsExpanded);
            }
        }

        [TestMethod]
        public void 階層を閉じて見えなくなった項目の代わりに閉じた項目を選ぶ()
        {
            using (LargeTreeView tree = CreateTree(3, 2))
            {
                tree.SelectedNode = tree.Nodes[1].Nodes[1];
                Rectangle glyph = (Rectangle)Invoke(tree, "GetGlyphBounds", tree.Nodes[1]);
                Invoke(tree, "OnMouseDown", new MouseEventArgs(
                    MouseButtons.Left, 1, glyph.Left + glyph.Width / 2, glyph.Top + glyph.Height / 2, 0));
                Assert.IsFalse(tree.Nodes[1].IsExpanded);
                Assert.AreSame(tree.Nodes[1], tree.SelectedNode);
            }
        }

        [TestMethod]
        public void 一覧で文字のキーを押すとその文字で始まる項目を選ぶ()
        {
            using (LargeTreeView tree = CreateTree(100, 1))
            {
                // Alt キーを押していないのに、ボタンのアクセスキーとして使われないようにする。
                Assert.AreEqual(true, Invoke(tree, "IsInputChar", 'D'));
                Invoke(tree, "OnKeyPress", new KeyPressEventArgs('4'));
                Assert.AreEqual("4", tree.SelectedNode.Text);
                Invoke(tree, "OnKeyPress", new KeyPressEventArgs('2'));
                Assert.AreEqual("42", tree.SelectedNode.Text);
            }
        }

        [TestMethod]
        public void 一覧の項目が多くても最後の項目まで見える()
        {
            using (LargeTreeView tree = CreateTree(100000, 1))
            {
                tree.CreateControl();
                Press(tree, Keys.End);
                Assert.AreEqual("99999-0", tree.SelectedNode.Text);
                Rectangle bounds = (Rectangle)Invoke(tree, "GetRowBounds", tree.SelectedNode);
                Assert.IsFalse(bounds.IsEmpty);
                Assert.IsTrue(bounds.Bottom <= tree.ClientSize.Height);
                Assert.AreSame(tree.Nodes[99999], tree.Nodes[99998].NextNode);
                Assert.IsNull(tree.Nodes[99999].NextNode);
            }
        }

        [TestMethod]
        public void 右へスクロールした後で文字が短くなっても見える()
        {
            using (var tree = new LargeTreeView { Size = new Size(200, 200) })
            {
                string text = new string('a', 200);
                tree.TextSelector = n => text;
                tree.Add("item");
                tree.CreateControl();
                tree.RefreshTexts();
                HScrollBar scrollBar = tree.Controls.OfType<HScrollBar>().Single();
                Assert.IsTrue(scrollBar.Visible);
                scrollBar.Value = scrollBar.Maximum - scrollBar.LargeChange + 1;
                Assert.IsTrue(scrollBar.Value > 200);

                text = "a";
                tree.RefreshTexts();
                Assert.IsFalse(scrollBar.Visible);
                Rectangle glyph = (Rectangle)Invoke(tree, "GetGlyphBounds", tree.Nodes[0]);
                Assert.AreEqual(0, glyph.Left);
            }
        }

        [TestMethod]
        public void 選択肢が多い時は操作するまで選んだものだけを加える()
        {
            using (var comboBox = new LargeComboBox { DropDownStyle = ComboBoxStyle.DropDownList })
            {
                object[] choices = Enumerable.Range(0, 5000).Select(i => (object)("c" + i)).ToArray();
                Assert.AreNotEqual(IntPtr.Zero, comboBox.Handle);
                comboBox.SetChoices(choices, choices[10]);
                Assert.AreEqual(1, comboBox.Items.Count);
                Assert.AreSame(choices[10], comboBox.SelectedItem);
                comboBox.SelectChoice(choices[20]);
                Assert.AreSame(choices[20], comboBox.SelectedItem);
                comboBox.SelectChoice(null);
                Assert.IsNull(comboBox.SelectedItem);
                comboBox.SelectChoice(choices[30]);

                // 残りを加えても、選択は変わったことにならない。
                int count = 0;
                comboBox.SelectedIndexChanged += (sender, e) => count++;
                Invoke(comboBox, "OnDropDown", EventArgs.Empty);
                Assert.AreEqual(5000, comboBox.Items.Count);
                Assert.AreEqual(30, comboBox.SelectedIndex);
                Assert.AreEqual(0, count);
                comboBox.SelectedIndex = 31;
                Assert.AreEqual(1, count);
                Assert.AreSame(choices[31], comboBox.SelectedItem);
            }
        }

        [TestMethod]
        public void 選択肢が少ない時は最初からすべて加える()
        {
            using (var comboBox = new LargeComboBox { DropDownStyle = ComboBoxStyle.DropDownList })
            {
                comboBox.SetChoices(new object[] { "a", "b" }, "b");
                CollectionAssert.AreEqual(new[] { "a", "b" }, comboBox.Items);
                Assert.AreEqual(1, comboBox.SelectedIndex);
            }
        }

        /// <summary>最上位の項目「0」、「1」…の下に、「0-0」、「0-1」…を持つ一覧を作成します。</summary>
        private static LargeTreeView CreateTree(int count, int childCount)
        {
            var tree = new LargeTreeView { Size = new Size(200, 200) };
            tree.BeginUpdate();
            for (int i = 0; i < count; i++)
            {
                LargeTreeNode node = tree.Add(i.ToString());
                for (int j = 0; j < childCount; j++)
                {
                    node.Add(i + "-" + j);
                }
            }
            tree.EndUpdate();
            return tree;
        }

        private static void Press(Control control, Keys key)
        {
            Invoke(control, "OnKeyDown", new KeyEventArgs(key));
        }

        private static object Invoke(Control control, string method, object argument)
        {
            return control.GetType()
                .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { argument.GetType() }, null)
                .Invoke(control, new[] { argument });
        }
    }
}
