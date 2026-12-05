using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private int caseSelection = -1;
        private bool caseFiled;
        private const int CaseFee = 4;

        private int CaseKind => (dayNumber - 1) % 3;
        private int CaseNumber => 214 + dayNumber * 3;
        private int CaseRecord(int slot) => (slot + dayNumber + (dayNumber - 1) / 3) % 3;
        private string CaseTitle => CaseKind switch
        {
            0 => "Дважды за одно колесо",
            1 => "Письмо без имени",
            _ => "Чужой фонарь"
        };
        private string CaseAction => CaseKind switch
        {
            0 => "Погасить копию", 1 => "Передать письмо", _ => "Закрыть заём"
        };
        private string CaseRequest => CaseKind switch
        {
            0 => "«В счёте за починку телеги лишняя квитанция. Сверь номер заказа и работу с моей оплаченной записью. Погаси только её копию».",
            1 => "«Дождь смыл имя. Конверт положили в ячейку утреннего дежурного, а на воске ещё видна ласточка. Кому его передать?»",
            _ => "«Мне вернули медный фонарь. На дне бирка, на ручке синяя лента. Найди запись, где совпадают и бирка, и лента».",
        };
        private string SourceRecord => CaseKind switch
        {
            0 => "Книга выплат\nЗаказ № " + CaseNumber + "   ·   Колесо\nВыплачено 6 з. мастеру Ольсу",
            1 => "Запись у почтовых ячеек\nДежурство   ·   Утро\nЛичная печать   ·   Ласточка",
            _ => "Бирка возвращённой вещи\nМедный фонарь № " + CaseNumber + "\nСиняя лента на ручке"
        };
        private string CaseSlip(int record)
        {
            int id = CaseNumber;
            if (CaseKind == 0)
                return record == 0 ? "№ " + id + "\nКолесо\nМастер Ольс · 6 з."
                    : record == 1 ? "№ " + (id + 1) + "\nКолесо\nМастер Ольс · 6 з."
                    : "№ " + id + "\nОсь\nМастер Ольс · 6 з.";
            if (CaseKind == 1)
                return record == 0 ? "Нелла\nУтро\nЛасточка" : record == 1 ? "Марта\nДень\nЛасточка" : "Левин\nУтро\nДрозд";
            return record == 0 ? "№ " + id + "\nСиняя лента\nВыдан Мире" : record == 1 ? "№ " + (id - 1) + "\nСиняя лента\nВыдан Брану"
                : "№ " + id + "\nБелая лента\nВыдан Тиму";
        }
        private string CaseExplanation => CaseKind switch
        {
            0 => "Оплачен ремонт колеса по заказу № " + CaseNumber + ". За ось и за другое колесо мастер выставил отдельные счета.",
            1 => "В утренней смене печать с ласточкой ставит Нелла. Марта заступает днём, Левин пользуется печатью с дроздом.",
            _ => "У Миры числился фонарь № " + CaseNumber + " с синей лентой. Номера повторяются в книгах разных мастерских."
        };

        private void FileCounterCase()
        {
            if (panel != Panel.CounterCase || caseFiled || caseSelection < 0) return;
            caseFiled = true;
            bool correct = CaseRecord(caseSelection) == 0;
            if (correct) ReceiveGold(CaseFee);
            campaignNews.Add(("День " + dayNumber + " · " + CaseTitle + (correct ? " · Сверено, +4 з." : " · Исправлено главой"), null));
            PlayDeskSound(DeskCue.Seal, .34f);
        }

        private void DrawCounterCase(float width, float height)
        {
            var box = new Rect((width - 1040)/2, (height - 550)/2,1040,550);
            Frame(box,true);
            float x = box.x + 30, y = box.y;
            Label(new Rect(x,y+22,590,22),"ДЕЛО СТОЙКИ    /    СМЕНА " + dayNumber,caption,14,Burgundy);
            Label(new Rect(x,y+52,980,50),CaseTitle,heading,40,Ink);
            if (caseFiled || VoiceDialogue(CaseKind == 0 ? "Ольс" : CaseKind == 1 ? "Посыльная" : "Кладовщик", CaseRequest))
                Label(new Rect(x,y+114,932,62),CaseRequest,body,19,Ink);
            var source = new Rect(x,y+206,312,171);
            Frame(source,false);
            Label(new Rect(x+16,source.y+17,278,135),SourceRecord,body,18,Ivory);
            for (int slot=0;slot<3;slot++)
            {
                int record=CaseRecord(slot);
                var card = new Rect(x+337+slot*217,y+206,205,171);
                Fill(card,caseSelection==slot ? new Color32(219,177,118,255) : new Color32(250,230,189,255));
                Stroke(card,caseSelection==slot ? Burgundy : DocumentRule);
                Label(new Rect(card.x+13,card.y+16,178,92),CaseSlip(record),body,18,Ink);
                Label(new Rect(card.x+12,card.yMax-40,180,25),caseFiled && record==0 ? "Верная запись" :
                    caseSelection==slot ? "Выбрано" : caseFiled ? "" : "Выбрать",caption,15,record==0 && caseFiled ? Moss : Burgundy);
                if (!caseFiled && GUI.Button(card,GUIContent.none,GUIStyle.none)) caseSelection=slot;
            }
            string feedback = caseFiled ? (CaseRecord(caseSelection)==0 ? "Сверено. В кассу поступило 4 з. " : "Ирма исправила запись. ") +
                (VoiceDialogue(MentorName, CaseExplanation) ? CaseExplanation : "") :
                "Сверь три записи с книгой слева. За верное решение гильдия получит 4 з.";
            Label(new Rect(x,y+397,968,62),feedback,body,17,Ink);
            Fill(new Rect(x,y+472,978,1),DocumentRule);
            if(Button(new Rect(x,y+489,226,38),"К журналу")) SetPanel(Panel.Journal);
            if(ActionButton(new Rect(box.xMax-316,y+489,286,38),caseFiled ? "Запись закрыта" : CaseAction+"  ·  Enter",
                !caseFiled && caseSelection>=0,SignedGreen)) FileCounterCase();
        }
    }
}
