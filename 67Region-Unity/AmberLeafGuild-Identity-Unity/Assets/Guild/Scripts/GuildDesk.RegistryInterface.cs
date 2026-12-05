using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private static readonly string[] InkKeys = { "ЙЦУКЕНГШЩЗХЪ", "ФЫВАПРОЛДЖЭ", "ЯЧСМИТЬБЮЁ" };

        private void DrawPresentedCard(float width, float height)
        {
            DrawDeskReticle(width, height, worldFocusActive);
            DrawTutorialPointers(width, height);
            string hint = PointedRegister ? "E / ЛКМ · Открыть книгу учёта" : "R · Книга учёта";
            var footer = new Rect((width - 420) * .5f, height - 69, 420, 32);
            Fill(footer, PointerInk);
            Label(footer, hint + "     Esc · Положить на стойку", center, 16, PointerGold);
        }

        private void DrawCardFlipHint(float width, float height)
        {
            if (Event.current.type != EventType.Repaint || !identity || !identity.gameObject.activeSelf) return;
            Transform card = identity.transform;
            Vector3 left = view.WorldToViewportPoint(card.TransformPoint(new Vector3(-.46f, .29f, 0)));
            Vector3 right = view.WorldToViewportPoint(card.TransformPoint(new Vector3(.46f, .29f, 0)));
            Vector3 corner = right.x > left.x ? right : left;
            if (corner.z <= view.nearClipPlane) return;
            var badge = new Rect(Mathf.Clamp(corner.x * width - 15, 4, width - 38),
                Mathf.Clamp((1 - corner.y) * height - 31, 4, height - 52), 34, 48);
            Fill(badge, PointerInk);
            Stroke(badge, PointerGold);
            DrawHintMouse(new Vector2(badge.center.x, badge.y + 15), rightPressed: true);
            var middle = new Vector2(badge.center.x, badge.y + 37);
            Vector2 Arc(float angle) => middle + new Vector2(Mathf.Cos(angle) * 9, Mathf.Sin(angle) * 5);
            Vector2 tip = Arc(-1.1f);
            for (int i = 1; i <= 14; i++)
            {
                Vector2 next = Arc(-1.1f + 5.4f * i / 14);
                DrawHintLine(tip, next, 2, PointerGold);
                tip = next;
            }
            DrawHintLine(tip, tip + new Vector2(-5, -1), 2, PointerGold);
            DrawHintLine(tip, tip + new Vector2(-2, 4), 2, PointerGold);
        }

        private void DrawEnrollmentAtCounter(float width, float height)
        {
            if (cardPlace == CardPlace.Table) DrawSleeves(width, height);
            if (cardPlace == CardPlace.Delivery) return;
            DrawDeskReticle(width, height, worldFocusActive);
            DrawTutorialPointers(width, height);
            var box = new Rect((width - 122) * .5f, height - 76, 122, 34);
            Fill(box, PointerInk);
            Stroke(box, worldFocusActive ? PointerGold : SoftInk);
            Label(box, "E / ЛКМ", center, 16, worldFocusActive ? PointerGold : Ivory);
        }

        private void DrawCardService(float width,float height)
        {
            bool inHand=cardPlace==CardPlace.Hand;
            var box=new Rect(35,(height-409)*.5f,457,409);
            CardPointer(width,height,box);
            Frame(box,true);
            float x=box.x+24,y=box.y+22,w=box.width-48;
            var visitor=visitors[activeVisitor];
            Label(new Rect(x,y,w,25),"СТОЛ РЕГИСТРАЦИИ",caption,14,Burgundy);
            string title=writingPurpose switch
            {
                CardPurpose.Promotion=>"Повышение ранга",
                CardPurpose.Replacement=>"Замена карточки",
                _=>"Выдача удостоверения"
            };
            Label(new Rect(x,y+32,w,50),title,heading,35,Ink);
            Fill(new Rect(x,y+89,w,1),DocumentRule);
            Label(new Rect(x,y+105,w,27),NameOnApplication(visitor.actor) == null ? "Имя по реестру" : "Имя из заявления",caption,15,SoftInk);
            Label(new Rect(x,y+135,w,52),inscription,heading,inscription.Length > 24 ? 19 : 29,Ink);
            Label(new Rect(x,y+195,w,60),cardPlace==CardPlace.Table ? "Удостоверение готово. Подними его с лотка." :
                "Проверь лицевую сторону и передай удостоверение владельцу.",body,17,Ink);

            if(cardPlace==CardPlace.Table)
            {
                Vector3 uv=view.WorldToViewportPoint(identity.transform.position);
                float cx=Mathf.Clamp(uv.x*width,box.xMax+150,width-145);
                float cy=Mathf.Clamp((1-uv.y)*height+34,65,height-151);
                if(Button(new Rect(cx-119,cy,238,35),"Поднять карточку  ·  Enter"))
                    PickUpCard();
            }
            if(inHand && CanDeliver)
            {
                var target=DeliveryTarget(width,height);
                if(cardDragging)
                {
                    Fill(target,new Color(.19f,.25f,.17f,.76f));
                    Stroke(target,Gold);
                    Label(target,"Передать сюда",center,16,Ivory);
                }
            }

            float footer=box.yMax-117;
            string label=cardPlace==CardPlace.Delivery ? "Карточка уходит к владельцу…" : "Выдать удостоверение  ·  Enter";
            if(ActionButton(new Rect(x,footer,w,37),label,CanDeliver,SignedGreen)) StartDelivery();
            if(ActionButton(new Rect(x,box.yMax-60,165,34),"К разговору",cardPlace!=CardPlace.Delivery)) LeaveRegister();
            if(ActionButton(new Rect(x+178,box.yMax-60,w-178,34),"Положить на стойку",inHand)) PutCardDown();

            var hints=new Rect(Mathf.Max(box.xMax+24,(width-390)*.56f),height-73,Mathf.Min(733,width-box.xMax-53),43);
            Fill(hints,Color.white,darkGrain);
            Stroke(hints,DocumentRule);
            string hint=inHand ? "ЛКМ — потянуть     ПКМ / Tab — оборот     Колесо — масштаб"
                : cardPlace==CardPlace.Table ? "ЛКМ по карточке — взять в руку" : "Посетитель забирает удостоверение";
            Label(hints,hint,center,16,Ivory);
        }

        private void DrawRank(Rect box,GuildRank rank,int size)
        {
            Fill(box,GuildCard.RankColor(rank));
            Stroke(box,Gold);
            Label(box,rank.ToString(),center,size,Ivory);
        }
    }
}
