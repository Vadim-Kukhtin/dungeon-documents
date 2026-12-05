using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum ShopCategory { All, Stationery, Gear, Potions }
        private enum Supply { None, RescueKit, Lantern, Cloak, Elixir }

        private const int MaxSupplyStock = 12;
        private static readonly string[] ShopTabs = { "Все товары", "Канцелярия", "Снаряжение", "Зелья" };
        private static readonly ShopItem[] ShopItems = {
            new("Пачка пергамента", "Paper", ShopCategory.Stationery, PaperPackPrice,
                "Четыре чистых листа для заявлений. После покупки пачка появится на полке под стойкой.", quantity: PaperPackSize),
            new("Стопка пергамента", "Paper", ShopCategory.Stationery, 10,
                "Двенадцать бланков для приёма авантюристов. Удобно пополнить полку перед оживлённой сменой.", quantity: 12),
            new("Спасательный набор", "Kit", ShopCategory.Gear, KitPrice,
                "Верёвка, бинты и крюк для опасного поручения. Вдвое снижает риск гибели при провале.", Supply.RescueKit),
            new("Полевой фонарь", "Lantern", ShopCategory.Gear, 5,
                "Защищённый от ветра огонь помогает заметить следы и ловушки. Внимание +1 на одно поручение.", Supply.Lantern),
            new("Дорожный плащ", "Cloak", ShopCategory.Gear, 6,
                "Плотная ткань с подкладкой защищает в долгой дороге. Стойкость +1 на одно поручение.", Supply.Cloak),
            new("Эликсир ясности", "Elixir", ShopCategory.Potions, 7,
                "Настой помогает удерживать в памяти сложные заклинания. Магия +1 на одно поручение.", Supply.Elixir)
        };

        private sealed class ShopItem
        {
            public readonly string Name, Art, Description;
            public readonly ShopCategory Category;
            public readonly int Price, Quantity;
            public readonly Supply Supply;

            public ShopItem(string name, string art, ShopCategory category, int price, string description,
                Supply supply = Supply.None, int quantity = 1)
            {
                Name = name;
                Art = art;
                Category = category;
                Price = price;
                Description = description;
                Supply = supply;
                Quantity = quantity;
            }
        }

        private readonly int[] supplyStock = new int[(int)Supply.Elixir + 1];
        private ShopCategory shopCategory;
        private int shopSelection;
        private string shopMessage;
        private Texture2D shopCoin;
        private Texture2D[] shopGoods;

        private void LoadShopArt()
        {
            if (shopGoods != null) return;
            const string artPath = "Guild/UI/Shop/";
            shopGoods = new Texture2D[ShopItems.Length];
            for (int i = 0; i < shopGoods.Length; i++)
                shopGoods[i] = Resources.Load<Texture2D>(artPath + ShopItems[i].Art);
        }

        private static string SupplyName(Supply supply) =>
            Array.Find(ShopItems, item => item.Supply == supply)?.Name ?? "";

        private int SupplyCount(Supply supply) => supplyStock[(int)supply];

        private bool InCatalogue(ShopItem item) => shopCategory == ShopCategory.All || item.Category == shopCategory;

        private void SelectShopCategory(ShopCategory category)
        {
            shopCategory = category;
            if (!InCatalogue(ShopItems[shopSelection])) shopSelection = Array.FindIndex(ShopItems, InCatalogue);
            shopMessage = null;
        }

        private int Stock(ShopItem item) => item.Supply == Supply.None ? paperStock : SupplyCount(item.Supply);
        private static int StockLimit(ShopItem item) => item.Supply == Supply.None ? MaxPaperStock : MaxSupplyStock;

        private string BuyBlocked(ShopItem item)
        {
            if (StarterShop && item != ShopItems[0]) return "Ирма выдала золото на четыре бланка.";
            if (reserve < item.Price) return "В казне не хватает золота.";
            if (Stock(item) + item.Quantity > StockLimit(item))
                return item.Supply == Supply.None ? "На полке не хватает места для пачки." : "Места для этого товара больше нет.";
            return null;
        }

        private void TradeShopItem(ShopItem item, bool sell)
        {
            if (panel != Panel.PaperShop) return;
            if (sell ? StarterShop || Stock(item) < item.Quantity : BuyBlocked(item) != null) return;
            int delta = sell ? -item.Quantity : item.Quantity;
            ChangeReserve(sell ? item.Price / 2 : -item.Price);
            if (item.Supply == Supply.None)
            {
                paperStock += delta;
                RefreshPaperStack();
            }
            else
            {
                supplyStock[(int)item.Supply] += delta;
                if (!sell) suppliesSpent += item.Price;
            }
            shopMessage = sell ? "Продано в магазин." : "Добавлено в запасы гильдии.";
            if (!sell && StarterShop) shopMessage = "Четыре бланка на полке. Можно вернуться к Ирме.";
        }

        private void RestoreSupplyStock(int[] saved)
        {
            for (int i = 1; i < supplyStock.Length; i++)
                supplyStock[i] = saved != null && i < saved.Length ? Mathf.Clamp(saved[i], 0, MaxSupplyStock) : 0;
        }

        private void DrawPaperShop(float width, float height)
        {
            float x = (width - 1440) * .5f;
            float y = (height - 810) * .5f;
            var title = new Rect(x + 367, y + 27, 620, 76);
            Frame(title, true);
            GUI.DrawTexture(new Rect(title.x + 27, title.y + 14, 48, 48), guildSeal, ScaleMode.ScaleToFit);
            Label(new Rect(title.x + 87, title.y, title.width - 140, title.height), "Магазин гильдии", heading, 47, Ink);
            var treasury = new Rect(x + 1119, y + 39, 286, 52);
            Frame(treasury, false);
            Label(new Rect(treasury.x + 19, treasury.y, 108, treasury.height), "Казна", caption, 18, Gold);
            DrawShopCoins(new Rect(treasury.x + 131, treasury.y, 135, treasury.height), reserve, Ivory, 24);

            var grid = new Rect(x + 328, y + 181, 650, 505);
            var detail = new Rect(grid.xMax + 12, grid.y, 414, grid.height);
            Frame(grid, true);
            Frame(detail, true);
            for (int i = 0; i < ShopTabs.Length; i++)
            {
                var tab = new Rect(grid.x + i * 164, y + 122, 158, 48);
                var category = (ShopCategory)i;
                if (ShopButton(tab, "shop-tab-" + i, ShopTabs[i], true, category == shopCategory, 21))
                    SelectShopCategory(category);
            }

            int slot = 0;
            for (int i = 0; i < ShopItems.Length; i++)
            {
                if (!InCatalogue(ShopItems[i])) continue;
                var card = new Rect(grid.x + 23 + slot % 2 * 305, grid.y + 23 + slot / 2 * 145, 294, 127);
                DrawShopGood(card, i);
                slot++;
            }

            if (shopMessage != null) Label(new Rect(grid.x + 24, grid.yMax - 49, 602, 29), shopMessage, caption, 17, Moss);
            DrawShopDetails(detail, ShopItems[shopSelection]);
            string back = StarterShop ? "‹  К Ирме  ·  Esc" : "Закрыть  ·  Esc";
            if (ShopButton(new Rect(x + 24, y + 727, 216, 47), "shop-back", back, true, false, 20)) LeavePaperShop();
        }

        private void DrawShopGood(Rect card, int index)
        {
            bool selected = index == shopSelection;
            bool over = card.Contains(paperPointer);
            DrawBoundPanel(card, folioArt, 17);
            if (selected || over)
            {
                var inset = new Rect(card.x + 2, card.y + 2, card.width - 4, card.height - 4);
                if (selected) Fill(inset, new Color32(248, 186, 67, 65));
                Stroke(card, selected ? Gold : DocumentRule);
                Stroke(inset, selected ? new Color32(174, 104, 31, 255) : Gold);
            }
            var art = new Rect(card.x + 12, card.y + 15, 89, 96);
            Fill(art, new Color32(191, 133, 68, 41));
            if (shopGoods[index]) GUI.DrawTexture(art, shopGoods[index], ScaleMode.ScaleToFit);
            var item = ShopItems[index];
            var name = new Rect(card.x + 111, card.y + 16, card.width - 121, 44);
            buttonCaption.text = item.Name;
            heading.fontSize = 21;
            while (heading.fontSize > 16 && heading.CalcSize(buttonCaption).x > name.width - 2) heading.fontSize--;
            Label(name, item.Name, heading, heading.fontSize, Ink);
            DrawShopCoins(new Rect(card.x + 111, card.y + 63, 164, 28), item.Price, Ink, 20);
            string stock = item.Supply == Supply.None ? $"Листов в пачке  {item.Quantity}" : $"В запасе  {Stock(item)}";
            Label(new Rect(card.x + 112, card.y + 93, 171, 22), stock, caption, 14, SoftInk);
            if (ClickNamedControl("shop-good-" + index, over) && !selected)
            {
                shopSelection = index;
                shopMessage = null;
            }
        }

        private void DrawShopDetails(Rect box, ShopItem item)
        {
            var banner = new Rect(box.x + 22, box.y + 19, box.width - 44, 47);
            DrawBoundPanel(banner, bindingArt, 14);
            Label(banner, item.Name, center, 25, Ivory);
            var art = new Rect(box.x + 111, box.y + 83, box.width - 222, 157);
            if (shopGoods[shopSelection]) GUI.DrawTexture(art, shopGoods[shopSelection], ScaleMode.ScaleToFit);
            Label(new Rect(box.x + 30, box.y + 253, box.width - 60, 85), item.Description, body, 19, Ink);
            Fill(new Rect(box.x + 28, box.y + 345, box.width - 56, 1), DocumentRule);
            string stock = item.Supply == Supply.None ? "Бланков на полке" : "На складе";
            Label(new Rect(box.x + 27, box.y + 354, box.width - 54, 35), $"{stock}  {Stock(item)} / {StockLimit(item)}", center, 17, SoftInk);
            Label(new Rect(box.x + 27, box.y + 394, 107, 31), "Цена", caption, 18, Ink);
            DrawShopCoins(new Rect(box.x + 120, box.y + 394, 195, 31), item.Price, Ink, 25);
            string blocked = BuyBlocked(item);
            if (blocked != null && !(StarterShop && item == ShopItems[0] && paperStock >= PaperPackSize))
                Label(new Rect(box.x + 27, box.y + 438, box.width - 54, 43), blocked, body, 16, Burgundy);

            bool sell = !StarterShop && Stock(item) >= item.Quantity;
            if (ShopButton(new Rect(box.x, box.yMax + 19, 203, 49), "shop-buy", "Купить", blocked == null, true, 25))
                TradeShopItem(item, false);
            if (ShopButton(new Rect(box.x + 211, box.yMax + 19, 203, 49), "shop-sell", $"Продать · {item.Price / 2} з.", sell, false, 21))
                TradeShopItem(item, true);
        }

        private void DrawShopCoins(Rect box, int amount, Color ink, int size)
        {
            if (shopCoin) GUI.DrawTexture(new Rect(box.x, box.center.y - 12, 25, 24), shopCoin, ScaleMode.ScaleToFit);
            Label(new Rect(box.x + 32, box.y, box.width - 32, box.height), $"{amount} з.", heading, size, ink);
        }

        private bool ShopButton(Rect box, string id, string label, bool enabled, bool selected, int size)
        {
            bool over = box.Contains(paperPointer);
            if (selected && enabled)
            {
                DrawBoundPanel(box, folioArt, 15);
                Stroke(box, over ? Ivory : Gold);
            }
            else
            {
                DrawBoundPanel(box, bindingArt, 15);
                if (over && enabled) Stroke(box, Gold);
            }
            Label(box, label, center, size, selected && enabled ? Ink : enabled ? Ivory : new Color32(202, 163, 131, 176));
            return ClickNamedControl(id, over, enabled);
        }
    }
}
