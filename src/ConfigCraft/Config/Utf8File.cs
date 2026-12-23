using System.IO;
using System.Text;

namespace ConfigCraft.Config
{
    /// <summary>
    /// BOM なしの UTF-8 でファイルを読み書きします。読み込みは BOM の有無を問いません。
    /// </summary>
    internal static class Utf8File
    {
        // 不正なバイト列は文字化けさせず例外にする。
        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        /// <exception cref="DecoderFallbackException">UTF-8 として読み込めません。</exception>
        public static string ReadAllText(string path)
        {
            // File.ReadAllText は、BOM があると不正なバイト列を例外にしない設定で読み直すため使わない。
            string text = StrictUtf8.GetString(File.ReadAllBytes(path));
            return text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text;
        }

        public static void WriteAllText(string path, string text)
        {
            File.WriteAllText(path, text, StrictUtf8);
        }
    }
}
