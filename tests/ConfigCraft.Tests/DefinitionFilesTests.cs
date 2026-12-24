using System;
using System.IO;
using System.Linq;
using System.Text;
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
        public void UTF8でないファイルを通知する()
        {
            // Shift_JIS の「あ」。
            byte[] invalid = { 0x82, 0xA0 };

            File.WriteAllBytes(Path.Combine(_folder, "settings.json"), invalid);
            StringAssert.Contains(AssertError("settings.json"), "UTF-8");

            Write("settings.json", Settings);
            File.WriteAllBytes(Path.Combine(_folder, "dependencies.json"), invalid);
            StringAssert.Contains(AssertError("dependencies.json"), "UTF-8");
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
            File.WriteAllText(Path.Combine(_folder, name), text, new UTF8Encoding(false));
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
