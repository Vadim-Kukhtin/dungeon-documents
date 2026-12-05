using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private Transform affinitySphere, surveyHex, intakeCoins;
        private MeshRenderer crystal;
        private readonly MeshRenderer[,] dialPins = new MeshRenderer[6,10];
        private readonly Dictionary<string,Material> instrumentMetals = new Dictionary<string,Material>();
        private MaterialPropertyBlock lensTint;
        private MaterialPropertyBlock pinTint;
        private float testStarted;
        private float orbSweep, lastOrbAngle;
        private float orbLastProgressAt, orbFarthest;
        private bool tracingOrb, orbHintSeen, orbIntroVisible;
        private const float OrbHintDelay = 5f;
        private static readonly Color ClearGlass = new Color(.29f,.47f,.51f);
        private static readonly Rect OrbHandUv = new Rect(.61f,0,.39f,.65f);
        private bool AtInstrument => panel == Panel.IntakeOrb || panel == Panel.IntakeHex;
        private bool TakingApplication => IsNewApplicant && !approvedApplications.ContainsKey(visitors[activeVisitor].actor);
        private bool CanReadIntakeInstrument(bool orb) => orb ? TakingApplication : AtCounter;
        private bool ShowOrbHint => !intake.orbRead && (orbIntroVisible || Time.time-orbLastProgressAt>=OrbHintDelay);
        private static readonly Color[] AffinityColors = {
            new Color32(255,98,36,255),new Color32(47,154,249,255),new Color32(104,235,201,255),
            new Color32(129,180,76,255),new Color32(144,157,166,255) };

        private void InstallIntakeTools()
        {
            lensTint = new MaterialPropertyBlock();
            pinTint = new MaterialPropertyBlock();
            darkHexIndex = new MaterialPropertyBlock();
            darkHexIndex.SetColor("_Color",new Color32(54,70,64,255));
            affinitySphere = InstallInstrument("AffinitySphere",new Vector3(1.53f,1.235f,1.48f),GuildStation.Kind.Affinity);
            surveyHex = InstallInstrument("SurveyHex",new Vector3(.73f,1.235f,1.20f),GuildStation.Kind.Survey);
            BuildIdlePinMesh();
            intakeCoins = Instantiate(Resources.Load<GameObject>("Guild/IntakeFee"),guestSpot).transform;
            intakeCoins.localPosition=new Vector3(1.33f,1.236f,1.82f);
            foreach(var coin in intakeCoins.GetComponentsInChildren<MeshRenderer>()) coin.sharedMaterial=instrumentMetals["Brass"];
            intakeCoins.gameObject.SetActive(false);
            LightSphere(-1);
        }

        private void ClearIntakeTools()
        {
            StopHexScan();
            if(intakeCoins!=null) intakeCoins.gameObject.SetActive(false);
        }

        private Transform InstallInstrument(string prefab, Vector3 position, GuildStation.Kind kind)
        {
            var model = Instantiate(Resources.Load<GameObject>("Guild/"+prefab),guestSpot);
            model.transform.localPosition=position;
            var collider=model.AddComponent<BoxCollider>();
            bool orb=kind==GuildStation.Kind.Affinity;
            collider.size=orb ? new Vector3(.26f,.26f,.26f) : new Vector3(.39f,.065f,.39f);
            collider.center=Vector3.up*collider.size.y*.5f;
            model.layer=GuildStation.Layer;
            model.AddComponent<GuildStation>().station=kind;
            GuildPaperSurfaces.AddMeshColliders(model.transform);
            foreach(var mesh in model.GetComponentsInChildren<MeshRenderer>())
            {
                string part=mesh.name.Split('_')[0];
                if(!instrumentMetals.TryGetValue(part,out Material mat))
                {
                    mat=new Material(part=="Crystal" ? Resources.Load<Shader>("Guild/IntakeCrystal") : Shader.Find("Standard"));
                    mat.color=part switch {
                        "Walnut" => new Color32(89,47,33,255), "Brass" => new Color32(200,148,74,255),
                        "Jade" => new Color32(77,151,139,255), "Etching" => new Color32(139,109,66,255), "Pin" => new Color32(77,81,76,255),
                        _ => new Color32(51,61,62,255)
                    };
                    if(part!="Crystal")
                    {
                        mat.SetFloat("_Metallic",part=="Brass" ? .68f : .20f);
                        mat.SetFloat("_Glossiness",.50f);
                        if(part=="Pin" || part=="Jade") mat.EnableKeyword("_EMISSION");
                    }
                    instrumentMetals.Add(part,mat);
                }
                mesh.sharedMaterial=mat;
                if(part=="Crystal") crystal=mesh;
                if(mesh.name=="Brass_Centre")
                {
                    hexButton=mesh;
                    hexButtonRest=mesh.transform.localPosition;
                }
                const string indexPrefix="Jade_Index";
                if(mesh.name.StartsWith(indexPrefix,System.StringComparison.Ordinal))
                {
                    hexIndexes[int.Parse(mesh.name.Substring(indexPrefix.Length))]=mesh;
                    mesh.SetPropertyBlock(darkHexIndex);
                }
                if(part=="Pin")
                {
                    string[] pieces=mesh.name.Split('_');
                    dialPins[int.Parse(pieces[1]),int.Parse(pieces[2])-1]=mesh;
                }
            }
            return model.transform;
        }

        private void LightSphere(int element)
        {
            lensTint.SetColor("_Color",element < 0 ? ClearGlass : AffinityColors[element]);
            lensTint.SetFloat("_Awake",element >= 0 && element < 4 ? 1 : 0);
            lensTint.SetFloat("_Opacity",element < 0 ? .14f : element == 4 ? 1 : .82f);
            crystal.SetPropertyBlock(lensTint);
        }

        private Vector2 OrbRing(out float radius)
        {
            Bounds crystalBounds = crystal.bounds;
            Vector3 center = view.WorldToScreenPoint(crystalBounds.center);
            Vector3 edge = view.WorldToScreenPoint(crystalBounds.center + view.transform.right * crystalBounds.extents.x);
            radius = (edge.x-center.x)*1.12f;
            return new Vector2(center.x,Screen.height-center.y);
        }

        // Signed travel cancels when the player reverses direction. Leaving the rim breaks the stroke.
        private void TraceOrb(Vector2 pointer)
        {
            float radiusSquared = pointer.sqrMagnitude;
            if (radiusSquared < .63f*.63f || radiusSquared > 1.37f*1.37f)
            {
                tracingOrb = false;
                return;
            }
            float angle = Mathf.Atan2(pointer.y,pointer.x)*Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(lastOrbAngle,angle);
            if (tracingOrb && Mathf.Abs(delta) <= 55f) orbSweep += delta;
            tracingOrb = true;
            lastOrbAngle = angle;
            float charge = Mathf.Abs(orbSweep);
            if (charge >= orbFarthest+4f)
            {
                orbFarthest=charge;
                orbLastProgressAt=Time.time;
                orbIntroVisible=false;
            }
            if (charge < 359.5f) return;
            intake.orbRead = true;
            tracingOrb = false;
            testStarted = Time.time;
            PlayDeskSound(DeskCue.OrbReveal, .21f);
        }

        private void UpdateOrb()
        {
            if (!intake.orbRead && Time.time-testStarted >= .32f && Application.isFocused)
            {
                Vector2 center = OrbRing(out float radius);
                Vector2 pointer = new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y);
                if (radius > 1) TraceOrb((pointer-center)/radius);
            }
            else tracingOrb = false;
            Cursor.visible = !tracingOrb || !sleeves;
            if (intake.orbRead)
            {
                LightSphere(DisplayedAffinity());
                return;
            }

            float charge = Mathf.Abs(orbSweep)/360f;
            lensTint.SetColor("_Color",Color.Lerp(ClearGlass,new Color(.67f,.5f,.32f),charge));
            lensTint.SetFloat("_Awake",charge*.32f);
            lensTint.SetFloat("_Opacity",Mathf.Lerp(.14f,.33f,charge));
            crystal.SetPropertyBlock(lensTint);
        }

        private void DrawOrbHand()
        {
            if (!tracingOrb || !sleeves || Event.current.type != EventType.Repaint) return;
            const float width = 150;
            float height = width * (sleeves.height * OrbHandUv.height)/(sleeves.width * OrbHandUv.width);
            var at = new Rect(paperPointer.x-5,paperPointer.y-5,width,height);
            Color before = GUI.color;
            GUI.color = daylight.PaperTint;
            GUI.DrawTextureWithTexCoords(at,sleeves,OrbHandUv);
            GUI.color = before;
        }

        private void DrawOrbRing()
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 center = OrbRing(out float radius)/uiScale;
            radius /= uiScale;
            const int marks = 32;
            int charged = Mathf.FloorToInt(Mathf.Abs(orbSweep)*marks/360f);
            int direction = orbSweep < 0 ? -1 : 1;
            for (int i=0;i<marks;i++)
            {
                float angle = i*direction*2*Mathf.PI/marks;
                Vector2 at = center + new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle))*radius;
                float size = i%8==0 ? 7 : 5;
                Diamond(at.x,at.y,size+2,new Color32(57,35,29,210));
                Diamond(at.x,at.y,size,i<charged ? new Color32(255,219,123,255) : new Color32(210,186,154,173));
            }
        }

        private void DrawOrbHint(float width,float height)
        {
            if (Event.current.type!=EventType.Repaint || !ShowOrbHint || Time.time-testStarted<.32f) return;
            Vector2 orbCenter=OrbRing(out float radius)/uiScale;
            const float w=224, h=158, demoRadius=34;
            float x=Mathf.Clamp(orbCenter.x-radius/uiScale-w-38,24,width-w-24);
            var frame=new Rect(x,Mathf.Clamp(orbCenter.y-h*.5f,105,height-h-22),w,h);
            Frame(frame,false);
            Vector2 demo=new Vector2(frame.center.x,frame.y+64);
            float began=orbIntroVisible ? testStarted+.32f : orbLastProgressAt+OrbHintDelay;
            float turn=Mathf.Repeat((Time.time-began)/2.1f,1);
            const int ticks=16;
            for(int i=0;i<ticks;i++)
            {
                float fraction=i/(float)ticks;
                float angle=fraction*2*Mathf.PI;
                Vector2 tick=demo+demoRadius*new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle));
                float glow=1-Mathf.Clamp01(Mathf.Repeat(turn-fraction,1)*3);
                Diamond(tick.x,tick.y,3+glow*2,Color.Lerp(new Color32(145,100,62,255),Gold,glow));
            }
            float pointerAngle=turn*2*Mathf.PI;
            Vector2 pointer=demo+demoRadius*new Vector2(Mathf.Sin(pointerAngle),-Mathf.Cos(pointerAngle));
            DrawHintMouse(pointer);
            Label(new Rect(frame.x+8,frame.yMax-47,frame.width-16,32),"Обведите сферу мышью",center,15,Ivory);
        }

        private static void DrawHintMouse(Vector2 at, bool leftPressed = false, bool showWheel = false, bool rightPressed = false)
        {
            Fill(new Rect(at.x-8,at.y-13,16,26),Ink);
            Fill(new Rect(at.x-10,at.y-10,20,20),Ink);
            Fill(new Rect(at.x-6,at.y-11,12,22),Ivory);
            Fill(new Rect(at.x-8,at.y-8,16,16),Ivory);
            if (leftPressed)
            {
                Fill(new Rect(at.x-6,at.y-11,6,9),HintYellow);
                Fill(new Rect(at.x-8,at.y-8,2,6),HintYellow);
            }
            if (rightPressed)
            {
                Fill(new Rect(at.x+1,at.y-11,5,9),HintYellow);
                Fill(new Rect(at.x+6,at.y-8,2,6),HintYellow);
            }
            Fill(new Rect(at.x-7,at.y-2,14,1),SoftInk);
            Fill(new Rect(at.x-1,at.y-10,2,7),SoftInk);
            if (showWheel)
            {
                Fill(new Rect(at.x-3, at.y-11, 6, 10), Ink);
                Fill(new Rect(at.x-2, at.y-10, 4, 8), PointerGold);
                Fill(new Rect(at.x-2, at.y-7, 4, 1), SoftInk);
            }
        }

        private int AffinityMask(Visitor visitor)
        {
            int mask = InnateAffinity(visitor.actor);
            foreach(var other in visitor.companions) if(!deceased.Contains(other)) mask |= InnateAffinity(other);
            return mask;
        }

        private static int InnateAffinity(GuildActor actor) => actor.Profile.name switch {
            "Лиэль" => 4, "Ная" => 2, "Селин" => 2|8, "Руна" => 1,
            "Аурен" => 8, "Мира" => 8, _ => (actor.Profile.talents & Talent.Fire)!=0 ? 1 : 0
        };

        private int DisplayedAffinity()
        {
            int mask=AffinityMask(visitors[activeVisitor]);
            if(mask==0) return 4;
            int count=0;
            for(int i=0;i<4;i++) if((mask&(1<<i))!=0) count++;
            int slot=Mathf.FloorToInt((Time.time-testStarted)/1.4f)%count;
            for(int i=0;i<4;i++) if((mask&(1<<i))!=0 && slot--==0) return i;
            return 4;
        }

        private void ReadIntakeInstrument(bool orb)
        {
            if (!CanReadIntakeInstrument(orb)) return;
            Visitor visitor = visitors[activeVisitor];
            if (TakingApplication) PrepareIntake(visitor);
            SetPanel(orb ? Panel.IntakeOrb : Panel.IntakeHex);
            testStarted=Time.time;
            if(orb)
            {
                orbSweep = 0;
                orbFarthest = 0;
                orbLastProgressAt = testStarted;
                orbIntroVisible = !orbHintSeen && !intake.orbRead;
                orbHintSeen = true;
                tracingOrb = false;
                LightSphere(intake.orbRead ? DisplayedAffinity() : -1);
            }
            else StopHexScan();
        }

        private void PoseIntakeInstrument(float dt)
        {
            bool orb=panel==Panel.IntakeOrb;
            Vector3 target=orb ? affinitySphere.position+Vector3.up*.13f : surveyHex.position+Vector3.up*.044f;
            Vector3 offset=orb ? new Vector3(0,.25f,.48f) : new Vector3(0,.59f,.135f);
            float t=1-Mathf.Exp(-dt*12);
            view.transform.SetPositionAndRotation(Vector3.Lerp(view.transform.position,target+offset,t),
                Quaternion.Slerp(view.transform.rotation,Quaternion.LookRotation(-offset,Vector3.up),t));
            if(orb) UpdateOrb();
            else UpdateHexScan(dt);
        }

        private void DrawIntakeInstrument(float width,float height)
        {
            bool orb=panel==Panel.IntakeOrb;
            bool charged = orb && intake.orbRead;
            int mask = charged ? AffinityMask(visitors[activeVisitor]) : 0;
            string sub = !orb ? HexScanCaption
                : !charged ? null
                : (mask&(mask-1))!=0 ? "Сфера меняет цвет при нескольких склонностях" : "Отклик · "+visitors[activeVisitor].name;
            var head=new Rect((width-560)/2,24,560,sub==null ? 47 : 68);
            Frame(head,false);
            Label(new Rect(head.x,head.y+7,head.width,28),orb ? "Сфера стихий" : "Измерительный шестигранник",center,23,Ivory);
            if(sub!=null) Label(new Rect(head.x,head.y+35,head.width,24),sub,center,15,Gold);
            var badge = new Rect((width-330)/2,height-155,330,46);
            if(orb && !charged)
            {
                DrawOrbRing();
                DrawOrbHint(width,height);
                DrawOrbHand();
            }
            else if(orb)
            {
                int element=DisplayedAffinity();
                Frame(badge,false);
                Diamond(badge.x+27,badge.center.y,10,AffinityColors[element]);
                Label(badge,GuildIntakeForm.Elements[element],center,20,Ivory);
            }
            else
            {
                HandleHexPointer();
                for(int i=0;i<Mathf.FloorToInt(hexScanProgress);i++)
                {
                    Vector3 edge=dialPins[i,9].bounds.center;
                    Vector3 radial=edge-surveyHex.position; radial.y=0;
                    Vector3 screen=view.WorldToScreenPoint(edge+radial.normalized*.051f);
                    if(screen.z<=0) continue;
                    var tag=new Rect(screen.x/uiScale-62,(Screen.height-screen.y)/uiScale-13,124,26);
                    Fill(tag,new Color(.12f,.08f,.09f,.93f));
                    Label(tag,AdventurerStats.Label(i)+"  "+hexScanStats.Value(i),center,15,Ivory);
                }
            }
            if (!head.Contains(paperPointer) && (!charged || !badge.Contains(paperPointer)))
                ClickAdjacentInstrumentOrSheet(orb ? GuildStation.Kind.Affinity : GuildStation.Kind.Survey);
        }
    }
}
