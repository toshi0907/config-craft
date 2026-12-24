using System.Windows.Forms;

namespace ConfigCraft
{
    /// <summary>
    /// 設定ファイルの操作で、ユーザーに尋ねたり知らせたりする画面です。単体テストで差し替えるために分けています。
    /// </summary>
    public interface IFileDialogs
    {
        /// <summary>開くファイルを選びます。取り消された場合は null を返します。</summary>
        string SelectFileToOpen(IWin32Window owner);

        /// <summary>保存先のファイルを選びます。取り消された場合は null を返します。</summary>
        /// <param name="owner">親のウィンドウ。</param>
        /// <param name="currentPath">開いているファイル。まだなければ null。</param>
        string SelectFileToSave(IWin32Window owner, string currentPath);

        /// <summary>操作に失敗した理由を表示します。</summary>
        void ShowError(IWin32Window owner, string message);
    }
}
