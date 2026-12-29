using System;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 編集中の定義に誤りがあることを表します。Message は、そのまま画面に表示できます。
    /// </summary>
    public class DefinitionDraftException : Exception
    {
        public DefinitionDraftException(object item, string message, Exception innerException = null)
            : base(message, innerException)
        {
            Item = item;
        }

        /// <summary>誤りのある項目。編集中のカテゴリか設定です。</summary>
        public object Item { get; private set; }
    }
}
