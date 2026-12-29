using System;
using System.IO;
using System.Text;
using ConfigCraft.Config;
using ConfigCraft.Definitions;

namespace ConfigCraft
{
    /// <summary>
    /// 決まった名前の設定定義ファイルを読み書きします。
    /// </summary>
    public static class DefinitionFile
    {
        /// <summary>設定定義ファイルの名前。</summary>
        public const string FileName = "settings.json";

        /// <summary>設定定義ファイルを読み込みます。</summary>
        /// <param name="folder">設定定義ファイルを置いたフォルダー。</param>
        /// <exception cref="DefinitionFileException">ファイルがないか、読み込めないか、内容に誤りがあります。</exception>
        public static SettingDefinitions Load(string folder)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            try
            {
                return SettingDefinitions.Load(Path.Combine(folder, FileName));
            }
            catch (FileNotFoundException ex)
            {
                throw new DefinitionFileException(
                    FileName, "ファイルがありません。次のフォルダーに置いてください: " + folder, ex);
            }
            catch (DecoderFallbackException ex)
            {
                throw new DefinitionFileException(
                    FileName, "文字コードが Shift-JIS ではありません。Shift-JIS（メモ帳では「ANSI」）で保存し直してください。", ex);
            }
            catch (SettingDefinitionException ex)
            {
                throw new DefinitionFileException(FileName, ex.Message, ex);
            }
            catch (IOException ex)
            {
                throw new DefinitionFileException(FileName, ex.Message, ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new DefinitionFileException(FileName, ex.Message, ex);
            }
        }

        /// <summary>変更した定義を、設定定義ファイルに保存します。保存した後に読み込めることは、先に確かめます。</summary>
        /// <param name="folder">設定定義ファイルを置いたフォルダー。</param>
        /// <param name="definitions">変更した定義。</param>
        /// <returns>保存した内容を読み込んだ定義。</returns>
        /// <exception cref="DefinitionFileException">定義に誤りがあるか、保存できません。ファイルは元の内容のままです。</exception>
        public static SettingDefinitions Save(string folder, SettingDefinitions definitions)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            string json = definitions.ToJson();
            try
            {
                // 作成した定義では検査していない誤りも、読み込む時と同じ検査で見つける。
                SettingDefinitions saved = SettingDefinitions.Parse(json);
                ShiftJisFile.WriteAllText(Path.Combine(folder, FileName), json);
                return saved;
            }
            catch (SettingDefinitionException ex)
            {
                throw DefinitionFileException.CreateForSaving(FileName, ex.Message, ex);
            }
            catch (EncoderFallbackException ex)
            {
                throw DefinitionFileException.CreateForSaving(
                    FileName, "Shift-JIS で保存できない文字が含まれています。", ex);
            }
            catch (IOException ex)
            {
                throw DefinitionFileException.CreateForSaving(FileName, ex.Message, ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw DefinitionFileException.CreateForSaving(FileName, ex.Message, ex);
            }
        }
    }
}
