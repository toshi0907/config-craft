using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ConfigCraft.Dependencies
{
    /// <summary>編集中の条件の種類。</summary>
    public enum ConditionKind
    {
        /// <summary>1つの設定の値を比べる。</summary>
        Comparison,

        /// <summary>中の条件をすべて満たす。</summary>
        All,

        /// <summary>中の条件のいずれかを満たす。</summary>
        Any,

        /// <summary>1つの設定を、設定ファイルに書くかどうかを調べる。</summary>
        Checked
    }

    /// <summary>
    /// 編集中の条件。種類に合わない項目も、種類を戻した時のために保持しますが、保存する内容には含めません。
    /// </summary>
    public sealed class ConditionDraft
    {
        internal ConditionDraft(ConditionKind kind)
        {
            Kind = kind;
            Value = string.Empty;
            IsChecked = true;
            Items = new List<ConditionDraft>();
            Children = Items.AsReadOnly();
        }

        public ConditionKind Kind { get; set; }

        /// <summary>ほかの条件を組み合わせる種類かどうか。</summary>
        public bool IsGroup
        {
            get { return Kind == ConditionKind.All || Kind == ConditionKind.Any; }
        }

        /// <summary>値かチェックを調べる設定のキー。まだ選んでいなければ null。</summary>
        public string Key { get; set; }

        public ComparisonOperator Comparison { get; set; }

        /// <summary>比べる相手の値。</summary>
        public string Value { get; set; }

        /// <summary>設定ファイルに書く時に満たすなら true、書かない時に満たすなら false。</summary>
        public bool IsChecked { get; set; }

        /// <summary>組み合わせる条件。</summary>
        public ReadOnlyCollection<ConditionDraft> Children { get; private set; }

        /// <summary>この条件を含む条件。依存関係の一番外側の条件なら null。</summary>
        public ConditionDraft Parent { get; private set; }

        internal List<ConditionDraft> Items { get; private set; }

        internal void Insert(int index, ConditionDraft child)
        {
            child.Parent = this;
            Items.Insert(index, child);
        }
    }
}
