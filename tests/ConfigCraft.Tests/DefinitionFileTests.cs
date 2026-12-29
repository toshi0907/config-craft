using System;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Definitions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class DefinitionFileTests
    {
        private const string Settings =
            @"{""settings"":[{""key"":""tls"",""type"":""flag""},{""key"":""host"",""type"":""text""}]}";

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
        public void 指定したフォルダーのファイルを読み込める()
        {
            Write("settings.json", Settings);

            SettingDefinitions definitions = DefinitionFile.Load(_folder);

            CollectionAssert.AreEqual(new[] { "tls", "host" }, definitions.Items.Select(d => d.Key).ToArray());
        }

        [TestMethod]
        public void 以前の版で使っていた依存関係ファイルは読み書きしない()
        {
            Write("settings.json", Settings);
            Write("dependencies.json", "{");

            DefinitionFile.Save(_folder, DefinitionFile.Load(_folder));

            Assert.AreEqual("{", File.ReadAllText(Path.Combine(_folder, "dependencies.json")));
        }

        [TestMethod]
        public void 設定定義ファイルがなければファイル名と置き場所を通知する()
        {
            StringAssert.Contains(AssertError("settings.json"), _folder);
        }

        [TestMethod]
        public void 内容の誤りをファイル名と理由で通知する()
        {
            Write("settings.json", @"{""settings"":[{""key"":""tls"",""type"":""none""}]}");
            StringAssert.Contains(AssertError("settings.json"), "1番目の設定: 種類「none」はありません。");

            Write("settings.json", "");
            AssertError("settings.json");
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
            }
        }

        [TestMethod]
        public void ShiftJISで読み書きする()
        {
            // 「ﾃｽ」は UTF-8 としても、「表」の2バイト目は「\」としても読めるバイト列になる。
            foreach (string label in new[] { "ﾃｽ", "表示名" })
            {
                Write("settings.json", @"{""settings"":[{""key"":""a"",""type"":""flag"",""label"":""" + label + @"""}]}");
                SettingDefinitions definitions = DefinitionFile.Load(_folder);
                Assert.AreEqual(label, definitions.Find("a").Label);

                DefinitionFile.Save(_folder, definitions);

                StringAssert.Contains(
                    File.ReadAllText(Path.Combine(_folder, "settings.json"), Encoding.GetEncoding(932)), label);
                Assert.AreEqual(label, DefinitionFile.Load(_folder).Find("a").Label);
            }
        }

        [TestMethod]
        public void 保存すると読み込めなくなる定義は保存しない()
        {
            // 「繧｢」の Shift-JIS のバイト列は、UTF-8 の「ア」と同じになる。
            Write("settings.json", @"{""settings"":[{""key"":""a"",""type"":""flag"",""label"":""\u7e67\uff62""}]}");
            byte[] original = File.ReadAllBytes(Path.Combine(_folder, "settings.json"));
            SettingDefinitions definitions = DefinitionFile.Load(_folder);
            try
            {
                DefinitionFile.Save(_folder, definitions);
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
        public void 保存した内容を読み込んだ定義を返す()
        {
            Write("settings.json", Settings);
            var draft = new DefinitionDraft(DefinitionFile.Load(_folder));
            draft.Settings[0].Key = "added";

            SettingDefinitions saved = DefinitionFile.Save(_folder, draft.CreateDefinitions());

            Assert.IsNotNull(saved.Find("added"));
            Assert.AreEqual(saved.ToJson(), DefinitionFile.Load(_folder).ToJson());
        }

        [TestMethod]
        public void 保存できなければ書きかけのファイルを残さない()
        {
            // 同じ名前のフォルダーがあれば、置き換えられない。
            string path = Path.Combine(_folder, "settings.json");
            Directory.CreateDirectory(path);
            try
            {
                DefinitionFile.Save(_folder, SettingDefinitions.Parse(Settings));
            }
            catch (DefinitionFileException ex)
            {
                StringAssert.StartsWith(ex.Message, "「settings.json」を保存できません。");
                Assert.IsTrue(Directory.Exists(path));
                Assert.AreEqual(0, Directory.GetFiles(_folder).Length);
                return;
            }
            Assert.Fail("DefinitionFileException が発生しませんでした。");
        }

        [TestMethod]
        public void 使用中で開けないファイルを通知する()
        {
            Write("settings.json", Settings);
            using (File.Open(
                Path.Combine(_folder, "settings.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                AssertError("settings.json");
            }
        }

        [TestMethod]
        public void ファイルと同じ名前のフォルダーがあれば通知する()
        {
            Directory.CreateDirectory(Path.Combine(_folder, "settings.json"));

            AssertError("settings.json");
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
                DefinitionFile.Load(_folder);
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
