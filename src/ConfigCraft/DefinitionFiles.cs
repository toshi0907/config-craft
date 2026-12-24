using System;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;

namespace ConfigCraft
{
    /// <summary>
    /// 決まった名前の設定定義ファイルと依存関係ファイルを、同じフォルダーからまとめて読み込みます。
    /// </summary>
    public static class DefinitionFiles
    {
        /// <summary>設定定義ファイルの名前。</summary>
        public const string SettingsFileName = "settings.json";

        /// <summary>依存関係ファイルの名前。</summary>
        public const string DependenciesFileName = "dependencies.json";

        /// <summary>
        /// 2つのファイルを読み込みます。依存関係ファイルがない場合は、依存関係なしとして扱います。
        /// 設定の定義は、戻り値の Definitions で取得できます。
        /// </summary>
        /// <param name="folder">2つのファイルを置いたフォルダー。</param>
        /// <exception cref="DefinitionFileException">
        /// 設定定義ファイルがないか、どちらかのファイルを読み込めないか、内容に誤りがあります。
        /// </exception>
        public static DependencyRuleSet Load(string folder)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }

            SettingDefinitions definitions = Read(folder, SettingsFileName, SettingDefinitions.Load);
            try
            {
                return Read(folder, DependenciesFileName, path => DependencyFile.Load(path, definitions));
            }
            catch (DefinitionFileException ex)
            {
                if (ex.InnerException is FileNotFoundException)
                {
                    return new DependencyRuleSet(definitions, Enumerable.Empty<DependencyRule>());
                }
                throw;
            }
        }

        private static T Read<T>(string folder, string fileName, Func<string, T> load)
        {
            try
            {
                return load(Path.Combine(folder, fileName));
            }
            catch (FileNotFoundException ex)
            {
                throw new DefinitionFileException(
                    fileName, "ファイルがありません。次のフォルダーに置いてください: " + folder, ex);
            }
            catch (DecoderFallbackException ex)
            {
                throw new DefinitionFileException(
                    fileName, "文字コードが UTF-8 ではありません。UTF-8 で保存し直してください。", ex);
            }
            catch (FormatException ex)
            {
                // SettingDefinitionException と DependencyException。
                throw new DefinitionFileException(fileName, ex.Message, ex);
            }
            catch (IOException ex)
            {
                throw new DefinitionFileException(fileName, ex.Message, ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new DefinitionFileException(fileName, ex.Message, ex);
            }
        }
    }
}
