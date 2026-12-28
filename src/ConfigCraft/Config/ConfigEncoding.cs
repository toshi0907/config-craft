using System.Text;

namespace ConfigCraft.Config
{
    /// <summary>
    /// ファイルの文字コードを扱います。どのファイルも Shift-JIS（Windows のコードページ 932）で書き出します。
    /// 設定ファイルに限り、UTF-8 と EUC-JP（同 51932）も読み込めます。
    /// </summary>
    internal static class ConfigEncoding
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Encoding ShiftJis = GetStrictEncoding(932);
        private static readonly Encoding EucJp = GetStrictEncoding(51932);

        /// <summary>
        /// バイト列の文字コードを判定し、文字列にします。
        /// UTF-8 と見なせれば UTF-8、違えば Shift-JIS と EUC-JP のうち、日本語として自然に読める方にします。
        /// 日本語がごく短いと、別の文字コードと取り違えることがあります。
        /// </summary>
        /// <exception cref="DecoderFallbackException">どの文字コードとしても読み込めません。</exception>
        public static string DecodeAny(byte[] bytes)
        {
            string text;
            Utf8Match match = MatchUtf8(bytes, out text);
            if (match == Utf8Match.Yes)
            {
                return text;
            }
            if (!HasUtf8Bom(bytes))
            {
                long shiftJis = JapaneseEncodingCost.GetShiftJis(bytes);
                long eucJp = JapaneseEncodingCost.GetEucJp(bytes);
                // UTF-8 か EUC-JP の漢字としても読める半角カタカナは、既定の Shift-JIS を優先する。
                bool prefersShiftJis = match == Utf8Match.Ambiguous || shiftJis < eucJp || IsLikelyHalfWidthKana(bytes);
                foreach (Encoding candidate in
                    prefersShiftJis ? new[] { ShiftJis, EucJp } : new[] { EucJp, ShiftJis })
                {
                    long cost = candidate == ShiftJis ? shiftJis : eucJp;
                    // 文字が割り当てられていない所があれば、もう一方で読み込む。
                    if (cost != JapaneseEncodingCost.Invalid && TryDecode(candidate, bytes, out text))
                    {
                        return text;
                    }
                }
            }
            throw new DecoderFallbackException("文字コードが Shift-JIS、UTF-8、EUC-JP のどれでもありません。");
        }

        /// <summary>
        /// Shift-JIS のバイト列を文字列にします。UTF-8 の日本語は、Shift-JIS としても読めて文字化けすることがあるため、例外にします。
        /// </summary>
        /// <exception cref="DecoderFallbackException">Shift-JIS として読み込めません。</exception>
        public static string DecodeShiftJis(byte[] bytes)
        {
            string text;
            if (MatchUtf8(bytes, out text) == Utf8Match.Yes && (HasUtf8Bom(bytes) || !IsAscii(bytes))
                || JapaneseEncodingCost.GetShiftJis(bytes) == JapaneseEncodingCost.Invalid)
            {
                throw new DecoderFallbackException("文字コードが Shift-JIS ではありません。");
            }
            return ShiftJis.GetString(bytes);
        }

        /// <exception cref="EncoderFallbackException">Shift-JIS で表せない文字があります。</exception>
        public static byte[] EncodeShiftJis(string text)
        {
            byte[] bytes = ShiftJis.GetBytes(text);
            // 変換は、実行環境によっては似た文字や「?」に置き換えることや、
            // 読み込む時に受け付けないバイト列にすることがあるため、元の文字列に戻ることを確かめる。
            if (JapaneseEncodingCost.GetShiftJis(bytes) == JapaneseEncodingCost.Invalid || ShiftJis.GetString(bytes) != text)
            {
                throw new EncoderFallbackException("Shift-JIS で表せない文字があります。");
            }
            return bytes;
        }

        public static bool CanEncodeShiftJis(string text)
        {
            try
            {
                EncodeShiftJis(text);
                return true;
            }
            catch (EncoderFallbackException)
            {
                return false;
            }
        }

        private enum Utf8Match
        {
            No,

            /// <summary>Shift-JIS の半角カタカナとしても読めます。</summary>
            Ambiguous,

            Yes
        }

        /// <summary>
        /// UTF-8 と見なせるかどうかを調べます。日本語は UTF-8 で3バイト以上になるため、2バイトの文字だけなら、
        /// 「ﾃｽ」のような Shift-JIS の半角カタカナかもしれないものとして扱います。
        /// </summary>
        private static Utf8Match MatchUtf8(byte[] bytes, out string text)
        {
            if (!TryDecode(Utf8, bytes, out text))
            {
                return Utf8Match.No;
            }
            if (HasUtf8Bom(bytes))
            {
                text = text.Substring(1);
                return Utf8Match.Yes;
            }
            bool hasTwoByteCharacter = false;
            foreach (char c in text)
            {
                if (c >= '\u0800')
                {
                    return Utf8Match.Yes;
                }
                hasTwoByteCharacter |= c >= '\u0080';
            }
            return hasTwoByteCharacter && JapaneseEncodingCost.GetShiftJis(bytes) != JapaneseEncodingCost.Invalid
                ? Utf8Match.Ambiguous
                : Utf8Match.Yes;
        }

        /// <summary>
        /// Shift-JIS なら日本語がすべて半角カタカナになり、EUC-JP ならひらがなも全角のカタカナも含まないかどうかを返します。
        /// EUC-JP の文章は、ほとんどの場合、かなを含むか、Shift-JIS の半角カタカナにならないバイトを含みます。
        /// </summary>
        private static bool IsLikelyHalfWidthKana(byte[] bytes)
        {
            foreach (byte value in bytes)
            {
                if (value > 0x7F && (value < 0xA1 || value > 0xDF))
                {
                    return false;
                }
            }
            string text;
            if (!TryDecode(EucJp, bytes, out text))
            {
                return true;
            }
            foreach (char c in text)
            {
                if (c >= '\u3041' && c <= '\u30FA')
                {
                    return false;
                }
            }
            return true;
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

        private static bool IsAscii(byte[] bytes)
        {
            foreach (byte value in bytes)
            {
                if (value > 0x7F)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool TryDecode(Encoding encoding, byte[] bytes, out string text)
        {
            try
            {
                text = encoding.GetString(bytes);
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
