using System;
using UnityEngine;

namespace AmberLeaf
{
    [Serializable]
    public sealed class GuildProof
    {
        public enum Kind { None, Document, Herbs, Trophy, StoneSamples, FirBranches, Oral }

        internal enum Variant { Genuine, WrongCount, WrongKind }

        public Kind kind;
        public string name;
        [TextArea] public string claim;
        public int stamp;
        public bool IsRequired => kind is not (Kind.None or Kind.Oral);
        internal bool UsesItems => kind is Kind.Herbs or Kind.Trophy or Kind.StoneSamples or Kind.FirBranches;
        public int ItemCount => kind == Kind.Document ? 2 : 3;
    }
}
