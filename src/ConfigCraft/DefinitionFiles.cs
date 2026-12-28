using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ConfigCraft.Config;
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

            // 内容が多い時に待つ時間を減らすため、設定定義ファイルを読み込んでいる間に解析を始める。
            Func<object> dependencies = Start(
                () => PropertyReader.ParseObject(ShiftJisFile.ReadAllText(Path.Combine(folder, DependenciesFileName))));
            SettingDefinitions definitions = LoadSettings(folder);
            try
            {
                return Read(folder, DependenciesFileName, path => DependencyFile.Read(dependencies, definitions));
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

        /// <summary>設定定義ファイルだけを読み込みます。</summary>
        /// <exception cref="DefinitionFileException">ファイルがないか、読み込めないか、内容に誤りがあります。</exception>
        public static SettingDefinitions LoadSettings(string folder)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            return Read(folder, SettingsFileName, SettingDefinitions.Load);
        }

        /// <summary>
        /// 変更した定義を、設定定義ファイルに保存する準備をします。依存関係ファイルがあれば、キーの変更と設定の削除に合わせます。
        /// 保存した後に読み込めることを確かめますが、ファイルはまだ変えません。
        /// </summary>
        /// <param name="folder">2つのファイルを置いたフォルダー。</param>
        /// <param name="before">変更前の定義。</param>
        /// <param name="after">変更後の定義。</param>
        /// <param name="keyChanges">設定のキーの変更。</param>
        /// <exception cref="DefinitionFileException">
        /// 変更後の定義に誤りがあるか、依存関係ファイルを読み込めないか、依存関係が変更後の定義に合いません。
        /// </exception>
        public static DefinitionUpdate PrepareUpdate(
            string folder, SettingDefinitions before, SettingDefinitions after, NameChanges keyChanges)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            if (before == null)
            {
                throw new ArgumentNullException("before");
            }
            if (after == null)
            {
                throw new ArgumentNullException("after");
            }
            if (keyChanges == null)
            {
                throw new ArgumentNullException("keyChanges");
            }

            string originalJson = null;
            Func<object> dependencies = Start(() =>
            {
                originalJson = ReadDependenciesText(folder);
                return originalJson == null ? null : PropertyReader.ParseObject(originalJson);
            });
            string settingsJson = after.ToJson();
            SettingDefinitions definitions;
            try
            {
                // 作成した定義では検査していない誤りも、読み込む時と同じ検査で見つける。
                definitions = SettingDefinitions.Parse(settingsJson);
            }
            catch (SettingDefinitionException ex)
            {
                throw DefinitionFileException.CreateForSaving(SettingsFileName, ex.Message, ex);
            }

            var removed = new List<string>();
            try
            {
                object root = dependencies();
                if (originalJson == null)
                {
                    return new DefinitionUpdate(
                        folder,
                        settingsJson,
                        null,
                        null,
                        new DependencyRuleSet(definitions, Enumerable.Empty<DependencyRule>()),
                        Enumerable.Empty<string>());
                }
                string json = DependencyFileRewriter.Rewrite(
                    originalJson, root, before, definitions, keyChanges, removed);
                PropertyReader.ThrowIfTooLong(json);
                return new DefinitionUpdate(
                    folder,
                    settingsJson,
                    originalJson,
                    json == originalJson ? null : json,
                    DependencyFile.Read(() => root, definitions),
                    removed);
            }
            catch (DependencyException ex)
            {
                throw CreateMismatchException(ex);
            }
            catch (ArgumentException ex)
            {
                throw CreateMismatchException(ex);
            }
        }

        /// <summary>依存関係ファイルを、編集するために読み込みます。ファイルがない場合は、依存関係なしとして扱います。</summary>
        /// <param name="folder">依存関係ファイルを置いたフォルダー。</param>
        /// <param name="definitions">同じフォルダーから読み込んだ定義。</param>
        /// <exception cref="DefinitionFileException">ファイルを読み込めないか、内容に誤りがあります。</exception>
        public static DependencyDraft LoadDependencyDraft(string folder, SettingDefinitions definitions)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            if (definitions == null)
            {
                throw new ArgumentNullException("definitions");
            }
            try
            {
                return Read(
                    folder,
                    DependenciesFileName,
                    path => DependencyDraft.Parse(ShiftJisFile.ReadAllText(path), definitions));
            }
            catch (DefinitionFileException ex)
            {
                if (ex.InnerException is FileNotFoundException)
                {
                    return new DependencyDraft(definitions);
                }
                throw;
            }
        }

        /// <summary>編集した依存関係を、依存関係ファイルに保存します。設定定義ファイルは変えません。</summary>
        /// <returns>保存した依存関係。</returns>
        /// <exception cref="DefinitionDraftException">内容に誤りがあります。ファイルは変わりません。</exception>
        /// <exception cref="DefinitionFileException">
        /// 保存できないか、編集している間に、どちらかの定義ファイルがほかで変えられました。ファイルは元の内容のままです。
        /// </exception>
        public static DependencyRuleSet SaveDependencies(string folder, DependencyDraft draft)
        {
            if (folder == null)
            {
                throw new ArgumentNullException("folder");
            }
            if (draft == null)
            {
                throw new ArgumentNullException("draft");
            }
            DependencyRuleSet ruleSet;
            string json = draft.ToJson(out ruleSet);
            try
            {
                // 大きすぎる、条件の入れ子が深すぎるなど、ファイルとして読み込めなくなる誤りも、保存する前に見つける。
                PropertyReader.ParseObject(json);
            }
            catch (ArgumentException ex)
            {
                throw DefinitionFileException.CreateForSaving(DependenciesFileName, ex.Message, ex);
            }
            ThrowIfChangedElsewhere(folder, draft);
            DefinitionUpdate.Write(
                DependenciesFileName, () => ShiftJisFile.WriteAllText(Path.Combine(folder, DependenciesFileName), json));
            draft.SourceJson = json;
            return ruleSet;
        }

        /// <summary>
        /// ほかで保存された依存関係を失ったり、今の設定の定義に合わない依存関係を保存して起動できなくなったりすることを防ぎます。
        /// </summary>
        private static void ThrowIfChangedElsewhere(string folder, DependencyDraft draft)
        {
            string changed =
                IsChanged(folder, draft.Definitions) ? SettingsFileName
                : ReadDependenciesText(folder) != draft.SourceJson ? DependenciesFileName
                : null;
            if (changed != null)
            {
                throw DefinitionFileException.CreateForSaving(
                    DependenciesFileName,
                    string.Format("編集している間に「{0}」がほかで変えられたためです。編集する画面を開き直してください。", changed),
                    null);
            }
        }

        /// <summary>設定定義ファイルが、読み込んだ定義と違うかどうかを返します。書き方だけの違いは無視します。</summary>
        private static bool IsChanged(string folder, SettingDefinitions definitions)
        {
            // 多くの場合は変わっていないため、解析せずに済ませる。
            return (definitions.SourceJson == null
                    || Read(folder, SettingsFileName, ShiftJisFile.ReadAllText) != definitions.SourceJson)
                && LoadSettings(folder).ToJson() != definitions.ToJson();
        }

        /// <summary>依存関係ファイルの内容を返します。ファイルがなければ null を返します。</summary>
        internal static string ReadDependenciesText(string folder)
        {
            try
            {
                return Read(folder, DependenciesFileName, ShiftJisFile.ReadAllText);
            }
            catch (DefinitionFileException ex)
            {
                if (ex.InnerException is FileNotFoundException)
                {
                    return null;
                }
                throw;
            }
        }

        /// <summary>別のスレッドで処理を始め、終わるのを待って結果を返す関数を返します。例外は、その関数を呼び出した時に出します。</summary>
        private static Func<object> Start(Func<object> action)
        {
            Task<object> task = Task.Factory.StartNew(action);
            return () => task.GetAwaiter().GetResult();
        }

        private static DefinitionFileException CreateMismatchException(Exception ex)
        {
            return DefinitionFileException.CreateForSaving(
                SettingsFileName, string.Format("「{0}」の内容と合いません。{1}", DependenciesFileName, ex.Message), ex);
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
                    fileName, "文字コードが Shift-JIS ではありません。Shift-JIS（メモ帳では「ANSI」）で保存し直してください。", ex);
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
