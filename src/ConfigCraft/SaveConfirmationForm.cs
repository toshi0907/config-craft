using System.Windows.Forms;

namespace ConfigCraft
{
    /// <summary>
    /// 未保存の変更を保存するかどうかを尋ねる画面です。MessageBox ではボタンの文言を選べないため、専用の画面にしています。
    /// 結果は、保存するなら Yes、保存しないなら No、取り消すか画面を閉じたら Cancel です。
    /// </summary>
    public partial class SaveConfirmationForm : Form
    {
        public SaveConfirmationForm(string fileName)
        {
            InitializeComponent();
            _messageLabel.Text = string.Format("「{0}」への変更を保存しますか？", fileName);
        }
    }
}
