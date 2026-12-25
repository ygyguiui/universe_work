using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Starforge
{
    public partial class GameUI
    {
        private const float ShopW = 1760f;
        private const float ShopH = 932f;
        private RectTransform shopRoot;
        private RectTransform shopPanel;
        private RectTransform shopCardsLayer;
        private Image shopHeaderAccent;
        private Image shopHeaderRule;
        private Text shopEyebrow;
        private Text shopTitle;
        private Text shopTagline;
        private Text shopHeaderIndex;
        private Text shopSelectedSummary;
        private PartCategory shopCategory;
        private readonly List<ShopCardView> shopCards = new List<ShopCardView>();
        private float shopOpenedAt = -10f;

        private class ShopCardView
        {
            public RectTransform root;
            public Image background;
            public Outline outline;
            public Image accentBar;
            public ButtonHandle button;
            public Color accent;
            public int index;
        }

        private static ButtonHandle TLButton(Transform parent, string name, float x, float y, float w, float h, string label, Color bg, Color fg, UnityAction onClick, int fontSize = 23)
        {
            var handle = UIFactory.Button(parent, name, 0f, 1f, x + w * 0.5f, -(y + h * 0.5f), w, h, label, bg, fg, onClick, fontSize);
            return handle;
        }

        private void BuildShop()
        {
            shopRoot = UIFactory.Fill("SHOP MODAL", canvas.transform);
            var backdrop = UIFactory.AddImage(shopRoot, new Color(0.008f, 0.016f, 0.035f, 0.86f), false, false, true);
            backdrop.raycastTarget = true;
            // Decorative perspective lines in the dim backdrop.
            for (int i = 0; i < 14; i++)
            {
                var l = UIFactory.Img("Backdrop Circuit", shopRoot, 0.5f, 0.5f, 0f, 0f, 2500f, 1f, UITheme.A(UITheme.Cyan, 0.035f));
                l.rectTransform.localEulerAngles = new Vector3(0f, 0f, -38f + i * 8.2f);
            }
            shopPanel = UIFactory.Rect(shopRoot, "Shop Panel", 0.5f, 0.5f, 0f, 0f, ShopW, ShopH);
            var bg = UIFactory.AddImage(shopPanel, new Color(0.031f, 0.055f, 0.092f, 0.985f), true, false, true);
            bg.type = Image.Type.Sliced;
            UIFactory.AddBorder(bg, UITheme.A(UITheme.Cyan, 0.30f), 1.8f, true);
            TLImage(shopPanel, "Top Horizon Accent", 0f, 0f, 520f, 4f, UITheme.Cyan, false);
            shopHeaderAccent = TLImage(shopPanel, "Header Accent", 52f, 28f, 6f, 84f, UITheme.Cyan, true);
            shopEyebrow = TLText(shopPanel, "Eyebrow", 76f, 22f, 1000f, 24f, "NEON BAZAAR  //  BOUTIQUE", 16, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            shopTitle = TLText(shopPanel, "Shop Title", 76f, 44f, 1000f, 58f, "处理器配件商店", 44, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, false, true);
            shopTagline = TLText(shopPanel, "Shop Tagline", 78f, 103f, 1140f, 30f, "计算之心", 21, UITheme.Dim, TextAnchor.MiddleLeft);
            shopHeaderIndex = TLText(shopPanel, "Header Index", ShopW - 1040f, 42f, 670f, 34f, "BOUTIQUE 01  //  CPU", 19, UITheme.A(UITheme.Cyan, 0.72f), TextAnchor.MiddleRight, FontStyle.Bold, true);
            shopHeaderRule = TLImage(shopPanel, "Header Rule", 52f, 141f, ShopW - 104f, 1.5f, UITheme.A(UITheme.Cyan, 0.46f));
            TLText(shopPanel, "Header Hint", ShopW - 840f, 76f, 470f, 28f, "3 款方案  ·  参数对比  ·  随时可更换", 16, UITheme.Muted, TextAnchor.MiddleRight, FontStyle.Normal, true);
            var close = TLButton(shopPanel, "Close Shop", ShopW - 214f, 24f, 166f, 44f, "ESC  返回集市", UITheme.A(UITheme.Panel3, 0.95f), UITheme.Dim, () => { if (app != null) app.CloseModal(); }, 17);
            close.outline.effectColor = UITheme.A(UITheme.Line, 0.9f);
            TLText(shopPanel, "Footer Guide", 54f, 870f, 1150f, 30f, "● 点击卡片按钮确认选用    ● 可随时切换更高配置    ● 选定后穿过传送门返回工坊装机", 19, UITheme.Dim, TextAnchor.MiddleLeft);
            shopSelectedSummary = TLText(shopPanel, "Selected Summary", ShopW - 570f, 865f, 516f, 38f, "当前方案  //  尚未选购", 21, UITheme.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
            shopRoot.gameObject.SetActive(false);
        }

        public void ShowShop(PartCategory category)
        {
            if (shopRoot == null) return;
            shopCategory = category;
            Color accent = Catalog.CategoryColor(category);
            int catIndex = System.Array.IndexOf(Catalog.Categories, category) + 1;
            shopHeaderAccent.color = accent;
            shopEyebrow.color = Color.Lerp(accent, Color.white, 0.15f);
            shopEyebrow.text = "NEON BAZAAR  //  " + Catalog.CategoryEnglish(category) + " BOUTIQUE  ·  BOUTIQUE 0" + catIndex;
            shopTitle.text = Catalog.CategoryName(category) + "配件商店";
            shopTagline.text = Catalog.CategoryTagline(category);
            shopHeaderIndex.text = "BOUTIQUE 0" + catIndex + "  //  " + Catalog.CategoryGlyph(category);
            shopHeaderIndex.color = UITheme.A(accent, 0.78f);
            shopHeaderRule.color = UITheme.A(accent, 0.48f);
            if (shopCardsLayer != null) Destroy(shopCardsLayer.gameObject);
            shopCards.Clear();
            shopCardsLayer = TL(shopPanel, "Cards Layer", 0f, 158f, ShopW, 700f);
            var list = Catalog.Parts[category];
            for (int i = 0; i < list.Count && i < 3; i++)
            {
                BuildShopCard(shopCardsLayer, category, i, list[i], accent, 52f + i * 560f);
            }
            shopRoot.gameObject.SetActive(true);
            shopOpenedAt = Time.unscaledTime;
            shopPanel.localScale = Vector3.one * 0.965f;
            RefreshShop();
        }

        public void HideShop()
        {
            if (shopRoot != null) shopRoot.gameObject.SetActive(false);
        }

        private void BuildShopCard(Transform parent, PartCategory cat, int index, PartSpec spec, Color accent, float x)
        {
            var view = new ShopCardView { accent = accent, index = index };
            view.root = TL(parent, "Offer " + (index + 1), x, 0f, 536f, 686f);
            Color fill = Color.Lerp(UITheme.Panel2, accent, 0.045f);
            fill.a = 0.98f;
            view.background = TLBorder(view.root, "Card Surface", 0f, 0f, 536f, 686f, fill, UITheme.A(accent, 0.38f), 1.6f);
            view.outline = view.background.GetComponent<Outline>();
            view.accentBar = TLImage(view.root, "Accent Line", 26f, 0f, 484f, 4f, accent, false);
            var tierPill = TLImage(view.root, "Tier Pill", 24f, 20f, 254f, 30f, UITheme.A(accent, 0.15f), true);
            TLText(tierPill.transform, "Tier", 0f, 0f, 254f, 30f, spec.tierLabel, 16, Color.Lerp(accent, Color.white, 0.22f), TextAnchor.MiddleCenter, FontStyle.Bold, false, false, false, true);
            TLText(view.root, "Offer Index", 444f, 20f, 68f, 30f, "0" + (index + 1), 18, UITheme.Muted, TextAnchor.MiddleRight, FontStyle.Bold, true);

            var stage = TL(view.root, "Hardware Illustration", 24f, 64f, 488f, 186f);
            Image stageBg = UIFactory.AddImage(stage, Color.Lerp(UITheme.Void, accent, 0.065f), true, false, false);
            UIFactory.AddBorder(stageBg, UITheme.A(accent, 0.22f), 1.3f, true);
            BuildCardIllustration(stage, cat, accent, index);

            var name = TLText(view.root, "Product Name", 24f, 260f, 488f, 68f, spec.name, 30, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 21;
            name.resizeTextMaxSize = 30;
            name.lineSpacing = 0.94f;
            TLText(view.root, "Tagline", 24f, 331f, 488f, 32f, spec.tagline, 20, UITheme.Dim, TextAnchor.MiddleLeft);
            TLImage(view.root, "Separator", 24f, 370f, 488f, 1f, UITheme.A(UITheme.Line, 0.75f));

            for (int r = 0; r < 5 && r < spec.specLabels.Length && r < spec.specValues.Length; r++)
            {
                float y = 379f + r * 34f;
                if (r % 2 == 1)
                {
                    TLImage(view.root, "Row Shade " + r, 24f, y - 1f, 488f, 31f, new Color(1f, 1f, 1f, 0.022f), true);
                }
                TLText(view.root, "Spec Label " + r, 24f, y, 176f, 30f, spec.specLabels[r], 18, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, false, false, false, false);
                TLText(view.root, "Spec Value " + r, 200f, y, 312f, 30f, spec.specValues[r], 19, Color.Lerp(accent, Color.white, 0.77f), TextAnchor.MiddleRight, FontStyle.Bold, false, false, false, false);
            }
            TLText(view.root, "Price", 24f, 558f, 230f, 38f, "¥ " + spec.price.ToString("N0"), 27, Color.Lerp(accent, Color.white, 0.42f), TextAnchor.MiddleLeft, FontStyle.Bold, true);
            TLText(view.root, "Score", 242f, 562f, 270f, 32f, "<color=#8EA6BD>性能评分</color>   <b>" + Mathf.RoundToInt(spec.score) + "</b>", 19, Color.Lerp(accent, Color.white, 0.30f), TextAnchor.MiddleRight, FontStyle.Normal, true).supportRichText = true;

            int chosen = index;
            PartCategory chosenCategory = cat;
            view.button = TLButton(view.root, "Choose Button", 24f, 612f, 488f, 48f, "选择此方案", UITheme.A(accent, 0.14f), Color.Lerp(accent, Color.white, 0.12f),
                () => { if (app != null) app.ChoosePartFromShop(chosenCategory, chosen); }, 23);
            shopCards.Add(view);
        }

        public void RefreshShop()
        {
            if (shopRoot == null || shopCards == null || shopCards.Count == 0) return;
            int selected = GameState.GetSelectedIndex(shopCategory);
            Color accent = Catalog.CategoryColor(shopCategory);
            for (int i = 0; i < shopCards.Count; i++)
            {
                var card = shopCards[i];
                bool isSelected = selected == i;
                card.outline.effectColor = isSelected ? accent : UITheme.A(accent, 0.34f);
                card.outline.effectDistance = new Vector2(isSelected ? 2.3f : 1.5f, isSelected ? -2.3f : -1.5f);
                Color fill = Color.Lerp(UITheme.Panel2, accent, isSelected ? 0.14f : 0.045f);
                fill.a = 0.985f;
                card.background.color = fill;
                card.accentBar.color = isSelected ? Color.Lerp(accent, Color.white, 0.30f) : accent;
                card.button.background.color = isSelected ? accent : UITheme.A(accent, 0.14f);
                card.button.label.color = isSelected ? UITheme.Ink : Color.Lerp(accent, Color.white, 0.16f);
                card.button.label.text = isSelected ? "✓  已选用这一款" : "选择此方案";
                card.button.button.interactable = true;
            }
            PartSpec spec = GameState.GetSelected(shopCategory);
            if (spec == null)
            {
                shopSelectedSummary.text = "当前方案  //  尚未选购";
                shopSelectedSummary.color = UITheme.Muted;
            }
            else
            {
                shopSelectedSummary.text = "当前方案  //  " + spec.shortName;
                shopSelectedSummary.color = Color.Lerp(accent, Color.white, 0.24f);
            }
        }

        private static Image ArtImage(Transform parent, string name, float cx, float cy, float w, float h, Color color, bool rounded = false, bool circle = false)
        {
            return UIFactory.Img(name, parent, 0.5f, 0.5f, cx, cy, w, h, color, rounded, circle);
        }

        private static Text ArtText(Transform parent, string name, float cx, float cy, float w, float h, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold, bool mono = true)
        {
            return UIFactory.Text(name, parent, 0.5f, 0.5f, cx, cy, w, h, text, size, color, align, style, mono);
        }

        /// <summary>Vector-style hardware illustrations drawn entirely with uGUI primitives; three tiers look distinct.</summary>
        private void BuildCardIllustration(RectTransform stage, PartCategory cat, Color accent, int tier)
        {
            Color dark = Color.Lerp(UITheme.Void, accent, 0.065f);
            Color silver = UITheme.Hex("#B6C8D6");
            Color brighterSilver = UITheme.Hex("#E3EEF5");
            Color pcb = UITheme.Hex("#0D2635");
            Color pcbBlue = UITheme.Hex("#122039");
            Color ink = UITheme.Hex("#172334");
            Color mutedInk = UITheme.Hex("#0D1625");
            // Shared stage furniture: baseline, side brackets and a subtle concentric backdrop emblem.
            ArtImage(stage, "Stage Horizon", 0f, -71f, 420f, 1.5f, UITheme.A(accent, 0.27f));
            ArtImage(stage, "Stage Glow", 0f, 6f, 340f, 130f, UITheme.A(accent, 0.055f), false, true);
            ArtImage(stage, "Stage Tick L", -222f, 0f, 2f, 58f, UITheme.A(accent, 0.38f));
            ArtImage(stage, "Stage Tick R", 222f, 0f, 2f, 58f, UITheme.A(accent, 0.38f));
            ArtText(stage, "Stage Watermark", 200f, -56f, 80f, 32f, "0" + (tier + 1), 18, UITheme.A(accent, 0.56f), TextAnchor.MiddleRight);
            ArtText(stage, "Stage Category", -186f, -56f, 180f, 26f, Catalog.CategoryEnglish(cat), 14, UITheme.A(accent, 0.58f), TextAnchor.MiddleLeft);

            switch (cat)
            {
                case PartCategory.CPU:
                    {
                        ArtImage(stage, "Socket Shadow", 0f, 0f, 138f, 138f, UITheme.A(accent, 0.11f), true);
                        ArtImage(stage, "CPU Substrate", 0f, 0f, 118f, 118f, pcbBlue, true);
                        var edgeFrame = UIFactory.Img("CPU Edge Glow", stage, 0.5f, 0.5f, 0f, 0f, 118f, 118f, UITheme.A(accent, 0.8f), true);
                        var edgeOutline = UIFactory.AddBorder(edgeFrame, UITheme.A(accent, 0.85f), 1.7f, true);
                        edgeOutline.effectDistance = new Vector2(2f, -2f);
                        ArtImage(stage, "CPU Edge Light Top", 0f, 52f, 90f, 3f, accent);
                        ArtImage(stage, "CPU Edge Light Bottom", 0f, -52f, 90f, 3f, accent);
                        ArtImage(stage, "CPU Edge Light Left", -52f, 0f, 3f, 84f, accent);
                        ArtImage(stage, "CPU Edge Light Right", 52f, 0f, 3f, 84f, accent);
                        for (int i = 0; i < 5; i++)
                        {
                            ArtImage(stage, "CPU Cap Top", -34f + i * 17f, 47f, 7f, 4f, UITheme.A(ink, 0.95f));
                            ArtImage(stage, "CPU Cap Bottom", -34f + i * 17f, -47f, 7f, 4f, UITheme.A(ink, 0.95f));
                        }
                        ArtImage(stage, "CPU Heatsink Base", 0f, 0f, 84f, 84f, ink, true);
                        ArtImage(stage, "CPU IHS", 0f, 0f, 76f, 76f, silver, true);
                        ArtImage(stage, "CPU IHS Top", 0f, 1f, 65f, 65f, brighterSilver, true);
                        ArtImage(stage, "CPU Laser Line 1", 0f, 12f, 35f, 3f, Color.Lerp(accent, UITheme.Ink, 0.42f));
                        ArtImage(stage, "CPU Laser Line 2", 9f, 2f, 17f, 2f, Color.Lerp(accent, UITheme.Ink, 0.56f));
                        ArtImage(stage, "CPU Pin1 Marker", -23f, 23f, 7f, 7f, accent).rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                        ArtText(stage, "CPU Intel", 0f, -15f, 60f, 18f, "intel CORE", 11, UITheme.Hex("#3E5368"), TextAnchor.MiddleCenter, FontStyle.Bold, true);
                        if (tier == 2)
                        {
                            ArtImage(stage, "CPU Flag Accent L", -52f, 0f, 4f, 28f, brighterSilver);
                            ArtImage(stage, "CPU Flag Accent R", 52f, 0f, 4f, 28f, brighterSilver);
                        }
                        break;
                    }
                case PartCategory.GPU:
                    {
                        int fans = tier == 0 ? 2 : 3;
                        float shroudW = tier == 2 ? 346f : 326f;
                        var shroud = ArtImage(stage, "GPU Shroud", 0f, 4f, shroudW, 84f, ink, true);
                        UIFactory.AddBorder(shroud, UITheme.A(accent, 0.55f), 1.7f, true);
                        ArtImage(stage, "GPU Backplate Edge", 0f, -40f, shroudW - 32f, 5f, UITheme.A(silver, 0.38f), true);
                        ArtImage(stage, "GPU Top RGB Bar", 0f, 43f, shroudW - 88f, 4f, accent, true);
                        ArtImage(stage, "GPU Bottom Light", -22f, -35f, shroudW - 132f, 3f, UITheme.A(accent, 0.72f), true);
                        for (int i = 0; i < fans; i++)
                        {
                            float cx = fans == 2 ? (i == 0 ? -69f : 69f) : -94f + i * 94f;
                            float d = tier == 2 ? 65f : 61f;
                            ArtImage(stage, "GPU Fan Well", cx, 5f, d + 3f, d + 3f, UITheme.A(accent, 0.14f), false, true);
                            ArtImage(stage, "GPU Fan Ring", cx, 5f, d, d, Color.Lerp(accent, UITheme.Ink, 0.18f), false, true);
                            ArtImage(stage, "GPU Fan Interior", cx, 5f, d - 7f, d - 7f, mutedInk, false, true);
                            for (int b = 0; b < 6; b++)
                            {
                                var blade = ArtImage(stage, "GPU Blade", cx, 5f, d * 0.60f, d * 0.11f, Color.Lerp(accent, ink, 0.5f), true);
                                blade.rectTransform.localEulerAngles = new Vector3(0f, 0f, b * 60f + (i % 2 == 0 ? 0f : 14f));
                                blade.rectTransform.anchoredPosition = new Vector2(cx + Mathf.Sin((b * 60f + (i % 2 == 0 ? 0f : 14f)) * Mathf.Deg2Rad) * -10f, 5f + Mathf.Cos((b * 60f + (i % 2 == 0 ? 0f : 14f)) * Mathf.Deg2Rad) * 10f);
                            }
                            ArtImage(stage, "GPU Fan Hub", cx, 5f, d * 0.31f, d * 0.31f, Color.Lerp(accent, UITheme.Ink, 0.25f), false, true);
                            ArtImage(stage, "GPU Hub Cap", cx, 5f, d * 0.10f, d * 0.10f, UITheme.A(brighterSilver, 0.9f), false, true);
                        }
                        ArtText(stage, "GPU Brand Engraving", -102f, -24f, 160f, 22f, "GEFORCE RTX", 13, Color.Lerp(accent, silver, 0.66f), TextAnchor.MiddleLeft, FontStyle.Bold, true);
                        ArtImage(stage, "GPU Power Connector", 130f, 38f, 28f, 10f, mutedInk, true);
                        if (tier == 2)
                        {
                            ArtImage(stage, "GPU Halo Line", 0f, 59f, 280f, 1.6f, UITheme.A(accent, 0.46f));
                        }
                        break;
                    }
                case PartCategory.RAM:
                    {
                        ArtImage(stage, "RAM Glow", 0f, 2f, 255f, 145f, UITheme.A(accent, 0.065f), false, true);
                        for (int stick = 0; stick < 2; stick++)
                        {
                            float cx = -34f + stick * 68f;
                            Color armorColor = tier == 1 ? UITheme.Hex("#DCE3E8") : ink;
                            var body = ArtImage(stage, "DIMM Armor " + stick, cx, 0f, 46f, 140f, armorColor, true);
                            UIFactory.AddBorder(body, UITheme.A(accent, 0.48f), 1.5f, true);
                            ArtImage(stage, "DIMM PCB Edge " + stick, cx, -3f, 38f, 128f, pcbBlue, true);
                            if (tier == 1)
                            {
                                // KLEVV FIT V: ceramic-white low-profile heat spreader, no RGB light bar.
                                ArtImage(stage, "DIMM Top Cap " + stick, cx, 56f, 44f, 14f, UITheme.Hex("#C7D1D8"), true);
                                ArtImage(stage, "DIMM Top Cap Highlight " + stick, cx, 59f, 36f, 2f, UITheme.Hex("#F2F6F8"), true);
                            }
                            else
                            {
                                ArtImage(stage, "DIMM Light Bar " + stick, cx, 56f, 44f, 16f, accent, true);
                                ArtImage(stage, "DIMM Light Core " + stick, cx, 56f, 34f, 4f, brighterSilver, true);
                            }
                            ArtImage(stage, "DIMM Armor Fin " + stick, cx, -2f, 28f, 88f, tier == 1 ? UITheme.Hex("#B3BFC7") : (tier == 2 ? silver : UITheme.Hex("#697E92")), true);
                            for (int k = 0; k < 4; k++)
                                ArtImage(stage, "DIMM Vent " + stick + "_" + k, cx, 22f - k * 15f, 18f, 3f, tier == 1 ? UITheme.Hex("#8C9BA6") : ink, true);
                            ArtImage(stage, "DIMM Gold Finger " + stick, cx, -63f, 37f, 5f, UITheme.Hex("#D7A954"), true);
                            ArtImage(stage, "DIMM Key Notch " + stick, cx + 5f, -63f, 5f, 6f, mutedInk);
                        }
                        ArtText(stage, "RAM Wordmark", 0f, -55f, 38f, 18f, tier == 0 ? "CR" : (tier == 1 ? "KV" : "TF"), 11, tier == 1 ? UITheme.Hex("#2C3B48") : UITheme.A(accent, 0.88f), TextAnchor.MiddleCenter, FontStyle.Bold, true);
                        break;
                    }
                case PartCategory.Storage:
                    {
                        if (tier == 0)
                        {
                            ArtImage(stage, "SSD Shadow", 0f, 0f, 172f, 125f, UITheme.A(accent, 0.11f), true);
                            var shell = ArtImage(stage, "SSD Aluminium Shell", 0f, 2f, 154f, 112f, ink, true);
                            UIFactory.AddBorder(shell, UITheme.A(accent, 0.55f), 1.6f, true);
                            ArtImage(stage, "SSD Face Plate", -28f, 4f, 82f, 82f, Color.Lerp(ink, accent, 0.10f), true);
                            ArtImage(stage, "SSD Accent Line", -28f, 35f, 61f, 4f, accent, true);
                            ArtImage(stage, "SSD Accent Line 2", -38f, -25f, 36f, 2.5f, UITheme.A(accent, 0.72f));
                            ArtText(stage, "SSD Wordmark", -28f, 7f, 80f, 26f, "NOVA", 21, Color.Lerp(accent, Color.white, 0.18f), TextAnchor.MiddleCenter, FontStyle.Bold, true);
                            ArtText(stage, "SSD Capacity", -28f, -10f, 80f, 17f, "SATA SSD · 1TB", 9, UITheme.Dim, TextAnchor.MiddleCenter, FontStyle.Bold, true);
                            for (int i = 0; i < 4; i++)
                                ArtImage(stage, "SSD Screw " + i, 48f + (i % 2) * 13f - 6f, 28f - (i / 2) * 49f, 6f, 6f, UITheme.A(silver, 0.9f), false, true);
                            ArtImage(stage, "SSD Status LED", 54f, -35f, 4f, 4f, accent, false, true);
                        }
                        else
                        {
                            float w = tier == 2 ? 334f : 316f;
                            var m2Board = ArtImage(stage, "M.2 PCB", 0f, 0f, w, 66f, pcb, true);
                            UIFactory.AddBorder(m2Board, UITheme.A(accent, 0.50f), 1.5f, true);
                            ArtImage(stage, "M.2 Gold Connector", w * 0.5f - 28f, 0f, 43f, 50f, UITheme.Hex("#D7A954"), true);
                            ArtImage(stage, "M.2 Key Notch", w * 0.5f - 24f, 4f, 9f, 12f, UITheme.Void);
                            ArtImage(stage, "M.2 NAND A", 4f, 0f, 40f, 42f, mutedInk, true);
                            ArtImage(stage, "M.2 NAND B", 50f, 0f, 34f, 42f, UITheme.Hex("#1A2B3E"), true);
                            ArtImage(stage, "M.2 Controller", 88f, 0f, 26f, 36f, UITheme.Hex("#26384A"), true);
                            ArtImage(stage, "M.2 Heatsink", -w * 0.5f + 78f, 3f, 125f, 68f, tier == 2 ? silver : ink, true);
                            for (int k = 0; k < 6; k++)
                                ArtImage(stage, "M.2 Fin " + k, -w * 0.5f + 28f + k * 19f, 3f, 5f, 52f, tier == 2 ? brighterSilver : UITheme.A(accent, 0.28f), true);
                            ArtImage(stage, "M.2 RGB Underline", -8f, -25f, w - 122f, 4f, accent, true);
                            ArtText(stage, "M.2 Label", -w * 0.5f + 70f, 18f, 90f, 22f, tier == 2 ? "APEX" : "PULSE", 15, ink, TextAnchor.MiddleCenter, FontStyle.Bold, true);
                            ArtImage(stage, "M.2 Label Light", -w * 0.5f + 64f, 3f, 46f, 2.5f, UITheme.A(ink, 0.8f));
                            ArtImage(stage, "M.2 Mount Notch", -w * 0.5f + 7f, 0f, 5f, 14f, UITheme.Void);
                        }
                        break;
                    }
                case PartCategory.Cooler:
                    {
                        ArtImage(stage, "Cooler Glow", 0f, 4f, 250f, 150f, UITheme.A(accent, 0.08f), false, true);
                        // Tower fin stack seen head-on.
                        var stack = ArtImage(stage, "Cooler Fin Stack", -30f, 2f, 150f, 138f, ink, true);
                        UIFactory.AddBorder(stack, UITheme.A(accent, 0.45f), 1.6f, true);
                        for (int i = 0; i < 11; i++)
                        {
                            float y = 62f - i * 12f;
                            ArtImage(stage, "Cooler Fin " + i, -30f, y, 142f, 4f, i % 3 == 0 ? UITheme.A(brighterSilver, 0.72f) : UITheme.A(silver, 0.48f));
                        }
                        for (int i = 0; i < 4 + tier; i++)
                        {
                            float x = -30f - 44f + i * (88f / Mathf.Max(1, 3 + tier));
                            ArtImage(stage, "Cooler Heatpipe " + i, x, 2f, 4f, 128f, tier == 2 ? UITheme.Hex("#B4703C") : UITheme.Hex("#9A6A44"), true);
                        }
                        // Top cover with the brand inlay.
                        ArtImage(stage, "Cooler Top Cover", -30f, 71f, 152f, 12f, ink, true);
                        ArtImage(stage, "Cooler Top Inlay", -30f, 71f, 86f, 4f, accent, true);
                        // Push fan on the right.
                        ArtImage(stage, "Cooler Fan Well", 74f, 2f, 118f, 118f, UITheme.A(accent, 0.14f), false, true);
                        ArtImage(stage, "Cooler Fan Frame", 74f, 2f, 112f, 112f, ink, true);
                        ArtImage(stage, "Cooler Fan Ring", 74f, 2f, 100f, 100f, Color.Lerp(accent, UITheme.Ink, 0.22f), false, true);
                        ArtImage(stage, "Cooler Fan Interior", 74f, 2f, 90f, 90f, mutedInk, false, true);
                        for (int b = 0; b < 7; b++)
                        {
                            var blade = ArtImage(stage, "Cooler Blade " + b, 74f, 2f, 84f * 0.6f, 84f * 0.11f, Color.Lerp(accent, ink, 0.52f), true);
                            blade.rectTransform.localEulerAngles = new Vector3(0f, 0f, b * (360f / 7f));
                            blade.rectTransform.anchoredPosition = new Vector2(74f + Mathf.Sin(b * (360f / 7f) * Mathf.Deg2Rad) * 14f, 2f + Mathf.Cos(b * (360f / 7f) * Mathf.Deg2Rad) * 14f);
                        }
                        ArtImage(stage, "Cooler Fan Hub", 74f, 2f, 28f, 28f, Color.Lerp(accent, UITheme.Ink, 0.26f), false, true);
                        ArtImage(stage, "Cooler Fan Hub Cap", 74f, 2f, 10f, 10f, UITheme.A(brighterSilver, 0.9f), false, true);
                        ArtText(stage, "Cooler Brand", -30f, -62f, 150f, 20f, tier == 0 ? "FROST EDGE" : (tier == 1 ? "GLACIER" : "ABYSS"), 13, Color.Lerp(accent, silver, 0.55f), TextAnchor.MiddleCenter, FontStyle.Bold, true);
                        break;
                    }
                case PartCategory.PSU:
                    {
                        ArtImage(stage, "PSU Glow", 0f, 0f, 300f, 130f, UITheme.A(accent, 0.07f), true);
                        var body = ArtImage(stage, "PSU Housing", 0f, 0f, 300f, 128f, ink, true);
                        UIFactory.AddBorder(body, UITheme.A(accent, 0.50f), 1.7f, true);
                        ArtImage(stage, "PSU Top Rail", 0f, 56f, 288f, 5f, UITheme.A(brighterSilver, 0.55f), true);
                        ArtImage(stage, "PSU Bottom Rail", 0f, -56f, 288f, 5f, UITheme.A(silver, 0.35f), true);
                        // Fan grille on the left.
                        ArtImage(stage, "PSU Fan Well", -84f, 2f, 108f, 108f, UITheme.A(accent, 0.12f), false, true);
                        ArtImage(stage, "PSU Fan Ring", -84f, 2f, 98f, 98f, Color.Lerp(accent, UITheme.Ink, 0.24f), false, true);
                        ArtImage(stage, "PSU Fan Interior", -84f, 2f, 86f, 86f, mutedInk, false, true);
                        for (int b = 0; b < 9; b++)
                        {
                            var blade = ArtImage(stage, "PSU Blade " + b, -84f, 2f, 80f * 0.58f, 80f * 0.10f, Color.Lerp(accent, ink, 0.55f), true);
                            blade.rectTransform.localEulerAngles = new Vector3(0f, 0f, b * 40f);
                        }
                        ArtImage(stage, "PSU Fan Hub", -84f, 2f, 26f, 26f, Color.Lerp(accent, UITheme.Ink, 0.3f), false, true);
                        for (int i = 0; i < 5; i++)
                            ArtImage(stage, "PSU Grille Bar " + i, -84f, 2f, 96f, 2f, UITheme.A(silver, 0.30f)).rectTransform.localEulerAngles = new Vector3(0f, 0f, i * 36f);
                        // Label plate with wattage typography on the right.
                        ArtImage(stage, "PSU Label Plate", 62f, 2f, 142f, 92f, Color.Lerp(ink, accent, 0.09f), true);
                        ArtImage(stage, "PSU Label Stripe", 62f, 34f, 122f, 3f, accent, true);
                        ArtText(stage, "PSU Brand", 62f, 8f, 132f, 24f, tier == 0 ? "SURGE" : "CORSAIR", 16, Color.Lerp(accent, Color.white, 0.30f), TextAnchor.MiddleCenter, FontStyle.Bold, true);
                        ArtText(stage, "PSU Wattage", 62f, -10f, 132f, 16f, tier == 0 ? "550W  ·  80+ BRONZE" : (tier == 1 ? "750W  ·  ATX 3.1 GOLD" : "1000W  ·  80+ GOLD"), 9, UITheme.Dim, TextAnchor.MiddleCenter, FontStyle.Bold, true);
                        ArtImage(stage, "PSU Modular Port A", 34f, -40f, 26f, 12f, mutedInk, true);
                        ArtImage(stage, "PSU Modular Port B", 66f, -40f, 26f, 12f, mutedInk, true);
                        ArtImage(stage, "PSU Modular Port C", 98f, -40f, 26f, 12f, mutedInk, true);
                        // Sleeved leads leaving the back.
                        for (int i = 0; i < 3; i++)
                            ArtImage(stage, "PSU Sleeved Lead " + i, 146f + i * 5f, 30f - i * 22f, 26f, 5f, UITheme.A(accent, 0.65f), true);
                        break;
                    }
                default:
                    {
                        ArtImage(stage, "Motherboard Glow", 0f, 0f, 175f, 172f, UITheme.A(accent, 0.12f), true);
                        var board = ArtImage(stage, "Motherboard PCB", 0f, 1f, 138f, 156f, pcb, true);
                        UIFactory.AddBorder(board, UITheme.A(accent, 0.55f), 1.7f, true);
                        // Rear IO shroud and VRM cooling.
                        ArtImage(stage, "Board IO Shroud", -34f, 58f, 65f, 30f, ink, true);
                        ArtImage(stage, "Board IO Accent", -34f, 63f, 43f, 4f, accent, true);
                        for (int i = 0; i < 5; i++)
                            ArtImage(stage, "Board VRM Fin " + i, -48f + i * 7f, 33f, 4f, 25f, tier == 2 ? silver : UITheme.A(silver, 0.55f));
                        // CPU socket.
                        ArtImage(stage, "Board Socket Frame", -19f, 21f, 49f, 49f, silver, true);
                        ArtImage(stage, "Board Socket Contacts", -19f, 21f, 37f, 37f, UITheme.Hex("#152030"), true);
                        for (int ix = -1; ix <= 1; ix++)
                            for (int iy = -1; iy <= 1; iy++)
                                ArtImage(stage, "Board Socket Pin", -19f + ix * 10f, 21f + iy * 10f, 3f, 3f, UITheme.Hex("#D7A954"), false, true);
                        ArtImage(stage, "Board Pin1", -39f, 41f, 5f, 5f, accent).rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                        // Four DIMM slots.
                        for (int i = 0; i < 4; i++)
                        {
                            ArtImage(stage, "Board DIMM Slot " + i, 34f + i * 8f, 28f, 4.5f, 80f, accent, true);
                            ArtImage(stage, "Board DIMM Latch " + i, 34f + i * 8f, 72f, 6f, 6f, silver, true);
                        }
                        // PCIe, M.2 and chipset.
                        ArtImage(stage, "Board PCIe Slot Long", -25f, -17f, 74f, 5f, silver, true);
                        ArtImage(stage, "Board PCIe Slot Short", -31f, -31f, 49f, 4f, UITheme.A(accent, 0.7f), true);
                        ArtImage(stage, "Board PCIe Slot Low", -31f, -45f, 49f, 4f, UITheme.A(ink, 0.9f), true);
                        ArtImage(stage, "Board M.2 Shield", -22f, -61f, 68f, 13f, tier == 2 ? silver : ink, true);
                        ArtImage(stage, "Board Chipset", 38f, -47f, 32f, 33f, ink, true);
                        ArtImage(stage, "Board Chipset Mark A", 38f, -47f, 15f, 3f, accent).rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                        ArtImage(stage, "Board Chipset Mark B", 38f, -47f, 15f, 3f, accent).rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);
                        ArtImage(stage, "Board 24-pin", 57f, 2f, 8f, 35f, tier == 2 ? silver : UITheme.Hex("#60758A"), true);
                        ArtImage(stage, "Board Trace A", -24f, -5f, 24f, 2f, UITheme.A(accent, 0.48f));
                        ArtImage(stage, "Board Trace B", -36f, -11f, 2f, 34f, UITheme.A(accent, 0.38f));
                        ArtImage(stage, "Board Trace C", -28f, -52f, 26f, 2f, UITheme.A(accent, 0.40f));
                        ArtImage(stage, "Board Coin Cell", 7f, -31f, 15f, 15f, silver, false, true);
                        ArtImage(stage, "Board Edge Light", -62f, -20f, 3f, 46f, accent, true);
                        break;
                    }
            }
        }

        private void UpdateShopAnimation()
        {
            if (shopRoot == null || !shopRoot.gameObject.activeSelf) return;
            float t = Mathf.Clamp01((Time.unscaledTime - shopOpenedAt) / 0.18f);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            if (shopPanel != null) shopPanel.localScale = Vector3.one * Mathf.Lerp(0.965f, 1f, e);
        }
    }
}
