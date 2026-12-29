using System;
using System.Windows.Forms;
using ConfigCraft.Definitions;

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

            SettingDefinitions definitions;
            try
            {
                // 作業フォルダーによらず、exe と同じフォルダーから読み込む。
                definitions = DefinitionFile.Load(Application.StartupPath);
            }
            catch (DefinitionFileException ex)
            {
                MessageBox.Show(ex.Message, "ConfigCraft", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Application.Run(new MainForm(definitions, Application.StartupPath));
        }
    }
}
