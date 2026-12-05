using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    // Centre-line pen paths. Coordinates are measured from the top of a letter, with the baseline at 16.
    // Each semicolon raises the nib. The same path draws the letter and guides the wrist.
    internal sealed class GuildPenAlphabet : IDisposable
    {
        internal const int CellWidth = 27, CellHeight = 27;
        private readonly Dictionary<char, Glyph> letters = new Dictionary<char, Glyph>();
        private readonly GuildInkSurface working = new GuildInkSurface(CellWidth, CellHeight, 3);

        internal sealed class Glyph
        {
            private struct Step { public Vector2 point; public float at; public bool ink; }
            private readonly List<Step> path = new List<Step>();
            private GuildInkSurface image;
            internal int Advance { get; }
            internal float Length => path[path.Count - 1].at;
            internal Vector2 Start => path[0].point;
            internal Vector2 End => path[path.Count - 1].point;

            internal Glyph(int width, string strokes)
            {
                Advance = width;
                foreach (string stroke in strokes.Split(';'))
                {
                    string[] pairs = stroke.Trim().Split(' ');
                    var knots = new Vector2[pairs.Length];
                    for (int i = 0; i < pairs.Length; i++)
                    {
                        var xy = pairs[i].Split(',');
                        knots[i] = new Vector2(int.Parse(xy[0]) + 2, int.Parse(xy[1]) + 2);
                    }
                    Add(knots[0], false);
                    if (knots.Length == 1) Add(knots[0], true);
                    for (int i = 1; i < knots.Length; i++)
                    {
                        Vector2 a = knots[i-1], b = knots[i];
                        Vector2 prev = knots[Mathf.Max(0, i-2)], next = knots[Mathf.Min(knots.Length-1, i+1)];
                        int samples = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(a,b) / 1.3f));
                        for (int j = 1; j <= samples; j++)
                        {
                            float t = (float)j / samples, t2 = t*t, t3 = t2*t;
                            // Short tangents keep a pointed pen's corners while rounding bowls.
                            Add((2*t3-3*t2+1)*a + (t3-2*t2+t)*.30f*(b-prev)
                                + (-2*t3+3*t2)*b + (t3-t2)*.30f*(next-a), true);
                        }
                    }
                }
            }

            private void Add(Vector2 point, bool ink)
            {
                float at = path.Count == 0 ? 0 : Length + Mathf.Max(.15f, Vector2.Distance(End, point));
                path.Add(new Step { point = point, at = at, ink = ink });
            }

            internal Vector2 Trace(GuildInkSurface surface, float fraction)
            {
                float stop = Mathf.Clamp01(fraction) * Length;
                Vector2 nib = Start;
                for (int i = 1; i < path.Count; i++)
                {
                    Step a = path[i-1], b = path[i];
                    float t = Mathf.InverseLerp(a.at, b.at, stop);
                    nib = Vector2.Lerp(a.point, b.point, t);
                    if (b.ink && t > 0)
                    {
                        float weight = (b.point.y > a.point.y) ? 1.35f : .96f;
                        surface.Line(a.point, nib, weight);
                    }
                    if (stop <= b.at) break;
                }
                return nib;
            }

            internal void TraceAutograph(GuildInkSurface surface, Vector2 origin, Vector2 scale, float slant, float weight)
            {
                Vector2 Place(Vector2 p) =>
                    origin + Vector2.Scale(p, scale) + Vector2.right * ((18 - p.y) * slant);

                for (int i = 1; i < path.Count; i++)
                {
                    if (!path[i].ink) continue;
                    Vector2 a = path[i - 1].point, b = path[i].point;
                    surface.Line(Place(a), Place(b), weight * (b.y > a.y ? 1.17f : .74f));
                }
            }

            internal Texture2D Finished
            {
                get
                {
                    if (image != null) return image.Texture;
                    image = new GuildInkSurface(CellWidth, CellHeight, 3);
                    Trace(image, 1);
                    image.Upload();
                    return image.Texture;
                }
            }
            internal void Dispose() => image?.Dispose();
        }

        internal Glyph Find(char letter) => letters.TryGetValue(letter, out Glyph g) ? g : null;

        internal Texture2D Trace(Glyph glyph, float progress, out Vector2 nib)
        {
            working.Clear();
            nib = glyph.Trace(working, progress);
            working.Upload();
            return working.Texture;
        }

        public void Dispose()
        {
            working.Dispose();
            // Several alphabets share identical letterforms.
            foreach (Glyph letter in new HashSet<Glyph>(letters.Values)) letter.Dispose();
        }

        private void Add(string symbols, int width, string strokes)
        {
            var glyph = new Glyph(width, strokes);
            foreach (char c in symbols) letters.Add(c, glyph);
        }

        internal GuildPenAlphabet()
        {
            Add("аa",11,"10,8 7,6 3,8 1,13 2,16 6,15 10,7 8,15 10,16 12,14");
            Add("б",11,"12,1 8,3 5,3 3,5 2,12 2,15 5,16 9,14 10,10 9,8 6,7 3,9");
            Add("в",11,"1,15 4,8 8,7 9,9 6,11 3,12 7,11 10,12 9,15 5,16 2,15 12,15");
            Add("г",9,"1,10 5,7 9,8 7,10 3,14 4,16 7,16 10,14");
            Add("дg",11,"10,8 7,6 3,8 1,13 2,16 5,16 10,8 8,17 5,22 2,22 1,20 5,17 12,14");
            Add("еe",10,"0,13 5,12 9,9 8,7 5,7 2,10 2,14 4,16 8,16 11,14");
            Add("ё",10,"0,13 5,12 9,9 8,7 5,7 2,10 2,14 4,16 8,16 11,14;5,3;9,3");
            Add("ж",17,"1,7 5,8 6,11 3,14 0,16;10,7 7,16;6,12 11,11 15,7 12,10 11,12 14,16 17,14");
            Add("з",10,"1,9 5,7 9,8 8,11 5,12 8,13 7,17 4,21 1,21 1,19 5,16 11,14");
            Add("иu",12,"0,10 4,7 2,15 3,16 6,15 11,7 9,15 10,16 13,14");
            Add("й",12,"0,10 4,7 2,15 3,16 6,15 11,7 9,15 10,16 13,14;5,2 6,4 9,4 11,2");
            Add("кk",11,"1,15 4,7;3,12 7,10 10,7;4,11 7,14 9,16 12,14");
            Add("л",12,"0,15 2,16 5,13 9,7 8,14 9,16 13,14");
            Add("м",15,"0,15 2,16 5,12 8,7 8,13 8,15 14,7 13,15 14,16 16,14");
            Add("н",12,"1,16 4,7;3,12 9,12;11,7 9,15 10,16 13,14");
            Add("оo",11,"10,9 8,7 5,7 2,10 1,14 3,16 6,16 9,13 10,9 8,8 9,11 12,11");
            Add("пn",12,"0,10 4,7 2,16 6,9 9,7 11,8 9,15 10,16 13,14");
            Add("рp",11,"0,10 4,7 1,22;3,13 7,8 9,7 11,9 10,13 7,16 4,16 3,14 7,16 12,14");
            Add("сc",10,"10,9 9,7 6,7 3,9 1,13 2,15 5,16 8,15 11,13");
            Add("тm",17,"0,10 4,7 2,16 6,9 8,7 9,8 7,16 12,9 15,7 16,8 14,15 15,16 18,14");
            Add("уy",12,"0,10 4,7 2,14 3,16 6,15 11,7 8,17 5,22 2,22 1,20 5,17 13,13");
            Add("ф",15,"8,9 5,7 2,8 1,12 2,15 5,16 8,13;11,1 6,22;9,10 12,7 15,8 15,12 13,15 10,16 8,14");
            Add("хx",11,"1,8 4,7 7,10 8,14 10,16 12,14;11,7 8,8 5,12 1,16");
            Add("ц",13,"0,10 4,7 2,15 3,16 6,15 11,7 9,15 11,16 13,15 12,19 10,21");
            Add("ч",12,"1,8 4,7 3,12 5,13 9,12 11,7 9,15 10,16 13,14");
            Add("ш",18,"0,10 4,7 2,15 3,16 6,15 10,7 8,15 9,16 12,15 17,7 15,15 16,16 19,14");
            Add("щ",19,"0,10 4,7 2,15 3,16 6,15 10,7 8,15 9,16 12,15 17,7 15,15 17,16 19,15 18,19 16,21");
            Add("ъ",13,"0,9 4,7 6,7 3,15 6,16 10,15 12,12 10,11 6,12 4,14 9,16 14,14");
            Add("ы",16,"0,9 4,7 2,15 5,16 8,15 9,12 7,11 3,13;14,7 12,15 13,16 16,14");
            Add("ь",10,"0,10 4,7 2,15 4,16 8,15 10,12 8,11 5,12 3,14 7,16 11,14");
            Add("э",11,"2,8 6,7 10,8 10,12 7,15 4,16 1,15;4,11 9,11");
            Add("ю",16,"1,16 4,7;3,12 7,12;15,9 13,7 10,7 8,10 7,14 9,16 12,16 15,13 15,9 14,9 16,11");
            Add("я",12,"1,16 4,13 8,12 5,12 3,10 5,8 11,7 9,15 10,16 13,14");

            Add("АA",16,"0,16 3,15 8,7 14,1 11,12 12,16 16,14;4,11 13,10");
            Add("Б",14,"2,16 6,2 15,2;4,8 9,7 13,9 13,12 10,15 6,16 2,15");
            Add("ВB",15,"1,16 5,2;1,5 5,2 10,1 14,3 13,6 8,9 5,9 10,8 13,10 12,13 8,16 3,16");
            Add("Г",14,"1,16 5,2 14,2 15,4");
            Add("Д",17,"0,15 3,14 7,8 10,2 15,2 12,15;1,20 2,15 15,15 14,20");
            Add("ЕE",14,"14,3 12,1 8,1 4,4 5,7 10,8 6,8 2,10 1,13 3,16 8,16 14,13");
            Add("Ё",14,"14,4 12,3 8,3 4,5 5,8 10,9 6,9 2,11 1,14 3,16 8,16 14,13;8,0;12,0");
            Add("Ж",22,"1,2 5,3 8,8 5,13 0,16;13,2 9,16;7,9 13,9 17,5 20,2;13,9 16,14 18,16 21,14");
            Add("З",14,"1,5 5,2 10,1 13,3 12,6 7,9 12,9 13,12 10,15 6,16 2,15");
            Add("И",16,"0,5 5,2 2,14 3,16 6,15 15,2 12,14 13,16 17,13");
            Add("Й",16,"0,6 5,3 2,14 3,16 6,15 15,3 12,14 13,16 17,13;7,0 9,2 11,2 13,0");
            Add("КK",16,"1,16 5,2;3,10 8,8 15,1;6,9 10,13 13,16 16,14");
            Add("Л",16,"0,14 2,16 5,14 9,7 14,2 12,14 13,16 17,14");
            Add("МM",20,"0,16 4,13 9,2 8,14 10,13 18,2 16,14 17,16 20,14");
            Add("НH",16,"1,16 5,2;3,9 13,9;15,2 12,14 13,16 16,14");
            Add("ОO",15,"14,5 12,2 7,2 3,5 1,10 2,14 5,16 10,15 13,12 15,7 14,5");
            Add("П",17,"0,16 4,14 7,2;1,4 7,2 16,2 13,14 14,16 17,14");
            Add("РP",15,"1,16 5,2;1,5 5,2 10,1 14,3 14,6 10,9 5,10");
            Add("СC",15,"14,5 13,2 9,1 5,3 2,7 1,12 3,15 7,16 12,14 15,12");
            Add("ТT",16,"0,5 2,2 7,2 16,2;10,2 7,14 5,16 3,15");
            Add("У",15,"1,3 4,2 3,9 4,11 7,11 14,2 11,13 8,17 4,19 1,17");
            Add("Ф",19,"10,5 7,4 3,5 1,9 2,12 5,14 9,12;13,1 9,17;10,8 14,4 17,5 18,8 16,12 13,14 10,12");
            Add("ХX",15,"1,3 4,2 7,5 10,13 13,16 15,14;15,2 12,3 8,8 1,16");
            Add("Ц",17,"0,5 5,2 2,15 5,16 10,15 15,2 12,15 16,15 15,19 13,21");
            Add("Ч",16,"0,4 4,2 3,8 5,10 9,10 13,8;15,2 12,15 13,16 16,14");
            Add("Ш",20,"1,4 5,2 2,15 5,16 9,14 12,2 9,15 12,16 16,14 19,2 16,15 20,15");
            Add("Щ",21,"1,4 5,2 2,15 5,16 9,14 12,2 9,15 12,16 16,14 19,2 16,15 20,15 19,19 17,21");
            Add("Ъ",16,"1,4 3,2 8,2 5,15 8,16 13,14 15,11 13,9 9,9 6,11");
            Add("Ы",20,"0,4 5,2 2,15 5,16 10,15 12,12 11,9 7,9 3,12;18,2 15,14 16,16 20,14");
            Add("Ь",14,"0,4 5,2 2,15 5,16 10,15 13,12 12,9 8,9 3,12");
            Add("Э",15,"2,4 6,2 11,2 14,5 13,10 9,15 5,16 1,15;5,9 12,8");
            Add("Ю",21,"1,16 5,2;3,9 8,9;20,5 18,2 14,2 10,5 8,10 9,14 12,16 16,15 19,11 21,6 20,5");
            Add("Я",16,"0,16 4,15 9,9 6,9 4,7 5,4 9,2 15,2 12,14 13,16 16,14");

            Add("b",11,"1,15 6,3 8,2 7,6 2,14 5,10 8,8 10,10 9,14 6,16 2,15");
            Add("d",12,"10,8 7,7 3,9 1,14 3,16 6,15 12,2 9,15 11,16 13,14");
            Add("f",9,"1,20 4,7 7,2 9,2 8,5;1,10 9,9");
            Add("h",12,"1,16 6,2 8,2 6,7 2,14 7,9 10,8 11,9 9,15 11,16 13,14");
            Add("i",5,"0,10 4,8 2,15 3,16 6,14;5,4");
            Add("j",6,"0,10 5,7 3,17 0,21 0,20;6,4");
            Add("l",6,"0,13 5,7 7,2 5,2 3,6 1,14 3,16 6,14");
            Add("q",12,"10,8 7,6 3,8 1,13 2,16 6,15 11,7 8,21 12,18");
            Add("r",9,"0,11 4,7 2,16 5,9 7,7 9,9");
            Add("s",9,"0,12 5,8 7,6 6,9 8,13 7,15 4,16 1,15 10,14");
            Add("t",8,"6,3 2,14 3,16 8,14;1,9 9,8");
            Add("v",11,"0,9 3,7 3,14 5,16 8,14 11,7 10,10 12,10");
            Add("w",16,"0,9 3,7 3,14 5,16 9,8 9,14 11,16 15,9 16,7");
            Add("z",10,"0,9 4,7 9,8 2,15 6,15 10,14");
            Add("D",16,"1,16 5,2;1,4 6,2 12,3 15,7 13,12 8,16 2,16");
            Add("F",14,"1,16 5,2 14,2;3,9 11,8");
            Add("G",15,"14,5 13,2 9,1 4,4 1,11 3,15 8,16 13,13 14,9 9,9");
            Add("I",8,"2,2 8,2;6,2 3,16;0,16 6,16");
            Add("J",11,"6,2 12,2;10,2 7,13 5,16 2,16 1,14");
            Add("L",13,"7,2 3,13 1,16 7,15 13,16");
            Add("N",16,"1,16 5,2 12,16 16,2");
            Add("Q",16,"14,4 12,2 7,2 3,5 1,11 3,15 7,16 12,13 15,7 14,4;8,12 11,16 16,18");
            Add("R",16,"1,16 5,2;2,4 7,2 12,2 15,5 12,8 5,10 9,11 12,15 16,16");
            Add("S",14,"14,4 12,2 8,2 4,4 4,7 10,10 12,12 10,15 5,16 1,14");
            Add("U",16,"1,4 5,2 2,12 3,15 7,16 12,13 15,2");
            Add("V",15,"1,3 5,2 4,14 6,16 15,2");
            Add("W",22,"1,3 5,2 4,14 6,16 12,4 12,14 14,16 22,2");
            Add("Y",15,"1,3 4,2 7,10 15,2;8,9 6,16");
            Add("Z",14,"1,4 5,2 14,2 1,16 8,15 14,16");
            Add("0",11,"10,4 8,2 5,3 2,7 1,13 3,16 6,16 9,12 11,6 10,4");
            Add("1",8,"1,7 8,2 5,16");
            Add("2",11,"1,6 4,3 8,2 11,4 10,8 2,15 1,16 7,15 11,16");
            Add("3",11,"2,4 6,2 10,3 9,7 6,9 10,10 10,13 6,16 1,15");
            Add("4",12,"9,2 1,12 12,12;10,6 8,16");
            Add("5",11,"11,2 5,2 2,9 6,8 10,9 10,13 6,16 1,15");
            Add("6",11,"11,2 7,3 3,7 1,13 3,16 7,16 10,12 9,9 6,8 2,11");
            Add("7",11,"1,4 3,2 11,2 4,16");
            Add("8",11,"6,9 2,6 4,3 8,2 11,4 10,7 6,9 2,12 2,15 6,16 10,14 10,12 6,9");
            Add("9",11,"10,7 8,3 5,3 2,6 2,9 5,11 9,9 11,4 8,13 4,16 1,16");
            Add(".",4,"2,16");
            Add(",",5,"3,15 2,17 1,18");
            Add(":",5,"3,9;2,16");
            Add(";",5,"3,9;3,15 2,17 1,18");
            Add("-",8,"1,11 7,11");
            Add("–—",15,"1,11 14,11");
            Add("!",5,"5,2 2,12;2,16");
            Add("?",10,"1,5 4,2 8,2 10,5 8,8 5,10 4,12;3,16");
            Add("«",9,"5,8 1,12 4,15;9,8 5,12 8,15");
            Add("»",9,"1,8 4,11 1,15;5,8 9,11 5,15");
            Add("(",7,"7,2 3,7 1,12 2,17 4,19");
            Add(")",7,"3,2 6,6 5,12 2,17 0,19");
            Add("'’‘",4,"4,3 2,6");
            Add("\"“”„",7,"3,3 1,6;7,3 5,6");
            Add("/",9,"0,17 9,1");
            Add("…",12,"2,16;6,16;10,16");
        }
    }
}
