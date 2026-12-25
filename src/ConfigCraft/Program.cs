using System;
using System.Windows.Forms;
using ConfigCraft.Dependencies;

namespace ConfigCraft
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            UnexpectedErrors.Handle();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            DependencyRuleSet ruleSet;
            try
            {
                // 作業フォルダーによらず、exe と同じフォルダーから読み込む。
                ruleSet = DefinitionFiles.Load(Application.StartupPath);
            }
            catch (DefinitionFileException ex)
            {
                MessageBox.Show(ex.Message, "ConfigCraft", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Application.Run(new MainForm(ruleSet, Application.StartupPath));
        }
    }
}
