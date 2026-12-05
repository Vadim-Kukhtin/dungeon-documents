using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf
{
    internal sealed class GuildPaperThrow : System.IDisposable
    {
        internal enum Contact { None, Impact, Basket }

        private const int Grid = 12;
        private const int RibbonCount = 24;
        internal const float Radius = .052f;
        private const float Gravity = 9.81f, CrumpleTime = .55f, FinishPause = .42f;
        private const float BasketSettleTime = .19f, FlightStep = 1f / 120f, ContactSkin = .003f, MaxAirTime = 5f;
        private const float BasketOpening = .193f;
        private const int SurfaceMask = 1 << GuildPaperSurfaces.Layer;
        private readonly Material paper, ribbon;
        private readonly Mesh morph, ball, confettiMesh;
        private readonly Transform prop;
        private readonly Vector3[] laidOut, crumpled, working;
        private readonly Queue<GameObject> basketScraps = new();
        private readonly Transform confetti;
        private readonly Vector3[] ribbons = new Vector3[RibbonCount * 4];
        private readonly Transform basket;
        private Vector2 sheetSize;
        private struct Flight
        {
            internal Vector3 position, velocity;
            internal bool inBasket, resting, struckSurface, bounced;
        }

        private Flight flight;
        private Vector3 pickup, landing, rimEntry;
        private Quaternion pickupRotation;
        private float elapsed, landedAt, rimTime, confettiTime, nextImpactTime;
        internal Vector3 Rim => basket.TransformPoint(Vector3.up * .413f);
        internal bool Ready => elapsed >= CrumpleTime;
        internal bool Flying { get; private set; }
        internal bool Hit => flight.inBasket;
        internal bool BasketRicochet => Hit && flight.bounced;
        internal bool Landed => Flying && flight.resting;
        internal bool Finished => Landed && elapsed >= landedAt + FinishPause;
        internal bool Celebrating => confetti.gameObject.activeSelf;

        internal GuildPaperThrow(Transform basket)
        {
            this.basket = basket;
            paper = new Material(Resources.Load<Shader>("Guild/ApplicationVellum"));
            ribbon = new Material(Shader.Find("Sprites/Default"));
            BuildFaces(out laidOut, out crumpled, out Vector2[] uv);
            working = new Vector3[laidOut.Length];
            morph = PaperMesh("Сминаемый лист", laidOut, uv);
            morph.MarkDynamic();
            ball = PaperMesh("Скомканная бумага", crumpled, uv);
            prop = CreateProp("Бумага для броска", morph);
            prop.gameObject.SetActive(false);
            confettiMesh = CreateConfettiMesh();
            confetti = CreateProp("Конфетти над корзиной", confettiMesh);
            confetti.GetComponent<MeshRenderer>().sharedMaterial = ribbon;
            confetti.gameObject.SetActive(false);
        }

        internal void Begin(Transform source, Vector2 size)
        {
            pickup = source.position;
            pickupRotation = source.rotation;
            sheetSize = Vector2.Scale(size, new Vector2(source.lossyScale.x, source.lossyScale.z));
            elapsed = 0;
            Flying = false;
            flight = default;
            PoseShape(0);
            prop.SetPositionAndRotation(pickup, pickupRotation);
            prop.gameObject.SetActive(true);
        }

        internal Vector3 RestingPosition => prop.position;

        internal Transform CreateLoosePaper(Vector3 position)
        {
            var scrap = CreateProp("Бумажный комок", ball);
            scrap.position = position;
            return scrap;
        }

        internal void PickUpBall(Transform source)
        {
            pickup = source.position;
            pickupRotation = source.rotation;
            elapsed = CrumpleTime;
            Flying = false;
            flight = default;
            PoseShape(1);
            prop.SetPositionAndRotation(pickup, pickupRotation);
            prop.gameObject.SetActive(true);
        }

        internal void Hold(Camera view, float dt)
        {
            bool wasReady = Ready;
            elapsed += dt;
            float progress = Mathf.Clamp01(elapsed / CrumpleTime);
            if (!wasReady) PoseShape(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.13f, .95f, progress)));
            float lift = Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress * 1.65f));
            prop.SetPositionAndRotation(Vector3.Lerp(pickup, HandPosition(view), lift),
                Quaternion.Slerp(pickupRotation, view.transform.rotation * Quaternion.Euler(-83, 12, 16), lift));
        }

        internal static float Charge(float seconds) => Mathf.PingPong(seconds / 1.25f, 1);

        internal Vector3 HandPosition(Camera view) => view.ViewportToWorldPoint(new Vector3(.70f, .235f, .60f));

        private Vector3 ThrowVelocity(Camera view, Vector3 origin, float power)
        {
            float reach = Vector3.Distance(view.transform.position, Rim);
            Vector3 aimedPoint = view.transform.position + view.transform.forward * reach;
            float idealTime = Mathf.Clamp(reach / 8.8f, .30f, .85f);
            Vector3 aimedVelocity = (aimedPoint - origin) / idealTime + Vector3.up * (Gravity * idealTime * .5f);
            // Ease the velocity around the ideal charge so a rim-sized hit is achievable at normal frame rates.
            float strength = Mathf.Lerp(.16f, 1.56f, power) + 1.08f * Mathf.Sin(power * Mathf.PI) * (.60f - power);
            return aimedVelocity * strength;
        }

        private Flight FlightFromHand(Camera view, float power)
        {
            Vector3 from = HandPosition(view);
            Vector3 offset = from - view.transform.position;
            // When aiming down close to furniture, release the paper on the player's side of its surface.
            if (Physics.SphereCast(view.transform.position, Radius, offset.normalized, out RaycastHit hit,
                offset.magnitude, SurfaceMask, QueryTriggerInteraction.Ignore))
                from = view.transform.position + offset.normalized * Mathf.Max(0, hit.distance - ContactSkin);
            return new Flight { position = from, velocity = ThrowVelocity(view, from, Mathf.Clamp01(power)) };
        }

        internal int Preview(Camera view, float power, Vector3[] points, float interval)
        {
            Physics.SyncTransforms();
            Flight preview = FlightFromHand(view, power);
            Vector3 rim = Rim;
            points[0] = preview.position;
            for (int i = 1; i < points.Length; i++)
            {
                Simulate(ref preview, interval, rim);
                points[i] = preview.position;
                if (preview.inBasket || preview.resting) return i + 1;
            }
            return points.Length;
        }

        internal bool Launch(Camera view, float power)
        {
            if (!Ready || Flying) return false;
            Flying = true;
            elapsed = 0;
            nextImpactTime = 0;
            Physics.SyncTransforms();
            flight = FlightFromHand(view, power);
            prop.position = flight.position;
            return true;
        }

        internal Contact Fly(float dt)
        {
            if (!Flying) return Contact.None;
            elapsed += dt;
            if (Landed) return Contact.None;
            prop.rotation *= Quaternion.Euler(dt * 520, dt * 745, dt * 215);
            if (Hit)
            {
                float progress = Mathf.Clamp01((elapsed - rimTime) / BasketSettleTime);
                prop.position = Vector3.Lerp(rimEntry, landing, progress);
                if (progress >= 1) LeaveScrap();
                return Contact.None;
            }

            Physics.SyncTransforms();
            Vector3 rim = Rim;
            flight.struckSurface = false;
            Simulate(ref flight, Mathf.Min(dt, .10f), rim);
            prop.position = flight.position;
            if (Hit)
            {
                rimEntry = flight.position;
                rimTime = elapsed;
                Vector3 offset = Vector3.ProjectOnPlane(rimEntry - rim + flight.velocity * .022f, Vector3.up);
                landing = basket.TransformPoint(Vector3.up * (.071f + Radius)) + Vector3.ClampMagnitude(offset, .10f);
                confetti.transform.position = rim + Vector3.up * .035f;
                confettiTime = 0;
                confetti.gameObject.SetActive(true);
                return Contact.Basket;
            }
            if (flight.resting || elapsed >= MaxAirTime) LeaveScrap();
            if (!flight.struckSurface || elapsed < nextImpactTime) return Contact.None;
            nextImpactTime = elapsed + .12f;
            return Contact.Impact;
        }

        private void LeaveScrap()
        {
            flight.resting = true;
            landedAt = elapsed;
            if (Hit)
            {
                var scrap = CreateProp("Бумага в корзине", ball);
                scrap.SetPositionAndRotation(prop.position, prop.rotation);
                basketScraps.Enqueue(scrap.gameObject);
                if (basketScraps.Count > 20) Object.Destroy(basketScraps.Dequeue());
                Hide();
            }
        }

        internal void Hide() => prop.gameObject.SetActive(false);

        private static void Simulate(ref Flight state, float duration, Vector3 rim)
        {
            while (duration > .0001f && !state.resting && !state.inBasket)
            {
                float step = Mathf.Min(duration, FlightStep);
                Step(ref state, step, rim);
                duration -= step;
            }
        }

        private static void Step(ref Flight state, float remaining, Vector3 rim)
        {
            for (int contact = 0; contact < 4 && remaining > .0001f; contact++)
            {
                Vector3 from = state.position;
                Vector3 movement = (state.velocity - Vector3.up * (.5f * Gravity * remaining)) * remaining;
                Vector3 target = from + movement;
                float distance = movement.magnitude;
                RaycastHit hit = default;
                bool hitSurface = distance > .00001f && Physics.SphereCast(from, Radius, movement / distance,
                    out hit, distance, SurfaceMask, QueryTriggerInteraction.Ignore);
                float fraction = hitSurface ? hit.distance / distance : 1;
                Vector3 normal = hitSurface ? hit.normal : Vector3.up;
                if (!hitSurface && target.y < Radius && movement.y < 0)
                {
                    // The threshold opens onto the courtyard, beyond the indoor floor mesh.
                    fraction = Mathf.Clamp01((Radius - from.y) / movement.y);
                    hitSurface = true;
                }

                if (movement.y < 0 && from.y >= rim.y && target.y <= rim.y)
                {
                    float atRim = (rim.y - from.y) / movement.y;
                    Vector3 entry = from + movement * atRim;
                    if (atRim <= fraction && (entry - rim).sqrMagnitude <= (BasketOpening - Radius) * (BasketOpening - Radius))
                    {
                        state.position = entry;
                        state.velocity -= Vector3.up * (Gravity * remaining * atRim);
                        state.inBasket = true;
                        return;
                    }
                }

                state.position = from + movement * fraction;
                state.velocity -= Vector3.up * (Gravity * remaining * fraction);
                if (!hitSurface) return;

                state.position += normal * ContactSkin;
                float inward = Mathf.Min(0, Vector3.Dot(state.velocity, normal));
                state.struckSurface |= inward < -.9f;
                Vector3 tangent = state.velocity - normal * inward;
                bool top = normal.y > .55f;
                state.velocity = tangent * (top ? .68f : .82f) - normal * inward * (top ? .36f : .52f);
                if (top && state.velocity.sqrMagnitude < .48f)
                {
                    state.resting = true;
                    return;
                }
                // A resting contact ends the throw. Only a reflected, continuing flight can score a bank shot.
                state.bounced |= inward < -.001f;
                remaining *= 1 - fraction;
            }
        }

        private void PoseShape(float progress)
        {
            for (int i = 0; i < working.Length; i++)
            {
                Vector3 p = laidOut[i];
                working[i] = Vector3.Lerp(new Vector3(p.x * sheetSize.x, 0, p.z * sheetSize.y), crumpled[i], progress);
            }
            morph.vertices = working;
            morph.RecalculateNormals();
            morph.RecalculateBounds();
        }

        private Transform CreateProp(string name, Mesh mesh)
        {
            var item = new GameObject(name);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var art = item.AddComponent<MeshRenderer>();
            art.sharedMaterial = paper;
            art.shadowCastingMode = ShadowCastingMode.Off;
            return item.transform;
        }

        private static Mesh PaperMesh(string name, Vector3[] vertices, Vector2[] uv)
        {
            var indices = new int[vertices.Length];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = new Mesh { name = name, vertices = vertices, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static void BuildFaces(out Vector3[] flat, out Vector3[] folded, out Vector2[] texture)
        {
            var paperPoints = new List<Vector3>();
            var foldedPoints = new List<Vector3>();
            var uv = new List<Vector2>();
            void Vertex(int x, int y)
            {
                var point = new Vector2((float)x / Grid, (float)y / Grid);
                Vector2 square = point * 2 - Vector2.one;
                var disc = new Vector2(square.x * Mathf.Sqrt(1 - .5f * square.y * square.y),
                    square.y * Mathf.Sqrt(1 - .5f * square.x * square.x));
                float bend = disc.magnitude * Mathf.PI * .97f;
                float ridges = 1 + .19f * Mathf.Sin(x * 17.73f + y * 8.31f) + .10f * Mathf.Sin(y * 3.42f - x * 9.45f);
                Vector2 round = disc.normalized * Mathf.Sin(bend);
                paperPoints.Add(new Vector3(point.x - .5f, 0, point.y - .5f));
                foldedPoints.Add(new Vector3(round.x, Mathf.Cos(bend) * .83f, round.y) * (Radius * ridges));
                uv.Add(point);
            }
            void Face(int x, int y, int bx, int by, int cx, int cy)
            {
                Vertex(x, y); Vertex(bx, by); Vertex(cx, cy);
                Vertex(x, y); Vertex(cx, cy); Vertex(bx, by);
            }
            for (int y = 0; y < Grid; y++)
                for (int x = 0; x < Grid; x++)
                {
                    Face(x, y, x, y + 1, x + 1, y);
                    Face(x + 1, y, x, y + 1, x + 1, y + 1);
                }
            flat = paperPoints.ToArray();
            folded = foldedPoints.ToArray();
            texture = uv.ToArray();
        }

        private Mesh CreateConfettiMesh()
        {
            var colors = new Color32[ribbons.Length];
            var indices = new int[RibbonCount * 6];
            for (int i = 0; i < RibbonCount; i++)
            {
                Color32 color = (i % 3) switch
                {
                    0 => new Color32(243, 93, 81, 255),
                    1 => new Color32(255, 222, 108, 255),
                    _ => new Color32(255, 241, 190, 255)
                };
                int v = i * 4, t = i * 6;
                colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = color;
                indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 2;
                indices[t + 3] = v + 2; indices[t + 4] = v + 3; indices[t + 5] = v;
            }
            var mesh = new Mesh { name = "Ленты конфетти", vertices = ribbons, colors32 = colors,
                uv = new Vector2[ribbons.Length], triangles = indices };
            mesh.MarkDynamic();
            return mesh;
        }

        internal void AnimateConfetti(float dt)
        {
            if (!Celebrating) return;
            confettiTime += dt;
            if (confettiTime >= .84f)
            {
                confetti.gameObject.SetActive(false);
                return;
            }
            float scale = 1 - Mathf.InverseLerp(.58f, .84f, confettiTime);
            for (int i = 0; i < RibbonCount; i++)
            {
                float angle = i * 2.39996f;
                float outward = .46f + .2f * (i % 6);
                var speed = new Vector3(Mathf.Cos(angle) * outward, 1.8f + .19f * (i % 8), Mathf.Sin(angle) * outward);
                Vector3 point = speed * confettiTime - Vector3.up * (3.25f * confettiTime * confettiTime);
                Quaternion roll = Quaternion.Euler(i * 71 + confettiTime * 430, i * 32 + confettiTime * 470, i * 43);
                Vector3 side = roll * Vector3.right * (.019f * scale);
                Vector3 longSide = roll * Vector3.up * ((.022f + .005f * (i % 4)) * scale);
                int v = i * 4;
                ribbons[v] = point - side - longSide;
                ribbons[v + 1] = point + side - longSide;
                ribbons[v + 2] = point + side + longSide;
                ribbons[v + 3] = point - side + longSide;
            }
            confettiMesh.vertices = ribbons;
            confettiMesh.RecalculateBounds();
        }

        public void Dispose()
        {
            if (prop) Object.Destroy(prop.gameObject);
            if (confetti) Object.Destroy(confetti.gameObject);
            foreach (GameObject scrap in basketScraps) Object.Destroy(scrap);
            Object.Destroy(morph);
            Object.Destroy(ball);
            Object.Destroy(confettiMesh);
            Object.Destroy(paper);
            Object.Destroy(ribbon);
        }
    }
}
