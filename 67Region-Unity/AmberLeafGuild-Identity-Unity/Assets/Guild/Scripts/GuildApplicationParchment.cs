using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf
{
    internal sealed class GuildApplicationParchment
    {
        internal const float Width = .58f, Depth = .37f;
        internal const float WritingWidth = 700, WritingHeight = 415, BodyHeight = 342;
        private const float Unit = Width / 808;
        internal readonly Transform sheet;
        internal static readonly Vector3 CounterPosition = new Vector3(.98f,1.2352f,1.74f);
        private readonly Material vellum, ink, print;
        private readonly Mesh quad;
        private readonly GuildInkSurface strike = new GuildInkSurface(32, 8, 3);
        private readonly MaterialPropertyBlock stamp = new MaterialPropertyBlock();
        internal static readonly Quaternion FlatRotation = Quaternion.Euler(0,-3.5f,0);
        private static readonly Quaternion InkRotation = Quaternion.LookRotation(Vector3.up,Vector3.forward);

        internal GuildApplicationParchment(Transform counterMarker)
        {
            var model = Object.Instantiate(Resources.Load<GameObject>("Guild/ApplicationParchment"), counterMarker);
            model.name = "Пергамент для заявления";
            sheet = model.transform;
            sheet.localPosition = CounterPosition;
            sheet.localRotation = FlatRotation;
            model.layer = GuildStation.Layer;
            var hit = model.AddComponent<BoxCollider>();
            hit.size = new Vector3(Width,.009f,Depth);
            hit.isTrigger = true;
            model.AddComponent<GuildStation>().station = GuildStation.Kind.Application;
            vellum = new Material(Resources.Load<Shader>("Guild/ApplicationVellum"));
            model.GetComponentInChildren<MeshRenderer>().sharedMaterial = vellum;
            ink = new Material(Resources.Load<Shader>("Guild/ApplicationInk"));
            print = new Material(ink) { renderQueue = ink.renderQueue - 1 };
            print.SetFloat("_Printed",1);
            strike.Line(new Vector2(.8f, 5.8f), new Vector2(31.2f, 2), 1.65f);
            strike.Upload();
            quad = new Mesh {
                name = "Буква на пергаменте",
                vertices = new[] { Vector3.zero, Vector3.right, new Vector3(1,1,0), Vector3.up },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
                triangles = new[] { 0,1,2,0,2,3 }
            };
        }

        internal Vector3 InkPoint(Vector2 text)
        {
            return sheet.TransformPoint(new Vector3((WritingWidth*.5f-text.x)*Unit, .00115f,
                (text.y-WritingHeight*.5f)*Unit));
        }

        internal Vector3 PaperEdgePoint(float rowY, bool right)
        {
            float halfWidth = Width / (2 * Unit);
            return InkPoint(new Vector2(WritingWidth * .5f + (right ? halfWidth : -halfWidth), rowY));
        }

        internal bool PaperPoint(Ray ray, out Vector2 point)
        {
            point = default;
            if (!new Plane(sheet.up,InkPoint(Vector2.zero)).Raycast(ray,out float distance)) return false;
            Vector3 p = sheet.InverseTransformPoint(ray.GetPoint(distance));
            point = new Vector2(WritingWidth*.5f-p.x/Unit, WritingHeight*.5f+p.z/Unit);
            return new Rect(0,0,WritingWidth,WritingHeight).Contains(point);
        }

        internal void DrawInk(Camera camera, Vector2 origin, Vector2 size, Texture mask,
            Vector4 topUV, Vector4 bottomUV, float reveal=1, float bottom=BodyHeight, bool printed=false)
        {
            if (origin.y+size.y<=0 || origin.y>=bottom) return;
            stamp.SetTexture("_MainTex",mask);
            stamp.SetVector("_TopUV",topUV);
            stamp.SetVector("_BottomUV",bottomUV);
            stamp.SetVector("_Window",new Vector4(-origin.y/size.y,(bottom-origin.y)/size.y,
                Mathf.Min(reveal,(WritingWidth-origin.x)/size.x),0));
            Matrix4x4 pose=Matrix4x4.TRS(InkPoint(origin),sheet.rotation*InkRotation,new Vector3(size.x*Unit,size.y*Unit,1));
            var draw=new RenderParams(printed ? print : ink) {camera=camera,matProps=stamp,shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false,worldBounds=new Bounds(pose.MultiplyPoint3x4(quad.bounds.center),
                    Vector3.one*(size.magnitude*Unit+.002f))};
            Graphics.RenderMesh(draw,quad,0,pose);
        }

        internal void DrawStrike(Camera camera, Vector2 start, float width, float scale)
        {
            DrawInk(camera, start + Vector2.up * (9 * scale), new Vector2(width, 8 * scale), strike.Texture,
                new Vector4(0, 1, 1, 1), new Vector4(0, 0, 1, 0));
        }

        internal void Dispose()
        {
            strike.Dispose();
            if (sheet) Object.Destroy(sheet.gameObject);
            Object.Destroy(vellum);
            Object.Destroy(ink);
            Object.Destroy(print);
            Object.Destroy(quad);
        }
    }
}
