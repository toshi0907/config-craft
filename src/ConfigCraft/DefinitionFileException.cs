using System;

namespace ConfigCraft
{
    /// <summary>
    /// 設定定義ファイルか依存関係ファイルを、読み込めないか保存できないことを表します。
    /// Message は、ファイル名と理由を含み、そのまま画面に表示できます。
    /// </summary>
    public class DefinitionFileException : Exception
    {
        // JSON の誤りの理由にはファイル全体の内容が含まれることがあり、そのままでは画面に収まらない。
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

        /// <summary>読み込めないか保存できなかったファイルの名前。フォルダーは含みません。</summary>
        public string FileName { get; private set; }

        /// <summary>保存できないことを表す例外を作成します。</summary>
        internal static DefinitionFileException CreateForSaving(
            string fileName, string reason, Exception innerException)
        {
            return new DefinitionFileException(fileName, "を保存できません。", reason, innerException);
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
