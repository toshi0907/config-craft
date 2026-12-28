using System.IO;
using System.Windows.Forms;

namespace ConfigCraft
{
    /// <summary>Windows 標準のダイアログを使います。</summary>
    internal sealed class FileDialogs : IFileDialogs
    {
        // 先頭の種類が、ダイアログを開いた時の既定になる。
        private const string Filter = "すべてのファイル (*.*)|*.*|設定ファイル (*.txt)|*.txt";

        public string SelectFileToOpen(IWin32Window owner)
        {
            // 拡張子を補うと、拡張子のないファイルを指定した時に、同じ名前の .txt を開いてしまうことがある。
            using (var dialog = new OpenFileDialog { AddExtension = false, Filter = Filter })
            {
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
            }
        }

        public string SelectFileToSave(IWin32Window owner, string currentPath)
        {
            // DefaultExt を指定すると、「すべてのファイル」でも拡張子のない名前に付け足されるため、指定しない。
            // 「設定ファイル」を選んだ時は、Filter の拡張子が補われる。
            using (var dialog = new SaveFileDialog { Filter = Filter })
            {
                if (currentPath != null)
                {
                    dialog.InitialDirectory = Path.GetDirectoryName(currentPath);
                    dialog.FileName = Path.GetFileName(currentPath);
                }
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
            }
        }

        public DialogResult ConfirmSave(IWin32Window owner, string fileName)
        {
            using (var dialog = new SaveConfirmationForm(fileName))
            {
                return dialog.ShowDialog(owner);
            }
        }

        public bool Confirm(IWin32Window owner, string message)
        {
            return MessageBox.Show(
                owner, message, "ConfigCraft", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK;
        }

        public void ShowSettingsEditor(IWin32Window owner, SettingsEditorForm editor)
        {
            editor.ShowDialog(owner);
        }

        public void ShowDependencyEditor(IWin32Window owner, DependencyEditorForm editor)
        {
            editor.ShowDialog(owner);
        }

        public void ShowRegistration(IWin32Window owner, RegistrationForm form)
        {
            form.ShowDialog(owner);
        }

        public void ShowInformation(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, message, "ConfigCraft", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public void ShowError(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, message, "ConfigCraft", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
