using System;

namespace ConfigCraft
{
    /// <summary>
    /// 設定定義ファイルか依存関係ファイルを読み込めないことを表します。
    /// Message は、ファイル名と理由を含み、そのまま画面に表示できます。
    /// </summary>
    public class DefinitionFileException : Exception
    {
        // JSON の誤りの理由にはファイル全体の内容が含まれることがあり、そのままでは画面に収まらない。
        private const int MaxReasonLength = 300;

        public DefinitionFileException(string fileName, string reason, Exception innerException = null)
            : base(CreateMessage(fileName, reason), innerException)
        {
            FileName = fileName;
        }

        /// <summary>読み込めなかったファイルの名前。フォルダーは含みません。</summary>
        public string FileName { get; private set; }

        private static string CreateMessage(string fileName, string reason)
        {
            string shortened = reason.Length > MaxReasonLength
                ? reason.Substring(0, MaxReasonLength) + "…"
                : reason;
            return string.Format("「{0}」を読み込めません。{1}{1}{2}", fileName, Environment.NewLine, shortened);
        }
    }
}
