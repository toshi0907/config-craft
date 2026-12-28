using System;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class DefinitionFilesTests
    {
        private const string Settings =
            @"{""settings"":[{""key"":""tls"",""type"":""flag""},{""key"":""host"",""type"":""text""}]}";
        private const string Dependencies =
            @"{""dependencies"":[{""target"":""host"",""when"":{""key"":""tls"",""equals"":1},""disable"":true}]}";

        private string _folder;

        [TestInitialize]
        public void フォルダーを作る()
        {
            _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
        }

        [TestCleanup]
        public void フォルダーを消す()
        {
            Directory.Delete(_folder, true);
        }

        [TestMethod]
        public void 指定したフォルダーの2つのファイルを読み込める()
        {
            Write("settings.json", Settings);
            Write("dependencies.json", Dependencies);

            DependencyRuleSet ruleSet = DefinitionFiles.Load(_folder);

            CollectionAssert.AreEqual(
                new[] { "tls", "host" }, ruleSet.Definitions.Items.Select(d => d.Key).ToArray());
            Assert.AreEqual("host", ruleSet.Rules.Single().Target.Key);
        }

        [TestMethod]
        public void 依存関係ファイルがなければ依存関係なしとして扱う()
        {
            Write("settings.json", Settings);

            DependencyRuleSet ruleSet = DefinitionFiles.Load(_folder);

            Assert.AreEqual(2, ruleSet.Definitions.Items.Count);
            Assert.AreEqual(0, ruleSet.Rules.Count);
        }

        [TestMethod]
        public void 設定定義ファイルがなければファイル名と置き場所を通知する()
        {
            Write("dependencies.json", Dependencies);

            StringAssert.Contains(AssertError("settings.json"), _folder);
        }

        [TestMethod]
        public void 内容の誤りをファイル名と理由で通知する()
        {
            Write("settings.json", @"{""settings"":[{""key"":""tls"",""type"":""none""}]}");
            StringAssert.Contains(AssertError("settings.json"), "1番目の設定: 種類「none」はありません。");

            Write("settings.json", Settings);
            Write("dependencies.json", @"{""dependencies"":[{""target"":""none""}]}");
            StringAssert.Contains(
                AssertError("dependencies.json"), "1番目の依存関係: キー「none」の設定は定義されていません。");

            Write("dependencies.json", "");
            AssertError("dependencies.json");
        }

        [TestMethod]
        public void 読み込めなくなるほど条件の入れ子が深ければ保存しない()
        {
            const string Settings = @"{""settings"":[{""key"":""a"",""type"":""flag""},{""key"":""b"",""type"":""flag""}]}";
            File.WriteAllText(Path.Combine(_folder, "settings.json"), Settings);
            foreach (int depth in new[] { 30, 200 })
            {
                var draft = new DependencyDraft(DefinitionFiles.LoadSettings(_folder));
                DependencyRuleDraft rule = draft.AddRule(null);
                rule.TargetKey = "a";
                rule.Disables = true;
                ConditionDraft condition = rule.Condition.Children[0];
                for (int i = 0; i < depth; i++)
                {
                    condition.Kind = ConditionKind.All;
                    condition = draft.AddCondition(condition, null);
                }
                condition.Key = "b";
                condition.Value = "1";
                string path = Path.Combine(_folder, "dependencies.json");
                if (depth == 30)
                {
                    DefinitionFiles.SaveDependencies(_folder, draft);
                    Assert.AreEqual(1, DefinitionFiles.Load(_folder).Rules.Count);
                    File.Delete(path);
                    continue;
                }
                try
                {
                    DefinitionFiles.SaveDependencies(_folder, draft);
                    Assert.Fail("DefinitionFileException が発生しませんでした。");
                }
                catch (DefinitionFileException)
                {
                    Assert.IsFalse(File.Exists(path));
                }
            }
        }

        [TestMethod]
        public void ShiftJISでないファイルを通知する()
        {
            var invalids = new[]
            {
                // UTF-8 の「あい」。Shift-JIS としても読めるため、文字化けしたまま読み込まないようにする。
                new byte[] { 0xE3, 0x81, 0x82, 0xE3, 0x81, 0x84 },
                // UTF-8 の BOM。
                new byte[] { 0xEF, 0xBB, 0xBF },
                // 2バイト目が正しくない。
                new byte[] { 0x82, 0x20 }
            };
            foreach (byte[] invalid in invalids)
            {
                WriteBytes("settings.json", invalid.Concat(Encoding.ASCII.GetBytes(Settings)).ToArray());
                StringAssert.Contains(AssertError("settings.json"), "Shift-JIS ではありません");

                Write("settings.json", Settings);
                WriteBytes("dependencies.json", invalid.Concat(Encoding.ASCII.GetBytes(Dependencies)).ToArray());
                StringAssert.Contains(AssertError("dependencies.json"), "Shift-JIS ではありません");
                File.Delete(Path.Combine(_folder, "dependencies.json"));
            }
        }

        [TestMethod]
        public void ShiftJISで読み書きする()
        {
            // 「ﾃｽ」は UTF-8 としても、「表」の2バイト目は「\」としても読めるバイト列になる。
            foreach (string label in new[] { "ﾃｽ", "表示名" })
            {
                Write("settings.json", @"{""settings"":[{""key"":""a"",""type"":""flag"",""label"":""" + label + @"""}]}");
                SettingDefinitions definitions = DefinitionFiles.LoadSettings(_folder);
                Assert.AreEqual(label, definitions.Find("a").Label);

                var draft = new DefinitionDraft(definitions);
                DefinitionFiles.PrepareUpdate(
                    _folder, definitions, draft.CreateDefinitions(), draft.KeyChanges).Save();

                StringAssert.Contains(
                    File.ReadAllText(Path.Combine(_folder, "settings.json"), Encoding.GetEncoding(932)), label);
                Assert.AreEqual(label, DefinitionFiles.LoadSettings(_folder).Find("a").Label);
            }
        }

        [TestMethod]
        public void 保存すると読み込めなくなる定義は保存しない()
        {
            // 「繧｢」の Shift-JIS のバイト列は、UTF-8 の「ア」と同じになる。
            Write("settings.json", @"{""settings"":[{""key"":""a"",""type"":""flag"",""label"":""\u7e67\uff62""}]}");
            byte[] original = File.ReadAllBytes(Path.Combine(_folder, "settings.json"));
            SettingDefinitions definitions = DefinitionFiles.LoadSettings(_folder);
            var draft = new DefinitionDraft(definitions);
            DefinitionUpdate update = DefinitionFiles.PrepareUpdate(
                _folder, definitions, draft.CreateDefinitions(), draft.KeyChanges);
            try
            {
                update.Save();
            }
            catch (DefinitionFileException ex)
            {
                StringAssert.Contains(ex.Message, "UTF-8 と区別できず");
                CollectionAssert.AreEqual(original, File.ReadAllBytes(Path.Combine(_folder, "settings.json")));
                return;
            }
            Assert.Fail("DefinitionFileException が発生しませんでした。");
        }

        [TestMethod]
        public void 依存関係ファイルを保存できない内容なら設定定義ファイルを書き換えない()
        {
            foreach (string value in new[] { "\\u7e67\\uff62", "\\u2764" })
            {
                Write("settings.json", @"{""settings"":[{""key"":""a"",""type"":""flag""},{""key"":""b"",""type"":""text""}]}");
                Write("dependencies.json",
                    @"{""dependencies"":[{""target"":""b"",""when"":{""key"":""a"",""equals"":1},""value"":""" + value + @"""}]}");
                string path = Path.Combine(_folder, "settings.json");
                // 書き換えてから元に戻した場合も見つける。
                var time = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                File.SetLastWriteTimeUtc(path, time);
                DependencyDraft dependencies = DefinitionFiles.LoadDependencyDraft(_folder, DefinitionFiles.LoadSettings(_folder));
                Assert.AreEqual(1, dependencies.Rules.Count);

                SettingDefinitions definitions = DefinitionFiles.LoadSettings(_folder);
                var draft = new DefinitionDraft(definitions);
                draft.Settings.Single(s => s.Key == "a").Key = "c";
                DefinitionUpdate update = DefinitionFiles.PrepareUpdate(
                    _folder, definitions, draft.CreateDefinitions(), draft.KeyChanges);
                try
                {
                    update.Save();
                    Assert.Fail("DefinitionFileException が発生しませんでした。");
                }
                catch (DefinitionFileException ex)
                {
                    StringAssert.Contains(ex.Message, "dependencies.json");
                    Assert.AreEqual(time, File.GetLastWriteTimeUtc(path));
                }
            }
        }

        [TestMethod]
        public void 使用中で開けないファイルを通知する()
        {
            Write("settings.json", Settings);
            Write("dependencies.json", Dependencies);
            foreach (string name in new[] { "settings.json", "dependencies.json" })
            {
                using (File.Open(Path.Combine(_folder, name), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    AssertError(name);
                }
            }
        }

        [TestMethod]
        public void ファイルと同じ名前のフォルダーがあれば通知する()
        {
            Write("settings.json", Settings);
            Directory.CreateDirectory(Path.Combine(_folder, "dependencies.json"));

            AssertError("dependencies.json");
        }

        [TestMethod]
        public void 長い理由は画面に収まる長さに切り詰める()
        {
            // JSON の形式の誤りでは、理由にファイル全体の内容が含まれることがある。
            Write("settings.json", "{" + new string('a', 10000));

            Assert.IsTrue(AssertError("settings.json").Length < 400);
        }

        private void Write(string name, string text)
        {
            File.WriteAllText(Path.Combine(_folder, name), text, Encoding.GetEncoding(932));
        }

        private void WriteBytes(string name, byte[] bytes)
        {
            File.WriteAllBytes(Path.Combine(_folder, name), bytes);
        }

        private string AssertError(string fileName)
        {
            try
            {
                DefinitionFiles.Load(_folder);
            }
            catch (DefinitionFileException ex)
            {
                Assert.AreEqual(fileName, ex.FileName);
                StringAssert.Contains(ex.Message, fileName);
                return ex.Message;
            }
            Assert.Fail("DefinitionFileException が発生しませんでした: " + fileName);
            return null;
        }
    }
}
