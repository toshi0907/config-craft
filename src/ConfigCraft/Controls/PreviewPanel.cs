using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 保存するファイルの内容を表示します。設定の値が変わるたびに表示を更新します。
    /// 「編集」を押すと、内容を直接編集できます。編集した内容は、「適用」を押された時に、使う側が設定に反映します。
    /// 保存できない値がある間は、その設定と理由を表示します。
    /// 内容が多い時は、入力を妨げないように、値が変わらなくなってから少し待って更新します。
    /// </summary>
    public sealed class PreviewPanel : Panel
    {
        private const int WM_PASTE = 0x0302;
        private const int EM_LINESCROLL = 0x00B6;
        private const int EM_GETFIRSTVISIBLELINE = 0x00CE;

        // 内容が多い時に、値が変わらなくなってから更新するまでの時間（ミリ秒）。
        private const int UpdateDelay = 300;

        private readonly PreviewTextBox _textBox = new PreviewTextBox();

        // TextBox は行が多いと代入に時間がかかるため、内容が多い時は代わりにこちらに表示する。
        private readonly LargeTextView _largeTextView = new LargeTextView { Dock = DockStyle.Fill, Visible = false };

        private readonly Button _editButton = CreateButton("_editButton", "編集(&P)");
        private readonly Button _applyButton = CreateButton("_applyButton", "適用(&Y)");
        private readonly Button _cancelButton = CreateButton("_cancelButton", "取消(&C)");

        private readonly Timer _updateTimer = new Timer { Interval = UpdateDelay };

        private SettingInputGroup _source;
        private string _shownText = string.Empty;

        public PreviewPanel()
        {
            _updateTimer.Tick += (sender, e) => ShowPreview();
            Controls.Add(_textBox);
            Controls.Add(_largeTextView);

            _textBox.TextChanged += (sender, e) =>
            {
                if (IsEditing)
                {
                    OnEditingChanged();
                }
            };
            _editButton.Enabled = false;
            _applyButton.Visible = _cancelButton.Visible = false;
            _editButton.Click += (sender, e) => BeginEdit();
            _applyButton.Click += (sender, e) =>
            {
                if (ApplyRequested != null)
                {
                    ApplyRequested(this, EventArgs.Empty);
                }
            };
            _cancelButton.Click += (sender, e) =>
            {
                EndEdit();
                _editButton.Focus();
            };
            var buttonPanel = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                TabIndex = 1
            };
            buttonPanel.Controls.AddRange(new Control[] { _editButton, _applyButton, _cancelButton });
            // 残りの部分に内容を表示するように、最後に加える。
            Controls.Add(buttonPanel);
        }

        /// <summary>編集を始めた時と終えた時、編集している内容が変わった時に発生します。</summary>
        internal event EventHandler EditingChanged;

        /// <summary>「適用」が押された時に発生します。</summary>
        internal event EventHandler ApplyRequested;

        /// <summary>内容を直接編集している間は true。その間は、設定の値が変わっても表示を更新しません。</summary>
        public bool IsEditing { get; private set; }

        /// <summary>編集している内容。編集していなければ、表示している内容と同じです。</summary>
        public string EditedText
        {
            get { return IsEditing ? _textBox.Text : _shownText; }
        }

        /// <summary>編集を始めた時から内容が変わったかどうか。</summary>
        public bool HasEdits
        {
            get { return IsEditing && _textBox.Text != _shownText; }
        }

        /// <summary>
        /// 内容を表示する設定。null なら空欄にします。代入すると、編集している内容は破棄します。
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SettingInputGroup Source
        {
            get { return _source; }
            set
            {
                EndEdit();
                Unsubscribe();
                _source = value;
                if (_source != null)
                {
                    _source.PreviewOutdated += OnPreviewOutdated;
                }
                ShowPreview();
            }
        }

        /// <summary>表示している内容。変わると <see cref="Control.TextChanged"/> が発生します。</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public override string Text
        {
            get { return _shownText; }
            set { throw new NotSupportedException("Source を指定してください。"); }
        }

        /// <summary>値が変わったのに、まだ表示を更新していなければ true。</summary>
        public bool IsUpdatePending
        {
            get { return _updateTimer.Enabled; }
        }

        /// <summary>
        /// 内容の直接の編集を始めます。値に問題があって保存する内容を表示できない間は、何もしません。
        /// </summary>
        public void BeginEdit()
        {
            if (_source == null || IsEditing)
            {
                return;
            }
            // 入力途中の数字と、まだ更新していない値も、編集する内容に含める。
            _source.CommitPendingInputs();
            ShowPreview();
            if (!_source.PreviewsDocument)
            {
                return;
            }
            if (_largeTextView.Visible || _source.HasLargePreview)
            {
                _textBox.SetText(_shownText, false);
                _textBox.Visible = true;
                _largeTextView.Visible = false;
                _textBox.ScrollLines(_largeTextView.TopLine);
            }
            IsEditing = true;
            _textBox.ReadOnly = false;
            ShowButtons();
            _textBox.Focus();
            OnEditingChanged();
        }

        /// <summary>編集している内容を破棄し、編集を終えます。編集していなければ、何もしません。</summary>
        public void EndEdit()
        {
            if (!IsEditing)
            {
                return;
            }
            IsEditing = false;
            _textBox.ReadOnly = true;
            ShowText(_source.HasLargePreview, true);
            ShowButtons();
            OnEditingChanged();
        }

        /// <summary>編集している内容の1行を選び、見えるようにスクロールします。</summary>
        /// <param name="lineNumber">行の番号（1から始まる）。</param>
        public void SelectLine(int lineNumber)
        {
            _textBox.SelectLine(lineNumber - 1);
            _textBox.Focus();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Unsubscribe();
                _source = null;
                _updateTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private void Unsubscribe()
        {
            if (_source != null)
            {
                _source.PreviewOutdated -= OnPreviewOutdated;
            }
        }

        private static Button CreateButton(string name, string text)
        {
            return new Button { AutoSize = true, Name = name, Text = text };
        }

        private void ShowButtons()
        {
            _applyButton.Visible = _cancelButton.Visible = IsEditing;
            _editButton.Visible = !IsEditing;
        }

        private void OnEditingChanged()
        {
            if (EditingChanged != null)
            {
                EditingChanged(this, EventArgs.Empty);
            }
        }

        private void OnPreviewOutdated(object sender, EventArgs e)
        {
            if (IsEditing)
            {
                return;
            }
            if (_source.HasLargePreview)
            {
                // 続けて変わっている間は、待つ時間を測り直す。
                _updateTimer.Stop();
                _updateTimer.Start();
            }
            else
            {
                ShowPreview();
            }
        }

        private void ShowPreview()
        {
            _updateTimer.Stop();
            string text = _source != null ? _source.CreatePreviewText() : string.Empty;
            _editButton.Enabled = _source != null && _source.PreviewsDocument;
            if (_shownText == text)
            {
                return;
            }
            _shownText = text;
            bool isLarge = _source != null && _source.HasLargePreview;
            // 表示できない理由は、保存する内容とは行の並びが違うので先頭から見せる。
            ShowText(isLarge, _source != null && _source.PreviewsDocument);
            OnTextChanged(EventArgs.Empty);
        }

        private void ShowText(bool isLarge, bool keepsPosition)
        {
            if (isLarge)
            {
                _largeTextView.SetText(_shownText, keepsPosition);
                _textBox.Clear();
            }
            else
            {
                _textBox.SetText(_shownText, keepsPosition);
                _largeTextView.SetText(string.Empty, false);
            }
            _largeTextView.Visible = isLarge;
            _textBox.Visible = !isLarge;
        }

        /// <summary>内容が少ない時と、内容を編集する時に使う TextBox。</summary>
        private sealed class PreviewTextBox : TextBox
        {
            public PreviewTextBox()
            {
                Dock = DockStyle.Fill;
                AcceptsReturn = true;
                // 既定の約3万文字の上限をなくす。超えると、貼り付けた内容が途中で切れる。
                MaxLength = 0;
                Multiline = true;
                ReadOnly = true;
                WordWrap = false;
                ScrollBars = ScrollBars.Both;
            }

            public void SetText(string text, bool keepsPosition)
            {
                // Text に代入すると先頭に戻るため、見ていた行までスクロールし直す。
                int firstLine = IsHandleCreated && keepsPosition ? SendToEdit(EM_GETFIRSTVISIBLELINE, 0) : 0;
                Text = text;
                ScrollLines(firstLine);
            }

            public void ScrollLines(int count)
            {
                if (count > 0)
                {
                    SendToEdit(EM_LINESCROLL, count);
                }
            }

            /// <param name="line">行の番号（0から始まる）。</param>
            public void SelectLine(int line)
            {
                int start = GetFirstCharIndexFromLine(line);
                if (start >= 0)
                {
                    int end = Text.IndexOf('\r', start);
                    Select(start, (end < 0 ? TextLength : end) - start);
                    ScrollToCaret();
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                // 複数行の TextBox は、Ctrl+A に対応していない。
                if (e.KeyData == (Keys.Control | Keys.A))
                {
                    SelectAll();
                    e.Handled = e.SuppressKeyPress = true;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg != WM_PASTE || ReadOnly || !PasteWithNewLines())
                {
                    base.WndProc(ref m);
                }
            }

            /// <summary>
            /// 改行が LF だけの文字列を、CRLF に直して貼り付けます。そのまま貼り付けると、1行につながって表示されるためです。
            /// </summary>
            /// <returns>貼り付ければ true。直す必要がなければ、何もせずに false。</returns>
            private bool PasteWithNewLines()
            {
                string text;
                try
                {
                    text = Clipboard.GetText();
                }
                catch (ExternalException)
                {
                    // ほかのアプリがクリップボードを使っている。
                    return false;
                }
                string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");
                if (normalized == text)
                {
                    return false;
                }
                Paste(normalized);
                return true;
            }

            private int SendToEdit(int message, int lParam)
            {
                Message m = Message.Create(Handle, message, IntPtr.Zero, (IntPtr)lParam);
                DefWndProc(ref m);
                return m.Result.ToInt32();
            }
        }
    }
}
