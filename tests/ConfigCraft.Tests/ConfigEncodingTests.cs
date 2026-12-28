using System;
using System.IO;
using System.Linq;
using System.Text;
using ConfigCraft.Config;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConfigCraft.Tests
{
    [TestClass]
    public class ConfigEncodingTests
    {
        private string _path;

        [TestInitialize]
        public void ファイルを作る()
        {
            _path = Path.GetTempFileName();
        }

        [TestCleanup]
        public void ファイルを消す()
        {
            File.Delete(_path);
        }

        [TestMethod]
        public void 日本語の文字コードを判定して読み込みShiftJISで保存できる()
        {
            var texts = new[]
            {
                "# サーバー設定\r\n\r\nホスト=東京,\r\nport=8080, # ポート番号\r\n",
                "a=あ,\r\n",
                "a=設定ファイル,\r\n",
                "a=カタカナ,\r\n",
                "a=漢字,\r\n",
                // 2バイト目が「\」や「|」と同じ文字と、丸数字。
                "a=表示ソ能ポ①,\r\n",
                "a=ﾃﾞｰﾀﾍﾞｰｽ,\r\nb=ﾊﾟｽﾜｰﾄﾞ,\r\n",
                "a=ﾃｽﾄ と 試験,\r\n"
            };
            foreach (string text in texts)
            {
                foreach (int codePage in new[] { 65001, 932, 51932 })
                {
                    AssertLoad(text, Encoding.GetEncoding(codePage).GetBytes(text));

                    ConfigDocument.Load(_path).Save(_path);

                    CollectionAssert.AreEqual(
                        Encoding.GetEncoding(932).GetBytes(text), File.ReadAllBytes(_path), codePage + ": " + text);
                    Assert.AreEqual(text, ConfigDocument.Load(_path).ToText());
                }
            }
        }

        [TestMethod]
        public void 決まったバイト列を読み込める()
        {
            AssertLoad("a=あ,\r\n", Bytes("a=", 0x82, 0xA0, ","));
            AssertLoad("a=あ,\r\n", Bytes("a=", 0xA4, 0xA2, ","));
            // Windows と同じく、「～」は U+301C ではなく U+FF5E にする。
            AssertLoad("a=～あ,\r\n", Bytes("a=", 0x81, 0x60, 0x82, 0xA0, ","));
            AssertLoad("a=～あ,\r\n", Bytes("a=", 0xA1, 0xC1, 0xA4, 0xA2, ","));
            // EUC-JP の半角カタカナは2バイト。
            AssertLoad("a=ﾃｽﾄ,\r\n", Bytes("a=", 0x8E, 0xC3, 0x8E, 0xBD, 0x8E, 0xC4, ","));
        }

        [TestMethod]
        public void 両方の文字コードとして読める短い文字列は自然な方にする()
        {
            // EUC-JP なら「名前」。漢字だけなら、既定の Shift-JIS にする。
            AssertLoad("a=ﾌｾﾁｰ,\r\n", Bytes("a=", 0xCC, 0xBE, 0xC1, 0xB0, ","));
            // Shift-JIS なら「ﾌｾﾁｰ､ﾎ」。
            AssertLoad("a=名前の,\r\n", Bytes("a=", 0xCC, 0xBE, 0xC1, 0xB0, 0xA4, 0xCE, ","));
            // Shift-JIS なら「､ｱ」。
            AssertLoad("a=い,\r\n", Bytes("a=", 0xA4, 0xA4, ","));
            // EUC-JP なら、漢字2文字。
            AssertLoad("a=ﾃﾞｰﾀ,\r\n", Bytes("a=", 0xC3, 0xDE, 0xB0, 0xC0, ","));
            // EUC-JP なら、半角カタカナ2文字。
            AssertLoad("a=実車,\r\n", Bytes("a=", 0x8E, 0xC0, 0x8E, 0xD4, ","));
        }

        [TestMethod]
        public void UTF8としても読める短い半角カタカナはShiftJISとして扱う()
        {
            // UTF-8 なら「ý」。
            AssertLoad("a=ﾃｽ,\r\n", Bytes("a=", 0xC3, 0xBD, ","));
            ConfigDocument.Load(_path).Save(_path);
            Assert.AreEqual("a=ﾃｽ,\r\n", ConfigDocument.Load(_path).ToText());

            // BOM があるか、Shift-JIS として正しくないか、3バイトの文字があれば UTF-8。
            AssertLoad("a=ý,\r\n", Bytes("", 0xEF, 0xBB, 0xBF, "a=", 0xC3, 0xBD, ","));
            AssertLoad("a=×,\r\n", Bytes("a=", 0xC3, 0x97, ","));
            AssertLoad("a=±あ,\r\n", Bytes("a=", 0xC2, 0xB1, 0xE3, 0x81, 0x82, ","));
        }

        [TestMethod]
        public void 半角カタカナだけの値を保存して開き直しても変わらない()
        {
            foreach (string value in new[] { "ｱｲｺﾝ", "ﾕｰｻﾞ", "ﾌｧｲﾙ", "ﾊﾟｽ", "ﾈｯﾄﾜｰｸ", "ｻｰﾊﾞ1" })
            {
                ConfigDocument.Parse("a=" + value + ",").Save(_path);
                Assert.AreEqual("a=" + value + ",\r\n", ConfigDocument.Load(_path).ToText());
            }
        }

        [TestMethod]
        public void 開き直すと文字化けする内容は保存しない()
        {
            byte[] original = Bytes("a=1,");
            // UTF-8 の「ア」と、EUC-JP の「い」と同じバイト列になる。
            foreach (string value in new[] { "繧｢", "､､" })
            {
                File.WriteAllBytes(_path, original);
                try
                {
                    ConfigDocument.Parse("a=" + value + ",").Save(_path);
                    Assert.Fail("保存できました: " + value);
                }
                catch (IOException)
                {
                    CollectionAssert.AreEqual(original, File.ReadAllBytes(_path));
                }

                // 理由に書いた方法で保存できる。
                string text = "# あ\r\na=" + value + ",\r\n";
                ConfigDocument.Parse(text).Save(_path);
                Assert.AreEqual(text, ConfigDocument.Load(_path).ToText());
            }
        }

        [TestMethod]
        public void ASCIIだけのファイルと空のファイルを読み込める()
        {
            AssertLoad("a=1,\r\n", Bytes("a=1,\r\n"));
            AssertLoad("", new byte[0]);
        }

        [TestMethod]
        public void どの文字コードでもないファイルを拒否する()
        {
            // 途中で終わる文字。
            AssertLoadError(Bytes("a=1,#", 0x82));
            // 2バイト目が正しくない。
            AssertLoadError(Bytes("a=", 0x82, ","));
            AssertLoadError(Bytes("a=", 0xA4, 0x20, ",", 0x82, 0xFF));
            // 使われないバイト。
            AssertLoadError(Bytes("a=", 0x80, ","));
            AssertLoadError(Bytes("a=", 0xA0, ","));
            AssertLoadError(Bytes("a=", 0xFF, ","));
            // 文字が割り当てられていない区。
            AssertLoadError(Bytes("a=", 0x85, 0x40, ","));
            // Shift-JIS の「あ」と、EUC-JP の「仝」に続く不正なバイト列。
            AssertLoadError(Bytes("a=", 0x82, 0xA0, 0xA1, 0xB8, 0xFD, ","));
            // BOM があれば、UTF-8 以外にはしない。
            AssertLoadError(Bytes("", 0xEF, 0xBB, 0xBF, "a=", 0x82, 0xA0, ","));
            // UTF-16。
            AssertLoadError(new byte[] { 0xFF, 0xFE, 0x61, 0x00, 0x3D, 0x00, 0x2C, 0x00 });
            AssertLoadError(new byte[] { 0x61, 0x00, 0x3D, 0x00, 0x82, 0xA0, 0x2C, 0x00 });
        }

        [TestMethod]
        public void 表せない文字は置き換えずに保存を拒否する()
        {
            byte[] shiftJis = Bytes("a=", 0x82, 0xA0, ",");
            byte[] eucJp = Bytes("a=", 0xA4, 0xA2, ",");
            byte[] utf8 = Bytes("a=", 0xE3, 0x81, 0x82, ",");
            // 似た文字に置き換えられやすい文字、読み込めないバイト列になりうる文字、JIS にない文字。
            foreach (string value in new[]
                { "\u301C", "\u00A5", "1\u00A02", "\u0080", "\uF8F1", "é", "😀", "한", "\uD800" })
            {
                foreach (byte[] original in new[] { shiftJis, eucJp, utf8 })
                {
                    File.WriteAllBytes(_path, original);
                    ConfigDocument document = ConfigDocument.Load(_path);
                    document.Entries.Single().Value = value;

                    try
                    {
                        document.Save(_path);
                    }
                    catch (EncoderFallbackException)
                    {
                        CollectionAssert.AreEqual(original, File.ReadAllBytes(_path));
                        continue;
                    }
                    Assert.Fail("保存できました: " + (int)value[0]);
                }
            }
        }

        /// <summary>ASCII の文字列と、バイトの値を並べたバイト列を作ります。</summary>
        private static byte[] Bytes(params object[] parts)
        {
            return parts
                .SelectMany(p => p is string ? Encoding.ASCII.GetBytes((string)p) : new[] { (byte)(int)p })
                .ToArray();
        }

        private void AssertLoad(string text, byte[] bytes)
        {
            File.WriteAllBytes(_path, bytes);
            ConfigDocument document = ConfigDocument.Load(_path);
            Assert.AreEqual(text, document.ToText());
        }

        private void AssertLoadError(byte[] bytes)
        {
            File.WriteAllBytes(_path, bytes);
            try
            {
                ConfigDocument.Load(_path);
            }
            catch (DecoderFallbackException)
            {
                return;
            }
            Assert.Fail("DecoderFallbackException が発生しませんでした: " + BitConverter.ToString(bytes));
        }
    }
}
