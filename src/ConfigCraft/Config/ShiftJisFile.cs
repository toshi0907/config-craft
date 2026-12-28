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
        /// 書き込めないか、保存すると UTF-8 と区別できず、読み込めなくなります。書きかけのファイルを削除できなかった場合は、その名前を Message に含みます。
        /// </exception>
        /// <exception cref="EncoderFallbackException">Shift-JIS で表せない文字があります。</exception>
        public static void WriteAllText(string path, string text)
        {
            byte[] bytes = ConfigEncoding.EncodeShiftJis(text);
            try
            {
                ConfigEncoding.DecodeShiftJis(bytes);
            }
            catch (DecoderFallbackException ex)
            {
                throw new IOException(
                    "Shift-JIS で保存すると、UTF-8 と区別できず、次に読み込めなくなる文字の並びがあります。"
                    + "表示名や説明などのどれかに、全角のひらがなを加えてください。",
                    ex);
            }
            SafeFile.WriteAllBytes(path, bytes);
        }
    }
}
