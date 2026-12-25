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
        // .NET Framework 4.5.1 で使えるパスの長さは、これより短い。
        private const int MaxPathLength = 260;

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
        /// <exception cref="IOException">
        /// 書き込めません。書きかけのファイルを削除できなかった場合は、その名前を Message に含みます。
        /// </exception>
        /// <exception cref="EncoderFallbackException">UTF-8 で表せない文字があります。</exception>
        public static void WriteAllText(string path, string text)
        {
            WriteAllBytes(path, StrictUtf8.GetBytes(text));
        }

        /// <summary>内容をそのまま書き込みます。保存できなかった場合の扱いは <see cref="WriteAllText"/> と同じです。</summary>
        public static void WriteAllBytes(string path, byte[] bytes)
        {
            // 途中で失敗しても元の内容を失わないように、同じフォルダーの別のファイルに書き終えてから置き換える。
            string temporaryPath = GetTemporaryPath(path);
            // ここで失敗した場合は、削除するファイルはない。
            var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (stream)
                {
                    stream.Write(bytes, 0, bytes.Length);
                }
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
            catch (Exception ex)
            {
                if (!DeleteTemporaryFile(temporaryPath))
                {
                    // 保存しようとした内容が残っているかもしれないため、利用者が削除できるように知らせる。
                    throw new IOException(
                        string.Format(
                            "書きかけのファイル「{0}」が同じフォルダーに残っている可能性があります。残っていれば削除してください。{1}{2}",
                            Path.GetFileName(temporaryPath), Environment.NewLine, ex.Message),
                        ex);
                }
                throw;
            }
        }

        private static string GetTemporaryPath(string path)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(path));
            string randomName = Path.GetRandomFileName();
            // 強制終了などで残った時に、利用者が見つけて削除できる名前にする。
            string temporaryPath = Path.Combine(
                folder, "ConfigCraft-" + Path.GetFileNameWithoutExtension(randomName) + ".tmp");
            // 保存先のパスが長い時に、一時ファイルのパスだけが上限を超えて保存できなくなることを防ぐ。
            return temporaryPath.Length < MaxPathLength ? temporaryPath : Path.Combine(folder, randomName);
        }

        /// <returns>削除できれば true。ネットワークの切断などで、残っているかどうかを確かめられない場合も false。</returns>
        private static bool DeleteTemporaryFile(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
