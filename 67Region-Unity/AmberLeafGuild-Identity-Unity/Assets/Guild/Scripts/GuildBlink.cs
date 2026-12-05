using UnityEngine;

namespace AmberLeaf
{
    internal sealed class GuildBlink
    {
        private readonly Material material;
        private readonly System.Random random;
        private float next, duration;
        private int pose;

        private GuildBlink(Material material, string name, Vector4 left, Vector4 right, Vector4 lids, Vector4 skin)
        {
            this.material = material;
            material.SetVector("_LeftEye", left);
            material.SetVector("_RightEye", right);
            material.SetVector("_Lids", lids);
            material.SetVector("_LidSkin", skin);
            int seed = 17;
            foreach (char c in name) seed = unchecked(seed * 31 + c);
            random = new System.Random(seed);
        }

        internal static GuildBlink Create(SpriteRenderer art)
        {
            // Eye corners (x,y) and upper/lower lid depths, in pixels from the top-left of the front artwork.
            string name = art.sprite.name;
            GuildBlink Eyes(Vector4 left, Vector4 right, Vector4 lids, Vector4 skin) => new GuildBlink(art.sharedMaterial, name, left, right, lids, skin);
            return name switch
            {
                "GuildMaster" => Eyes(new(474,115,505,107), new(528,103,552,100), new(7,4,7,4), new(489,126,544,115)),
                "GuildMentor" => Eyes(new(141,185,162,184), new(185,185,209,178), new(6,4,6,6), new(148,194,196,194)),
                "Isekai" => Eyes(new(293,188,335,173), new(376,163,414,155), new(13,11,15,11), new(312,202,402,181)),
                "Paladin" => Eyes(new(326,122,364,127), new(391,131,417,133), new(8,7,9,6), new(344,142,409,154)),
                "EmberWitch" => Eyes(new(341,245,405,230), new(443,221,488,207), new(17,8,18,9), new(377,254,466,231)),
                "PartyBarbarian" => Eyes(new(180,87,208,85), new(226,82,244,76), new(8,4,6,4), new(194,96,237,91)),
                "PartyFairy" => Eyes(new(212,89,236,80), new(253,74,269,64), new(6,5,7,4), new(226,96,265,80)),
                "PartyMage" => Eyes(new(182,103,209,100), new(229,98,245,91), new(7,5,6,4), new(195,109,237,104)),
                "Ranger" => Eyes(new(156,95,185,89), new(203,82,225,72), new(9,7,8,8), new(172,102,215,87)),
                "Dwarf" => Eyes(new(174,79,199,73), new(223,67,241,67), new(4,1,4,1), new(184,82,233,69)),
                "Mage" => Eyes(new(156,81,184,87), new(204,94,225,94), new(8,6,8,6), new(172,94,211,103)),
                "Veyra" => Eyes(new(201,153,218,155), new(252,151,291,139), new(6,12,8,10), new(205,170,273,164)),
                "Nyxa" => Eyes(new(417,193,465,217), new(503,229,547,211), new(11,8,11,7), new(442,227,529,241)),
                "RenarVelt" => Eyes(new(411,142,433,135), new(457,127,488,116), new(5,4,6,4), new(421,146,475,132)),
                "Aldric" => Eyes(new(360,123,387,113), new(410,104,434,98), new(6,4,5,4), new(373,126,424,110)),
                _ => null
            };
        }

        private float Between(float first, float last) => Mathf.Lerp(first, last, (float)random.NextDouble());

        internal void Restart(float time)
        {
            next = time + Between(.8f, 3.6f);
            duration = Between(.17f,.23f);
            Set(0);
        }

        internal void Update(float time)
        {
            if (time < next) return;
            float t = (time-next)/duration;
            if (t >= 1)
            {
                next = time + Between(2.5f, 6.4f);
                duration = Between(.17f,.23f);
                Set(0);
                return;
            }
            float amount = t < .38f ? Mathf.SmoothStep(0,1,t/.38f) : 1-Mathf.SmoothStep(0,1,(t-.48f)/.52f);
            Set(Mathf.RoundToInt(24*amount));
        }

        private void Set(int position)
        {
            if (position == pose) return;
            pose = position;
            material.SetFloat("_Blink", pose/24f);
        }
    }
}
