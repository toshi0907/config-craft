using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 選択肢が何十万件あっても、表示に時間がかからない ComboBox。
    /// 選択肢が多い時は、選んだものだけを加えておき、一覧を開くかキーで選ぼうとした時に残りを加えます。
    /// </summary>
    public sealed class LargeComboBox : ComboBox
    {
        // 選択肢がこの数までなら、最初からすべて加える。
        private const int MaxImmediateChoices = 1000;

        private IList<object> _choices = new object[0];

        // まだ加えていない選択肢があれば true。
        private bool _isPartial;

        // 選択を変えずに選択肢を入れ替えている間は true。
        private bool _replacing;

        /// <summary>
        /// 選択肢を置き換えて、1つを選びます。ユーザーが操作するまでは、
        /// 一部だけが <see cref="ComboBox.Items"/> に入っていることがあります。
        /// </summary>
        /// <param name="choices">選択肢。後で使うため、渡した後は変更しないでください。</param>
        /// <param name="selected">選ぶもの。選択肢に含まれるか、null。</param>
        public void SetChoices(IList<object> choices, object selected)
        {
            _choices = choices;
            BeginUpdate();
            Items.Clear();
            _isPartial = choices.Count > MaxImmediateChoices;
            if (!_isPartial)
            {
                AddItems(choices);
            }
            SelectChoice(selected);
            EndUpdate();
        }

        /// <summary>選択肢の1つを選びます。</summary>
        /// <param name="choice">選択肢に含まれるか、null。</param>
        public void SelectChoice(object choice)
        {
            if (_isPartial && choice != SelectedItem)
            {
                Items.Clear();
                if (choice != null)
                {
                    Items.Add(choice);
                }
            }
            SelectedItem = choice;
        }

        protected override void OnDropDown(EventArgs e)
        {
            AddRemainingChoices();
            base.OnDropDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Tab)
            {
                AddRemainingChoices();
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            AddRemainingChoices();
            base.OnMouseWheel(e);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            if (!_replacing)
            {
                base.OnSelectedIndexChanged(e);
            }
        }

        protected override void OnSelectedItemChanged(EventArgs e)
        {
            if (!_replacing)
            {
                base.OnSelectedItemChanged(e);
            }
        }

        /// <summary>まだ加えていない選択肢があれば、選択を変えずにすべて加えます。</summary>
        private void AddRemainingChoices()
        {
            if (!_isPartial)
            {
                return;
            }
            _isPartial = false;
            object selected = SelectedItem;
            _replacing = true;
            BeginUpdate();
            try
            {
                Items.Clear();
                AddItems(_choices);
                SelectedItem = selected;
            }
            finally
            {
                EndUpdate();
                _replacing = false;
            }
        }

        private void AddItems(IList<object> choices)
        {
            var items = new object[choices.Count];
            choices.CopyTo(items, 0);
            Items.AddRange(items);
        }
    }
}
