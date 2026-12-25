using System;
using System.Collections.Generic;
using System.Linq;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// 定義の編集で変わった、設定のキーかカテゴリの名称の対応を表します。作成後に内容は変わりません。
    /// </summary>
    public sealed class NameChanges
    {
        /// <summary>名称の変更なし。</summary>
        public static readonly NameChanges None = new NameChanges(new Dictionary<string, string>());

        private readonly Dictionary<string, string> _originalByCurrent;
        private readonly Dictionary<string, string> _currentByOriginal;

        /// <param name="originalByCurrent">変わった名称だけの、変更後の名称から元の名称への対応。</param>
        public NameChanges(IDictionary<string, string> originalByCurrent)
        {
            if (originalByCurrent == null)
            {
                throw new ArgumentNullException("originalByCurrent");
            }
            _originalByCurrent = new Dictionary<string, string>(originalByCurrent);
            _currentByOriginal = _originalByCurrent.ToDictionary(p => p.Value, p => p.Key);
        }

        /// <summary>
        /// 元の名称を返します。元の名称がほかの名称に変わった後で、同じ名称が新しく使われていれば null を返します。
        /// 新しく追加した名称かどうかは分からないため、元の定義にあるかどうかは別に確かめてください。
        /// </summary>
        public string GetOriginalName(string currentName)
        {
            string original;
            if (_originalByCurrent.TryGetValue(currentName, out original))
            {
                return original;
            }
            return _currentByOriginal.ContainsKey(currentName) ? null : currentName;
        }

        /// <summary>
        /// 変更後の名称を返します。元のものが削除され、同じ名称がほかの名称の変更に使われていれば null を返します。
        /// 削除されたかどうかは分からないため、変更後の定義にあるかどうかは別に確かめてください。
        /// </summary>
        public string GetCurrentName(string originalName)
        {
            string current;
            if (_currentByOriginal.TryGetValue(originalName, out current))
            {
                return current;
            }
            return _originalByCurrent.ContainsKey(originalName) ? null : originalName;
        }
    }
}
