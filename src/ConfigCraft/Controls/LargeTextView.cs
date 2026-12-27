using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 何十万行あっても表示できる、読み取り専用の文章の欄。見えている行だけを描きます。
    /// マウスとキーで文字を選び、コピーできます。
    /// </summary>
    public sealed class LargeTextView : Control
    {
        private const int WS_EX_CLIENTEDGE = 0x00000200;

        private const int TextMargin = 3;

        private const TextFormatFlags TextFlags =
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

        private readonly VScrollBar _verticalScrollBar = new VScrollBar { Dock = DockStyle.Right, Enabled = false };
        private readonly HScrollBar _horizontalScrollBar = new HScrollBar { Dock = DockStyle.Bottom, Enabled = false };

        private string _text = string.Empty;

        // 各行の先頭の位置。空でも1行はある。
        private readonly List<int> _lineStarts = new List<int> { 0 };

        // 描いた行の中で、最も長いものの幅。
        private int _contentWidth;

        // 選んでいる範囲の、選び始めた位置と、今の位置（カーソル）。
        private int _anchor;
        private int _caret;

        public LargeTextView()
        {
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.ResizeRedraw | ControlStyles.Selectable,
                true);
            BackColor = SystemColors.Control;
            ForeColor = SystemColors.WindowText;
            Cursor = Cursors.IBeam;
            TabStop = true;
            AccessibleRole = AccessibleRole.Text;
            _verticalScrollBar.Cursor = _horizontalScrollBar.Cursor = Cursors.Default;
            _verticalScrollBar.ValueChanged += (sender, e) => Invalidate();
            _horizontalScrollBar.ValueChanged += (sender, e) => Invalidate();
            Controls.Add(_verticalScrollBar);
            Controls.Add(_horizontalScrollBar);

            var copyItem = new ToolStripMenuItem("コピー(&C)", null, (sender, e) => Copy());
            var selectAllItem = new ToolStripMenuItem("すべて選択(&A)", null, (sender, e) => SelectAll());
            ContextMenuStrip = new ContextMenuStrip { Cursor = Cursors.Default };
            ContextMenuStrip.Items.AddRange(new ToolStripItem[] { copyItem, selectAllItem });
            ContextMenuStrip.Opening += (sender, e) => copyItem.Enabled = _anchor != _caret;
        }

        /// <summary>選んでいる文字列。</summary>
        public string SelectedText
        {
            get
            {
                int start = Math.Min(_anchor, _caret);
                return _text.Substring(start, Math.Max(_anchor, _caret) - start);
            }
        }

        /// <summary>一番上に見えている行の番号。</summary>
        public int TopLine
        {
            get { return _verticalScrollBar.Value; }
            set { _verticalScrollBar.Value = Math.Max(0, Math.Min(LastTopLine, value)); }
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

        // スクロールバーの幅は Windows の設定に従うため、画面の拡大縮小を重ねて適用しない。
        protected override bool ScaleChildren
        {
            get { return false; }
        }

        private Size ViewSize
        {
            get
            {
                return new Size(
                    Math.Max(1, ClientSize.Width - _verticalScrollBar.Width),
                    Math.Max(1, ClientSize.Height - _horizontalScrollBar.Height));
            }
        }

        private int VisibleLineCount
        {
            get { return Math.Max(1, (ViewSize.Height - TextMargin) / Font.Height); }
        }

        private int LastTopLine
        {
            get { return Math.Max(0, _lineStarts.Count - VisibleLineCount); }
        }

        /// <summary>内容を置き換えます。文字の選択は解除します。</summary>
        /// <param name="text">内容。</param>
        /// <param name="keepsPosition">見ていた行の番号を保つかどうか。false なら先頭に戻します。</param>
        public void SetText(string text, bool keepsPosition)
        {
            _text = text;
            _lineStarts.Clear();
            _lineStarts.Add(0);
            for (int i = text.IndexOf('\n'); i >= 0; i = text.IndexOf('\n', i + 1))
            {
                _lineStarts.Add(i + 1);
            }
            _anchor = _caret = 0;
            if (!keepsPosition)
            {
                _contentWidth = 0;
                _verticalScrollBar.Value = 0;
                _horizontalScrollBar.Value = 0;
            }
            UpdateScrollBars();
        }

        public void SelectAll()
        {
            _anchor = 0;
            _caret = _text.Length;
            Invalidate();
        }

        /// <summary>選んでいる文字列を、クリップボードにコピーします。利用者がコピーを選んだ時だけ呼び出してください。</summary>
        public void Copy()
        {
            if (_anchor != _caret)
            {
                Clipboard.SetText(SelectedText);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && ContextMenuStrip != null)
            {
                ContextMenuStrip.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateScrollBars();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            _contentWidth = 0;
            UpdateScrollBars();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SetClip(new Rectangle(Point.Empty, ViewSize));
            int contentWidth = _contentWidth;
            for (int line = TopLine; line < _lineStarts.Count && line <= TopLine + VisibleLineCount; line++)
            {
                contentWidth = Math.Max(contentWidth, DrawLine(e.Graphics, line));
            }
            if (contentWidth > _contentWidth)
            {
                _contentWidth = contentWidth;
                if (IsHandleCreated)
                {
                    // 描いて初めて分かる長い行に合わせて、横に動かせる範囲を後で広げる。
                    BeginInvoke(new Action(UpdateScrollBars));
                }
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & ~Keys.Shift)
            {
                case Keys.Up:
                case Keys.Down:
                case Keys.Left:
                case Keys.Right:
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
            if (e.Handled || e.Alt)
            {
                return;
            }
            int line = GetLine(_caret);
            e.Handled = true;
            switch (e.KeyCode)
            {
                case Keys.Up:
                    MoveToLine(line - 1, e.Shift);
                    break;
                case Keys.Down:
                    MoveToLine(line + 1, e.Shift);
                    break;
                case Keys.PageUp:
                    MoveToLine(line - VisibleLineCount, e.Shift);
                    break;
                case Keys.PageDown:
                    MoveToLine(line + VisibleLineCount, e.Shift);
                    break;
                case Keys.Left:
                    MoveTo(_caret == _lineStarts[line] && line > 0 ? GetLineEnd(line - 1) : _caret - 1, e.Shift);
                    break;
                case Keys.Right:
                    MoveTo(
                        _caret == GetLineEnd(line) && line + 1 < _lineStarts.Count
                            ? _lineStarts[line + 1]
                            : _caret + 1,
                        e.Shift);
                    break;
                case Keys.Home:
                    MoveTo(e.Control ? 0 : _lineStarts[line], e.Shift);
                    break;
                case Keys.End:
                    MoveTo(e.Control ? _text.Length : GetLineEnd(line), e.Shift);
                    break;
                case Keys.A:
                    e.Handled = e.Control;
                    if (e.Control)
                    {
                        SelectAll();
                    }
                    break;
                case Keys.C:
                case Keys.Insert:
                    e.Handled = e.Control;
                    if (e.Control)
                    {
                        Copy();
                    }
                    break;
                default:
                    e.Handled = false;
                    break;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                MoveTo(GetPositionAt(e.Location), (ModifierKeys & Keys.Shift) != 0);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button == MouseButtons.Left && Capture)
            {
                MoveTo(GetPositionAt(e.Location), true);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int lines = SystemInformation.MouseWheelScrollLines;
            TopLine -= Math.Sign(e.Delta) * (lines < 0 ? VisibleLineCount : lines);
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new TextAccessibleObject(this);
        }

        /// <returns>横にスクロールしていない時の、行の右端の位置。</returns>
        private int DrawLine(Graphics graphics, int line)
        {
            int start = _lineStarts[line];
            string text = GetLineText(line);
            int left = TextMargin - _horizontalScrollBar.Value;
            int top = TextMargin + (line - TopLine) * Font.Height;
            TextRenderer.DrawText(graphics, text, Font, new Point(left, top), ForeColor, TextFlags);

            int selectionStart = Math.Min(_anchor, _caret);
            int selectionEnd = Math.Max(_anchor, _caret);
            // 改行も選んでいる時は、行の終わりの少し後ろまで色を付ける。
            bool includesNewLine = line + 1 < _lineStarts.Count
                && selectionStart < _lineStarts[line + 1] && selectionEnd >= _lineStarts[line + 1];
            int from = Math.Max(0, Math.Min(text.Length, selectionStart - start));
            int to = Math.Max(0, Math.Min(text.Length, selectionEnd - start));
            if (from < to || includesNewLine)
            {
                int fromLeft = left + MeasureWidth(text, from);
                int toLeft = left + MeasureWidth(text, to) + (includesNewLine ? Font.Height / 3 : 0);
                var bounds = new Rectangle(fromLeft, top, toLeft - fromLeft, Font.Height);
                graphics.FillRectangle(Focused ? SystemBrushes.Highlight : SystemBrushes.ControlDark, bounds);
                TextRenderer.DrawText(
                    graphics,
                    text.Substring(from, to - from),
                    Font,
                    new Point(fromLeft, top),
                    SystemColors.HighlightText,
                    TextFlags);
            }
            if (Focused && GetLine(_caret) == line)
            {
                int caretLeft = left + MeasureWidth(text, _caret - start);
                graphics.DrawLine(SystemPens.WindowText, caretLeft, top, caretLeft, top + Font.Height - 1);
            }
            return TextMargin * 2 + MeasureWidth(text, text.Length);
        }

        private int MeasureWidth(string text, int length)
        {
            return length <= 0
                ? 0
                : TextRenderer.MeasureText(
                    text.Substring(0, Math.Min(length, text.Length)), Font, Size.Empty, TextFlags).Width;
        }

        /// <summary>行の文字列を、改行を含めずに返します。</summary>
        private string GetLineText(int line)
        {
            return _text.Substring(_lineStarts[line], GetLineEnd(line) - _lineStarts[line]);
        }

        /// <summary>行の最後の文字の次の位置を返します。改行は含めません。</summary>
        private int GetLineEnd(int line)
        {
            if (line + 1 == _lineStarts.Count)
            {
                return _text.Length;
            }
            int end = _lineStarts[line + 1] - 1;
            return end > _lineStarts[line] && _text[end - 1] == '\r' ? end - 1 : end;
        }

        private int GetLine(int position)
        {
            int index = _lineStarts.BinarySearch(position);
            return index >= 0 ? index : ~index - 1;
        }

        private int GetPositionAt(Point location)
        {
            int row = (int)Math.Floor((location.Y - TextMargin) / (double)Font.Height);
            int line = Math.Max(0, Math.Min(_lineStarts.Count - 1, TopLine + row));
            return _lineStarts[line] + GetColumnAt(GetLineText(line), location.X);
        }

        /// <summary>横の位置に最も近い、文字の境目を返します。</summary>
        private int GetColumnAt(string text, int x)
        {
            int target = x - TextMargin + _horizontalScrollBar.Value;
            int low = 0;
            int high = text.Length;
            while (low < high)
            {
                int middle = (low + high) / 2;
                // 文字の中央より右なら、その文字の後ろにする。
                if ((MeasureWidth(text, middle) + MeasureWidth(text, middle + 1)) / 2 < target)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }
            return low;
        }

        private void MoveToLine(int line, bool extends)
        {
            int current = GetLine(_caret);
            line = Math.Max(0, Math.Min(_lineStarts.Count - 1, line));
            int x = TextMargin - _horizontalScrollBar.Value
                + MeasureWidth(GetLineText(current), _caret - _lineStarts[current]);
            MoveTo(_lineStarts[line] + GetColumnAt(GetLineText(line), x), extends);
        }

        /// <summary>カーソルを動かし、見えるようにスクロールします。</summary>
        /// <param name="position">動かす先の位置。</param>
        /// <param name="extends">選んでいる範囲を広げるかどうか。false なら選択を解除します。</param>
        private void MoveTo(int position, bool extends)
        {
            _caret = Math.Max(0, Math.Min(_text.Length, position));
            if (!extends)
            {
                _anchor = _caret;
            }
            int line = GetLine(_caret);
            if (line < TopLine)
            {
                TopLine = line;
            }
            else if (line >= TopLine + VisibleLineCount)
            {
                TopLine = line - VisibleLineCount + 1;
            }
            int x = MeasureWidth(GetLineText(line), _caret - _lineStarts[line]);
            int width = ViewSize.Width - TextMargin * 2;
            int offset = Math.Max(x - width, Math.Min(x, _horizontalScrollBar.Value));
            _contentWidth = Math.Max(_contentWidth, x + TextMargin * 2);
            UpdateScrollBars();
            _horizontalScrollBar.Value = Math.Max(0, Math.Min(GetLastValue(_horizontalScrollBar), offset));
            Invalidate();
        }

        private void UpdateScrollBars()
        {
            SetRange(_verticalScrollBar, _lineStarts.Count, VisibleLineCount);
            SetRange(_horizontalScrollBar, _contentWidth, ViewSize.Width);
            _horizontalScrollBar.SmallChange = Math.Min(Font.Height, _horizontalScrollBar.LargeChange);
            Invalidate();
        }

        // 内容によって幅が変わらないように、スクロールバーは隠さずに、使えない表示にする。
        private static void SetRange(ScrollBar scrollBar, int length, int page)
        {
            int lastValue = Math.Max(0, length - page);
            scrollBar.Value = Math.Min(scrollBar.Value, lastValue);
            scrollBar.Maximum = lastValue + page - 1;
            scrollBar.LargeChange = page;
            scrollBar.Enabled = lastValue > 0;
        }

        private static int GetLastValue(ScrollBar scrollBar)
        {
            return Math.Max(0, scrollBar.Maximum - scrollBar.LargeChange + 1);
        }

        /// <summary>画面読み上げなどに、カーソルのある行を伝えます。</summary>
        private sealed class TextAccessibleObject : ControlAccessibleObject
        {
            private readonly LargeTextView _view;

            public TextAccessibleObject(LargeTextView view)
                : base(view)
            {
                _view = view;
            }

            public override string Value
            {
                get { return _view.GetLineText(_view.GetLine(_view._caret)); }
                set { }
            }

            public override AccessibleStates State
            {
                get { return base.State | AccessibleStates.ReadOnly; }
            }
        }
    }
}
