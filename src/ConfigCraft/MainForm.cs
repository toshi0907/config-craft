using System;
using System.Windows.Forms;
using ConfigCraft.Config;
using ConfigCraft.Controls;
using ConfigCraft.Dependencies;

namespace ConfigCraft
{
    public partial class MainForm : Form
    {
        // 起動時に読み込んだ設定の定義と依存関係。入力欄の作成に使う。
        private readonly DependencyRuleSet _ruleSet;

        // 表示している設定ファイルの入力欄。
        private SettingInputGroup _inputGroup;

        public MainForm(DependencyRuleSet ruleSet)
        {
            if (ruleSet == null)
            {
                throw new ArgumentNullException("ruleSet");
            }
            _ruleSet = ruleSet;
            InitializeComponent();
            ShowDocument(new ConfigDocument());
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // プレビューではなく、先頭の入力欄から操作を始められるようにする。
            _settingTreePanel.SelectNextControl(null, true, true, true, false);
        }

        /// <summary>
        /// 設定ファイルの内容を表示します。入力欄はすべて作り直します。
        /// <paramref name="document"/> は保存する内容の元として使い続けるため、渡した後は変更しないでください。
        /// </summary>
        private void ShowDocument(ConfigDocument document)
        {
            // 作成に失敗した時に、表示中の内容を失わないように先に作成する。
            var inputGroup = new SettingInputGroup(_ruleSet, document);
            SettingInputGroup previous = _inputGroup;
            _inputGroup = inputGroup;
            _previewTextBox.Source = inputGroup;
            _settingTreePanel.Source = inputGroup;
            if (previous != null)
            {
                previous.Dispose();
            }
        }
    }
}
