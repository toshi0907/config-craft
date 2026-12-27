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
        public void 日本語の文字コードを判定してバイト列を変えずに書き戻せる()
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
                foreach (ConfigEncoding encoding in new[] { ConfigEncoding.Utf8, ConfigEncoding.ShiftJis, ConfigEncoding.EucJp })
                {
                    byte[] bytes = GetEncoding(encoding).GetBytes(text);
                    AssertLoad(encoding, text, bytes);

                    ConfigDocument.Load(_path).Save(_path);

                    CollectionAssert.AreEqual(bytes, File.ReadAllBytes(_path), encoding.Name + ": " + text);
                }
            }
        }

        [TestMethod]
        public void 決まったバイト列を読み込める()
        {
            AssertLoad(ConfigEncoding.ShiftJis, "a=あ,\r\n", Bytes("a=", 0x82, 0xA0, ","));
            AssertLoad(ConfigEncoding.EucJp, "a=あ,\r\n", Bytes("a=", 0xA4, 0xA2, ","));
            // Windows と同じく、「～」は U+301C ではなく U+FF5E にする。
            AssertLoad(ConfigEncoding.ShiftJis, "a=～あ,\r\n", Bytes("a=", 0x81, 0x60, 0x82, 0xA0, ","));
            AssertLoad(ConfigEncoding.EucJp, "a=～あ,\r\n", Bytes("a=", 0xA1, 0xC1, 0xA4, 0xA2, ","));
            // EUC-JP の半角カタカナは2バイト。
            AssertLoad(ConfigEncoding.EucJp, "a=ﾃｽﾄ,\r\n", Bytes("a=", 0x8E, 0xC3, 0x8E, 0xBD, 0x8E, 0xC4, ","));
        }

        [TestMethod]
        public void 両方の文字コードとして読める短い文字列は自然な方にする()
        {
            // Shift-JIS なら「ﾌｾﾁｰ」。
            AssertLoad(ConfigEncoding.EucJp, "a=名前,\r\n", Bytes("a=", 0xCC, 0xBE, 0xC1, 0xB0, ","));
            // Shift-JIS なら「､ｱ」。
            AssertLoad(ConfigEncoding.EucJp, "a=い,\r\n", Bytes("a=", 0xA4, 0xA4, ","));
            // EUC-JP なら、漢字2文字。
            AssertLoad(ConfigEncoding.ShiftJis, "a=ﾃﾞｰﾀ,\r\n", Bytes("a=", 0xC3, 0xDE, 0xB0, 0xC0, ","));
            // EUC-JP なら、半角カタカナ2文字。
            AssertLoad(ConfigEncoding.ShiftJis, "a=実車,\r\n", Bytes("a=", 0x8E, 0xC0, 0x8E, 0xD4, ","));
        }

        [TestMethod]
        public void ASCIIだけのファイルはUTF8として扱う()
        {
            AssertLoad(ConfigEncoding.Utf8, "a=1,\r\n", Bytes("a=1,\r\n"));
            AssertLoad(ConfigEncoding.Utf8, "", new byte[0]);
            Assert.AreSame(ConfigEncoding.Utf8, new ConfigDocument().Encoding);
            Assert.AreSame(ConfigEncoding.Utf8, ConfigDocument.Parse("a=あ,").Encoding);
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
            // 似た文字に置き換えられやすい文字、読み込めないバイト列になりうる文字、JIS にない文字。
            foreach (string value in new[]
                { "\u301C", "\u00A5", "1\u00A02", "\u0080", "\uF8F1", "é", "😀", "한", "\uD800" })
            {
                foreach (byte[] original in new[] { shiftJis, eucJp })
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
                    Assert.Fail(document.Encoding.Name + " で保存できました: " + (int)value[0]);
                }
            }
        }

        private static Encoding GetEncoding(ConfigEncoding encoding)
        {
            return encoding == ConfigEncoding.Utf8
                ? new UTF8Encoding(false)
                : Encoding.GetEncoding(encoding == ConfigEncoding.ShiftJis ? 932 : 51932);
        }

        /// <summary>ASCII の文字列と、バイトの値を並べたバイト列を作ります。</summary>
        private static byte[] Bytes(params object[] parts)
        {
            return parts
                .SelectMany(p => p is string ? Encoding.ASCII.GetBytes((string)p) : new[] { (byte)(int)p })
                .ToArray();
        }

        private void AssertLoad(ConfigEncoding encoding, string text, byte[] bytes)
        {
            File.WriteAllBytes(_path, bytes);
            ConfigDocument document = ConfigDocument.Load(_path);
            Assert.AreEqual(encoding.Name, document.Encoding.Name, text);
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
