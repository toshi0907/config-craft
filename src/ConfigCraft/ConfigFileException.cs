using System;

namespace ConfigCraft
{
    /// <summary>
    /// 設定ファイルを読み書きできないことを表します。
    /// Message は、ファイル名と理由を含み、そのまま画面に表示できます。
    /// </summary>
    public class ConfigFileException : Exception
    {
        public ConfigFileException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
