using System.IO;
using System.Text;

namespace ConfigCraft.Config
{
    /// <summary>
    /// Shift-JIS でファイルを読み書きします。
    /// </summary>
    internal static class ShiftJisFile
    {
        /// <exception cref="DecoderFallbackException">Shift-JIS として読み込めません。</exception>
        public static string ReadAllText(string path)
        {
            return ConfigEncoding.DecodeShiftJis(File.ReadAllBytes(path));
        }

        /// <summary>保存できなかった場合、元のファイルは変更しません。</summary>
        /// <exception cref="IOException">
        /// 書き込めません。書きかけのファイルを削除できなかった場合は、その名前を Message に含みます。
        /// </exception>
        /// <exception cref="EncoderFallbackException">Shift-JIS で表せない文字があります。</exception>
        public static void WriteAllText(string path, string text)
        {
            SafeFile.WriteAllBytes(path, ConfigEncoding.EncodeShiftJis(text));
        }
    }
}
