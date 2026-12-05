using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private void PressRegisterTab(GuildRank rank)
        {
            if (!registerSpreadOpen || registerRank!=rank)
            {
                if (registerSpreadOpen) PlayPageTurn();
                else SetRegisterSpread(true);
                SelectRegisterRank(rank);
            }
        }

        private void TurnRegisterPage(int direction)
        {
            int next = registerIndex + direction;
            if (!registerSpreadOpen || next == registerIndex || next < 0 || next >= registerPages.Count) return;
            SelectRegisterPage(next);
            PlayPageTurn();
        }

        private void DrawRegisterHand(Rect book,float height)
        {
            if (!sleeves || Event.current.type != EventType.Repaint || CardService) return;
            DrawRestingRegisterSleeve(new Vector2(book.xMin+125,height-39),true);
            DrawRestingRegisterSleeve(new Vector2(book.xMax-125,height-39),false);
        }

        private void DrawRestingRegisterSleeve(Vector2 tip,bool left)
        {
            const float width = 334;
            float h = width*2*sleeves.height/sleeves.width;
            float u = left ? 0 : .5f;
            var box = new Rect(tip.x-width*(left ? .735f : .265f),tip.y-h*.42f,width,h);
            Color color = GUI.color;
            GUI.color = daylight.PaperTint;
            GUI.DrawTextureWithTexCoords(box,sleeves,new Rect(u,0,.5f,1));
            GUI.color = color;
        }
    }
}
