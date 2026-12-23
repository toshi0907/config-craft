using System;

namespace ConfigCraft.Dependencies
{
    /// <summary>
    /// 依存関係ファイルの内容に誤りがあることを表します。
    /// </summary>
    public class DependencyException : FormatException
    {
        public DependencyException(string message, Exception innerException = null)
            : base(message, innerException)
        {
        }
    }
}
