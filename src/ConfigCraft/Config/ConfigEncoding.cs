using System;
using System.Text;

namespace ConfigCraft.Config
{
    /// <summary>設定ファイルの文字コードを表します。</summary>
    public sealed class ConfigEncoding
    {
        /// <summary>UTF-8。読み込みは BOM の有無を問わず、BOM なしで書き出します。</summary>
        public static readonly ConfigEncoding Utf8 = new ConfigEncoding("UTF-8", new UTF8Encoding(false, true));

        /// <summary>Shift-JIS（Windows のコードページ 932）。</summary>
        public static readonly ConfigEncoding ShiftJis = new ConfigEncoding("Shift-JIS", GetStrictEncoding(932));

        /// <summary>EUC-JP（Windows のコードページ 51932）。</summary>
        public static readonly ConfigEncoding EucJp = new ConfigEncoding("EUC-JP", GetStrictEncoding(51932));

        private readonly Encoding _encoding;

        private ConfigEncoding(string name, Encoding encoding)
        {
            Name = name;
            _encoding = encoding;
        }

        /// <summary>画面に表示する名前。</summary>
        public string Name { get; private set; }

        /// <summary>
        /// バイト列の文字コードを判定し、文字列にします。
        /// UTF-8 として正しければ UTF-8、違えば Shift-JIS と EUC-JP のうち、日本語として自然に読める方にします。
        /// 日本語がごく短いと、Shift-JIS と EUC-JP を取り違えることがあります。
        /// </summary>
        /// <exception cref="DecoderFallbackException">どの文字コードとしても読み込めません。</exception>
        internal static string Decode(byte[] bytes, out ConfigEncoding encoding)
        {
            string text;
            encoding = Utf8;
            if (Utf8.TryDecode(bytes, out text))
            {
                return text;
            }
            if (!HasUtf8Bom(bytes))
            {
                long shiftJis = JapaneseEncodingCost.GetShiftJis(bytes);
                long eucJp = JapaneseEncodingCost.GetEucJp(bytes);
                bool prefersShiftJis = shiftJis < eucJp;
                foreach (ConfigEncoding candidate in
                    prefersShiftJis ? new[] { ShiftJis, EucJp } : new[] { EucJp, ShiftJis })
                {
                    long cost = candidate == ShiftJis ? shiftJis : eucJp;
                    // 文字が割り当てられていない所があれば、もう一方で読み込む。
                    if (cost != JapaneseEncodingCost.Invalid && candidate.TryDecode(bytes, out text))
                    {
                        encoding = candidate;
                        return text;
                    }
                }
            }
            throw new DecoderFallbackException("文字コードが UTF-8、Shift-JIS、EUC-JP のどれでもありません。");
        }

        /// <exception cref="DecoderFallbackException">この文字コードとして読み込めません。</exception>
        internal string Decode(byte[] bytes)
        {
            string text = _encoding.GetString(bytes);
            return text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text;
        }

        /// <exception cref="EncoderFallbackException">この文字コードで表せない文字があります。</exception>
        internal byte[] Encode(string text)
        {
            byte[] bytes = _encoding.GetBytes(text);
            // Shift-JIS と EUC-JP の変換は、実行環境によっては似た文字や「?」に置き換えることや、
            // 読み込む時に受け付けないバイト列にすることがあるため、元の文字列に戻ることを確かめる。
            if (this != Utf8 && (!IsValid(bytes) || _encoding.GetString(bytes) != text))
            {
                throw new EncoderFallbackException(Name + " で表せない文字があります。");
            }
            return bytes;
        }

        internal bool CanEncode(string text)
        {
            try
            {
                Encode(text);
                return true;
            }
            catch (EncoderFallbackException)
            {
                return false;
            }
        }

        private static Encoding GetStrictEncoding(int codePage)
        {
            // 既定では、読み書きできない文字を例外にせず「?」や似た文字に置き換える。
            return Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        }

        private static bool HasUtf8Bom(byte[] bytes)
        {
            return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        }

        private bool IsValid(byte[] bytes)
        {
            long cost = this == ShiftJis
                ? JapaneseEncodingCost.GetShiftJis(bytes)
                : JapaneseEncodingCost.GetEucJp(bytes);
            return cost != JapaneseEncodingCost.Invalid;
        }

        private bool TryDecode(byte[] bytes, out string text)
        {
            try
            {
                text = Decode(bytes);
                return true;
            }
            catch (DecoderFallbackException)
            {
                text = null;
                return false;
            }
        }
    }
}
