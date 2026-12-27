using System;
using System.IO;
using System.Windows.Forms;

namespace ConfigCraft
{
    /// <summary>Windows 標準のダイアログを使います。</summary>
    internal sealed class FileDialogs : IFileDialogs
    {
        private const string Extension = "txt";
        private const string Filter = "設定ファイル (*.txt)|*.txt|すべてのファイル (*.*)|*.*";

        // Filter の中の「すべてのファイル」の番号（1から始まる）。
        private const int AllFilesFilterIndex = 2;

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
            using (var dialog = new SaveFileDialog { DefaultExt = Extension, Filter = Filter })
            {
                if (currentPath != null)
                {
                    dialog.InitialDirectory = Path.GetDirectoryName(currentPath);
                    dialog.FileName = Path.GetFileName(currentPath);
                    if (!string.Equals(
                        Path.GetExtension(currentPath), "." + Extension, StringComparison.OrdinalIgnoreCase))
                    {
                        // ほかの拡張子のファイル名に .txt を付け足さないようにする。
                        dialog.FilterIndex = AllFilesFilterIndex;
                    }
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

        public void ShowError(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, message, "ConfigCraft", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
