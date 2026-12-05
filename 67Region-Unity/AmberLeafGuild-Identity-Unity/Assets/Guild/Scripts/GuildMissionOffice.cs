using System;
using UnityEngine;

namespace AmberLeaf
{
    internal sealed class GuildMissionOffice : IDisposable
    {
        internal readonly Transform board, basket, held;
        internal readonly GuildStation shelfStation, boardStation, incomingStation;
        internal readonly BoxCollider stackTarget, shelfTarget, boardTarget, basketTarget;
        internal const int BoardPageSize = 8;
        internal static readonly Vector3 StackPosition = new Vector3(1.02f, 1.267f, 2.759f);
        private readonly Transform[] stack = new Transform[4], wall = new Transform[BoardPageSize];
        private readonly Transform[] shelfStack = new Transform[4];
        private readonly TextMesh[] headings = new TextMesh[BoardPageSize];
        private readonly TextMesh[] summaries = new TextMesh[BoardPageSize];
        private readonly BoxCollider[] noteTargets = new BoxCollider[BoardPageSize];
        private readonly Renderer[][] noteArt = new Renderer[BoardPageSize][];
        private readonly GuildMissionSheet printed;
        private readonly Transform shelf;
        private readonly Material vellum, ink;
        private readonly GameObject paper;
        private GuildCardGrip grip;

        internal GuildMissionOffice(Font regular, Font heading)
        {
            board = GameObject.Find("Доска заявок").transform;
            basket = GameObject.Find("Корзина для бумаг").transform;
            paper = Resources.Load<GameObject>("Guild/MissionLeaf");
            vellum = new Material(Resources.Load<Shader>("Guild/ApplicationVellum"));
            ink = new Material(Resources.Load<Shader>("Guild/Cards/CardInk"));
            ink.renderQueue += 10;
            shelf = new GameObject("Отложенные заявки на полке").transform;
            shelf.SetParent(GameObject.Find("Полки для заявлений").transform);
            shelf.position = new Vector3(1.14f, .209f, 2.785f);
            shelf.gameObject.layer = GuildStation.Layer;
            shelfTarget = HitZone(shelf, new Vector3(0, .03f, 0), new Vector3(.34f, .07f, .38f));
            shelfStation = shelf.gameObject.AddComponent<GuildStation>();
            shelfStation.station = GuildStation.Kind.RequestShelf;
            var incoming = new GameObject("Стопка входящих заявок").transform;
            incoming.position = StackPosition;
            incoming.gameObject.layer = GuildStation.Layer;
            stackTarget = HitZone(incoming, Vector3.up * .018f, new Vector3(.36f, .065f, .43f));
            incomingStation = incoming.gameObject.AddComponent<GuildStation>();
            incomingStation.station = GuildStation.Kind.IncomingRequests;
            stackTarget.enabled = false;
            boardTarget = HitZone(board, new Vector3(0, 1.66f, -.15f), new Vector3(2.48f, 1.36f, .14f));
            boardStation = board.gameObject.AddComponent<GuildStation>();
            boardStation.station = GuildStation.Kind.MissionBoard;
            basketTarget = HitZone(basket, Vector3.up * .21f, new Vector3(.45f, .42f, .45f));

            for (int i = 0; i < stack.Length; i++)
            {
                stack[i] = Leaf(incoming, "Входящая заявка");
                Pose pose = StackTop(i + 1);
                stack[i].SetPositionAndRotation(pose.position, pose.rotation);
                stack[i].localScale = Vector3.one * .73f;
                stack[i].gameObject.SetActive(false);
            }

            for (int i = 0; i < wall.Length; i++)
            {
                wall[i] = Leaf(board, "Заявка на доске");
                Pose pose = BoardSlot(i);
                wall[i].SetPositionAndRotation(pose.position, pose.rotation);
                wall[i].localScale = Vector3.one * .74f;
                noteTargets[i] = HitZone(wall[i], new Vector3(0, .004f, 0), new Vector3(.43f, .028f, .55f));
                noteArt[i] = wall[i].GetComponentsInChildren<Renderer>();
                headings[i] = GuildMissionSheet.Text(wall[i], ink, heading, -.177f, .154f, new Color32(68, 36, 26, 255));
                summaries[i] = GuildMissionSheet.Text(wall[i], ink, regular, -.177f, -.106f, new Color32(112, 49, 36, 255));
                var pin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pin.name = "Кнопка";
                UnityEngine.Object.Destroy(pin.GetComponent<Collider>());
                pin.transform.SetParent(wall[i], false);
                pin.transform.localPosition = new Vector3(0, .012f, .214f);
                pin.transform.localScale = Vector3.one * .023f;
                pin.GetComponent<Renderer>().sharedMaterial = board.GetChild(0).GetComponentInChildren<Renderer>().sharedMaterial;
                wall[i].gameObject.SetActive(false);
            }

            for (int i = 0; i < shelfStack.Length; i++)
            {
                shelfStack[i] = Leaf(shelf, "Отложенный лист");
                Pose pose = ShelfTop(i + 1);
                shelfStack[i].SetPositionAndRotation(pose.position, pose.rotation);
                shelfStack[i].localScale = Vector3.one * .64f;
                shelfStack[i].gameObject.SetActive(false);
            }
            held = Leaf(null, "Заявка в руке");
            printed = new GuildMissionSheet(held, ink, regular, heading);
            held.gameObject.SetActive(false);
        }

        private static BoxCollider HitZone(Transform target, Vector3 center, Vector3 size)
        {
            var collider = target.gameObject.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.center = center;
            collider.size = size;
            return collider;
        }

        private Transform Leaf(Transform parent, string name)
        {
            var leaf = new GameObject(name).transform;
            leaf.SetParent(parent, false);
            UnityEngine.Object.Instantiate(paper, leaf, false);
            foreach (var renderer in leaf.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = vellum;
            return leaf;
        }

        internal void ShowInHand(GuildMission mission, Pose origin, Sprite customerSignature = null)
        {
            held.gameObject.SetActive(true);
            held.SetPositionAndRotation(origin.position, origin.rotation);
            held.localScale = Vector3.one * .73f;
            printed.Print(mission, customerSignature);
        }

        internal void PoseHand(Camera camera, float opacity)
        {
            if (opacity <= .01f) return;
            Vector3 point = camera.WorldToViewportPoint(held.TransformPoint(new Vector3(.186f, .003f, -.239f)));
            if (point.z <= camera.nearClipPlane) return;
            grip ??= new GuildCardGrip();
            const float span = .27f;
            var palm = new Vector2(point.x - .008f, point.y + .009f);
            grip.ExtendSleeve(Mathf.Max(0, palm.y / span - .88f));
            grip.Draw(camera, palm, span, opacity, point.z + .006f, point.z - .006f);
        }

        internal Pose StackTop(int count)
        {
            int layer = Mathf.Clamp(count - 1, 0, stack.Length - 1);
            return new Pose(StackPosition + Vector3.up * (.006f * layer), Quaternion.Euler(0, -4 + 2 * layer, 0));
        }

        internal Pose BoardSlot(int index)
        {
            int slot = Mathf.Clamp(index, 0, wall.Length - 1);
            return new Pose(board.TransformPoint(new Vector3(-.81f + .54f * (slot % 4), slot < 4 ? 1.93f : 1.39f, -.162f)),
                board.rotation * Quaternion.Euler(-90, 2 * (slot % 3 - 1), 0));
        }

        internal Pose ShelfTop(int count)
        {
            int layer = Mathf.Clamp(count - 1, 0, shelfStack.Length - 1);
            return new Pose(shelf.position + Vector3.up * (.005f * layer), Quaternion.Euler(0, 3 - 2 * layer, 0));
        }
        internal void SetStack(int count)
        {
            stackTarget.enabled = count > 0;
            for (int i = 0; i < stack.Length; i++) stack[i].gameObject.SetActive(i < count);
        }

        internal void SetShelf(int count)
        {
            for (int i = 0; i < shelfStack.Length; i++) shelfStack[i].gameObject.SetActive(i < count);
        }

        internal void SetBoard(System.Collections.Generic.IReadOnlyList<GuildMission> available, int offset = 0)
        {
            for (int i = 0; i < wall.Length; i++)
            {
                int entry = i + offset;
                wall[i].gameObject.SetActive(entry < available.Count);
                if (entry >= available.Count) continue;
                GuildMission mission = available[entry];
                GuildIdentityModel.Fit(headings[i], GuildMissionSheet.Wrap(mission.title, 14), .052f, .354f);
                GuildIdentityModel.Fit(summaries[i], "Ранг " + mission.rank + "   ·   " + mission.fee + " з.", .030f, .354f);
            }
        }

        internal int NoteAt(Ray ray)
        {
            for (int i = 0; i < noteTargets.Length; i++)
                if (wall[i].gameObject.activeSelf && noteTargets[i].Raycast(ray, out _, 12)) return i;
            return -1;
        }

        internal Renderer[] NoteArt(int slot) => slot >= 0 ? noteArt[slot] : null;
        internal void SetBoardNoteVisible(int slot, bool visible) => wall[slot].gameObject.SetActive(visible);

        public void Dispose()
        {
            grip?.Dispose();
            printed.Dispose();
            UnityEngine.Object.Destroy(vellum);
            UnityEngine.Object.Destroy(ink);
        }
    }
}
