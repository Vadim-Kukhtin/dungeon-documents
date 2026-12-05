using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AmberLeaf
{
    public sealed class GuildSlime : MonoBehaviour
    {
        public const string CharacterName = "Боб";
        public const string ArtName = "GuildSlimeBob";
        private static readonly string[] SmallTalk = {
            "Блоп-бип?", "Блуп, блоп-боп.", "Бип-бип, блуп!", "Боп... блоп?", "Блоп-блоп, бип.", "Блуп-боп!"
        };
        private static readonly Regex BubbleTokens = new(@"[\p{L}]+|[^\p{L}]+");
        private static readonly Dictionary<string, (float seconds, float start, float end)> BubbleNotes =
            new(StringComparer.OrdinalIgnoreCase) {
                ["бип"] = (.11f, 830f, 1010f), ["боп"] = (.15f, 570f, 305f),
                ["блюп"] = (.27f, 285f, 535f),
                ["блуп"] = (.22f, 270f, 390f), ["блоп"] = (GuildSpeechWave.BlopSeconds, GuildSpeechWave.BlopStartHz, GuildSpeechWave.BlopEndHz)
            };

        internal static bool IsBubbleSpeech(string text)
        {
            if (string.IsNullOrEmpty(text) || char.ToLowerInvariant(text[0]) != 'б') return false;
            foreach (Match token in BubbleTokens.Matches(text))
                if (char.IsLetter(token.Value[0]) && !BubbleNotes.ContainsKey(token.Value)) return false;
            return true;
        }

        internal static string InSlimeLanguage(string line)
        {
            if (IsBubbleSpeech(line)) return line;
            if (line == Greeting) return "Блуп! Бип-блоп!";
            if (line == Accepted) return "Бип-боп!";
            if (line == Replacement) return "Бип-бип, блоп!";
            if (line == Refusal || line == "Мне такая работа не подходит. Есть другое поручение?") return "Блуп... боп.";
            uint hash = 2166136261;
            foreach (char letter in line) hash = unchecked((hash ^ letter) * 16777619u);
            return SmallTalk[hash % (uint)SmallTalk.Length];
        }
        internal const string Greeting = "Пи-пи!", Refusal = "Я такие задания не люблю. Дашь другое?",
            Accepted = "Боб берётся. Будет чисто.", Replacement = "Вот это Боб умеет! Дай лист, Боб понёс.";
        private const float HopSeconds = .47f, Lift = .19f;
        private const float Takeoff = .20f, Touchdown = .80f;
        private static readonly int CrumbShift = Shader.PropertyToID("_CrumbShift");
        private static readonly int Displeasure = Shader.PropertyToID("_Displeasure");
        private static readonly int Bubble = Shader.PropertyToID("_Bubble");

        // Placement in the original slime illustration, shared by the world and dialogue portrait.
        internal const float CapCenterX = .48f, CapBottom = .82f, CapWidth = .54f;
        private SpriteRenderer festivalCap;
        internal Sprite WornCap => festivalCap && festivalCap.enabled ? festivalCap.sprite : null;

        private void DressForShift(SpriteRenderer art, int day)
        {
            bool wearing = day == 4;
            if (wearing && !festivalCap)
            {
                var cap = new GameObject("Колпак Боба") { layer = art.gameObject.layer };
                cap.transform.SetParent(art.transform, false);
                festivalCap = cap.AddComponent<SpriteRenderer>();
                festivalCap.sprite = Resources.Load<Sprite>("Guild/BobFestivalCap");
                festivalCap.sortingLayerID = art.sortingLayerID;
                festivalCap.sortingOrder = art.sortingOrder + 1;
                festivalCap.color = art.color;
                Bounds body = art.sprite.bounds;
                cap.transform.localPosition = new Vector3(body.min.x + body.size.x * CapCenterX,
                    body.min.y + body.size.y * CapBottom, -.006f);
                float capWidth = festivalCap.sprite.rect.width / festivalCap.sprite.pixelsPerUnit;
                cap.transform.localScale = Vector3.one * (body.size.x * CapWidth / capWidth);
            }
            if (festivalCap && festivalCap.enabled != wearing) festivalCap.enabled = wearing;
        }

        internal void TintCap(Color color)
        {
            if (festivalCap && festivalCap.enabled) festivalCap.color = color;
        }

        internal enum Cue { Peek, Bubble }
        private readonly Dictionary<Cue, AudioClip> clips = new();
        private readonly Dictionary<string, AudioClip> spokenClips = new(StringComparer.Ordinal);
        internal bool CarriesHen { get; set; }
        internal Texture2D HenTexture { get; private set; }
        private bool paintedHen;
        private Material paint;
        private Sprite outlineSprite;
        private Vector2[][] outlines;
        private float hopPhase = 1, pathPhase, climbTime, heightOffset, nextBubble, bubbleStarted;
        private bool climbing, inTransit, bubblePopped;
        private float displeasure;
        private Vector3 climbOrigin;

        internal int CounterHop => Mathf.Min(2, Mathf.FloorToInt(climbTime / HopSeconds));
        internal bool InFlight => hopPhase > Takeoff && hopPhase < Touchdown;
        internal bool InMotion => climbing || inTransit;

        private void OnEnable()
        {
            hopPhase = 1;
            pathPhase = climbTime = heightOffset = displeasure = 0;
            climbing = inTransit = false;
            nextBubble = Time.time + 8;
            bubbleStarted = float.NegativeInfinity;
        }

        internal bool HopTo(Vector3 destination, float dt, float speed)
        {
            inTransit = true;
            float oldPhase = pathPhase;
            float advanced = oldPhase + Mathf.Min(dt, .10f) / HopSeconds;
            pathPhase = Mathf.Repeat(advanced, 1);
            float distance = Flight(pathPhase) - Flight(oldPhase) + Mathf.Floor(advanced);
            transform.position = Vector3.MoveTowards(transform.position, destination, speed * HopSeconds * distance);
            hopPhase = pathPhase;
            heightOffset = Arc(Flight(pathPhase)) * Lift;
            if (transform.position != destination || advanced < 1 && pathPhase < Touchdown) return false;
            pathPhase = 0;
            inTransit = false;
            return true;
        }

        internal void BeginCounterClimb()
        {
            climbing = true;
            climbOrigin = transform.position;
            climbTime = 0;
        }

        internal bool Climbing => climbing;

        internal bool ClimbCounter(Vector3 seat, float dt, out bool firstPeep)
        {
            float before = climbTime;
            climbTime = Mathf.Min(HopSeconds * 3, climbTime + dt);
            firstPeep = before < HopSeconds * .40f && climbTime >= HopSeconds * .40f;
            int hop = CounterHop;
            hopPhase = Mathf.Clamp01(climbTime / HopSeconds - hop);
            float air = Flight(hopPhase);
            if (hop < 2)
            {
                transform.position = climbOrigin;
                heightOffset = Arc(air) * (hop == 0 ? .66f : .93f);
            }
            else
            {
                transform.position = Vector3.Lerp(climbOrigin, seat, air);
                heightOffset = Arc(air) * .68f;
            }
            if (climbTime < HopSeconds * 3) return false;
            climbing = false;
            return true;
        }

        private static float Flight(float phase) => Mathf.InverseLerp(Takeoff, Touchdown, phase);
        private static float Arc(float air) => Mathf.Max(0, 4 * air * (1 - air));

        internal void Respond(bool pleased)
        {
            displeasure = pleased ? -1 : 1;
            if (pleased) hopPhase = .34f;
        }

        internal void Pose(SpriteRenderer art, float time, float dt, bool idle, int day)
        {
            DressForShift(art, day);
            if (!paint)
            {
                paint = new Material(Resources.Load<Shader>("Guild/Slime")) { name = "Боб · акварельная слизь" };
                HenTexture = Resources.Load<Texture2D>("Guild/BobHen");
                paint.SetTexture("_HenTex", HenTexture);
                art.sharedMaterial = paint;
            }
            if (paintedHen != CarriesHen)
            {
                paintedHen = CarriesHen;
                paint.SetFloat("_CarryHen", paintedHen ? 1 : 0);
            }
            float compression = hopPhase < Takeoff ? Mathf.Sin(Mathf.PI * hopPhase / Takeoff) :
                hopPhase > Touchdown ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(Touchdown, 1, hopPhase)) : 0;
            float extension = Arc(Flight(hopPhase));
            float wobble = hopPhase > Touchdown ? Mathf.Sin((hopPhase - Touchdown) * 5 * Mathf.PI) : 0;
            if (idle)
            {
                heightOffset = 0;
                if (displeasure < 0) heightOffset = .09f * extension;
                hopPhase = Mathf.MoveTowards(hopPhase, 1, dt * 3.4f);
            }
            displeasure = Mathf.MoveTowards(displeasure, 0, dt * .58f);
            Vector3 scale = art.transform.localScale;
            art.transform.localScale = new Vector3(scale.x * (1 + .24f * compression - .15f * extension),
                scale.y * (1 - .25f * compression + .23f * extension), scale.z);
            float lean = Mathf.Max(0, displeasure);
            art.transform.localPosition = Vector3.up * heightOffset + Vector3.right * (.045f * lean);
            art.transform.rotation *= Quaternion.Euler(0, 0, wobble * 4 + lean * 5);
            art.flipX = false;
            float crumbLag = extension * (.5f - Flight(hopPhase));
            paint.SetVector(CrumbShift, new Vector4(crumbLag * .03f, crumbLag * -.10f, 0, 0));
            paint.SetFloat(Displeasure, Mathf.Max(0, displeasure));
            paint.SetFloat(Bubble, Mathf.Clamp(time - bubbleStarted, 0, 2));
        }

        internal bool HitArtwork(SpriteRenderer art, Ray ray)
        {
            var plane = new Plane(art.transform.forward, art.transform.position);
            if (!plane.Raycast(ray, out float distance)) return false;
            Vector3 hit = art.transform.InverseTransformPoint(ray.GetPoint(distance));
            hit.z = 0;
            Sprite sprite = art.sprite;
            if (!sprite.bounds.Contains(hit)) return false;

            if (outlineSprite != sprite)
            {
                outlineSprite = sprite;
                outlines = new Vector2[sprite.GetPhysicsShapeCount()][];
                var points = new List<Vector2>();
                for (int i = 0; i < outlines.Length; i++)
                {
                    points.Clear();
                    sprite.GetPhysicsShape(i, points);
                    outlines[i] = points.ToArray();
                }
            }
            // The imported contours use the same local coordinates as the animated artwork.
            bool inside = false;
            foreach (Vector2[] outline in outlines)
            {
                for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                {
                    Vector2 a = outline[i], b = outline[j];
                    if ((a.y > hit.y) == (b.y > hit.y)) continue;
                    float crossing = a.x + (hit.y - a.y) * (b.x - a.x) / (b.y - a.y);
                    if (hit.x < crossing) inside = !inside;
                }
            }
            return outlines.Length == 0 || inside;
        }

        internal bool BubblePops(float time, bool quiet)
        {
            if (quiet && time >= nextBubble)
            {
                bubbleStarted = time;
                nextBubble = time + 11 + Mathf.Sin(time) * 2;
                bubblePopped = false;
            }
            if (bubblePopped || time - bubbleStarted < .86f || time - bubbleStarted >= 1) return false;
            bubblePopped = true;
            return quiet;
        }

        internal AudioClip Sound(Cue cue)
        {
            if (clips.TryGetValue(cue, out AudioClip saved)) return saved;
            float[] samples = cue switch
            {
                Cue.Peek => GuildSpeechWave.Chirps(24000, (.12f, 680f, 1080f)),
                _ => GuildSpeechWave.Chirps(24000, (.14f, 360f, 115f))
            };
            AudioClip clip = AudioClip.Create("Боб · " + cue, samples.Length, 1, 24000, false);
            clip.SetData(samples, 0);
            clips.Add(cue, clip);
            return clip;
        }

        internal AudioClip SpokenSound(string text)
        {
            if (spokenClips.TryGetValue(text, out var saved)) return saved;
            var notes = new List<(float seconds, float start, float end)>();
            foreach (Match token in BubbleTokens.Matches(text))
            {
                if (BubbleNotes.TryGetValue(token.Value, out var syllable))
                {
                    notes.Add(syllable);
                    continue;
                }
                var last = notes[notes.Count - 1];
                string punctuation = token.Value;
                if (punctuation.Contains("?")) notes[notes.Count - 1] = (last.seconds * 1.2f, last.start, last.start * 1.45f);
                else if (punctuation.Contains("!")) notes[notes.Count - 1] = (last.seconds, last.start * 1.25f, last.end);
                float pause = punctuation.Contains("…") || punctuation.Contains("...") ? .25f :
                    punctuation.Contains(" ") ? .14f : .05f;
                notes.Add((pause, 0, 0));
            }
            float[] samples = GuildSpeechWave.Chirps(24000, notes.ToArray());
            var clip = AudioClip.Create("Боб · " + text, samples.Length, 1, 24000, false);
            clip.SetData(samples, 0);
            spokenClips.Add(text, clip);
            return clip;
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in clips.Values) Destroy(clip);
            foreach (AudioClip clip in spokenClips.Values) Destroy(clip);
            if (paint) Destroy(paint);
        }
    }
}
