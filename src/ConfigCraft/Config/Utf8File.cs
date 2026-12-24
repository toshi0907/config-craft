using System;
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

        /// <summary>保存できなかった場合、元のファイルは変更しません。</summary>
        /// <exception cref="EncoderFallbackException">UTF-8 で表せない文字があります。</exception>
        public static void WriteAllText(string path, string text)
        {
            byte[] bytes = StrictUtf8.GetBytes(text);
            // 途中で失敗しても元の内容を失わないように、同じフォルダーの別のファイルに書き終えてから置き換える。
            string temporaryPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetRandomFileName());
            try
            {
                File.WriteAllBytes(temporaryPath, bytes);
                if (File.Exists(path))
                {
                    // 元のファイルの属性やアクセス権は引き継がれる。
                    File.Replace(temporaryPath, path, null, true);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
            }
            catch
            {
                DeleteTemporaryFile(temporaryPath);
                throw;
            }
        }

        private static void DeleteTemporaryFile(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // 保存に失敗した理由の方を通知する。
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
