using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Config;
using ConfigCraft.Dependencies;

namespace ConfigCraft
{
    /// <summary>
    /// 定義ファイルに保存する内容を表します。<see cref="DefinitionFiles.PrepareUpdate"/> で作成し、
    /// 誤りがなく、保存した後に読み込めることは確認済みです。<see cref="Save"/> を呼び出すまでファイルは変わりません。
    /// </summary>
    public sealed class DefinitionUpdate
    {
        private readonly string _folder;
        private readonly string _settingsJson;

        // 準備した時の依存関係ファイルの内容。ファイルがなければ null。
        private readonly string _originalDependenciesJson;

        // 書き換えなければ null。
        private readonly string _dependenciesJson;

        internal DefinitionUpdate(
            string folder,
            string settingsJson,
            string originalDependenciesJson,
            string dependenciesJson,
            DependencyRuleSet ruleSet,
            IEnumerable<string> removedDependencies)
        {
            _folder = folder;
            _settingsJson = settingsJson;
            _originalDependenciesJson = originalDependenciesJson;
            _dependenciesJson = dependenciesJson;
            RuleSet = ruleSet;
            RemovedDependencies = removedDependencies.ToList().AsReadOnly();
        }

        /// <summary>保存する定義と依存関係。</summary>
        public DependencyRuleSet RuleSet { get; private set; }

        /// <summary>削除した設定を使っているため、依存関係ファイルから取り除く依存関係の説明。</summary>
        public ReadOnlyCollection<string> RemovedDependencies { get; private set; }

        /// <summary>設定定義ファイルを保存し、変更があれば依存関係ファイルも保存します。</summary>
        /// <remarks>
        /// 保存できた後は、もう一度呼び出さないでください。続けて保存する時は、<see cref="DefinitionFiles.PrepareUpdate"/> からやり直します。
        /// </remarks>
        /// <exception cref="DefinitionFileException">
        /// 保存できないか、準備した後に依存関係ファイルがほかで変えられました。どちらのファイルも元の内容のままです。
        /// 依存関係ファイルを保存できず、設定定義ファイルも元に戻せなかった場合は、両方の理由を Message に含みます。
        /// </exception>
        public void Save()
        {
            // 準備した後の確認に時間がかかることもある。その間に保存された依存関係を失わず、新しい定義に合わないまま残さない。
            if (DefinitionFiles.ReadDependenciesText(_folder) != _originalDependenciesJson)
            {
                throw DefinitionFileException.CreateForSaving(
                    DefinitionFiles.SettingsFileName,
                    string.Format(
                        "保存する準備をした後に「{0}」がほかで変えられたためです。もう一度保存してください。",
                        DefinitionFiles.DependenciesFileName),
                    null);
            }
            // 片方だけを変えた後で気付かないように、どちらのファイルも変える前に、両方の内容を保存できることを確かめる。
            byte[] settings = null;
            byte[] dependencies = null;
            Write(DefinitionFiles.SettingsFileName, () => settings = ShiftJisFile.GetBytes(_settingsJson));
            if (_dependenciesJson != null)
            {
                Write(DefinitionFiles.DependenciesFileName, () => dependencies = ShiftJisFile.GetBytes(_dependenciesJson));
            }
            string settingsPath = Path.Combine(_folder, DefinitionFiles.SettingsFileName);
            byte[] original = null;
            Write(DefinitionFiles.SettingsFileName, () =>
            {
                original = dependencies != null && File.Exists(settingsPath)
                    ? File.ReadAllBytes(settingsPath)
                    : null;
                SafeFile.WriteAllBytes(settingsPath, settings);
            });
            if (dependencies == null)
            {
                return;
            }
            try
            {
                Write(DefinitionFiles.DependenciesFileName, () => SafeFile.WriteAllBytes(
                    Path.Combine(_folder, DefinitionFiles.DependenciesFileName), dependencies));
            }
            catch (DefinitionFileException ex)
            {
                // 片方だけを変えると次に起動できなくなるため、元に戻す。
                try
                {
                    Write(DefinitionFiles.SettingsFileName, () =>
                    {
                        if (original == null)
                        {
                            File.Delete(settingsPath);
                        }
                        else
                        {
                            // 新しいファイルを作れない時や空き容量がない時も戻せるように、直接書き込む。
                            File.WriteAllBytes(settingsPath, original);
                        }
                    });
                }
                catch (DefinitionFileException restoreError)
                {
                    throw DefinitionFileException.CreateForRestoring(ex, restoreError);
                }
                throw;
            }
        }

        /// <summary>ファイルに書き込む処理を行い、失敗を <see cref="DefinitionFileException"/> で通知します。</summary>
        internal static void Write(string fileName, Action write)
        {
            try
            {
                write();
            }
            catch (EncoderFallbackException ex)
            {
                throw DefinitionFileException.CreateForSaving(
                    fileName, "Shift-JIS で保存できない文字が含まれています。", ex);
            }
            catch (IOException ex)
            {
                throw DefinitionFileException.CreateForSaving(fileName, ex.Message, ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw DefinitionFileException.CreateForSaving(fileName, ex.Message, ex);
            }
        }
    }
}
