using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf
{
    // A small, legible version of the open spread stays on the physical desk.
    internal sealed class GuildRegisterPrint : IDisposable
    {
        internal const string CoverTitle = "Книга Учета";
        internal const string CoverSubtitle = "Гильдии Красного Дракона";
        private readonly Transform sheet;
        private readonly Transform closedBook;
        private readonly List<GameObject> openParts = new List<GameObject>();
        private readonly BoxCollider bookTarget;
        private readonly SpriteRenderer portrait, fairy, companion;
        private readonly TextMesh name, role, number, strengths, weaknesses, empty;
        private readonly TextMesh weaknessHeading, historyHeading;
        private readonly TextMesh[] titles = new TextMesh[3];
        private readonly Material lettering;
        private readonly Font font;

        internal GuildRegisterPrint(Transform book,Font font,Font titleFont)
        {
            this.font=font;
            bookTarget=book.GetComponent<BoxCollider>();
            foreach (Transform child in book)
                if (child.name.StartsWith("Строчка имён",StringComparison.Ordinal) ||
                    child.name.StartsWith("Номер записи",StringComparison.Ordinal)) child.gameObject.SetActive(false);
                else openParts.Add(child.gameObject);
            sheet=new GameObject("Разворот личного дела").transform;
            sheet.SetParent(book,false);
            sheet.localPosition=new Vector3(.005f,.063f,0);
            sheet.localRotation=Quaternion.LookRotation(Vector3.down,Vector3.left);
            lettering=new Material(Resources.Load<Shader>("Guild/Cards/CardInk")){name="Чернила книги учёта"};
            portrait=Photo("Портрет на странице");
            fairy=Photo("Фея");
            companion=Photo("Спутница");
            name=Line("Имя",-.135f,-.074f);
            role=Line("Специализация",-.135f,-.123f);
            number=Line("Удостоверение",-.135f,-.168f);
            AddHeading("Сильные стороны",.184f);
            strengths=Line("Достоинства",.135f,.134f);
            weaknessHeading=AddHeading("Слабые стороны",.073f);
            weaknesses=Line("Недостатки",.135f,.023f);
            historyHeading=AddHeading("Поручения",-.052f);
            empty=Line("Пустой раздел",.135f,-.094f);
            for (int i=0;i<titles.Length;i++) titles[i]=Line("Поручение",.135f,-.097f-.04f*i);

            Transform cover=book.Find("Кожаный переплёт");
            closedBook=new GameObject("Закрытая книга").transform;
            closedBook.SetParent(book,false);
            closedBook.localPosition=new Vector3(0,0,.135f);
            AddClosedLayer(cover,"Нижняя крышка",.011f,new Vector3(1,.47f,.51f));
            AddClosedLayer(book.Find("Лист книги"),"Обрез страниц",.036f,new Vector3(1,1.55f,1));
            AddClosedLayer(cover,"Верхняя крышка",.062f,new Vector3(1,.47f,.51f));
            var emblem=new GameObject("Герб на обложке").AddComponent<SpriteRenderer>();
            emblem.transform.SetParent(closedBook,false);
            emblem.transform.localPosition=new Vector3(-.077f,.072f,0);
            emblem.transform.localRotation=sheet.localRotation;
            emblem.sprite=Resources.Load<Sprite>("Guild/UI/LeafSeal");
            if (emblem.sprite) emblem.transform.localScale=Vector3.one*(.11f/emblem.sprite.bounds.size.y);
            var coverType=new GameObject("Надпись на обложке").transform;
            coverType.SetParent(closedBook,false);
            coverType.localPosition=Vector3.up*.072f;
            coverType.localRotation=sheet.localRotation;
            PrintCoverLine(CoverTitle,-.022f,.030f);
            PrintCoverLine(CoverSubtitle,-.074f,.021f);

            void PrintCoverLine(string heading,float y,float size)
            {
                TextMesh caption=Line(heading,0,y,coverType);
                caption.font=titleFont;
                caption.color=new Color32(239,199,124,255);
                GuildIdentityModel.Fit(caption,heading,size,.226f);
            }

            var dividers=new GameObject("Закладки книги").transform;
            dividers.SetParent(book,false);
            dividers.localPosition=sheet.localPosition;
            dividers.localRotation=sheet.localRotation;
            for (int i=0;i<7;i++)
            {
                GuildRank rank=(GuildRank)((int)GuildRank.S-i);
                var tab=GameObject.CreatePrimitive(PrimitiveType.Cube);
                tab.name="Закладка "+rank;
                tab.transform.SetParent(dividers,false);
                tab.transform.localPosition=new Vector3(.28f,.17f-.057f*i,.01f);
                tab.transform.localScale=new Vector3(.050f,.044f,.007f);
                tab.layer=GuildStation.Layer;
                tab.GetComponent<BoxCollider>().isTrigger=true;
                var target=tab.AddComponent<GuildStation>();
                target.station=GuildStation.Kind.Registry;
                target.registerTab=rank;
                var renderer=tab.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=cover.GetComponent<MeshRenderer>().sharedMaterial;
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_Color",GuildCard.RankColor(rank));
                renderer.SetPropertyBlock(tint);
                var letter=Line("Ранг "+rank,.285f,.17f-.057f*i,dividers);
                letter.color=Color.white;
                GuildIdentityModel.Fit(letter,rank.ToString(),.022f,.031f);
            }
            SetOpen(false);
        }

        private void AddClosedLayer(Transform source,string label,float height,Vector3 scale)
        {
            var layer=UnityEngine.Object.Instantiate(source,closedBook,false);
            layer.name=label;
            layer.localPosition=Vector3.up*height;
            layer.localScale=scale;
        }

        internal void SetOpen(bool open)
        {
            foreach (GameObject piece in openParts) piece.SetActive(open);
            sheet.gameObject.SetActive(open);
            closedBook.gameObject.SetActive(!open);
            bookTarget.center=open ? Vector3.up*.025f : new Vector3(0,.047f,.135f);
            bookTarget.size=open ? new Vector3(.495f,.05f,.57f) : new Vector3(.495f,.06f,.273f);
        }

        private TextMesh AddHeading(string title,float y)
        {
            var label=Line(title,.135f,y);
            GuildIdentityModel.Fit(label,title,.024f,.219f);
            return label;
        }

        private SpriteRenderer Photo(string label)
        {
            var photo=new GameObject(label);
            photo.transform.SetParent(sheet,false);
            return photo.AddComponent<SpriteRenderer>();
        }

        private TextMesh Line(string label,float x,float y,Transform parent=null)
        {
            var obj=new GameObject(label);
            obj.transform.SetParent(parent ?? sheet,false);
            obj.transform.localPosition=new Vector3(x,y,-.001f);
            var line=obj.AddComponent<TextMesh>();
            line.font=font;
            line.fontSize=64;
            line.characterSize=.012f;
            line.anchor=TextAnchor.MiddleCenter;
            line.alignment=TextAlignment.Center;
            line.richText=false;
            line.color=new Color32(63,39,32,255);
            var renderer=obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=lettering;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return line;
        }

        private static void PlacePhoto(SpriteRenderer print,Sprite sprite,float x,float y,float width,float height,float depth)
        {
            print.sprite=sprite;
            if (!sprite) return;
            float scale=Mathf.Min(width/sprite.bounds.size.x,height/sprite.bounds.size.y);
            print.transform.localScale=Vector3.one*scale;
            print.transform.localPosition=new Vector3(x,y,depth)-sprite.bounds.center*scale;
        }

        private static string ShortNote(string value)
        {
            const int columns=22;
            if(value.Length<=columns) return value;
            int split=value.LastIndexOf(' ',columns);
            if(split<1) split=columns;
            string rest=value.Substring(split).TrimStart();
            if(rest.Length>columns)
            {
                int end=rest.LastIndexOf(' ',columns-1);
                rest=rest.Substring(0,end>0 ? end : columns-1)+"…";
            }
            return value.Substring(0,split)+"\n"+rest;
        }

        internal void Show(GuildRank rank,int serial,Sprite sprite,GuildActor[] companions,string holder,string profession,string strength,string weakness,List<GuildMission> history,bool historical)
        {
            bool party=companions!=null && companions.Length==2;
            PlacePhoto(portrait,sprite,party ? -.178f : -.135f,.082f,party ? .13f : .19f,.217f,-.002f);
            PlacePhoto(companion,party ? companions[1].Portrait : null,-.082f,.080f,.113f,.201f,-.001f);
            PlacePhoto(fairy,party ? companions[0].Portrait : null,-.133f,.166f,.048f,.060f,-.003f);
            GuildIdentityModel.Fit(name,holder,.034f,.221f);
            GuildIdentityModel.Fit(role,profession,.022f,.221f);
            string rankLine=serial==0 ? "Ранг "+rank : "№ "+serial+"  ·  Ранг "+rank;
            GuildIdentityModel.Fit(number,historical ? rankLine+"  ·  Не вернулся" : rankLine,.021f,.221f);
            GuildIdentityModel.Fit(strengths,ShortNote(strength),.015f,.217f);
            GuildIdentityModel.Fit(weaknesses,ShortNote(weakness),.015f,.217f);
            GuildIdentityModel.Fit(weaknessHeading,historical ? "Последняя запись" : "Слабые стороны",.024f,.219f);
            historyHeading.gameObject.SetActive(!historical);
            GuildIdentityModel.Fit(empty,!historical && history.Count==0 ? "Пока нет записей" : "",.018f,.218f);
            for (int i=0;i<titles.Length;i++)
                GuildIdentityModel.Fit(titles[i],i<history.Count ? history[i].title : "",.021f,.218f);
        }

        public void Dispose() => UnityEngine.Object.Destroy(lettering);
    }
}
