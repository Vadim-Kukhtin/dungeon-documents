using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf
{
    // A single double-sided object is moved from the stock or visitor to the administrator and back.
    internal sealed class GuildIdentityModel : MonoBehaviour
    {
        internal const int HitLayer = 27;
        internal const float CardWidth = .255f;
        private Mesh paper;
        private Material front, reverse, printedInk;
        private TextMesh owner, serial;
        private SpriteRenderer autograph;
        private Font ownerFont, bodyFont;
        private GuildRank? displayedRank;
        private bool displayedFang;
        private GuildCardPhoto photograph;
        internal Renderer[] FocusRenderers { get; private set; }

        internal void SyncForPicking()
        {
            // The hand moves the kinematic collider between fixed physics steps.
            // Several input and highlight queries can inspect the same card pose.
            if (!transform.hasChanged) return;
            Physics.SyncTransforms();
            transform.hasChanged = false;
        }

        internal static GuildIdentityModel Create(Font bodyFont, Font nameFont)
        {
            var go = new GameObject("Удостоверение в обращении");
            var model = go.AddComponent<GuildIdentityModel>();
            model.bodyFont = bodyFont;
            model.ownerFont = nameFont;
            go.layer = HitLayer;
            go.transform.localScale = Vector3.one * CardWidth;
            var hull = go.AddComponent<BoxCollider>();
            hull.size = new Vector3(1.012f, .627f, .028f);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var blank = Instantiate(Resources.Load<GameObject>("Guild/Cards/IdentityBody"), go.transform, false);
            blank.name = "Переплёт и латунная кромка";
            model.FocusRenderers = blank.GetComponentsInChildren<MeshRenderer>();
            model.BuildPrint();
            return model;
        }

        private void BuildPrint()
        {
            const float w=.499f, h=.3079f, cut=.019f;
            Vector3[] verts = { new(-w+cut,-h,0),new(w-cut,-h,0),new(w,-h+cut,0),new(w,h-cut,0),
                new(w-cut,h,0),new(-w+cut,h,0),new(-w,h-cut,0),new(-w,-h+cut,0) };
            var uv = new Vector2[8];
            var colors = new Color32[8];
            for (int i=0;i<verts.Length;i++)
            {
                uv[i]=new Vector2(.5f+verts[i].x/(2*w),.5f+verts[i].y/(2*h));
                colors[i]=Color.white;
            }
            paper=new Mesh { name="Печатный лист со срезанными углами", vertices=verts, uv=uv, colors32=colors,
                triangles=new[]{0,2,1,0,3,2,0,4,3,0,5,4,0,6,5,0,7,6} };
            paper.RecalculateBounds();
            var shader=Resources.Load<Shader>("Guild/Cards/CardPrint");
            front=Face("Лицевая сторона",false,shader);
            reverse=Face("Оборот с печатью",true,shader);
            photograph=new GuildCardPhoto(transform);
            owner=Line("Вписанное имя",ownerFont,new Vector2(-.087f,.043f));
            serial=Line("Номер в книге",bodyFont,new Vector2(.113f,-.134f));
            printedInk=new Material(Resources.Load<Shader>("Guild/Cards/CardInk")){name="Чернила удостоверения"};
            // Both lines use their own dynamic font atlas.
            owner.GetComponent<MeshRenderer>().sharedMaterial=printedInk;
            serial.GetComponent<MeshRenderer>().sharedMaterial=printedInk;
            var signatureCaption = Line("Поле подписи", bodyFont, new Vector2(.112f, -.192f));
            signatureCaption.GetComponent<MeshRenderer>().sharedMaterial = printedInk;
            Fit(signatureCaption, "ПОДПИСЬ", .021f, .105f);
            autograph = new GameObject("Подпись владельца").AddComponent<SpriteRenderer>();
            autograph.transform.SetParent(transform, false);
            autograph.transform.localPosition = new Vector3(.330f, -.190f, -.017f);
            autograph.transform.localScale = Vector3.one * .21f;
            autograph.color = Color.white;
        }

        private Material Face(string label,bool back,Shader shader)
        {
            var side=new GameObject(label);
            side.transform.SetParent(transform,false);
            side.transform.localPosition=new Vector3(0,0,back?.0139f:-.0139f);
            side.transform.localRotation=Quaternion.Euler(0,back?180:0,0);
            side.AddComponent<MeshFilter>().sharedMesh=paper;
            var render=side.AddComponent<MeshRenderer>();
            render.shadowCastingMode=ShadowCastingMode.Off;
            var mat=new Material(shader){name=label};
            render.sharedMaterial=mat;
            return mat;
        }

        private TextMesh Line(string label,Font font,Vector2 at)
        {
            var line=new GameObject(label);
            line.transform.SetParent(transform,false);
            line.transform.localPosition=new Vector3(at.x,at.y,-.0152f);
            var text=line.AddComponent<TextMesh>();
            text.font=font;
            text.fontSize=96;
            text.characterSize=.018f;
            text.anchor=TextAnchor.MiddleLeft;
            text.alignment=TextAlignment.Left;
            text.color=new Color32(65,40,38,255);
            text.richText=false;
            var renderer=line.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return text;
        }

        internal void SetHolder(GuildDesk.Visitor visitor, Sprite signature)
        {
            photograph.SetHolder(visitor);
            autograph.sprite = signature;
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
                part.gameObject.layer=HitLayer;
        }

        internal void Print(GuildRank rank,int number,string name,bool silverFang = false)
        {
            if(displayedRank!=rank || displayedFang!=silverFang)
            {
                front.mainTexture=Resources.Load<Texture2D>(silverFang ? "Guild/Cards/SilverFangA" : "Guild/Cards/Face"+rank);
                reverse.mainTexture=Resources.Load<Texture2D>(silverFang ? "Guild/Cards/SilverFangBack" : "Guild/Cards/Reverse");
                displayedRank=rank;
                displayedFang=silverFang;
            }
            Fit(owner,name,.079f,.517f);
            Fit(serial,"№ "+number,.044f,.30f);
        }

        internal static void Fit(TextMesh text,string value,float height,float maxWidth)
        {
            text.transform.localScale=Vector3.one;
            text.text="Ай";
            var renderer=text.GetComponent<MeshRenderer>();
            float scale=height/Mathf.Max(.001f,renderer.localBounds.size.y);
            text.text=value;
            scale=Mathf.Min(scale,maxWidth/Mathf.Max(.001f,renderer.localBounds.size.x));
            text.transform.localScale=Vector3.one*scale;
            var parameters=new MaterialPropertyBlock();
            parameters.SetTexture("_MainTex",text.font.material.mainTexture);
            renderer.SetPropertyBlock(parameters);
        }

        private void OnDestroy()
        {
            photograph?.Dispose();
            Destroy(paper); Destroy(front); Destroy(reverse); Destroy(printedInk);
        }
    }
}
