using System.Collections.Generic;
using System.Linq;
using ConfigCraft.Definitions;

namespace ConfigCraft
{
    /// <summary>カテゴリを選ぶ入力欄の項目。</summary>
    internal sealed class CategoryChoice
    {
        // 選択肢が多くても遅くならないように、表示する時に作成する。
        private string _text;

        public CategoryChoice(CategoryDraft category)
        {
            Category = category;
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
            // 同じような名称でも区別できるように、上位のカテゴリから並べる。
            return _text = _text ?? (Category == null
                ? "（なし）"
                : string.Join(" > ", DefinitionDraft.GetSelfAndAncestors(Category).Reverse().Select(c => c.Name)));
        }
    }
}
