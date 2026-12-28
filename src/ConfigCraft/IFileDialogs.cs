using System.Windows.Forms;

namespace ConfigCraft
{
    /// <summary>
    /// 設定ファイルと定義ファイルの操作で、ユーザーに尋ねたり知らせたりする画面です。単体テストで差し替えるために分けています。
    /// </summary>
    public interface IFileDialogs
    {
        /// <summary>開くファイルを選びます。取り消された場合は null を返します。</summary>
        string SelectFileToOpen(IWin32Window owner);

        /// <summary>保存先のファイルを選びます。取り消された場合は null を返します。</summary>
        /// <param name="owner">親のウィンドウ。</param>
        /// <param name="currentPath">開いているファイル。まだなければ null。</param>
        string SelectFileToSave(IWin32Window owner, string currentPath);

        /// <summary>未保存の変更を保存するかどうかを尋ねます。</summary>
        /// <param name="owner">親のウィンドウ。</param>
        /// <param name="fileName">変更したファイルの名前。</param>
        /// <returns>保存するなら Yes、保存しないなら No、元の操作を取り消すなら Cancel。</returns>
        DialogResult ConfirmSave(IWin32Window owner, string fileName);

        /// <summary>操作を続けてよいかどうかを尋ねます。</summary>
        /// <returns>続けるなら true。取り消すなら false。</returns>
        bool Confirm(IWin32Window owner, string message);

        /// <summary>設定定義ファイルを編集する画面を表示し、閉じるまで待ちます。</summary>
        void ShowSettingsEditor(IWin32Window owner, SettingsEditorForm editor);

        /// <summary>依存関係ファイルを編集する画面を表示し、閉じるまで待ちます。</summary>
        void ShowDependencyEditor(IWin32Window owner, DependencyEditorForm editor);

        /// <summary>設定定義ファイルにない設定を登録する画面を表示し、閉じるまで待ちます。</summary>
        void ShowRegistration(IWin32Window owner, RegistrationForm form);

        /// <summary>操作の結果を表示します。</summary>
        void ShowInformation(IWin32Window owner, string message);

        /// <summary>操作に失敗した理由を表示します。</summary>
        void ShowError(IWin32Window owner, string message);
    }
}
