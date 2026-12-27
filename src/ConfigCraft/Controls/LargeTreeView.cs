using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 項目が何十万件あっても使える、階層の一覧。TreeView は項目ごとにウィンドウ側にも登録するため、件数に応じて遅くなります。
    /// ここでは見えている行だけを描きます。
    /// </summary>
    public sealed class LargeTreeView : Control
    {
        private const int WS_EX_CLIENTEDGE = 0x00000200;

        private const int Indent = 16;
        private const int TextMargin = 3;

        // 続けて押した文字を、1つの検索する文字列と見なす間隔（ミリ秒）。
        private const int SearchInterval = 1000;

        private readonly VScrollBar _verticalScrollBar = new VScrollBar { Dock = DockStyle.Right, Visible = false };
        private readonly HScrollBar _horizontalScrollBar = new HScrollBar { Dock = DockStyle.Bottom, Visible = false };
        private readonly List<LargeTreeNode> _nodes = new List<LargeTreeNode>();

        // 上の階層が開いていて、一覧に並ぶ項目。
        private readonly List<LargeTreeNode> _rows = new List<LargeTreeNode>();

        private bool _areRowsValid = true;
        private int _updateCount;
        private LargeTreeNode _selectedNode;

        // 描いた行の中で、最も長いものの幅。
        private int _contentWidth;

        private string _searchText = string.Empty;
        private int _searchTime;

        public LargeTreeView()
        {
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.ResizeRedraw | ControlStyles.Selectable,
                true);
            BackColor = SystemColors.Window;
            ForeColor = SystemColors.WindowText;
            TabStop = true;
            AccessibleRole = AccessibleRole.Outline;
            Nodes = _nodes.AsReadOnly();
            TextSelector = n => Convert.ToString(n.Tag);
            ColorSelector = n => ForeColor;
            _verticalScrollBar.ValueChanged += (sender, e) => Invalidate();
            _horizontalScrollBar.ValueChanged += (sender, e) => Invalidate();
            Controls.Add(_verticalScrollBar);
            Controls.Add(_horizontalScrollBar);
        }

        /// <summary>選んだ項目が変わった時に発生します。</summary>
        public event EventHandler AfterSelect;

        /// <summary>
        /// チェックボックスを操作した時に発生します。チェックの状態は変えないため、受け取った側で変えてください。
        /// </summary>
        public event EventHandler<LargeTreeNodeEventArgs> CheckBoxClick;

        /// <summary>最上位の項目。</summary>
        [Browsable(false)]
        public ReadOnlyCollection<LargeTreeNode> Nodes { get; private set; }

        /// <summary>項目に表示する文字を返す関数。結果が変わる時は <see cref="Control.Invalidate()"/> を呼び出してください。</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<LargeTreeNode, string> TextSelector { get; set; }

        /// <summary>項目の文字の色を返す関数。</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<LargeTreeNode, Color> ColorSelector { get; set; }

        /// <summary>選んでいる項目。なければ null。閉じている階層の項目を選ぶと、見えるように開きます。</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public LargeTreeNode SelectedNode
        {
            get { return _selectedNode; }
            set
            {
                if (value != null)
                {
                    for (LargeTreeNode node = value.Parent; node != null; node = node.Parent)
                    {
                        node.IsExpanded = true;
                    }
                }
                if (_selectedNode != value)
                {
                    _selectedNode = value;
                    Invalidate();
                    if (AfterSelect != null)
                    {
                        AfterSelect(this, EventArgs.Empty);
                    }
                    NotifyAccessibleFocus();
                }
                if (_selectedNode != null)
                {
                    EnsureVisible(_selectedNode);
                }
            }
        }

        /// <summary>一覧に並んでいる項目。閉じている階層の項目は含みません。</summary>
        internal IList<LargeTreeNode> Rows
        {
            get
            {
                EnsureRows();
                return _rows;
            }
        }

        /// <summary>一番上に見えている行の番号。</summary>
        internal int TopRow
        {
            get { return _verticalScrollBar.Visible ? _verticalScrollBar.Value : 0; }
        }

        // ほかの入力欄と同じ、くぼんだ枠を付ける。
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= WS_EX_CLIENTEDGE;
                return parameters;
            }
        }

        protected override Size DefaultSize
        {
            get { return new Size(200, 200); }
        }

        // スクロールバーの幅は Windows の設定に従うため、画面の拡大縮小を重ねて適用しない。
        protected override bool ScaleChildren
        {
            get { return false; }
        }

        private int RowHeight
        {
            get { return Math.Max(Font.Height + 4, 18); }
        }

        /// <summary>スクロールバーを除いた、項目を描く領域の大きさ。</summary>
        private Size ViewSize
        {
            get
            {
                return new Size(
                    Math.Max(0, ClientSize.Width - (_verticalScrollBar.Visible ? _verticalScrollBar.Width : 0)),
                    Math.Max(0, ClientSize.Height - (_horizontalScrollBar.Visible ? _horizontalScrollBar.Height : 0)));
            }
        }

        private int VisibleRowCount
        {
            get { return Math.Max(1, ViewSize.Height / RowHeight); }
        }

        /// <summary>最上位の末尾に加えます。</summary>
        public LargeTreeNode Add(object tag)
        {
            var node = new LargeTreeNode(this, null, _nodes.Count, tag);
            _nodes.Add(node);
            InvalidateRows();
            return node;
        }

        /// <summary>すべての項目を取り除きます。選んでいる項目もなくなりますが、<see cref="AfterSelect"/> は発生させません。</summary>
        public void Clear()
        {
            _nodes.Clear();
            _selectedNode = null;
            _contentWidth = 0;
            InvalidateRows();
        }

        /// <summary><see cref="EndUpdate"/> を呼び出すまで、表示を更新しません。</summary>
        public void BeginUpdate()
        {
            _updateCount++;
        }

        public void EndUpdate()
        {
            _updateCount--;
            InvalidateRows();
        }

        /// <summary>すべての項目を、開閉の状態によらず上から順に返します。</summary>
        public IEnumerable<LargeTreeNode> GetAllNodes()
        {
            return _nodes.SelectMany(n => n.GetSelfAndDescendants());
        }

        /// <summary>項目が見えるように、縦にスクロールします。</summary>
        public void EnsureVisible(LargeTreeNode node)
        {
            EnsureRows();
            if (node.Row < 0)
            {
                return;
            }
            if (node.Row < TopRow)
            {
                ScrollTo(node.Row);
            }
            else if (node.Row >= TopRow + VisibleRowCount)
            {
                ScrollTo(node.Row - VisibleRowCount + 1);
            }
        }

        /// <summary>項目の文字が変わった時に、横に動かせる範囲を求め直して、表示を更新します。</summary>
        public void RefreshTexts()
        {
            EnsureRows();
            // 短くなった時に、右へスクロールしたままで見えなくならないように、見えている行だけで測り直す。
            _contentWidth = 0;
            for (int row = TopRow; row < _rows.Count && row <= TopRow + VisibleRowCount; row++)
            {
                _contentWidth = Math.Max(
                    _contentWidth, GetRowWidth(_rows[row], MeasureText(_rows[row].Text).Width));
            }
            UpdateScrollBars();
        }

        /// <summary>並ぶ行が変わったことを記録し、表示を更新します。</summary>
        internal void InvalidateRows()
        {
            _areRowsValid = false;
            if (_updateCount == 0)
            {
                Invalidate();
                if (IsHandleCreated)
                {
                    UpdateScrollBars();
                }
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateScrollBars();
            if (_selectedNode != null)
            {
                EnsureVisible(_selectedNode);
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateScrollBars();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            UpdateScrollBars();
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
            NotifyAccessibleFocus();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            EnsureRows();
            Size view = ViewSize;
            int rowHeight = RowHeight;
            int contentWidth = _contentWidth;
            for (int row = TopRow; row < _rows.Count; row++)
            {
                var bounds = new Rectangle(0, (row - TopRow) * rowHeight, view.Width, rowHeight);
                if (bounds.Top >= view.Height)
                {
                    break;
                }
                contentWidth = Math.Max(contentWidth, DrawRow(e.Graphics, _rows[row], bounds));
            }
            if (contentWidth > _contentWidth)
            {
                // 描いて初めて分かる長い行に合わせて、横のスクロールバーを後で表示する。
                _contentWidth = contentWidth;
                if (contentWidth > view.Width && IsHandleCreated)
                {
                    BeginInvoke(new Action(UpdateScrollBars));
                }
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Up:
                case Keys.Down:
                case Keys.Left:
                case Keys.Right:
                case Keys.Home:
                case Keys.End:
                case Keys.PageUp:
                case Keys.PageDown:
                    return true;
                default:
                    return base.IsInputKey(keyData);
            }
        }

        /// <summary>
        /// 文字のキーをすべて受け取ります。受け取らないと、Alt キーを押していなくても、
        /// 「削除(&amp;D)」のようなボタンのアクセスキーとして使われます。
        /// </summary>
        protected override bool IsInputChar(char charCode)
        {
            return true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.Modifiers != Keys.None || Rows.Count == 0)
            {
                return;
            }
            int row = _selectedNode == null ? -1 : _selectedNode.Row;
            e.Handled = true;
            switch (e.KeyCode)
            {
                case Keys.Up:
                    SelectRow(row - 1);
                    break;
                case Keys.Down:
                    SelectRow(row + 1);
                    break;
                case Keys.Home:
                    SelectRow(0);
                    break;
                case Keys.End:
                    SelectRow(_rows.Count - 1);
                    break;
                case Keys.PageUp:
                    SelectRow(row - VisibleRowCount);
                    break;
                case Keys.PageDown:
                    SelectRow(row + VisibleRowCount);
                    break;
                case Keys.Left:
                    CollapseOrSelectParent();
                    break;
                case Keys.Right:
                    ExpandOrSelectChild();
                    break;
                case Keys.Space:
                    if (_selectedNode != null)
                    {
                        ClickCheckBox(_selectedNode);
                    }
                    break;
                default:
                    e.Handled = false;
                    break;
            }
        }

        /// <summary>入力した文字で始まる項目を、選んでいる項目の後ろから探して選びます。</summary>
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (e.Handled || char.IsControl(e.KeyChar) || (e.KeyChar == ' ' && _searchText.Length == 0))
            {
                return;
            }
            e.Handled = true;
            int now = Environment.TickCount;
            bool continues = unchecked(now - _searchTime) < SearchInterval;
            _searchText = (continues ? _searchText : string.Empty) + e.KeyChar;
            _searchTime = now;

            IList<LargeTreeNode> rows = Rows;
            int start = _selectedNode == null ? 0 : _selectedNode.Row + (_searchText.Length == 1 ? 1 : 0);
            for (int i = 0; i < rows.Count; i++)
            {
                int row = (start + i) % rows.Count;
                if (rows[row].Text.StartsWith(_searchText, StringComparison.CurrentCultureIgnoreCase))
                {
                    SelectRow(row);
                    return;
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
            LargeTreeNode node = GetNodeAt(e.Location);
            if (e.Button != MouseButtons.Left || node == null)
            {
                return;
            }
            if (node.CanExpand && GetGlyphBounds(node).Contains(e.Location))
            {
                ToggleExpanded(node);
            }
            else if (node.IsChecked != null && GetCheckBoxBounds(node).Contains(e.Location))
            {
                ClickCheckBox(node);
            }
            else
            {
                SelectedNode = node;
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            LargeTreeNode node = GetNodeAt(e.Location);
            if (e.Button == MouseButtons.Left && node != null && node.CanExpand
                && e.X >= GetTextLeft(node) && node == _selectedNode)
            {
                ToggleExpanded(node);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int lines = SystemInformation.MouseWheelScrollLines;
            ScrollTo(TopRow - Math.Sign(e.Delta) * (lines < 0 ? VisibleRowCount : lines));
            var handled = e as HandledMouseEventArgs;
            if (handled != null)
            {
                handled.Handled = true;
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new TreeAccessibleObject(this);
        }

        /// <summary>項目を表示している領域を返します。見えていなければ空の領域を返します。</summary>
        internal Rectangle GetRowBounds(LargeTreeNode node)
        {
            EnsureRows();
            int row = node.Row - TopRow;
            Size view = ViewSize;
            return node.Row < 0 || row < 0 || row * RowHeight >= view.Height
                ? Rectangle.Empty
                : new Rectangle(0, row * RowHeight, view.Width, RowHeight);
        }

        internal Rectangle GetGlyphBounds(LargeTreeNode node)
        {
            Rectangle row = GetRowBounds(node);
            return row.IsEmpty ? row : new Rectangle(GetLeft(node), row.Top, Indent, row.Height);
        }

        internal Rectangle GetCheckBoxBounds(LargeTreeNode node)
        {
            Rectangle row = GetRowBounds(node);
            return row.IsEmpty || node.IsChecked == null
                ? Rectangle.Empty
                : new Rectangle(GetLeft(node) + Indent, row.Top, GetTextLeft(node) - GetLeft(node) - Indent, row.Height);
        }

        private int GetLeft(LargeTreeNode node)
        {
            return node.Level * Indent - (_horizontalScrollBar.Visible ? _horizontalScrollBar.Value : 0);
        }

        private int GetTextLeft(LargeTreeNode node)
        {
            return GetLeft(node) + Indent + (node.IsChecked == null ? 0 : GetCheckBoxSize().Width + TextMargin);
        }

        private Size GetCheckBoxSize()
        {
            // 描く時と同じ大きさを、描いていない時にも使えるように、文字の高さから決める。
            int size = Math.Max(13, Font.Height - 1);
            return new Size(size, size);
        }

        private LargeTreeNode GetNodeAt(Point location)
        {
            EnsureRows();
            int row = TopRow + location.Y / RowHeight;
            return location.Y >= 0 && location.Y < ViewSize.Height && row < _rows.Count ? _rows[row] : null;
        }

        /// <returns>横にスクロールしていない時の、行の右端の位置。</returns>
        private int DrawRow(Graphics graphics, LargeTreeNode node, Rectangle bounds)
        {
            string text = node.Text;
            Size textSize = MeasureText(text);
            int textLeft = GetTextLeft(node);
            var textBounds = new Rectangle(textLeft, bounds.Top, textSize.Width + TextMargin * 2, bounds.Height);
            Color color = ColorSelector(node);
            if (node == _selectedNode)
            {
                graphics.FillRectangle(Focused ? SystemBrushes.Highlight : SystemBrushes.Control, textBounds);
                color = Focused ? SystemColors.HighlightText : color;
                if (Focused && ShowFocusCues)
                {
                    ControlPaint.DrawFocusRectangle(graphics, textBounds);
                }
            }
            if (node.CanExpand)
            {
                DrawGlyph(graphics, GetGlyphBounds(node), node.IsExpanded);
            }
            if (node.IsChecked != null)
            {
                DrawCheckBox(graphics, GetCheckBoxBounds(node), node.IsChecked.Value);
            }
            textBounds.X += TextMargin;
            TextRenderer.DrawText(graphics, text, Font, textBounds, color, GetTextFlags());
            return GetRowWidth(node, textSize.Width);
        }

        private Size MeasureText(string text)
        {
            return TextRenderer.MeasureText(text, Font, Size.Empty, GetTextFlags());
        }

        /// <summary>横にスクロールしていない時の、行の右端の位置を返します。</summary>
        private int GetRowWidth(LargeTreeNode node, int textWidth)
        {
            int offset = _horizontalScrollBar.Visible ? _horizontalScrollBar.Value : 0;
            return GetTextLeft(node) + offset + textWidth + TextMargin * 3;
        }

        private static TextFormatFlags GetTextFlags()
        {
            return TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPadding;
        }

        private void DrawGlyph(Graphics graphics, Rectangle bounds, bool isExpanded)
        {
            int x = bounds.Left + bounds.Width / 2;
            int y = bounds.Top + bounds.Height / 2;
            Point[] points = isExpanded
                ? new[] { new Point(x - 4, y - 2), new Point(x + 5, y - 2), new Point(x, y + 3) }
                : new[] { new Point(x - 2, y - 5), new Point(x + 3, y), new Point(x - 2, y + 5) };
            using (var brush = new SolidBrush(ForeColor))
            {
                graphics.FillPolygon(brush, points);
            }
        }

        private void DrawCheckBox(Graphics graphics, Rectangle bounds, bool isChecked)
        {
            Size size = GetCheckBoxSize();
            var box = new Rectangle(bounds.Left, bounds.Top + (bounds.Height - size.Height) / 2, size.Width, size.Height);
            VisualStyleElement element = isChecked
                ? VisualStyleElement.Button.CheckBox.CheckedNormal
                : VisualStyleElement.Button.CheckBox.UncheckedNormal;
            if (Application.RenderWithVisualStyles && VisualStyleRenderer.IsElementDefined(element))
            {
                new VisualStyleRenderer(element).DrawBackground(graphics, box);
            }
            else
            {
                ControlPaint.DrawCheckBox(graphics, box, isChecked ? ButtonState.Checked : ButtonState.Normal);
            }
        }

        private void EnsureRows()
        {
            if (_areRowsValid)
            {
                return;
            }
            _areRowsValid = true;
            foreach (LargeTreeNode node in _rows)
            {
                node.Row = -1;
            }
            _rows.Clear();
            var remaining = new Stack<LargeTreeNode>(Enumerable.Reverse(_nodes));
            while (remaining.Count > 0)
            {
                LargeTreeNode node = remaining.Pop();
                node.Row = _rows.Count;
                _rows.Add(node);
                if (node.IsExpanded && node.CanExpand)
                {
                    for (int i = node.Nodes.Count - 1; i >= 0; i--)
                    {
                        remaining.Push(node.Nodes[i]);
                    }
                }
            }
        }

        private void UpdateScrollBars()
        {
            EnsureRows();
            bool showsSelectedNode = _selectedNode != null && !GetRowBounds(_selectedNode).IsEmpty;
            // 片方のスクロールバーで狭くなり、もう片方も必要になることがある。
            bool needsHorizontal = _contentWidth > ClientSize.Width;
            int height = ClientSize.Height - (needsHorizontal ? _horizontalScrollBar.Height : 0);
            bool needsVertical = _rows.Count * (long)RowHeight > height;
            needsHorizontal = _contentWidth > ClientSize.Width - (needsVertical ? _verticalScrollBar.Width : 0);
            _horizontalScrollBar.Visible = needsHorizontal;
            _verticalScrollBar.Visible = needsVertical;
            if (needsHorizontal)
            {
                SetRange(_horizontalScrollBar, _contentWidth, ViewSize.Width);
                _horizontalScrollBar.SmallChange = Indent;
            }
            if (needsVertical)
            {
                SetRange(_verticalScrollBar, _rows.Count, VisibleRowCount);
            }
            if (showsSelectedNode)
            {
                // 横のスクロールバーが後から現れても、見えていた項目を隠さない。
                EnsureVisible(_selectedNode);
            }
            Invalidate();
        }

        private static void SetRange(ScrollBar scrollBar, int length, int page)
        {
            page = Math.Max(1, page);
            int maximumValue = Math.Max(0, length - page);
            if (scrollBar.Value > maximumValue)
            {
                scrollBar.Value = maximumValue;
            }
            scrollBar.Maximum = Math.Max(0, length - 1);
            scrollBar.LargeChange = page;
        }

        private void ScrollTo(int row)
        {
            EnsureRows();
            if (_verticalScrollBar.Visible)
            {
                _verticalScrollBar.Value = Math.Max(0, Math.Min(_rows.Count - VisibleRowCount, row));
            }
        }

        private void SelectRow(int row)
        {
            SelectedNode = _rows[Math.Max(0, Math.Min(_rows.Count - 1, row))];
        }

        private void CollapseOrSelectParent()
        {
            if (_selectedNode == null)
            {
                return;
            }
            if (_selectedNode.CanExpand && _selectedNode.IsExpanded)
            {
                ToggleExpanded(_selectedNode);
            }
            else if (_selectedNode.Parent != null)
            {
                SelectedNode = _selectedNode.Parent;
            }
        }

        private void ExpandOrSelectChild()
        {
            if (_selectedNode == null || !_selectedNode.CanExpand)
            {
                return;
            }
            if (_selectedNode.IsExpanded)
            {
                SelectedNode = _selectedNode.Nodes[0];
            }
            else
            {
                ToggleExpanded(_selectedNode);
            }
        }

        private void ToggleExpanded(LargeTreeNode node)
        {
            node.IsExpanded = !node.IsExpanded;
            EnsureRows();
            if (_selectedNode != null && _selectedNode.Row < 0)
            {
                // 見えなくなった項目の代わりに、閉じた項目を選ぶ。
                SelectedNode = node;
            }
        }

        private void ClickCheckBox(LargeTreeNode node)
        {
            if (node.IsChecked != null && CheckBoxClick != null)
            {
                CheckBoxClick(this, new LargeTreeNodeEventArgs(node));
            }
        }

        private void NotifyAccessibleFocus()
        {
            if (IsHandleCreated && Focused && _selectedNode != null && Rows.Count > 0 && _selectedNode.Row >= 0)
            {
                AccessibilityNotifyClients(AccessibleEvents.Focus, _selectedNode.Row);
                AccessibilityNotifyClients(AccessibleEvents.Selection, _selectedNode.Row);
            }
        }

        /// <summary>画面読み上げなどに、並んでいる項目を伝えます。</summary>
        private sealed class TreeAccessibleObject : ControlAccessibleObject
        {
            private readonly LargeTreeView _view;

            public TreeAccessibleObject(LargeTreeView view)
                : base(view)
            {
                _view = view;
            }

            public override int GetChildCount()
            {
                return _view.Rows.Count;
            }

            public override AccessibleObject GetChild(int index)
            {
                return index >= 0 && index < _view.Rows.Count
                    ? new NodeAccessibleObject(this, _view.Rows[index])
                    : null;
            }

            public override AccessibleObject GetSelected()
            {
                return _view.SelectedNode == null ? null : new NodeAccessibleObject(this, _view.SelectedNode);
            }

            public override AccessibleObject GetFocused()
            {
                return _view.Focused ? GetSelected() : null;
            }

            public override AccessibleObject HitTest(int x, int y)
            {
                LargeTreeNode node = _view.GetNodeAt(_view.PointToClient(new Point(x, y)));
                return node == null ? this : (AccessibleObject)new NodeAccessibleObject(this, node);
            }
        }

        private sealed class NodeAccessibleObject : AccessibleObject
        {
            private readonly TreeAccessibleObject _parent;
            private readonly LargeTreeNode _node;

            public NodeAccessibleObject(TreeAccessibleObject parent, LargeTreeNode node)
            {
                _parent = parent;
                _node = node;
            }

            public override string Name
            {
                get { return _node.Text; }
            }

            public override string Value
            {
                get { return _node.Level.ToString(); }
            }

            public override AccessibleObject Parent
            {
                get { return _parent; }
            }

            public override AccessibleRole Role
            {
                get { return _node.IsChecked == null ? AccessibleRole.OutlineItem : AccessibleRole.CheckButton; }
            }

            public override Rectangle Bounds
            {
                get
                {
                    Rectangle bounds = _node.View.GetRowBounds(_node);
                    return bounds.IsEmpty ? bounds : _node.View.RectangleToScreen(bounds);
                }
            }

            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates state = AccessibleStates.Selectable | AccessibleStates.Focusable;
                    if (_node.IsChecked == true)
                    {
                        state |= AccessibleStates.Checked;
                    }
                    if (_node.CanExpand)
                    {
                        state |= _node.IsExpanded ? AccessibleStates.Expanded : AccessibleStates.Collapsed;
                    }
                    if (_node == _node.View.SelectedNode)
                    {
                        state |= AccessibleStates.Selected;
                        state |= _node.View.Focused ? AccessibleStates.Focused : AccessibleStates.None;
                    }
                    if (_node.View.GetRowBounds(_node).IsEmpty)
                    {
                        state |= AccessibleStates.Offscreen;
                    }
                    return state;
                }
            }

            public override string DefaultAction
            {
                get { return _node.IsChecked == null ? "選択" : "切り替え"; }
            }

            public override void DoDefaultAction()
            {
                if (_node.IsChecked == null)
                {
                    _node.View.SelectedNode = _node;
                }
                else
                {
                    _node.View.ClickCheckBox(_node);
                }
            }

            public override void Select(AccessibleSelection flags)
            {
                if ((flags & AccessibleSelection.TakeFocus) != 0)
                {
                    _node.View.Focus();
                }
                if ((flags & (AccessibleSelection.TakeSelection | AccessibleSelection.TakeFocus)) != 0)
                {
                    _node.View.SelectedNode = _node;
                }
            }
        }
    }

    /// <summary><see cref="LargeTreeView"/> の項目についてのイベントの内容。</summary>
    public sealed class LargeTreeNodeEventArgs : EventArgs
    {
        internal LargeTreeNodeEventArgs(LargeTreeNode node)
        {
            Node = node;
        }

        public LargeTreeNode Node { get; private set; }
    }
}
