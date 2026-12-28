using System;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Config;

namespace ConfigCraft
{
    /// <summary>
    /// 設定ファイルを読み書きします。失敗した理由は、そのまま画面に表示できる形で通知します。
    /// </summary>
    public static class ConfigFile
    {
        /// <exception cref="ConfigFileException">ファイルを読み込めないか、形式の誤った行があります。</exception>
        public static ConfigDocument Load(string path)
        {
            try
            {
                return ConfigDocument.Load(path);
            }
            catch (Exception ex)
            {
                string reason = GetReason(ex);
                if (reason == null)
                {
                    throw;
                }
                throw CreateException(path, "開けません。", reason, ex);
            }
        }

        /// <exception cref="ConfigFileException">ファイルに書き込めません。</exception>
        public static void Save(string path, ConfigDocument document)
        {
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }
            try
            {
                document.Save(path);
            }
            catch (Exception ex)
            {
                string reason = ex is EncoderFallbackException ? GetEncodingError(document) : GetReason(ex);
                if (reason == null)
                {
                    throw;
                }
                throw CreateException(path, "保存できません。", reason, ex);
            }
        }

        /// <summary>読み書きに失敗した理由を返します。想定していない例外なら null を返します。</summary>
        private static string GetReason(Exception ex)
        {
            if (ex is FileNotFoundException)
            {
                return "ファイルがありません。";
            }
            if (ex is DecoderFallbackException)
            {
                return "文字コードが UTF-8、Shift-JIS、EUC-JP のどれでもありません。UTF-8 で保存し直してください。";
            }
            if (ex is ConfigFormatException || ex is IOException || ex is UnauthorizedAccessException)
            {
                return ex.Message;
            }
            return null;
        }

        /// <summary>文字コードで表せない文字がある設定を、直せるように知らせます。値は機密情報かもしれないため含めません。</summary>
        private static string GetEncodingError(ConfigDocument document)
        {
            EntryLine entry = document.Entries.FirstOrDefault(e => !document.Encoding.CanEncode(e.ToText()));
            string place = string.Empty;
            if (entry != null)
            {
                place = "「" + entry.Key + "」に、";
            }
            else
            {
                // 「記載済」のコメントに書く、カテゴリの名称のことがある。
                int index = document.Lines.ToList().FindIndex(l => !document.Encoding.CanEncode(l.ToText()));
                place = index < 0 ? place : string.Format("{0}行目のコメントに、", index + 1);
            }
            return string.Format(
                "{0}ファイルの文字コード（{1}）で保存できない文字が含まれています。", place, document.Encoding.Name);
        }

        private static ConfigFileException CreateException(
            string path, string failure, string reason, Exception innerException)
        {
            string message = string.Format(
                "「{0}」を{1}{2}{2}{3}", Path.GetFileName(path), failure, Environment.NewLine, reason);
            return new ConfigFileException(message, innerException);
        }
    }
}
