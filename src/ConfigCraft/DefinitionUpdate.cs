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

        // 書き換えなければ null。
        private readonly string _dependenciesJson;

        internal DefinitionUpdate(
            string folder,
            string settingsJson,
            string dependenciesJson,
            DependencyRuleSet ruleSet,
            IEnumerable<string> removedDependencies)
        {
            _folder = folder;
            _settingsJson = settingsJson;
            _dependenciesJson = dependenciesJson;
            RuleSet = ruleSet;
            RemovedDependencies = removedDependencies.ToList().AsReadOnly();
        }

        /// <summary>保存する定義と依存関係。</summary>
        public DependencyRuleSet RuleSet { get; private set; }

        /// <summary>削除した設定を使っているため、依存関係ファイルから取り除く依存関係の説明。</summary>
        public ReadOnlyCollection<string> RemovedDependencies { get; private set; }

        /// <summary>設定定義ファイルを保存し、変更があれば依存関係ファイルも保存します。</summary>
        /// <exception cref="DefinitionFileException">
        /// 保存できません。どちらのファイルも元の内容のままです。
        /// 依存関係ファイルを保存できず、設定定義ファイルも元に戻せなかった場合は、両方の理由を Message に含みます。
        /// </exception>
        public void Save()
        {
            string settingsPath = Path.Combine(_folder, DefinitionFiles.SettingsFileName);
            byte[] original = null;
            Write(DefinitionFiles.SettingsFileName, () =>
            {
                original = _dependenciesJson != null && File.Exists(settingsPath)
                    ? File.ReadAllBytes(settingsPath)
                    : null;
                Utf8File.WriteAllText(settingsPath, _settingsJson);
            });
            if (_dependenciesJson == null)
            {
                return;
            }
            try
            {
                Write(DefinitionFiles.DependenciesFileName, () => Utf8File.WriteAllText(
                    Path.Combine(_folder, DefinitionFiles.DependenciesFileName), _dependenciesJson));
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
                    fileName, "UTF-8 で保存できない文字が含まれています。", ex);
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
