using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const int PaperPackSize = 4, PaperPackPrice = 4, MaxPaperStock = 28;
        private int paperStock;
        private bool StarterShop => tutorialStep == TutorialStep.SupplyOrder;
        private string shopLine;
        private static readonly string[] ShopLines =
        {
            "Конечно. Сейчас покажу, что у нас есть.",
            "Вот каталог. Цены я сверила утром.",
            "Давай посмотрим, чего не хватает у стойки.",
            "У меня с собой список запасов. Выбирай.",
            "Хорошо. Сейчас открою список товаров.",
            "Секунду, я заложила нужную страницу.",
            "Да, конечно. Держи свежий список.",
            "Посмотрим, что сегодня есть на складе.",
            "Давай заглянем в каталог, пока у стойки тихо.",
            "Вот что можно заказать. Скажи, что тебе нужно."
        };

        private void RequestPaperShop() => shopLine = ShopLines[Random.Range(0, ShopLines.Length)];

        private void OpenPaperShop()
        {
            if (shopLine == null || guildClosed || !signatureConfirmed || !mentor || !mentor.gameObject.activeSelf || panel != Panel.Tutorial ||
                tutorialStep is not (TutorialStep.Supplies or TutorialStep.SupplyOrder or TutorialStep.MorningBriefing)) return;
            shopLine = null;
            if (tutorialStep == TutorialStep.Supplies) tutorialStep = TutorialStep.SupplyOrder;
            LoadShopArt();
            shopCategory = StarterShop ? ShopCategory.Stationery : ShopCategory.All;
            shopSelection = 0;
            shopMessage = null;
            SetPanel(Panel.PaperShop);
        }

        private void LeavePaperShop()
        {
            if (StarterShop && paperStock >= PaperPackSize) tutorialStep = TutorialStep.Signed;
            if (tutorialStep == TutorialStep.MorningBriefing) morningBriefingHeard = true;
            SetPanel(Panel.Tutorial);
        }
    }
}
