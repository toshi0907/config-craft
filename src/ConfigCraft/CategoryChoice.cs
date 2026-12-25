using System.Collections.Generic;
using System.Linq;
using ConfigCraft.Definitions;

namespace ConfigCraft
{
    /// <summary>カテゴリを選ぶ入力欄の項目。</summary>
    internal sealed class CategoryChoice
    {
        private readonly string _text;

        public CategoryChoice(CategoryDraft category)
        {
            Category = category;
            // 同じような名称でも区別できるように、上位のカテゴリから並べる。
            _text = category == null
                ? "（なし）"
                : string.Join(" > ", DefinitionDraft.GetSelfAndAncestors(category).Reverse().Select(c => c.Name));
        }

        /// <summary>選んだカテゴリ。「（なし）」なら null。</summary>
        public CategoryDraft Category { get; private set; }

        /// <summary>「（なし）」と、指定したカテゴリの項目を作成します。</summary>
        public static CategoryChoice[] CreateAll(IEnumerable<CategoryDraft> categories)
        {
            return new CategoryDraft[] { null }.Concat(categories).Select(c => new CategoryChoice(c)).ToArray();
        }

        public override string ToString()
        {
            return _text;
        }
    }
}
