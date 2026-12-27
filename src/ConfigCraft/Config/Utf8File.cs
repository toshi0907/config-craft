using System.IO;
using System.Text;

namespace ConfigCraft.Config
{
    /// <summary>
    /// BOM なしの UTF-8 でファイルを読み書きします。読み込みは BOM の有無を問いません。
    /// </summary>
    internal static class Utf8File
    {
        /// <exception cref="DecoderFallbackException">UTF-8 として読み込めません。</exception>
        public static string ReadAllText(string path)
        {
            // File.ReadAllText は、BOM があると不正なバイト列を例外にしない設定で読み直すため使わない。
            return ConfigEncoding.Utf8.Decode(File.ReadAllBytes(path));
        }

        /// <summary>保存できなかった場合、元のファイルは変更しません。</summary>
        /// <exception cref="IOException">
        /// 書き込めません。書きかけのファイルを削除できなかった場合は、その名前を Message に含みます。
        /// </exception>
        /// <exception cref="EncoderFallbackException">UTF-8 で表せない文字があります。</exception>
        public static void WriteAllText(string path, string text)
        {
            SafeFile.WriteAllBytes(path, ConfigEncoding.Utf8.Encode(text));
        }
    }
}
