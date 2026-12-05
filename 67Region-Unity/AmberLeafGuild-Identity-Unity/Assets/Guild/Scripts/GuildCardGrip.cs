using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf
{
    internal sealed class GuildCardGrip
    {
        // Upper outline of the thumb, in the 627-unit drawing from its top left.
        private static readonly Vector2[] ThumbEdge = {
            new(0,17), new(20,19), new(41,25), new(62,34), new(78,45),
            new(93,59), new(108,78), new(120,96), new(132,112), new(151,128),
            new(169,138), new(207,151), new(257,168), new(340,189), new(627,208)
        };

        private readonly BoxCollider card;
        private readonly Material material;
        private readonly Mesh fingers;
        private readonly Vector3[] original, posed;
        private float sleeveLength;

        public GuildCardGrip(BoxCollider card=null)
        {
            this.card = card;
            material = new Material(Shader.Find("Sprites/Default")) {
                name = "Рука с удостоверением", mainTexture = Resources.Load<Texture2D>("Guild/Cards/CardHand")
            };
            int count = ThumbEdge.Length;
            // Extra rows in the loose sleeve allow it to reach the bottom of the first-person view.
            const int rows = 10;
            var vertices = new Vector3[rows * count];
            var uv = new Vector2[vertices.Length];
            var colors = new Color32[vertices.Length];
            for (int i = 0; i < count; i++)
            {
                Vector2 seam = ThumbEdge[i] / 627f;
                for (int row = 0; row < rows; row++)
                {
                    float y = row == 0 ? 0 : Mathf.Lerp(seam.y,1,(float)(row-1)/(rows-2));
                    int index = row * count + i;
                    vertices[index] = new Vector3(seam.x, -y, 0);
                    uv[index] = new Vector2(seam.x, 1 - y);
                    colors[index] = Color.white;
                }
            }
            fingers = new Mesh { name = "Хват удостоверения", vertices = vertices, uv = uv, colors32 = colors, subMeshCount = 2 };
            var strip = new int[(count - 1) * 6];
            for (int i = 0; i < count - 1; i++)
            {
                int t = i * 6;
                strip[t] = i; strip[t + 1] = i + 1; strip[t + 2] = i + count;
                strip[t + 3] = i + count; strip[t + 4] = i + 1; strip[t + 5] = i + count + 1;
            }
            fingers.SetTriangles(strip, 0);
            var front=new int[strip.Length*(rows-2)];
            for (int row=1;row<rows-1;row++)
                for (int i=0;i<strip.Length;i++) front[(row-1)*strip.Length+i]=strip[i]+row*count;
            fingers.SetTriangles(front,1);
            original=vertices;
            posed=new Vector3[vertices.Length];
            fingers.MarkDynamic();
        }

        internal void ExtendSleeve(float length)
        {
            if(Mathf.Abs(length-sleeveLength)<.002f) return;
            sleeveLength=length;
            for (int i=0;i<original.Length;i++)
            {
                Vector3 p=original[i];
                float cloth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.06f,1.55f,p.x-p.y));
                posed[i]=p+new Vector3(.80f,-1,0)*(length*cloth);
            }
            fingers.vertices=posed;
            fingers.RecalculateBounds();
        }

        public void Draw(Camera camera, Vector2 topLeft, float viewportHeight, float opacity)
        {
            Vector3 forward = card.transform.localToWorldMatrix.transpose.MultiplyVector(camera.transform.forward);
            Vector3 size = card.size;
            float radius = .5f * (Mathf.Abs(forward.x) * size.x + Mathf.Abs(forward.y) * size.y + Mathf.Abs(forward.z) * size.z) + .001f;
            float centre = camera.WorldToViewportPoint(card.transform.TransformPoint(card.center)).z;
            Draw(camera,topLeft,viewportHeight,opacity,centre+radius,centre-radius);
        }

        internal void Draw(Camera camera,Vector2 topLeft,float viewportHeight,float opacity,float rearDepth,float frontDepth)
        {
            material.color = new Color(1, 1, 1, opacity);
            var draw = new RenderParams(material) { camera = camera, layer = card ? GuildIdentityModel.HitLayer : 0,
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            for (int side = 0; side < 2; side++)
            {
                // Both strips project to the same drawing. The physical card covers the rear strip as it turns.
                float depth = Mathf.Max(camera.nearClipPlane + .001f, side == 0 ? rearDepth : frontDepth);
                Vector3 origin = camera.ViewportToWorldPoint(new Vector3(topLeft.x, topLeft.y, depth));
                float span = 2 * depth * Mathf.Tan(.5f * camera.fieldOfView * Mathf.Deg2Rad) * viewportHeight;
                var pose = Matrix4x4.TRS(origin, camera.transform.rotation, Vector3.one * span);
                draw.worldBounds = new Bounds(pose.MultiplyPoint3x4(fingers.bounds.center), Vector3.one * (span*fingers.bounds.size.magnitude));
                Graphics.RenderMesh(draw, fingers, side, pose);
            }
        }

        public void Dispose()
        {
            Object.Destroy(fingers);
            Object.Destroy(material);
        }
    }
}
