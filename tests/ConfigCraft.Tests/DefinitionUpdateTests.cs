using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Definitions;
using ConfigCraft.Dependencies;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class DefinitionUpdateTests
    {
        private const string Dependencies =
            @"{ ""dependencies"": [
              { ""target"": ""b"", ""when"": { ""key"": ""a"", ""equals"": ""x"" }, ""disable"": true },
              { ""target"": ""c"", ""when"": { ""any"": [ { ""all"": [ { ""key"": ""a"", ""notEquals"": """" } ] }, { ""key"": ""n"", ""min"": 0.50 } ] }, ""require"": true, ""value"": ""a"" }
            ] }";

        private string _folder;
        private SettingDefinitions _before;

        [TestInitialize]
        public void フォルダーを作る()
        {
            _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
            _before = new SettingDefinitions(new SettingDefinition[]
            {
                new TextDefinition("a"), new TextDefinition("b"), new TextDefinition("c"),
                new NumberDefinition("n", decimalPlaces: 2)
            });
            Write("settings.json", _before.ToJson());
            Write("dependencies.json", Dependencies);
        }

        [TestCleanup]
        public void フォルダーを消す()
        {
            Directory.Delete(_folder, true);
        }

        [TestMethod]
        public void キーを使わない変更では依存関係ファイルを書き換えない()
        {
            DefinitionUpdate update = Prepare(d => d.AddSetting(null, null));
            Assert.AreEqual(_before.ToJson(), Read("settings.json"));

            update.Save();

            Assert.AreEqual(5, SettingDefinitions.Parse(Read("settings.json")).Items.Count);
            Assert.AreEqual(Dependencies, Read("dependencies.json"));
            Assert.AreEqual(2, update.RuleSet.Rules.Count);
            Assert.AreEqual(5, update.RuleSet.Definitions.Items.Count);
        }

        [TestMethod]
        public void キーの変更を依存関係の対象と条件に反映する()
        {
            DefinitionUpdate update = Prepare(d =>
            {
                // 入れ替えても、混ざらない。
                d.Settings[0].Key = "b";
                d.Settings[1].Key = "a";
            });
            update.Save();

            Assert.AreEqual(0, update.RemovedDependencies.Count);
            Assert.AreEqual(
                "{\r\n  \"dependencies\": [\r\n"
                + "    { \"target\": \"a\", \"when\": { \"key\": \"b\", \"equals\": \"x\" }, \"disable\": true },\r\n"
                + "    { \"target\": \"c\", \"when\": { \"any\": [{ \"all\": [{ \"key\": \"b\", \"notEquals\": \"\" }] }, "
                + "{ \"key\": \"n\", \"min\": 0.50 }] }, \"require\": true, \"value\": \"a\" }\r\n  ]\r\n}\r\n",
                Read("dependencies.json"));
            Assert.AreEqual(2, DefinitionFiles.Load(_folder).Rules.Count);
        }

        [TestMethod]
        public void 削除した設定を対象か条件に使う依存関係を取り除く()
        {
            DefinitionUpdate update = Prepare(d => d.Remove(d.Settings[3]));
            StringAssert.Contains(update.RemovedDependencies.Single(), "2番目");
            StringAssert.Contains(update.RemovedDependencies.Single(), "c、a、n");
            Assert.AreEqual(Dependencies, Read("dependencies.json"));
            update.Save();
            Assert.AreEqual("b", DefinitionFiles.Load(_folder).Rules.Single().Target.Key);

            // 削除した設定のキーをほかの設定に付けても、取り除く。
            Write("settings.json", _before.ToJson());
            Write("dependencies.json", Dependencies);
            update = Prepare(d =>
            {
                d.Remove(d.Settings[0]);
                d.Settings[2].Key = "a";
            });
            Assert.AreEqual(2, update.RemovedDependencies.Count);
        }

        [TestMethod]
        public void 依存関係に合わない変更は理由を示して何も保存しない()
        {
            try
            {
                Prepare(d => d.Settings[3].Type = SettingType.Text);
                Assert.Fail("例外が発生しませんでした。");
            }
            catch (DefinitionFileException ex)
            {
                StringAssert.StartsWith(ex.Message, "「settings.json」を保存できません。");
                StringAssert.Contains(ex.Message, "「dependencies.json」の内容と合いません。2番目");
            }

            Write("dependencies.json", "{");
            try
            {
                Prepare(d => d.AddSetting(null, null));
                Assert.Fail("例外が発生しませんでした。");
            }
            catch (DefinitionFileException ex)
            {
                StringAssert.Contains(ex.Message, "dependencies.json");
            }
            Assert.AreEqual(_before.ToJson(), Read("settings.json"));
        }

        [TestMethod]
        public void 依存関係ファイルがなければ作らない()
        {
            File.Delete(Path.Combine(_folder, "dependencies.json"));
            Prepare(d => d.Settings[0].Key = "x").Save();
            Assert.IsFalse(File.Exists(Path.Combine(_folder, "dependencies.json")));
            Assert.IsNotNull(DefinitionFiles.Load(_folder).Definitions.Find("x"));
        }

        [TestMethod]
        public void 依存関係ファイルを保存できなければ設定定義ファイルも元に戻す()
        {
            DefinitionUpdate update = Prepare(d => d.Settings[0].Key = "x");
            // 読み込みだけを許して開いている間は、置き換えられない。
            using (new FileStream(
                Path.Combine(_folder, "dependencies.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try
                {
                    update.Save();
                    Assert.Fail("例外が発生しませんでした。");
                }
                catch (DefinitionFileException ex)
                {
                    Assert.AreEqual("dependencies.json", ex.FileName);
                }
            }
            Assert.AreEqual(_before.ToJson(), Read("settings.json"));
            Assert.AreEqual(Dependencies, Read("dependencies.json"));
            // 書きかけのファイルを残さない。
            Assert.AreEqual(0, Directory.GetFiles(_folder, "ConfigCraft-*").Length);
        }

        [TestMethod]
        public void 準備した後に変えられた依存関係ファイルを上書きしない()
        {
            const string Changed = @"{ ""dependencies"": [] }";
            // 依存関係ファイルを書き換える変更と、書き換えない変更。
            foreach (string key in new[] { "x", "a" })
            {
                Write("dependencies.json", Dependencies);
                DefinitionUpdate update = Prepare(d =>
                {
                    d.Settings[0].Key = key;
                    d.AddSetting(null, null);
                });
                Write("dependencies.json", Changed);
                try
                {
                    update.Save();
                    Assert.Fail("例外が発生しませんでした。");
                }
                catch (DefinitionFileException ex)
                {
                    StringAssert.StartsWith(ex.Message, "「settings.json」を保存できません。");
                    StringAssert.Contains(ex.Message, "「dependencies.json」がほかで変えられた");
                }
                Assert.AreEqual(Changed, Read("dependencies.json"));
                Assert.AreEqual(_before.ToJson(), Read("settings.json"));
            }
        }

        private DefinitionUpdate Prepare(Action<DefinitionDraft> edit)
        {
            var draft = new DefinitionDraft(_before);
            edit(draft);
            return DefinitionFiles.PrepareUpdate(_folder, _before, draft.CreateDefinitions(), draft.KeyChanges);
        }

        private string Read(string name)
        {
            return File.ReadAllText(Path.Combine(_folder, name), Encoding.GetEncoding(932));
        }

        private void Write(string name, string text)
        {
            File.WriteAllText(Path.Combine(_folder, name), text, Encoding.GetEncoding(932));
        }
    }
}
