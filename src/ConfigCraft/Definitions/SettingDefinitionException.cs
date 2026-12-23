using System;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 設定定義ファイルの内容に誤りがあることを表します。
    /// </summary>
    public class SettingDefinitionException : FormatException
    {
        public SettingDefinitionException(string message, Exception innerException = null)
            : base(message, innerException)
        {
        }
    }
}
