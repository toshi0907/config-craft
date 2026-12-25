using System;
using System.Reflection;
using System.Windows.Forms;

namespace ConfigCraft
{
    /// <summary>
    /// 想定していない例外を、機密情報を表示も記録も送信もせずに知らせます。
    /// 標準の画面は例外の Message を表示し、そのまま異常終了すると Windows のエラー報告にメモリの内容が含まれることがあるため、代わりに使います。
    /// </summary>
    public static class UnexpectedErrors
    {
        /// <summary>想定していない例外を扱うように設定します。画面を作成する前に呼び出してください。</summary>
        internal static void Handle()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (sender, e) =>
            {
                // 編集中の内容を失わないように、続けることもできるようにする。
                DialogResult result = MessageBox.Show(
                    CreateMessage(e.Exception) + Environment.NewLine + Environment.NewLine
                        + "操作を続けますか？「いいえ」を選ぶと、保存していない変更を破棄して終了します。",
                    "ConfigCraft",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Error);
                if (result == DialogResult.No)
                {
                    Environment.Exit(1);
                }
            };
            AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            {
                try
                {
                    MessageBox.Show(
                        CreateMessage(e.ExceptionObject as Exception) + Environment.NewLine + "終了します。",
                        "ConfigCraft",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                finally
                {
                    // Windows のエラー報告に渡さずに終了する。
                    Environment.Exit(1);
                }
            };
        }

        /// <summary>
        /// 画面に表示する文章を作成します。Message には設定の値が含まれることがあるため、例外の種類と発生した場所だけを使います。
        /// </summary>
        public static string CreateMessage(Exception ex)
        {
            string message = "予期しないエラーが発生しました。";
            if (ex == null)
            {
                return message;
            }
            message += Environment.NewLine + Environment.NewLine + "種類: " + ex.GetType().FullName;
            MethodBase method = ex.TargetSite;
            if (method != null)
            {
                message += Environment.NewLine + "場所: "
                    + (method.DeclaringType == null ? string.Empty : method.DeclaringType.FullName + ".") + method.Name;
            }
            return message;
        }
    }
}
