using ConfigCraft.Definitions;

namespace ConfigCraft.Values
{
    /// <summary>
    /// 現在の値と、設定とカテゴリのチェックによって決まる、1つの設定の状態を表します。
    /// </summary>
    public sealed class SettingState
    {
        /// <param name="isVisible">表示するかどうか。</param>
        /// <param name="isChecked">設定のチェックが付いているかどうか。</param>
        /// <param name="definition">設定の定義。</param>
        /// <param name="value">値。</param>
        /// <param name="isWrittenElsewhere">同じ設定の、ほかのカテゴリの箇所が、表示中でチェックも付いているかどうか。</param>
        /// <param name="conflictError">同じ設定の、ほかのカテゴリの箇所と値が食い違う理由。食い違わなければ null。</param>
        internal SettingState(
            bool isVisible,
            bool isChecked,
            SettingDefinition definition,
            string value,
            bool isWrittenElsewhere,
            string conflictError)
        {
            IsVisible = isVisible;
            IsChecked = isChecked;

            // 非表示の設定と、チェックを外した設定は保存しないため、値の検査もしない。
            if (isVisible && !isChecked)
            {
                // ほかの箇所で書くなら、書き忘れではない。
                Error = definition.IsRequired && !isWrittenElsewhere ? "必須の項目ですが、チェックが外れています。" : null;
            }
            else if (isVisible)
            {
                bool isEmpty = value.Length == 0;
                string blockingError = (isEmpty ? null : definition.Validate(value)) ?? conflictError;
                Error = blockingError ?? (isEmpty && definition.IsRequired ? "必須の項目が入力されていません。" : null);
                PreventsSaving = blockingError != null;
            }
        }

        /// <summary>表示するかどうか。属するカテゴリか、その上位のカテゴリのチェックが外れている設定は表示せず、保存もしません。</summary>
        public bool IsVisible { get; private set; }

        /// <summary>
        /// 設定のチェックが付いているかどうか。外れている設定は保存されません。非表示の間も、元の状態を保持します。
        /// 固定値の設定は、値が行を書くかどうかを表すため、常に true です。
        /// </summary>
        public bool IsChecked { get; private set; }

        /// <summary>値を入力できるかどうか。表示していて、チェックが付いている設定が該当します。</summary>
        public bool CanInput
        {
            get { return IsVisible && IsChecked; }
        }

        /// <summary>値の問題点。なければ null。</summary>
        public string Error { get; private set; }

        /// <summary>値に問題があり、直すまで保存できないかどうか。未入力と、必須の設定のチェックが外れているだけでは、保存を妨げません。
        /// ほかのカテゴリの箇所と値が食い違う場合は、未入力でも妨げます。</summary>
        public bool PreventsSaving { get; private set; }
    }
}
