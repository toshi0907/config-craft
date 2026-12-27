using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ConfigCraft.Controls
{
    /// <summary><see cref="LargeTreeView"/> の項目。文字は、表示する時に <see cref="LargeTreeView.TextSelector"/> で求めます。</summary>
    public sealed class LargeTreeNode
    {
        private readonly List<LargeTreeNode> _nodes = new List<LargeTreeNode>();
        private bool _isExpanded = true;
        private bool? _isChecked;
        private bool _hidesNodes;

        internal LargeTreeNode(LargeTreeView view, LargeTreeNode parent, int index, object tag)
        {
            View = view;
            Parent = parent;
            Index = index;
            Level = parent == null ? 0 : parent.Level + 1;
            Tag = tag;
            Nodes = _nodes.AsReadOnly();
            Row = -1;
        }

        public LargeTreeView View { get; private set; }

        /// <summary>1つ上の階層の項目。最上位なら null。</summary>
        public LargeTreeNode Parent { get; private set; }

        /// <summary>同じ階層の中の順序。</summary>
        public int Index { get; private set; }

        /// <summary>階層の深さ。最上位なら 0。</summary>
        public int Level { get; private set; }

        /// <summary>項目が表すもの。</summary>
        public object Tag { get; private set; }

        /// <summary>1つ下の階層の項目。</summary>
        public ReadOnlyCollection<LargeTreeNode> Nodes { get; private set; }

        public string Text
        {
            get { return View.TextSelector(this); }
        }

        public LargeTreeNode PrevNode
        {
            get { return Index == 0 ? null : Siblings[Index - 1]; }
        }

        public LargeTreeNode NextNode
        {
            get { return Index + 1 == Siblings.Count ? null : Siblings[Index + 1]; }
        }

        /// <summary>下の階層を開いているかどうか。最初は開いています。</summary>
        public bool IsExpanded
        {
            get { return _isExpanded; }
            set
            {
                if (_isExpanded != value)
                {
                    _isExpanded = value;
                    View.InvalidateRows();
                }
            }
        }

        /// <summary>チェックが付いているかどうか。チェックボックスを表示しないなら null。</summary>
        public bool? IsChecked
        {
            get { return _isChecked; }
            set
            {
                if (_isChecked != value)
                {
                    _isChecked = value;
                    View.Invalidate();
                }
            }
        }

        /// <summary>下の階層を、開閉の状態によらず隠すかどうか。</summary>
        public bool HidesNodes
        {
            get { return _hidesNodes; }
            set
            {
                if (_hidesNodes != value)
                {
                    _hidesNodes = value;
                    View.InvalidateRows();
                }
            }
        }

        /// <summary>開閉できるかどうか。</summary>
        internal bool CanExpand
        {
            get { return _nodes.Count > 0 && !_hidesNodes; }
        }

        /// <summary>一覧の中の行の番号。上の階層が閉じていて表示されなければ -1。</summary>
        internal int Row { get; set; }

        private IList<LargeTreeNode> Siblings
        {
            get { return Parent == null ? (IList<LargeTreeNode>)View.Nodes : Parent.Nodes; }
        }

        /// <summary>1つ下の階層の末尾に加えます。</summary>
        public LargeTreeNode Add(object tag)
        {
            var node = new LargeTreeNode(View, this, _nodes.Count, tag);
            _nodes.Add(node);
            View.InvalidateRows();
            return node;
        }

        /// <summary>自身と、すべての下の階層の項目を、上から順に返します。</summary>
        public IEnumerable<LargeTreeNode> GetSelfAndDescendants()
        {
            // 階層の数に上限がないため、再帰呼び出しは使わない。
            var remaining = new Stack<LargeTreeNode>();
            remaining.Push(this);
            while (remaining.Count > 0)
            {
                LargeTreeNode node = remaining.Pop();
                yield return node;
                for (int i = node._nodes.Count - 1; i >= 0; i--)
                {
                    remaining.Push(node._nodes[i]);
                }
            }
        }
    }
}
