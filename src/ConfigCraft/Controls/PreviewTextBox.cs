using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace ConfigCraft.Controls
{
    /// <summary>
    /// 保存するファイルの内容を表示する、読み取り専用の TextBox。設定の値が変わるたびに表示を更新します。
    /// 保存できない値がある間は、その設定と理由を表示します。
    /// </summary>
    public sealed class PreviewTextBox : TextBox
    {
        private const int EM_LINESCROLL = 0x00B6;
        private const int EM_GETFIRSTVISIBLELINE = 0x00CE;

        private SettingInputGroup _source;

        public PreviewTextBox()
        {
            Multiline = true;
            ReadOnly = true;
            WordWrap = false;
            ScrollBars = ScrollBars.Both;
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
                    _source.Changed += OnSourceChanged;
                    _source.ReflectionStateChanged += OnSourceChanged;
                }
                ShowPreview();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Unsubscribe();
                _source = null;
            }
            base.Dispose(disposing);
        }

        private void Unsubscribe()
        {
            if (_source != null)
            {
                _source.Changed -= OnSourceChanged;
                _source.ReflectionStateChanged -= OnSourceChanged;
            }
        }

        private void OnSourceChanged(object sender, EventArgs e)
        {
            ShowPreview();
        }

        private void ShowPreview()
        {
            string text = _source != null ? _source.CreatePreviewText() : string.Empty;
            if (Text == text)
            {
                return;
            }

            // Text に代入すると先頭に戻るため、見ていた行までスクロールし直す。
            // エラーは、保存する内容とは行の並びが違うので先頭から見せる。
            bool keepsPosition = IsHandleCreated && _source != null && !_source.HasErrorPreventingSave;
            int firstLine = keepsPosition ? SendToEdit(EM_GETFIRSTVISIBLELINE, 0) : 0;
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
