using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 保存するファイルの内容を表示します。編集はできません。設定の値が変わるたびに表示を更新します。
    /// 保存できない値がある間は、その設定と理由を表示します。
    /// 内容が多い時は、入力を妨げないように、値が変わらなくなってから少し待って更新します。
    /// </summary>
    public sealed class PreviewPanel : Panel
    {
        private const int EM_LINESCROLL = 0x00B6;
        private const int EM_GETFIRSTVISIBLELINE = 0x00CE;

        // 内容が多い時に、値が変わらなくなってから更新するまでの時間（ミリ秒）。
        private const int UpdateDelay = 300;

        private readonly PreviewTextBox _textBox = new PreviewTextBox();

        // TextBox は行が多いと代入に時間がかかるため、内容が多い時は代わりにこちらに表示する。
        private readonly LargeTextView _largeTextView = new LargeTextView { Dock = DockStyle.Fill, Visible = false };

        private readonly Timer _updateTimer = new Timer { Interval = UpdateDelay };

        private SettingInputGroup _source;
        private string _shownText = string.Empty;

        public PreviewPanel()
        {
            _updateTimer.Tick += (sender, e) => ShowPreview();
            Controls.Add(_textBox);
            Controls.Add(_largeTextView);
        }

        /// <summary>内容を表示する設定。null なら空欄にします。</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SettingInputGroup Source
        {
            get { return _source; }
            set
            {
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

        private void OnPreviewOutdated(object sender, EventArgs e)
        {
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
            if (_shownText == text)
            {
                return;
            }
            _shownText = text;
            bool isLarge = _source != null && _source.HasLargePreview;
            // 表示できない理由は、保存する内容とは行の並びが違うので先頭から見せる。
            bool keepsPosition = _source != null && _source.PreviewsDocument;
            if (isLarge)
            {
                _largeTextView.SetText(text, keepsPosition);
                _textBox.Clear();
            }
            else
            {
                _textBox.SetText(text, keepsPosition);
                _largeTextView.SetText(string.Empty, false);
            }
            _largeTextView.Visible = isLarge;
            _textBox.Visible = !isLarge;
            OnTextChanged(EventArgs.Empty);
        }

        /// <summary>内容が少ない時に使う、読み取り専用の TextBox。</summary>
        private sealed class PreviewTextBox : TextBox
        {
            public PreviewTextBox()
            {
                Dock = DockStyle.Fill;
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
                if (firstLine > 0)
                {
                    SendToEdit(EM_LINESCROLL, firstLine);
                }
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
