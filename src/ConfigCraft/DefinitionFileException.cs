using System;

namespace ConfigCraft
{
    /// <summary>
    /// 設定定義ファイルか依存関係ファイルを、読み込めないか保存できないことを表します。
    /// Message は、ファイル名と理由を含み、そのまま画面に表示できます。
    /// </summary>
    public class DefinitionFileException : Exception
    {
        // 理由には長いキーなどが含まれることがあり、そのままでは画面に収まらない。
        private const int MaxReasonLength = 300;

        public DefinitionFileException(string fileName, string reason, Exception innerException = null)
            : this(fileName, "を読み込めません。", reason, innerException)
        {
        }

        private DefinitionFileException(string fileName, string failure, string reason, Exception innerException)
            : base(CreateMessage(fileName, failure, reason), innerException)
        {
            FileName = fileName;
        }

        private DefinitionFileException(DefinitionFileException saveError, DefinitionFileException restoreError)
            : base(
                string.Format(
                    "{0}{1}{1}先に保存した「{2}」を元の内容に戻すこともできませんでした。{1}{1}{3}",
                    saveError.Message, Environment.NewLine, restoreError.FileName, restoreError.Message),
                saveError)
        {
            FileName = saveError.FileName;
        }

        /// <summary>読み込めないか保存できなかったファイルの名前。フォルダーは含みません。</summary>
        public string FileName { get; private set; }

        /// <summary>保存できないことを表す例外を作成します。</summary>
        internal static DefinitionFileException CreateForSaving(
            string fileName, string reason, Exception innerException)
        {
            return new DefinitionFileException(fileName, "を保存できません。", reason, innerException);
        }

        /// <summary>
        /// 保存に失敗した後で、先に保存したファイルを元に戻すこともできなかったことを表す例外を作成します。
        /// 残った一時ファイルの名前などを失わないように、両方の Message を含めます。
        /// </summary>
        internal static DefinitionFileException CreateForRestoring(
            DefinitionFileException saveError, DefinitionFileException restoreError)
        {
            return new DefinitionFileException(saveError, restoreError);
        }

        private static string CreateMessage(string fileName, string failure, string reason)
        {
            string shortened = reason.Length > MaxReasonLength
                ? reason.Substring(0, MaxReasonLength) + "…"
                : reason;
            return string.Format("「{0}」{1}{2}{2}{3}", fileName, failure, Environment.NewLine, shortened);
        }
    }
}
