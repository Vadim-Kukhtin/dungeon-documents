using UnityEngine;

namespace AmberLeaf
{
    // The landmarks are measured on the original PNG, from the top left.
    // Each set follows the painted lip from left to right at nine equally spaced points.
    internal sealed class GuildMouth
    {
        private readonly Material material;
        private readonly Material original;
        private readonly SpriteRenderer renderer;
        private int pose;

        private GuildMouth(SpriteRenderer renderer, int artWidth, int artHeight, int left, int right,
            int[] top, int[] bottom, float gape, bool visor = false, Vector4 rightCorner = default)
        {
            this.renderer = renderer;
            original = renderer.sharedMaterial;
            material = new Material(Resources.Load<Shader>("Guild/SpeakingFace")) { name = "Мимика · " + renderer.sprite.name };
            var sprite = renderer.sprite;
            var tex = sprite.texture;
            Rect s = sprite.rect;
            var imageUV = new Vector4(s.x / tex.width, s.y / tex.height, s.width / tex.width, s.height / tex.height);
            float pad = Mathf.Max(5, (right - left) * .4f, gape * 1.5f);
            float yMin = Mathf.Min(Mathf.Min(top), Mathf.Min(bottom)) - pad;
            float yMax = Mathf.Max(Mathf.Max(top), Mathf.Max(bottom)) + pad + gape;
            int width = right - left + 8;
            var patchUV = new Rect(imageUV.x + (left - 4f) / artWidth * imageUV.z,
                imageUV.y + (1f - yMax / artHeight) * imageUV.w,
                width / (float)artWidth * imageUV.z, (yMax-yMin) / artHeight * imageUV.w);
            material.SetVector("_Art", new Vector4(artWidth, artHeight, left, right));
            material.SetVector("_ImageUV", imageUV);
            material.SetVector("_Patch", new Vector4(patchUV.x,patchUV.y,patchUV.width,patchUV.height));
            material.SetVector("_TopA", Four(top,0)); material.SetVector("_TopB", Four(top,4));
            material.SetVector("_BottomA", Four(bottom,0)); material.SetVector("_BottomB", Four(bottom,4));
            material.SetVector("_RightCorner", rightCorner);
            material.SetVector("_Shape", new Vector4(top[8], bottom[8], gape, visor ? 2 : top == bottom ? 0 : 1));
            renderer.sharedMaterial = material;
        }

        private static Vector4 Four(int[] y,int start) => new Vector4(y[start], y[start+1], y[start+2], y[start+3]);

        internal static GuildMouth Create(SpriteRenderer renderer)
        {
            GuildMouth Face(int w,int h,int l,int r,float gap,int[] top,int[] bottom = null) =>
                new GuildMouth(renderer,w,h,l,r,top,bottom ?? top,gap);
            return renderer.sprite.name switch
            {
                "GuildMaster" => Face(1024,1536,497,552,11,new[]{155,154,154,153,152,151,149,147,144}),
                "GuildMentor" => Face(370,1060,164,187,7,new[]{214,214,215,215,215,215,214,214,213}),
                "Isekai" => Face(767,2051,346,401,14,new[]{242,240,236,233,231,229,228,227,229},
                    new[]{244,245,246,245,243,241,239,235,230}),
                "Paladin" => Face(767,2051,345,399,11,new[]{177,179,181,181,182,183,184,185,184}),
                "EmberWitch" => new GuildMouth(renderer,767,2051,400,481,
                    new[]{283,282,279,275,271,267,265,263,260},
                    new[]{284,293,301,307,311,312,310,304,261},38,
                    rightCorner: new Vector4(300,287,268,265)),
                "PartyBarbarian" => Face(387,1015,202,240,12,new[]{111,113,112,110,108,107,107,108,106},
                    new[]{112,116,118,119,119,119,118,115,106}),
                "PartyFairy" => Face(467,873,241,267,6,new[]{104,104,104,104,103,101,99,98,95},
                    new[]{104,105,105,105,105,104,103,101,95}),
                "PartyMage" => Face(393,979,209,239,7,new[]{128,129,129,129,128,127,127,126,123}),
                "Ranger" => Face(351,937,189,218,7,new[]{118,119,119,118,117,116,115,114,110}),
                "Dwarf" => Face(418,835,215,244,6,new[]{112,110,109,108,107,107,106,105,106}),
                "Mage" => Face(351,939,175,204,7,new[]{116,117,118,119,120,121,122,122,122}),
                "Veyra" => Face(536,1536,233,258,8,new[]{204,204,203,203,203,203,204,204,203}),
                "Nyxa" => Face(896,1536,453,494,8,new[]{265,268,270,270,270,270,271,273,274}),
                "RenarVelt" => Face(1024,1536,443,475,7,new[]{185,184,183,182,180,179,179,179,177}),
                "Aldric" => Face(864,1536,384,436,9,new[]{163,162,161,160,157,154,152,150,148}),
                "DarkKnight" => new GuildMouth(renderer,768,2048,344,464,
                    new[]{160,164,166,169,172,175,178,173,163}, new[]{160,164,166,169,172,175,178,173,163},4,true),
                _ => null
            };
        }

        internal void SetOpening(float opening)
        {
            int next = Mathf.RoundToInt(Mathf.Clamp01(opening) * 24);
            if (pose == next) return;
            pose = next;
            material.SetFloat("_Opening", pose / 24f);
        }

        internal void Dispose()
        {
            if (renderer != null) renderer.sharedMaterial = original;
            Object.Destroy(material);
        }
    }
}
