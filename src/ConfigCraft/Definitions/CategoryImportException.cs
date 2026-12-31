using System;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// カテゴリの一覧のファイルを読み込めないことを表します。Message は、そのまま画面に表示できます。
    /// 違うファイルを選んだ時に値を表示しないように、Message にファイルの内容は含めません。
    /// </summary>
    public class CategoryImportException : Exception
    {
        public CategoryImportException(string reason, Exception innerException = null)
            : base(reason, innerException)
        {
        }

        public CategoryImportException(int lineNumber, string reason)
            : base(string.Format("{0}行目: {1}", lineNumber, reason))
        {
        }
    }
}
