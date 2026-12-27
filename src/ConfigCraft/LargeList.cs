using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ConfigCraft
{
    /// <summary>項目が多い一覧の処理を、複数のスレッドに分けて速くします。</summary>
    internal static class LargeList
    {
        // 項目がこの数より少なければ、分けるより1つのスレッドで処理する方が速い。
        private const int MinParallelCount = 2000;

        /// <summary>
        /// 各項目を変換し、元の順序で返します。例外が出た時は、最初の項目から順に処理した時と同じ例外を出します。
        /// </summary>
        /// <param name="items">項目。</param>
        /// <param name="convert">
        /// 項目とその番号を受け取り、変換した結果を返す関数。同時に、また同じ項目に2度呼び出されることがあるため、
        /// 共有しているものを変えないでください。
        /// </param>
        public static List<TResult> Convert<T, TResult>(IList<T> items, Func<T, int, TResult> convert)
        {
            if (items.Count >= MinParallelCount)
            {
                var results = new TResult[items.Count];
                try
                {
                    Parallel.For(0, items.Count, i => results[i] = convert(items[i], i));
                    return results.ToList();
                }
                catch (AggregateException)
                {
                    // どの例外が先に出るかは決まらないため、順に処理し直して最初の例外を出す。
                }
            }
            return items.Select(convert).ToList();
        }
    }
}
