using System;
using System.Windows.Forms;
using ConfigCraft.Dependencies;

namespace ConfigCraft
{
    public partial class MainForm : Form
    {
        // 起動時に読み込んだ設定の定義と依存関係。入力欄の作成に使う。
        private readonly DependencyRuleSet _ruleSet;

        public MainForm(DependencyRuleSet ruleSet)
        {
            if (ruleSet == null)
            {
                throw new ArgumentNullException("ruleSet");
            }
            _ruleSet = ruleSet;
            InitializeComponent();
        }
    }
}
