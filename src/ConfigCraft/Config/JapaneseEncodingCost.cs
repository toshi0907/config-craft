namespace ConfigCraft.Config
{
    /// <summary>
    /// バイト列を Shift-JIS か EUC-JP とみなした時の、日本語の文章としての不自然さを調べます。
    /// 両方の文字コードとして読めるバイト列で、妥当な方を選ぶために使います。
    /// </summary>
    /// <remarks>
    /// 同じバイト列を読んだ結果を比べるため、文字ごとに、日本語の文章に現れにくいほど大きい値を足し合わせます。
    /// 値は、実際の日本語の単語で確かめて決めた目安です。
    /// </remarks>
    internal static class JapaneseEncodingCost
    {
        /// <summary>その文字コードのバイト列として正しくないことを表します。</summary>
        public const long Invalid = long.MaxValue;

        // 半角カタカナの並びが始まる時に加える値。EUC-JP で使われることは、Shift-JIS よりも少ない。
        private const int ShiftJisKanaStart = 1;
        private const int EucJpKanaStart = 12;

        /// <returns>大きいほど不自然です。Shift-JIS として正しくなければ <see cref="Invalid"/> です。</returns>
        public static long GetShiftJis(byte[] bytes)
        {
            long total = 0;
            byte previousKana = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                byte lead = bytes[i];
                if (IsAscii(lead))
                {
                    previousKana = 0;
                    continue;
                }
                if (IsKana(lead))
                {
                    total += GetKanaCost(lead, previousKana, ShiftJisKanaStart);
                    previousKana = lead;
                    continue;
                }

                previousKana = 0;
                i++;
                if (!((lead >= 0x81 && lead <= 0x9F) || (lead >= 0xE0 && lead <= 0xFC)) || i == bytes.Length)
                {
                    return Invalid;
                }
                byte trail = bytes[i];
                if (trail < 0x40 || trail == 0x7F || trail > 0xFC)
                {
                    return Invalid;
                }
                // 1つの先頭のバイトが、JIS の2つの区に対応する。
                int row = (lead - (lead <= 0x9F ? 0x81 : 0xC1)) * 2 + (trail >= 0x9F ? 2 : 1);
                int cost = GetRowCost(row);
                if (cost < 0)
                {
                    return Invalid;
                }
                total += cost;
            }
            return total;
        }

        /// <returns>大きいほど不自然です。EUC-JP として正しくなければ <see cref="Invalid"/> です。</returns>
        public static long GetEucJp(byte[] bytes)
        {
            long total = 0;
            byte previousKana = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                byte lead = bytes[i];
                if (IsAscii(lead))
                {
                    previousKana = 0;
                    continue;
                }

                // 3バイトの補助漢字（先頭が 0x8F）は、.NET の EUC-JP で扱えないため、正しくないものとする。
                i++;
                if (i == bytes.Length)
                {
                    return Invalid;
                }
                byte trail = bytes[i];
                if (lead == 0x8E && IsKana(trail))
                {
                    total += GetKanaCost(trail, previousKana, EucJpKanaStart);
                    previousKana = trail;
                    continue;
                }

                previousKana = 0;
                if (lead < 0xA1 || lead > 0xFE || trail < 0xA1 || trail > 0xFE)
                {
                    return Invalid;
                }
                int row = lead - 0xA0;
                // Shift-JIS と違い、94 区までしかない。
                int cost = GetRowCost(row);
                if (cost < 0)
                {
                    return Invalid;
                }
                total += cost;
            }
            return total;
        }

        // 設定ファイルに現れない NUL は、UTF-16 などを誤って読み込まないように除く。
        private static bool IsAscii(byte value)
        {
            return value > 0 && value <= 0x7F;
        }

        private static bool IsKana(byte value)
        {
            return value >= 0xA1 && value <= 0xDF;
        }

        /// <param name="row">JIS の区。95 区以降は、Shift-JIS の外字と拡張漢字。</param>
        /// <returns>文字が割り当てられていない区なら負の値。</returns>
        private static int GetRowCost(int row)
        {
            if (row == 4 || row == 5)
            {
                // ひらがなとカタカナ。
                return 8;
            }
            if (row == 1 || row == 3)
            {
                // 句読点などの記号と、全角の英数字。
                return 10;
            }
            if (row >= 16 && row <= 47)
            {
                // 第1水準の漢字。
                return 12;
            }
            if ((row >= 9 && row <= 12) || row == 14 || row == 15 || (row >= 85 && row <= 88) || row == 93 || row == 94)
            {
                return -1;
            }
            // 第2水準の漢字、ギリシャ文字、丸数字など。
            return 20;
        }

        /// <param name="previous">直前の半角カタカナ。並びの先頭なら 0。</param>
        private static int GetKanaCost(byte kana, byte previous, int startCost)
        {
            // 濁点と半濁点は、付けられる文字の直後だけに現れる。
            bool isHaRow = previous >= 0xCA && previous <= 0xCE;
            if (kana == 0xDE)
            {
                return isHaRow || previous == 0xB3 || (previous >= 0xB6 && previous <= 0xC4) ? 3 : 20;
            }
            if (kana == 0xDF)
            {
                return isHaRow ? 3 : 20;
            }

            bool isSymbol = kana <= 0xA5;
            bool isSmall = kana >= 0xA7 && kana <= 0xAF;
            bool isLongMark = kana == 0xB0;
            if (previous == 0)
            {
                // 小さい文字と長音記号からは始まらない。
                return startCost + (isSymbol ? 12 : isSmall || isLongMark ? 20 : 7);
            }
            return isSymbol ? 12 : isLongMark ? 4 : isSmall ? 5 : 7;
        }
    }
}
