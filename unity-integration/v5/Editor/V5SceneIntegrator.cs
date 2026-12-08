using System;
using System.Collections.Generic;
using System.Linq;
using DragonArena.V5;
using SnakeWarzIO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DragonArena.EditorTools
{
    public static class V5SceneIntegrator
    {
        private const string SceneRoot = "Assets/SnakeWarzIO/_Scenes/";
        private static Font cachedFont;
        private static readonly Vector2 ShopCardSize = new Vector2(280f, 330f);
        private static readonly Color FooterFill = new Color(0.11f, 0.21f, 0.34f, 1f);

        [MenuItem("Dragon Arena/V5/Apply Full V5 Scene Integration")]
        public static void ApplyAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");
            cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!cachedFont) cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            IntegrateInitScene();
            IntegrateMenuScene();
            IntegrateSkinsScene();
            IntegrateGameScene();

            AssetDatabase.SaveAssets();
            Debug.Log("V5_SCENE_INTEGRATION_APPLIED");
        }

        private static Sprite LoadSprite(string relPath)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>("Assets/SnakeWarzIO/Textures/" + relPath);
        }

        private static Sprite CreateSolidSprite()
        {
            // Reuse an existing white UI texture so no orphan runtime-only assets remain unreferenced.
            var s = LoadSprite("UI/button_white.png");
            if (s) return s;
            return LoadSprite("UI/Panel.png");
        }

        private static void SetAnchors(RectTransform rt, HomeBounds b)
        {
            rt.anchorMin = new Vector2(b.XMin, b.YMin);
            rt.anchorMax = new Vector2(b.XMax, b.YMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static GameObject EnsureChild(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t) return t.gameObject;
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static T EnsureComponent<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c ? c : go.AddComponent<T>();
        }

        private static Text CreateText(Transform parent, string name, string text, int fontSize, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = EnsureChild(parent, name);
            var t = EnsureComponent<Text>(go);
            t.font = cachedFont;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = align;
            t.supportRichText = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = fontSize >= 24 ? 18 : 10;
            t.resizeTextMaxSize = fontSize;
            t.raycastTarget = false;
            var ol = EnsureComponent<Outline>(go);
            ol.effectColor = new Color(0f, 0f, 0f, 0.60f);
            ol.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private static Button CreateStyledButton(Transform parent, string name, string label, Sprite bgSprite, Color tint, int fontSize = 24)
        {
            var go = EnsureChild(parent, name);
            var img = EnsureComponent<Image>(go);
            img.sprite = bgSprite ? bgSprite : CreateSolidSprite();
            img.type = img.sprite && img.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = tint;
            var btn = EnsureComponent<Button>(go);
            btn.targetGraphic = img;
            ClearAllPersistentListeners(btn);
            if (!string.IsNullOrEmpty(label))
            {
                var txt = CreateText(go.transform, "Label", label, fontSize, Color.white);
                var trt = txt.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(6f, 4f);
                trt.offsetMax = new Vector2(-6f, -4f);
            }
            return btn;
        }

        private static void ClearAllPersistentListeners(Button btn)
        {
            while (btn.onClick.GetPersistentEventCount() > 0)
                UnityEventTools.RemovePersistentListener(btn.onClick, 0);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var f = target.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f != null) f.SetValue(target, value);
        }

        // -------------------------------------------------------------------------
        // 1. INIT SCENE (V5-02 Splash Reveal + V5-03 Loading Bar)
        // -------------------------------------------------------------------------
        private static void IntegrateInitScene()
        {
            var scene = EditorSceneManager.OpenScene(SceneRoot + "Init.unity", OpenSceneMode.Single);
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            if (!canvas) throw new Exception("Init Canvas missing");

            var splashGo = canvas.transform.Find("DragonArenaSplash")?.gameObject;
            if (splashGo)
            {
                var cg = EnsureComponent<CanvasGroup>(splashGo);
                cg.alpha = 1f;
                var reveal = EnsureComponent<V5SplashReveal>(splashGo);
                SetPrivateField(reveal, "logoRect", splashGo.GetComponent<RectTransform>());
                SetPrivateField(reveal, "logoOpacity", cg);
                EditorUtility.SetDirty(reveal);
            }

            var barRoot = EnsureChild(canvas.transform, "V5LoadingBar");
            var barRt = barRoot.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.2f, 0.06f);
            barRt.anchorMax = new Vector2(0.8f, 0.14f);
            barRt.offsetMin = Vector2.zero;
            barRt.offsetMax = Vector2.zero;

            var bgImg = EnsureComponent<Image>(barRoot);
            bgImg.sprite = LoadSprite("UI/user_level_bar_bg.png");
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.15f, 0.2f, 0.3f, 0.95f);

            var fillGo = EnsureChild(barRoot.transform, "Fill");
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0.01f, 0.15f);
            fillRt.anchorMax = new Vector2(0.99f, 0.85f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = EnsureComponent<Image>(fillGo);
            fillImg.sprite = LoadSprite("UI/slider_fill_yellow.png");
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0f;

            var statusTxt = CreateText(barRoot.transform, "StatusText", "Loading...", 20, Color.white);
            var stRt = statusTxt.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 1.05f);
            stRt.anchorMax = new Vector2(0.75f, 1.75f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            statusTxt.alignment = TextAnchor.MiddleLeft;

            var pctTxt = CreateText(barRoot.transform, "PercentText", "0%", 20, Color.yellow);
            var pctRt = pctTxt.GetComponent<RectTransform>();
            pctRt.anchorMin = new Vector2(0.75f, 1.05f);
            pctRt.anchorMax = new Vector2(1f, 1.75f);
            pctRt.offsetMin = Vector2.zero;
            pctRt.offsetMax = Vector2.zero;
            pctTxt.alignment = TextAnchor.MiddleRight;

            var view = EnsureComponent<V5LoadingView>(barRoot);
            SetPrivateField(view, "progressFill", fillImg);
            SetPrivateField(view, "progressLabel", pctTxt);
            SetPrivateField(view, "statusLabel", statusTxt);
            EditorUtility.SetDirty(view);

            EditorSceneManager.SaveScene(scene);
        }

        // -------------------------------------------------------------------------
        // 2. MENU SCENE (V5-04 Home 17 Regions, V5-06 Settings Routes, V5-07 6-page Help,
        //    V5-08 Mode Selector, V5-21 Booster Shop, V5-29 Coin Shop, V5-30 Cloud Status)
        // -------------------------------------------------------------------------
        private static void IntegrateMenuScene()
        {
            var scene = EditorSceneManager.OpenScene(SceneRoot + "Menu.unity", OpenSceneMode.Single);
            var menuMgr = UnityEngine.Object.FindFirstObjectByType<MenuManager>(FindObjectsInactive.Include);
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            if (!menuMgr || !canvas) throw new Exception("MenuManager or Canvas missing");

            // Preserve original Menu 1920x1080 CanvasScaler so existing modals keep authored proportions
            // while normalized V5 regions scale cleanly across 16:9 and 20:9.
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 1f;
            }

            ApplyHomeDashboardLayout(canvas.transform, menuMgr);
            UpgradeHelpPanelToSixSlides(menuMgr);
            UpgradeSettingsPrivacyRoutes(menuMgr, out var cloudBtn, out var privacyBtn, out var deleteBtn, out var privacyStatus);
            var modeSelector = UpgradeModeSelectionPanel(menuMgr);
            var (boosterPanel, boosterShop, boosterGuard) = BuildBoosterShopPanel(canvas.transform);
            var (coinPanel, coinShop, coinGuard) = BuildCoinShopPanel(canvas.transform);
            var (cloudPanel, cloudStatus, cloudClose, cloudStatusTxt) = BuildCloudStatusPanel(canvas.transform);

            menuMgr.boosterShopPanel = boosterPanel;
            menuMgr.coinShopPanel = coinPanel;
            menuMgr.cloudStatusPanel = cloudPanel;

            // Wire Home action buttons to MenuManager
            WireHomeButtons(canvas.transform, menuMgr);

            var host = EnsureComponent<V5MenuHost>(menuMgr.gameObject);
            host.modeSelector = modeSelector;
            host.boosterShop = boosterShop;
            host.coinShop = coinShop;
            host.cloudStatus = cloudStatus;
            host.boosterScrollGuard = boosterGuard;
            host.coinShopScrollGuard = coinGuard;
            host.cloudPanelStatusText = cloudStatusTxt;
            host.settingsPrivacyStatusText = privacyStatus;
            host.cloudCloseButton = cloudClose;
            host.settingsCloudBackupButton = cloudBtn;
            host.settingsPanelRoot = menuMgr.settingsPanel.gameObject;
            host.settingsPrivacyPolicyButton = privacyBtn;
            host.settingsDeleteProgressButton = deleteBtn;
            EditorUtility.SetDirty(host);
            EditorUtility.SetDirty(menuMgr);

            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyHomeDashboardLayout(Transform canvas, MenuManager mgr)
        {
            // Apply R2 17-region anchors to existing Menu objects + create new V5 Home buttons
            void Place(string childName, HomeRegion region)
            {
                var t = canvas.Find(childName) as RectTransform;
                if (t) SetAnchors(t, HomeLayout.Get(region));
            }

            Place("PlayerDataLeft", HomeRegion.Profile);
            Place("Logo", HomeRegion.Logo);
            Place("AudioSettingsButton", HomeRegion.Audio);
            Place("WheelOfFortuneGroup", HomeRegion.SpinWheel);
            Place("HelpButton", HomeRegion.HowToPlay);
            Place("SettingsButton", HomeRegion.Settings);
            Place("SkinsButton", HomeRegion.Skins);
            Place("PlayButton", HomeRegion.Play);

            // Position AudioButtons popup right next to Audio button
            var audioPopup = canvas.Find("AudioButtons") as RectTransform;
            if (audioPopup)
            {
                audioPopup.anchorMin = new Vector2(0.06f, 0.65f);
                audioPopup.anchorMax = new Vector2(0.18f, 0.80f);
                audioPopup.offsetMin = Vector2.zero;
                audioPopup.offsetMax = Vector2.zero;
            }

            // Place PlayerDataRight cleanly across Coins + BestScore right column without right-edge clipping on 16:9 or 20:9
            var rightData = canvas.Find("PlayerDataRight") as RectTransform;
            if (rightData)
            {
                var c = HomeLayout.Get(HomeRegion.Coins);
                var b = HomeLayout.Get(HomeRegion.BestScore);
                rightData.anchorMin = new Vector2(Mathf.Min(0.810f, Mathf.Min(c.XMin, b.XMin)), b.YMin);
                rightData.anchorMax = new Vector2(Mathf.Min(0.985f, Mathf.Max(c.XMax, b.XMax) + 0.008f), c.YMax);
                rightData.offsetMin = Vector2.zero;
                rightData.offsetMax = Vector2.zero;

                void FitRightChild(string childName, float xPos, float? width = null, float? height = null)
                {
                    var ch = rightData.Find(childName) as RectTransform;
                    if (!ch) return;
                    ch.anchoredPosition = new Vector2(xPos, ch.anchoredPosition.y);
                    if (width.HasValue || height.HasValue)
                    {
                        ch.sizeDelta = new Vector2(width ?? ch.sizeDelta.x, height ?? ch.sizeDelta.y);
                    }
                }
                FitRightChild("MoneyBack", 24f, 205f, 68f);
                FitRightChild("PlayerMoneyUI", 32f, 150f, 36f);
                FitRightChild("MoneyIcon", -76f, 72f, 72f);
                FitRightChild("BestScoreBack", 24f, 205f, 68f);
                FitRightChild("PlayerBestScoreUI", 32f, 150f, 36f);
                FitRightChild("ScoreIcon", -76f, 72f, 72f);
                FitRightChild("Cell", 24f, 170f, 40f);
                FitRightChild("BestScoreLabel", 24f, 160f, 30f);

                // Ensure Coins+ button and BestScore button exist on rightData
                var coinsPlus = CreateStyledButton(rightData, "V5CoinsPlusBtn", "+", LoadSprite("UI/button_green.png"), Color.white, 20);
                var cprt = coinsPlus.GetComponent<RectTransform>();
                cprt.anchorMin = new Vector2(0.5f, 0.5f);
                cprt.anchorMax = new Vector2(0.5f, 0.5f);
                cprt.anchoredPosition = new Vector2(-132f, 11f);
                cprt.sizeDelta = new Vector2(48f, 48f);

                var bestGo = rightData.Find("BestScoreBack")?.gameObject ?? rightData.gameObject;
                var bestBtn = EnsureComponent<Button>(bestGo);
                if (!bestBtn.targetGraphic) bestBtn.targetGraphic = bestGo.GetComponent<Image>();
                ClearAllPersistentListeners(bestBtn);
                UnityEventTools.AddPersistentListener(bestBtn.onClick, mgr.DisplayPlayerProfilePanel);
            }

            // Give each resource its own navigation target without displaying a raw, black pit texture.
            var settingsRt = canvas.Find("SettingsButton") as RectTransform;
            if (settingsRt)
            {
                AddHomeResourceShortcut(settingsRt, mgr, "V5FoodTile", "FOOD", 0,
                    new HomeBounds(0.04f, 0.20f, 0.48f, 0.60f));
                AddHomeResourceShortcut(settingsRt, mgr, "V5PitTile", "PITS", 1,
                    new HomeBounds(0.52f, 0.20f, 0.96f, 0.60f));
                mgr.homeFoodTilePreview = null;
                mgr.homePitTilePreview = null;
            }

            // Normalize legacy SkinsButton children so its icon & label stay inside its HomeRegion bounds
            var skinsRt = canvas.Find("SkinsButton") as RectTransform;
            if (skinsRt)
            {
                var skinIcon = skinsRt.Find("SkinIcon") as RectTransform;
                if (skinIcon)
                {
                    skinIcon.anchorMin = new Vector2(0.08f, 0.36f);
                    skinIcon.anchorMax = new Vector2(0.92f, 0.94f);
                    skinIcon.offsetMin = Vector2.zero; skinIcon.offsetMax = Vector2.zero;
                    var ski = skinIcon.GetComponent<Image>();
                    if (ski) { ski.preserveAspect = true; ski.raycastTarget = false; }
                }
                var skinLbl = skinsRt.Find("Label") as RectTransform;
                if (skinLbl)
                {
                    skinLbl.anchorMin = new Vector2(0.04f, 0.04f);
                    skinLbl.anchorMax = new Vector2(0.96f, 0.34f);
                    skinLbl.offsetMin = Vector2.zero; skinLbl.offsetMax = Vector2.zero;
                    var slt = skinLbl.GetComponent<Text>();
                    if (slt)
                    {
                        slt.alignment = TextAnchor.MiddleCenter;
                        slt.horizontalOverflow = HorizontalWrapMode.Wrap;
                        slt.verticalOverflow = VerticalWrapMode.Truncate;
                        slt.resizeTextForBestFit = true;
                        slt.resizeTextMinSize = 9;
                        slt.resizeTextMaxSize = 18;
                        slt.raycastTarget = false;
                    }
                }
            }

            // New Home buttons: RemoveAds, Shop, Boosters, FreeCoins
            var removeAdsBtn = CreateStyledButton(canvas, "V5RemoveAdsButton", "NO ADS", LoadSprite("UI/button_purple.png"), Color.white, 18);
            SetAnchors(removeAdsBtn.GetComponent<RectTransform>(), HomeLayout.Get(HomeRegion.RemoveAds));

            var shopBtn = CreateStyledButton(canvas, "V5ShopButton", "SHOP", LoadSprite("UI/button_yellow.png"), Color.white, 18);
            SetAnchors(shopBtn.GetComponent<RectTransform>(), HomeLayout.Get(HomeRegion.Shop));
            var shopLbl = shopBtn.transform.Find("Label") as RectTransform;
            if (shopLbl)
            {
                shopLbl.anchorMin = new Vector2(0.04f, 0.04f);
                shopLbl.anchorMax = new Vector2(0.96f, 0.34f);
                shopLbl.offsetMin = Vector2.zero; shopLbl.offsetMax = Vector2.zero;
            }
            var shopIcon = EnsureChild(shopBtn.transform, "Icon");
            var shopIconImg = EnsureComponent<Image>(shopIcon);
            shopIconImg.sprite = LoadSprite("Menu/Coin-v1.png");
            shopIconImg.preserveAspect = true;
            shopIconImg.raycastTarget = false;
            var sirt = shopIcon.GetComponent<RectTransform>();
            sirt.anchorMin = new Vector2(0.14f, 0.38f);
            sirt.anchorMax = new Vector2(0.86f, 0.92f);
            sirt.offsetMin = Vector2.zero; sirt.offsetMax = Vector2.zero;

            var boostersBtn = CreateStyledButton(canvas, "V5BoostersButton", "BOOSTERS", LoadSprite("UI/button_blue.png"), Color.white, 18);
            SetAnchors(boostersBtn.GetComponent<RectTransform>(), HomeLayout.Get(HomeRegion.Boosters));
            var bstLbl = boostersBtn.transform.Find("Label") as RectTransform;
            if (bstLbl)
            {
                bstLbl.anchorMin = new Vector2(0.04f, 0.04f);
                bstLbl.anchorMax = new Vector2(0.96f, 0.34f);
                bstLbl.offsetMin = Vector2.zero; bstLbl.offsetMax = Vector2.zero;
            }
            var bstIcon = EnsureChild(boostersBtn.transform, "Icon");
            var bstIconImg = EnsureComponent<Image>(bstIcon);
            bstIconImg.sprite = LoadSprite("Menu/BoostersMenuIcon.png");
            bstIconImg.preserveAspect = true;
            bstIconImg.raycastTarget = false;
            var birt = bstIcon.GetComponent<RectTransform>();
            birt.anchorMin = new Vector2(0.14f, 0.38f);
            birt.anchorMax = new Vector2(0.86f, 0.92f);
            birt.offsetMin = Vector2.zero; birt.offsetMax = Vector2.zero;

            var freeCoinsBtn = CreateStyledButton(canvas, "V5FreeCoinsButton", "FREE COINS\n(Ad N/A)", LoadSprite("UI/button_gray.png"), new Color(0.8f, 0.8f, 0.8f, 0.95f), 18);
            SetAnchors(freeCoinsBtn.GetComponent<RectTransform>(), HomeLayout.Get(HomeRegion.FreeCoins));
            freeCoinsBtn.interactable = false;

            // Ensure modals remain above the new Home buttons in sibling draw order
            foreach (var modalName in new[] { "HelpPanel", "SettingsPanel", "WheelOfFortunePanel", "PlayerProfilePanel", "ModeSelectionPanel" })
            {
                var m = canvas.Find(modalName);
                if (m) m.SetAsLastSibling();
            }
        }

        private static void WireHomeButtons(Transform canvas, MenuManager mgr)
        {
            var shopBtn = canvas.Find("V5ShopButton")?.GetComponent<Button>();
            if (shopBtn)
            {
                ClearAllPersistentListeners(shopBtn);
                UnityEventTools.AddPersistentListener(shopBtn.onClick, mgr.OpenCoinShopPanel);
            }
            var coinsPlus = canvas.Find("PlayerDataRight/V5CoinsPlusBtn")?.GetComponent<Button>();
            if (coinsPlus)
            {
                ClearAllPersistentListeners(coinsPlus);
                UnityEventTools.AddPersistentListener(coinsPlus.onClick, mgr.OpenCoinShopPanel);
            }
            var removeAds = canvas.Find("V5RemoveAdsButton")?.GetComponent<Button>();
            if (removeAds)
            {
                ClearAllPersistentListeners(removeAds);
                UnityEventTools.AddPersistentListener(removeAds.onClick, mgr.OpenCoinShopPanel);
            }
            var boostersBtn = canvas.Find("V5BoostersButton")?.GetComponent<Button>();
            if (boostersBtn)
            {
                ClearAllPersistentListeners(boostersBtn);
                UnityEventTools.AddPersistentListener(boostersBtn.onClick, mgr.OpenBoosterShopPanel);
            }
            var playBtn = canvas.Find("PlayButton")?.GetComponent<Button>();
            if (playBtn)
            {
                ClearAllPersistentListeners(playBtn);
                UnityEventTools.AddPersistentListener(playBtn.onClick, mgr.OpenModeSelectionPanel);
            }
            var avatar = canvas.Find("PlayerDataLeft/PlayerAvatarUI")?.GetComponent<Button>();
            if (avatar)
            {
                ClearAllPersistentListeners(avatar);
                UnityEventTools.AddPersistentListener(avatar.onClick, mgr.DisplayPlayerProfilePanel);
            }
        }

        private static void UpgradeHelpPanelToSixSlides(MenuManager mgr)
        {
            if (!mgr.helpPanel) return;
            var master = mgr.helpPanel.transform.Find("Holder/MasterDataHolder");
            if (!master) return;

            var slideSprites = new[]
            {
                LoadSprite("Slides/HelpSlide-01.psd"),
                LoadSprite("Slides/HelpSlide-02.psd"),
                LoadSprite("Slides/HelpSlide-03.psd"),
                LoadSprite("Slides/HelpSlide-04.psd"),
                LoadSprite("SnakeHeads/Head-05.psd"),
                LoadSprite("SnakeHeads/Head-08.psd"),
            };

            for (int i = 0; i < HelpContent.Count; i++)
            {
                var page = HelpContent.Get(i);
                var slideGo = EnsureChild(master, "DataHolder-" + i);
                var rt = slideGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(2000f * i, 0f);
                rt.sizeDelta = new Vector2(1180f, 520f);

                // Normalize image + description anchors across ALL 6 slides (including existing DataHolder-0..3)
                var existingImg = slideGo.GetComponentInChildren<Image>(true);
                if (!existingImg)
                {
                    var imgGo = EnsureChild(slideGo.transform, "Image");
                    existingImg = EnsureComponent<Image>(imgGo);
                }
                var imgRt = existingImg.GetComponent<RectTransform>();
                imgRt.anchorMin = new Vector2(0.12f, 0.44f);
                imgRt.anchorMax = new Vector2(0.88f, 0.96f);
                imgRt.offsetMin = Vector2.zero; imgRt.offsetMax = Vector2.zero;
                if (slideSprites[i])
                {
                    existingImg.sprite = slideSprites[i];
                    existingImg.preserveAspect = true;
                    existingImg.raycastTarget = false;
                }

                var existingTxt = slideGo.GetComponentInChildren<Text>(true);
                if (!existingTxt)
                {
                    existingTxt = CreateText(slideGo.transform, "Description", string.Empty, 24, Color.white);
                }
                var trt = existingTxt.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.04f, 0.02f);
                trt.anchorMax = new Vector2(0.96f, 0.39f);
                trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
                existingTxt.alignment = TextAnchor.MiddleCenter;
                existingTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                existingTxt.verticalOverflow = VerticalWrapMode.Truncate;
                existingTxt.resizeTextForBestFit = true;
                existingTxt.resizeTextMinSize = 12;
                existingTxt.resizeTextMaxSize = 24;
                existingTxt.raycastTarget = false;
                existingTxt.resizeTextMaxSize = 24;
                existingTxt.raycastTarget = false;
                existingTxt.text = page.Title.ToUpperInvariant() + ": " + page.Instructions;
            }
        }

        private static void AddHomeResourceShortcut(RectTransform holder, MenuManager mgr, string name,
            string label, int tab, HomeBounds bounds)
        {
            var button = CreateStyledButton(holder, name, label, LoadSprite("UI/button_dark.png"), Color.white, 26);
            var image = button.GetComponent<Image>();
            image.preserveAspect = false;
            SetAnchors(button.GetComponent<RectTransform>(), bounds);
            UnityEventTools.AddIntPersistentListener(button.onClick, mgr.OpenSettingsTab, tab);
        }

        private static void UpgradeSettingsPrivacyRoutes(
            MenuManager mgr, out Button cloudBtn, out Button privacyBtn, out Button deleteBtn, out Text statusTxt)
        {
            var holder = mgr.settingsPanel.transform.Find("MainHolder");
            if (!holder) throw new Exception("Settings MainHolder missing");

            cloudBtn = CreateSettingsFooterButton(holder, "V5CloudBackupBtn", "Cloud Backup", 0.14f, 0.37f);
            privacyBtn = CreateSettingsFooterButton(holder, "V5PrivacyPolicyBtn", "Privacy Policy", 0.385f, 0.615f);
            deleteBtn = CreateSettingsFooterButton(holder, "V5DeleteProgressBtn", "Delete Progress", 0.63f, 0.86f);

            statusTxt = CreateText(holder, "V5PrivacyStatus", string.Empty, 24, Color.yellow);
            statusTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetAnchors(statusTxt.GetComponent<RectTransform>(), new HomeBounds(0.14f, 0.12f, 0.86f, 0.18f));

            foreach (var tabName in new[] { "FoodSkinTabButton", "PitSkinTabButton" })
            {
                var tabRt = holder.Find(tabName) as RectTransform;
                if (!tabRt) continue;
                var ap = tabRt.anchoredPosition;
                tabRt.sizeDelta = new Vector2(260f, 108f);
                tabRt.anchoredPosition = new Vector2(-155f, ap.y);
                var tabTxt = tabRt.Find("Text") as RectTransform;
                if (tabTxt) tabTxt.anchoredPosition = new Vector2(-10f, 0f);
            }
        }

        private static Button CreateSettingsFooterButton(Transform holder, string name, string label, float left, float right)
        {
            var button = CreateStyledButton(holder, name, label, LoadSprite("UI/button_white.png"), FooterFill, 27);
            SetAnchors(button.GetComponent<RectTransform>(), new HomeBounds(left, 0.022f, right, 0.115f));
            return button;
        }

        private static V5ModeSelector UpgradeModeSelectionPanel(MenuManager mgr)
        {
            var panel = mgr.modeSelectionPanel;
            if (!panel) throw new Exception("ModeSelectionPanel missing");

            // Hide legacy Holder, Title, Line, and CloseButton so V5ModeSelector owns the exact R2 5-card 2-row mosaic cleanly
            foreach (var legacyName in new[] { "MainHolder/Holder", "MainHolder/Title", "MainHolder/Line", "MainHolder/CloseButton" })
            {
                var legacy = panel.transform.Find(legacyName);
                if (legacy) legacy.gameObject.SetActive(false);
            }

            var mainHolder = panel.transform.Find("MainHolder") as RectTransform;
            if (!mainHolder) throw new Exception("ModeSelectionPanel/MainHolder missing");

            // Remove any LayoutGroup on mainHolder if present so V5ModeSelector.TryApplyLayout succeeds
            var lg = mainHolder.GetComponent<LayoutGroup>();
            if (lg) UnityEngine.Object.DestroyImmediate(lg);

            var root = EnsureChild(mainHolder, "V5ModeContent");
            var rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var backReg = EnsureChild(rootRt, "V5ModeBack").GetComponent<RectTransform>();
            var backBtn = CreateStyledButton(backReg, "Button", "BACK", LoadSprite("UI/button_orange.png"), Color.white, 20);
            SetAnchors(backBtn.GetComponent<RectTransform>(), new HomeBounds(0f, 0f, 1f, 1f));

            var titleReg = EnsureChild(rootRt, "V5ModeTitle").GetComponent<RectTransform>();
            CreateText(titleReg, "Title", "SELECT MODE", 30, Color.white);

            var coinsReg = EnsureChild(rootRt, "V5ModeCoins").GetComponent<RectTransform>();
            var coinsBg = EnsureComponent<Image>(coinsReg.gameObject);
            coinsBg.sprite = LoadSprite("UI/button_dark.png");
            coinsBg.type = Image.Type.Sliced;
            var coinsLbl = CreateText(coinsReg, "CoinsLabel", "0", 20, Color.yellow);
            SetAnchors(coinsLbl.GetComponent<RectTransform>(), new HomeBounds(0.05f, 0.1f, 0.72f, 0.9f));
            var shopBtn = CreateStyledButton(coinsReg, "ShopPlus", "+", LoadSprite("UI/button_green.png"), Color.white, 20);
            SetAnchors(shopBtn.GetComponent<RectTransform>(), new HomeBounds(0.75f, 0.1f, 0.98f, 0.9f));

            var scrollBarReg = EnsureChild(rootRt, "V5ModeScrollThumb").GetComponent<RectTransform>();
            var sbImg = EnsureComponent<Image>(scrollBarReg.gameObject);
            sbImg.enabled = false; // Fit-to-view layout has no scrolling.
            sbImg.raycastTarget = false;

            var statusLbl = CreateText(rootRt, "V5ModeStatus", string.Empty, 16, Color.yellow);
            SetAnchors(statusLbl.GetComponent<RectTransform>(), new HomeBounds(0.25f, 0.85f, 0.75f, 0.91f));

            var cardColors = new Dictionary<ModeCard, Color>
            {
                { ModeCard.QuickPlay, new Color(0.18f, 0.62f, 0.95f, 1f) },
                { ModeCard.Infinity, new Color(0.18f, 0.74f, 0.44f, 1f) },
                { ModeCard.BossHunt, new Color(0.86f, 0.25f, 0.25f, 1f) },
                { ModeCard.Ghetto, new Color(0.55f, 0.34f, 0.78f, 1f) },
                { ModeCard.BattleRoyale, new Color(0.95f, 0.56f, 0.12f, 1f) }
            };
            var cardSprites = new Dictionary<ModeCard, string>
            {
                { ModeCard.QuickPlay, "UI/common_icon_stopwatch.png" },
                { ModeCard.Infinity, "UI/common_icon_star.png" },
                { ModeCard.BossHunt, "UI/common_icon_sword.png" },
                { ModeCard.Ghetto, "UI/common_icon_target.png" },
                { ModeCard.BattleRoyale, "UI/common_icon_trophy.png" }
            };

            var modes = new[] { ModeCard.QuickPlay, ModeCard.Infinity, ModeCard.BossHunt, ModeCard.Ghetto, ModeCard.BattleRoyale };
            var bindings = new List<V5ModeSelector.CardBinding>();
            foreach (var mode in modes)
            {
                var cardGo = EnsureChild(rootRt, "V5Card_" + mode);
                var cardRt = cardGo.GetComponent<RectTransform>();
                var frameImg = EnsureComponent<Image>(cardGo);
                frameImg.sprite = LoadSprite("NewUI/CardFrame01.png") ?? CreateSolidSprite();
                frameImg.type = Image.Type.Sliced;
                frameImg.color = cardColors[mode];

                var glow = EnsureChild(cardRt, "V5AmbientGlow");
                glow.transform.SetSiblingIndex(0);
                SetAnchors(glow.GetComponent<RectTransform>(), new HomeBounds(0.06f, 0.28f, 0.94f, 0.75f));
                var glowImage = EnsureComponent<Image>(glow);
                glowImage.sprite = LoadSprite("NewUI/CardFrame01.png");
                glowImage.type = glowImage.sprite && glowImage.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                glowImage.color = Color.Lerp(cardColors[mode], Color.white, 0.40f);
                glowImage.raycastTarget = false;
                EnsureComponent<V5ModeCardAmbience>(glow).Configure(glowImage, (int)mode);

                var iconGo = EnsureChild(cardRt, "Icon");
                var iconImg = EnsureComponent<Image>(iconGo);
                iconImg.sprite = LoadSprite(cardSprites[mode]);
                iconImg.preserveAspect = true;
                SetAnchors(iconGo.GetComponent<RectTransform>(), new HomeBounds(0.28f, 0.42f, 0.72f, 0.70f));

                var titleTxt = CreateText(cardRt, "Title", ModeSelectionCatalog.Title(mode), 30, Color.white);
                SetAnchors(titleTxt.GetComponent<RectTransform>(), new HomeBounds(0.06f, 0.76f, 0.94f, 0.95f));

                var priceTxt = CreateText(cardRt, "Price", string.Empty, 26, Color.yellow);
                SetAnchors(priceTxt.GetComponent<RectTransform>(), new HomeBounds(0.06f, 0.25f, 0.94f, 0.41f));

                // Locked overlay MUST be a separate child, NOT an ancestor of play/buy
                var lockedOverlay = EnsureChild(cardRt, "LockedOverlay");
                SetAnchors(lockedOverlay.GetComponent<RectTransform>(), new HomeBounds(0.68f, 0.62f, 0.98f, 0.76f));
                var dimImg = EnsureComponent<Image>(lockedOverlay);
                dimImg.color = new Color(0.10f, 0.12f, 0.19f, 0.95f);
                dimImg.raycastTarget = false;
                var lockLbl = CreateText(lockedOverlay.transform, "LockedLabel", "LOCKED", 22, Color.white);
                SetAnchors(lockLbl.GetComponent<RectTransform>(), new HomeBounds(0.03f, 0f, 0.97f, 1f));

                var playBtn = CreateStyledButton(cardRt, "PlayBtn", "PLAY", LoadSprite("UI/button_green.png"), Color.white, 20);
                SetAnchors(playBtn.GetComponent<RectTransform>(), new HomeBounds(0.12f, 0.04f, 0.88f, 0.24f));

                var buyBtn = CreateStyledButton(cardRt, "BuyBtn", "BUY", LoadSprite("UI/button_yellow.png"), Color.white, 20);
                SetAnchors(buyBtn.GetComponent<RectTransform>(), new HomeBounds(0.12f, 0.04f, 0.88f, 0.24f));

                bindings.Add(new V5ModeSelector.CardBinding
                {
                    mode = mode,
                    region = cardRt,
                    title = titleTxt,
                    price = priceTxt,
                    lockedOverlay = lockedOverlay,
                    play = playBtn,
                    buy = buyBtn
                });
            }

            var selector = EnsureComponent<V5ModeSelector>(panel);
            SetPrivateField(selector, "contentRoot", rootRt);
            SetPrivateField(selector, "backRegion", backReg);
            SetPrivateField(selector, "titleRegion", titleReg);
            SetPrivateField(selector, "coinsRegion", coinsReg);
            SetPrivateField(selector, "scrollbarRegion", scrollBarReg);
            SetPrivateField(selector, "cards", bindings.ToArray());
            SetPrivateField(selector, "coinsLabel", coinsLbl);
            SetPrivateField(selector, "statusLabel", statusLbl);
            SetPrivateField(selector, "backButton", backBtn);
            SetPrivateField(selector, "shopButton", shopBtn);
            SetPrivateField(selector, "scroll", null);
            SetPrivateField(selector, "scrollGuard", null);

            // Apply R2 2-row 3-column layout directly in scene as well
            SetAnchors(backReg, ModeSelectionLayout.Back);
            SetAnchors(titleReg, ModeSelectionLayout.Title);
            SetAnchors(coinsReg, ModeSelectionLayout.Coins);
            SetAnchors(scrollBarReg, ModeSelectionLayout.Scrollbar);
            foreach (var b in bindings) SetAnchors(b.region, ModeSelectionLayout.Card(b.mode));
            EditorUtility.SetDirty(selector);
            return selector;
        }

        private static GameObject BuildFullBleedModalShell(Transform canvas, string panelName, string titleText, out RectTransform mainHolder, out Button backBtn, out Button shopPlusBtn, out Text coinsLbl, out Text statusLbl)
        {
            var panel = EnsureChild(canvas, panelName);
            panel.SetActive(false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
            var dim = EnsureComponent<Image>(panel);
            dim.color = new Color(0.05f, 0.09f, 0.16f, 1f);

            var mhGo = EnsureChild(panel.transform, "MainHolder");
            mainHolder = mhGo.GetComponent<RectTransform>();
            mainHolder.anchorMin = Vector2.zero; mainHolder.anchorMax = Vector2.one;
            mainHolder.offsetMin = Vector2.zero; mainHolder.offsetMax = Vector2.zero;

            var backReg = EnsureChild(mainHolder, "BackRegion").GetComponent<RectTransform>();
            SetAnchors(backReg, BoosterShopLayout.Back);
            backBtn = CreateStyledButton(backReg, "BackBtn", "BACK", LoadSprite("UI/button_orange.png"), Color.white, 20);
            SetAnchors(backBtn.GetComponent<RectTransform>(), new HomeBounds(0f, 0f, 1f, 1f));

            var titleReg = EnsureChild(mainHolder, "TitleRegion").GetComponent<RectTransform>();
            SetAnchors(titleReg, BoosterShopLayout.Title);
            CreateText(titleReg, "Title", titleText, 30, Color.white);

            var coinsReg = EnsureChild(mainHolder, "CoinsRegion").GetComponent<RectTransform>();
            SetAnchors(coinsReg, BoosterShopLayout.Coins);
            var coinsBg = EnsureComponent<Image>(coinsReg.gameObject);
            coinsBg.sprite = LoadSprite("UI/button_dark.png");
            coinsBg.type = Image.Type.Sliced;
            coinsLbl = CreateText(coinsReg, "CoinsLabel", "0", 20, Color.yellow);
            SetAnchors(coinsLbl.GetComponent<RectTransform>(), new HomeBounds(0.05f, 0.1f, 0.72f, 0.9f));
            shopPlusBtn = CreateStyledButton(coinsReg, "ShopBtn", "+", LoadSprite("UI/button_green.png"), Color.white, 20);
            SetAnchors(shopPlusBtn.GetComponent<RectTransform>(), new HomeBounds(0.75f, 0.1f, 0.98f, 0.9f));

            statusLbl = CreateText(mainHolder, "StatusLabel", string.Empty, 16, Color.yellow);
            SetAnchors(statusLbl.GetComponent<RectTransform>(), new HomeBounds(0.22f, 0.85f, 0.78f, 0.92f));

            return panel;
        }

        private static (GameObject, V5BoosterShop, V5ScrollTapGuard) BuildBoosterShopPanel(Transform canvas)
        {
            var panel = BuildFullBleedModalShell(canvas, "BoosterShopPanel", "BOOSTERS",
                out var root, out var backBtn, out var shopBtn, out var coinsLbl, out var statusLbl);

            var invReg = EnsureChild(root, "InventoryRegion").GetComponent<RectTransform>();
            SetAnchors(invReg, BoosterShopLayout.Inventory);

            var icons = new[]
            {
                LoadSprite("Boosters/BoosterIcon-Unzoom.psd"),
                LoadSprite("Boosters/BoosterIcon-Magnet.psd"),
                LoadSprite("Boosters/BoosterIcon-ScoreMultiplier.psd"),
                LoadSprite("Boosters/BoosterIcon-ExtraSpeed.psd")
            };
            var invBindings = new List<V5BoosterShop.InventoryBinding>();
            for (int i = 0; i < 4; i++)
            {
                var slot = EnsureChild(invReg, "Inv_" + i).GetComponent<RectTransform>();
                SetAnchors(slot, new HomeBounds(i * 0.25f, 0f, (i + 1) * 0.25f, 1f));
                var ico = EnsureChild(slot, "Icon");
                var icoImg = EnsureComponent<Image>(ico);
                icoImg.sprite = icons[i];
                icoImg.preserveAspect = true;
                SetAnchors(ico.GetComponent<RectTransform>(), new HomeBounds(0.05f, 0.15f, 0.45f, 0.85f));
                var cnt = CreateText(slot, "Count", "x0", 18, Color.white);
                SetAnchors(cnt.GetComponent<RectTransform>(), new HomeBounds(0.45f, 0.1f, 0.95f, 0.9f));
                invBindings.Add(new V5BoosterShop.InventoryBinding { kind = (HudBooster)i, count = cnt });
            }

            var scrollBarReg = EnsureChild(root, "ScrollbarRegion").GetComponent<RectTransform>();
            SetAnchors(scrollBarReg, BoosterShopLayout.Scrollbar);
            EnsureComponent<Image>(scrollBarReg.gameObject).sprite = LoadSprite("UI/slider_fill_yellow.png");

            var scrollGo = EnsureChild(root, "ScrollView");
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            SetAnchors(scrollRt, new HomeBounds(0.01f, 0.05f, 0.99f, 0.65f));
            var scroll = EnsureComponent<ScrollRect>(scrollGo);
            scroll.horizontal = true; scroll.vertical = false;
            var tapGuard = EnsureComponent<V5ScrollTapGuard>(scrollGo);

            var vpGo = EnsureChild(scrollGo.transform, "Viewport");
            var vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero; vpRt.offsetMax = Vector2.zero;
            EnsureComponent<Image>(vpGo).color = new Color(0f, 0f, 0f, 0.01f);
            EnsureComponent<Mask>(vpGo).showMaskGraphic = false;

            var contentGo = EnsureChild(vpGo.transform, "Content");
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 0f);
            contentRt.anchorMax = new Vector2(0f, 1f);
            contentRt.pivot = new Vector2(0f, 0.5f);
            contentRt.sizeDelta = new Vector2(2200f, 0f);
            var hlg = EnsureComponent<HorizontalLayoutGroup>(contentGo);
            hlg.spacing = 12f;
            hlg.padding = new RectOffset(24, 24, 8, 8);
            hlg.childControlWidth = false; hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            var csf = EnsureComponent<ContentSizeFitter>(contentGo);
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = vpRt;
            scroll.content = contentRt;

            var cardBindings = new List<V5BoosterShop.CardBinding>();
            for (int i = 0; i < 8; i++)
            {
                var kind = BoosterShopCatalog.KindAt(i);
                var offer = BoosterShopCatalog.OfferAt(i);
                var cardGo = EnsureChild(contentRt, $"BoosterCard_{i}_{kind}_{offer}");
                var cardRt = cardGo.GetComponent<RectTransform>();
                cardRt.sizeDelta = ShopCardSize;
                var bg = EnsureComponent<Image>(cardGo);
                bg.sprite = LoadSprite("NewUI/CardFrame02.png") ?? CreateSolidSprite();
                bg.type = Image.Type.Sliced;

                var titleTxt = CreateText(cardRt, "Title", BoosterShopCatalog.Title(kind), 28, Color.white);
                SetAnchors(titleTxt.GetComponent<RectTransform>(), new HomeBounds(0.06f, 0.80f, 0.94f, 0.95f));

                var artGo = EnsureChild(cardRt, "Art");
                var artImg = EnsureComponent<Image>(artGo);
                artImg.sprite = icons[(int)kind];
                artImg.preserveAspect = true;
                SetAnchors(artGo.GetComponent<RectTransform>(), new HomeBounds(0.15f, 0.42f, 0.85f, 0.78f));

                var qtyTxt = CreateText(cardRt, "Qty", "x1", 24, Color.cyan);
                SetAnchors(qtyTxt.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.30f, 0.92f, 0.41f));

                var priceTxt = CreateText(cardRt, "Price", string.Empty, 25, Color.yellow);
                SetAnchors(priceTxt.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.18f, 0.92f, 0.29f));

                var btn = CreateStyledButton(cardRt, "ActionBtn", offer == BoosterOffer.Coin ? "Buy" : "Watch",
                    LoadSprite(offer == BoosterOffer.Coin ? "UI/button_green.png" : "UI/button_purple.png"), Color.white, 25);
                SetAnchors(btn.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.03f, 0.92f, 0.17f));
                var actionLbl = btn.GetComponentInChildren<Text>();

                cardBindings.Add(new V5BoosterShop.CardBinding
                {
                    kind = kind, offer = offer, region = cardRt, artwork = artImg,
                    ownedIcon = icons[(int)kind], title = titleTxt, quantity = qtyTxt,
                    price = priceTxt, actionLabel = actionLbl, action = btn
                });

                if (offer == BoosterOffer.Coin)
                {
                    var orGo = EnsureChild(contentRt, "OR_" + kind);
                    orGo.GetComponent<RectTransform>().sizeDelta = new Vector2(56f, ShopCardSize.y);
                    CreateText(orGo.transform, "OrText", "OR", 22, Color.white);
                }
            }

            var shopComp = EnsureComponent<V5BoosterShop>(panel);
            SetPrivateField(shopComp, "root", root);
            SetPrivateField(shopComp, "backRegion", root.Find("BackRegion"));
            SetPrivateField(shopComp, "titleRegion", root.Find("TitleRegion"));
            SetPrivateField(shopComp, "coinsRegion", root.Find("CoinsRegion"));
            SetPrivateField(shopComp, "inventoryRegion", invReg);
            SetPrivateField(shopComp, "scrollbarRegion", scrollBarReg);
            SetPrivateField(shopComp, "scroll", scroll);
            SetPrivateField(shopComp, "inventory", invBindings.ToArray());
            SetPrivateField(shopComp, "cards", cardBindings.ToArray());
            SetPrivateField(shopComp, "coinsLabel", coinsLbl);
            SetPrivateField(shopComp, "statusLabel", statusLbl);
            SetPrivateField(shopComp, "backButton", backBtn);
            SetPrivateField(shopComp, "shopButton", shopBtn);
            EditorUtility.SetDirty(shopComp);

            return (panel, shopComp, tapGuard);
        }

        private static (GameObject, V5CoinShop, V5ScrollTapGuard) BuildCoinShopPanel(Transform canvas)
        {
            var panel = BuildFullBleedModalShell(canvas, "CoinShopPanel", "SHOP",
                out var root, out var backBtn, out var unusedShopPlus, out var coinsLbl, out var statusLbl);
            unusedShopPlus.gameObject.SetActive(false);

            var invReg = EnsureChild(root, "InventoryRegion").GetComponent<RectTransform>();
            SetAnchors(invReg, CoinShopLayout.Inventory);
            var icons = new[]
            {
                LoadSprite("Boosters/BoosterIcon-Unzoom.psd"),
                LoadSprite("Boosters/BoosterIcon-Magnet.psd"),
                LoadSprite("Boosters/BoosterIcon-ScoreMultiplier.psd"),
                LoadSprite("Boosters/BoosterIcon-ExtraSpeed.psd")
            };
            var countLabels = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var slot = EnsureChild(invReg, "Inv_" + i).GetComponent<RectTransform>();
                SetAnchors(slot, new HomeBounds(i * 0.25f, 0f, (i + 1) * 0.25f, 1f));
                var ico = EnsureChild(slot, "Icon");
                var icoImg = EnsureComponent<Image>(ico);
                icoImg.sprite = icons[i];
                icoImg.preserveAspect = true;
                SetAnchors(ico.GetComponent<RectTransform>(), new HomeBounds(0.05f, 0.15f, 0.45f, 0.85f));
                countLabels[i] = CreateText(slot, "Count", "x0", 18, Color.white);
                SetAnchors(countLabels[i].GetComponent<RectTransform>(), new HomeBounds(0.45f, 0.1f, 0.95f, 0.9f));
            }

            var restoreBtn = CreateStyledButton(root, "RestoreBtn", "Restore", LoadSprite("UI/button_blue.png"), Color.white, 16);
            SetAnchors(restoreBtn.GetComponent<RectTransform>(), new HomeBounds(0.01f, 0.72f, 0.13f, 0.82f));

            var scrollGo = EnsureChild(root, "ScrollView");
            SetAnchors(scrollGo.GetComponent<RectTransform>(), new HomeBounds(0.01f, 0.05f, 0.99f, 0.65f));
            var scroll = EnsureComponent<ScrollRect>(scrollGo);
            scroll.horizontal = true; scroll.vertical = false;
            var tapGuard = EnsureComponent<V5ScrollTapGuard>(scrollGo);

            var vpGo = EnsureChild(scrollGo.transform, "Viewport");
            var vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero; vpRt.offsetMax = Vector2.zero;
            EnsureComponent<Image>(vpGo).color = new Color(0f, 0f, 0f, 0.01f);
            EnsureComponent<Mask>(vpGo).showMaskGraphic = false;

            var contentGo = EnsureChild(vpGo.transform, "Content");
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 0f); contentRt.anchorMax = new Vector2(0f, 1f);
            contentRt.pivot = new Vector2(0f, 0.5f); contentRt.sizeDelta = new Vector2(2200f, 0f);
            var hlg = EnsureComponent<HorizontalLayoutGroup>(contentGo);
            hlg.spacing = 12f; hlg.padding = new RectOffset(24, 24, 8, 8);
            hlg.childControlWidth = false; hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            EnsureComponent<ContentSizeFitter>(contentGo).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = vpRt; scroll.content = contentRt;

            // Card 0: Free Coins
            var freeCard = EnsureChild(contentRt, "FreeCoinsCard").GetComponent<RectTransform>();
            freeCard.sizeDelta = ShopCardSize;
            var freeBg = EnsureComponent<Image>(freeCard.gameObject);
            freeBg.sprite = LoadSprite("NewUI/CardFrame03.png") ?? CreateSolidSprite();
            freeBg.type = Image.Type.Sliced;
            var ft = CreateText(freeCard, "Title", "Free Coins", 28, Color.white);
            SetAnchors(ft.GetComponent<RectTransform>(), new HomeBounds(0.06f, 0.80f, 0.94f, 0.95f));
            var freeArt = EnsureChild(freeCard, "Art");
            var faImg = EnsureComponent<Image>(freeArt);
            faImg.sprite = LoadSprite("Menu/Coin-v1.png");
            faImg.preserveAspect = true;
            SetAnchors(freeArt.GetComponent<RectTransform>(), new HomeBounds(0.15f, 0.40f, 0.85f, 0.78f));
            var fp = CreateText(freeCard, "Desc", "100 Coins (Video)", 25, Color.yellow);
            SetAnchors(fp.GetComponent<RectTransform>(), new HomeBounds(0.06f, 0.20f, 0.94f, 0.36f));
            var freeBtn = CreateStyledButton(freeCard, "FreeBtn", "Watch", LoadSprite("UI/button_green.png"), Color.white, 25);
            SetAnchors(freeBtn.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.03f, 0.92f, 0.17f));

            var offerArts = new[]
            {
                CreateSolidSprite(),
                LoadSprite("Menu/Coin-v1.png"),
                LoadSprite("Menu/Coin-v2.png"),
                LoadSprite("Menu/Coin-v3.png"),
                LoadSprite("Menu/BoostersMenuIcon-v2.png"),
                LoadSprite("SnakeHeads/Head-01.psd"),
                LoadSprite("UI/common_icon_trophy.png"),
                LoadSprite("UI/Crown_ (1).png")
            };
            var cardList = new List<V5CoinShop.Card>();
            for (int i = 0; i < 8; i++)
            {
                var offer = (LogicalPaidOffer)i;
                var cardGo = EnsureChild(contentRt, "OfferCard_" + offer);
                var cardRt = cardGo.GetComponent<RectTransform>();
                cardRt.sizeDelta = ShopCardSize;
                var bg = EnsureComponent<Image>(cardGo);
                bg.sprite = LoadSprite("NewUI/CardFrame04.png") ?? CreateSolidSprite();
                bg.type = Image.Type.Sliced;

                var titleTxt = CreateText(cardRt, "Title", offer.ToString(), 28, Color.white);
                SetAnchors(titleTxt.GetComponent<RectTransform>(), new HomeBounds(0.06f, 0.80f, 0.94f, 0.95f));
                var artGo = EnsureChild(cardRt, "Art");
                var artImg = EnsureComponent<Image>(artGo);
                artImg.sprite = offerArts[i] ?? LoadSprite("Menu/Coin-v1.png");
                artImg.preserveAspect = true;
                SetAnchors(artGo.GetComponent<RectTransform>(), new HomeBounds(0.15f, 0.38f, 0.85f, 0.78f));
                if (offer == LogicalPaidOffer.RemoveAds)
                {
                    artImg.color = new Color(0.14f, 0.23f, 0.37f, 1f);
                    var badge = CreateText(artGo.transform, "NoAdsBadge", "AD", 48, Color.white);
                    SetAnchors(badge.GetComponent<RectTransform>(), new HomeBounds(0.15f, 0.15f, 0.85f, 0.85f));
                    var slash = EnsureChild(artGo.transform, "NoAdsSlash");
                    var stripe = EnsureComponent<Image>(slash);
                    stripe.sprite = null;
                    stripe.color = new Color(1f, 0.43f, 0.38f, 1f);
                    stripe.raycastTarget = false;
                    var slashRt = slash.GetComponent<RectTransform>();
                    SetAnchors(slashRt, new HomeBounds(0.28f, 0.46f, 0.72f, 0.54f));
                    slashRt.localRotation = Quaternion.Euler(0f, 0f, 40f);
                }
                var priceTxt = CreateText(cardRt, "Price", "Unavailable", 25, Color.yellow);
                SetAnchors(priceTxt.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.18f, 0.92f, 0.34f));
                var btn = CreateStyledButton(cardRt, "ActionBtn", "Unavailable", LoadSprite("UI/button_gray.png"), Color.white, 25);
                SetAnchors(btn.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.03f, 0.92f, 0.17f));

                cardList.Add(new V5CoinShop.Card
                {
                    offer = offer, region = cardRt, art = artImg,
                    ownedArt = artImg.sprite, title = titleTxt, price = priceTxt,
                    actionLabel = btn.GetComponentInChildren<Text>(), action = btn
                });
            }

            var coinComp = EnsureComponent<V5CoinShop>(panel);
            SetPrivateField(coinComp, "scroll", scroll);
            SetPrivateField(coinComp, "freeRegion", freeCard);
            SetPrivateField(coinComp, "freeButton", freeBtn);
            SetPrivateField(coinComp, "restoreButton", restoreBtn);
            SetPrivateField(coinComp, "backButton", backBtn);
            SetPrivateField(coinComp, "coinsLabel", coinsLbl);
            SetPrivateField(coinComp, "statusLabel", statusLbl);
            SetPrivateField(coinComp, "counts", countLabels);
            SetPrivateField(coinComp, "cards", cardList.ToArray());
            EditorUtility.SetDirty(coinComp);

            return (panel, coinComp, tapGuard);
        }

        private static (GameObject, V5CloudStatus, Button, Text) BuildCloudStatusPanel(Transform canvas)
        {
            var panel = EnsureChild(canvas, "CloudStatusPanel");
            panel.SetActive(false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
            EnsureComponent<Image>(panel).color = new Color(0.04f, 0.07f, 0.13f, 0.92f);

            var mh = EnsureChild(panel.transform, "MainHolder").GetComponent<RectTransform>();
            SetAnchors(mh, new HomeBounds(0.15f, 0.15f, 0.85f, 0.85f));
            var boxBg = EnsureComponent<Image>(mh.gameObject);
            boxBg.sprite = LoadSprite("UI/Panel.png") ?? CreateSolidSprite();
            boxBg.type = Image.Type.Sliced;

            CreateText(mh, "Title", "PLAY GAMES CLOUD SAVE", 28, Color.white);
            var statusLbl = CreateText(mh, "StatusLabel", "Play Games unavailable — local mode", 20, Color.yellow);
            SetAnchors(statusLbl.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.62f, 0.92f, 0.78f));

            var detailTxt = CreateText(mh, "DetailLabel", "Offline guest mode active. Local two-generation save is preserved.", 16, Color.white);
            SetAnchors(detailTxt.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.45f, 0.92f, 0.60f));

            var refreshBtn = CreateStyledButton(mh, "RefreshBtn", "Check Cloud", LoadSprite("UI/button_blue.png"), Color.white, 18);
            SetAnchors(refreshBtn.GetComponent<RectTransform>(), new HomeBounds(0.15f, 0.10f, 0.45f, 0.24f));

            var closeBtn = CreateStyledButton(mh, "CloseBtn", "Close", LoadSprite("UI/button_orange.png"), Color.white, 18);
            SetAnchors(closeBtn.GetComponent<RectTransform>(), new HomeBounds(0.55f, 0.10f, 0.85f, 0.24f));

            var conflictPanel = EnsureChild(mh, "ConflictPanel");
            conflictPanel.SetActive(false);
            SetAnchors(conflictPanel.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.26f, 0.92f, 0.60f));
            var localSum = CreateText(conflictPanel.transform, "LocalSummary", string.Empty, 16, Color.white);
            SetAnchors(localSum.GetComponent<RectTransform>(), new HomeBounds(0.02f, 0.35f, 0.48f, 0.95f));
            var remoteSum = CreateText(conflictPanel.transform, "RemoteSummary", string.Empty, 16, Color.cyan);
            SetAnchors(remoteSum.GetComponent<RectTransform>(), new HomeBounds(0.52f, 0.35f, 0.98f, 0.95f));
            var keepBtn = CreateStyledButton(conflictPanel.transform, "KeepLocalBtn", "Keep Local", LoadSprite("UI/button_green.png"), Color.white, 16);
            SetAnchors(keepBtn.GetComponent<RectTransform>(), new HomeBounds(0.08f, 0.04f, 0.42f, 0.30f));
            var useBtn = CreateStyledButton(conflictPanel.transform, "UseCloudBtn", "Use Cloud", LoadSprite("UI/button_purple.png"), Color.white, 16);
            SetAnchors(useBtn.GetComponent<RectTransform>(), new HomeBounds(0.58f, 0.04f, 0.92f, 0.30f));

            var cloudComp = EnsureComponent<V5CloudStatus>(panel);
            SetPrivateField(cloudComp, "statusLabel", statusLbl);
            SetPrivateField(cloudComp, "localSummary", localSum);
            SetPrivateField(cloudComp, "remoteSummary", remoteSum);
            SetPrivateField(cloudComp, "conflictPanel", conflictPanel);
            SetPrivateField(cloudComp, "keepLocal", keepBtn);
            SetPrivateField(cloudComp, "useCloud", useBtn);
            SetPrivateField(cloudComp, "refresh", refreshBtn);
            EditorUtility.SetDirty(cloudComp);

            return (panel, cloudComp, closeBtn, detailTxt);
        }

        // -------------------------------------------------------------------------
        // 3. SKINS SCENE (V5-20 R2 Top Row Carousel + Lower DemoSnake Preview + Blue/Green/Purple)
        // -------------------------------------------------------------------------
        private static void IntegrateSkinsScene()
        {
            var scene = EditorSceneManager.OpenScene(SceneRoot + "Skins.unity", OpenSceneMode.Single);
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            if (!canvas) throw new Exception("Skins Canvas missing");

            var backBtn = canvas.transform.Find("BackButton") as RectTransform;
            if (backBtn) SetAnchors(backBtn, SkinShopLayout.Back);

            var label = canvas.transform.Find("SceneLabel") as RectTransform;
            if (label) SetAnchors(label, SkinShopLayout.Title);

            var pInfo = canvas.transform.Find("PlayerInfo") as RectTransform;
            if (pInfo) SetAnchors(pInfo, SkinShopLayout.Coins);

            var skinsScroll = canvas.transform.Find("Skins") as RectTransform;
            if (skinsScroll)
            {
                skinsScroll.anchorMin = new Vector2(0f, 0.42f);
                skinsScroll.anchorMax = new Vector2(1f, 0.82f);
                skinsScroll.offsetMin = Vector2.zero;
                skinsScroll.offsetMax = Vector2.zero;
            }

            var demoSnake = UnityEngine.Object.FindFirstObjectByType<DemoSnake>(FindObjectsInactive.Include);
            if (demoSnake)
            {
                demoSnake.transform.position = new Vector3(0f, -2.9f, 0f);
            }

            // Ensure SkinItem prefab uses R2 Buy (purple), Use (green), In Use (blue) button sprites
            var prefabPath = "Assets/SnakeWarzIO/Prefabs/HUD/SkinItem.prefab";
            var prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var item = prefabRoot.GetComponent<ShopItemController>();
                if (item)
                {
                    var purple = LoadSprite("UI/button_purple.png");
                    var green = LoadSprite("UI/button_green.png");
                    var blue = LoadSprite("UI/button_blue.png");
                    if (purple && green && blue)
                        item.buttonSprites = new[] { purple, green, blue };
                }
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            EditorSceneManager.SaveScene(scene);
        }

        // -------------------------------------------------------------------------
        // 4. GAME SCENE (V5-03 Loading Bar + V5-09 Pause Button & Pause Panel)
        // -------------------------------------------------------------------------
        private static void IntegrateGameScene()
        {
            var scene = EditorSceneManager.OpenScene(SceneRoot + "Game.unity", OpenSceneMode.Single);
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            var gc = UnityEngine.Object.FindFirstObjectByType<GameController>(FindObjectsInactive.Include);
            if (!canvas || !gc) throw new Exception("Game Canvas or GameController missing");

            // Add V5LoadingView bar to LoadingPanel
            var loadingPanel = canvas.transform.Find("LoadingPanel");
            if (loadingPanel)
            {
                var barRoot = EnsureChild(loadingPanel, "V5LoadingBar");
                var brt = barRoot.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(0.2f, 0.08f);
                brt.anchorMax = new Vector2(0.8f, 0.14f);
                brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
                EnsureComponent<Image>(barRoot).color = new Color(0.1f, 0.15f, 0.25f, 0.9f);

                var fillGo = EnsureChild(barRoot.transform, "Fill");
                var frt = fillGo.GetComponent<RectTransform>();
                frt.anchorMin = new Vector2(0.01f, 0.15f);
                frt.anchorMax = new Vector2(0.99f, 0.85f);
                frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
                var fillImg = EnsureComponent<Image>(fillGo);
                fillImg.sprite = LoadSprite("UI/slider_fill_yellow.png");
                fillImg.type = Image.Type.Filled;
                fillImg.fillMethod = Image.FillMethod.Horizontal;
                fillImg.fillAmount = 0f;

                var statusTxt = CreateText(barRoot.transform, "StatusText", "Preparing arena...", 18, Color.white);
                SetAnchors(statusTxt.GetComponent<RectTransform>(), new HomeBounds(0f, 1.05f, 0.75f, 1.8f));
                var pctTxt = CreateText(barRoot.transform, "PercentText", "0%", 18, Color.yellow);
                SetAnchors(pctTxt.GetComponent<RectTransform>(), new HomeBounds(0.75f, 1.05f, 1f, 1.8f));

                var lv = EnsureComponent<V5LoadingView>(loadingPanel.gameObject);
                SetPrivateField(lv, "progressFill", fillImg);
                SetPrivateField(lv, "progressLabel", pctTxt);
                SetPrivateField(lv, "statusLabel", statusTxt);
                EditorUtility.SetDirty(lv);
            }

            // Add top-left Pause button & full-bleed PausePanel (V5-09)
            var pauseBtn = CreateStyledButton(canvas.transform, "V5PauseButton", "||", LoadSprite("UI/button_blue.png"), Color.white, 22);
            SetAnchors(pauseBtn.GetComponent<RectTransform>(), new HomeBounds(0.015f, 0.62f, 0.075f, 0.72f));

            var pausePanel = EnsureChild(canvas.transform, "PausePanel");
            pausePanel.SetActive(false);
            var pprt = pausePanel.GetComponent<RectTransform>();
            pprt.anchorMin = Vector2.zero; pprt.anchorMax = Vector2.one;
            pprt.offsetMin = Vector2.zero; pprt.offsetMax = Vector2.zero;
            EnsureComponent<Image>(pausePanel).color = new Color(0.04f, 0.07f, 0.14f, 0.86f);

            var box = EnsureChild(pausePanel.transform, "MainHolder").GetComponent<RectTransform>();
            SetAnchors(box, new HomeBounds(0.28f, 0.22f, 0.72f, 0.78f));
            var boxImg = EnsureComponent<Image>(box.gameObject);
            boxImg.sprite = LoadSprite("UI/Panel.png") ?? CreateSolidSprite();
            boxImg.type = Image.Type.Sliced;

            var title = CreateText(box, "Title", "PAUSED", 34, Color.white);
            SetAnchors(title.GetComponent<RectTransform>(), new HomeBounds(0.1f, 0.72f, 0.9f, 0.92f));
            var modeLbl = CreateText(box, "ModeHeader", "Quick Play", 20, Color.yellow);
            SetAnchors(modeLbl.GetComponent<RectTransform>(), new HomeBounds(0.1f, 0.56f, 0.9f, 0.70f));

            var resumeBtn = CreateStyledButton(box, "ResumeBtn", "RESUME", LoadSprite("UI/button_green.png"), Color.white, 24);
            SetAnchors(resumeBtn.GetComponent<RectTransform>(), new HomeBounds(0.15f, 0.30f, 0.85f, 0.50f));
            var homeBtn = CreateStyledButton(box, "HomeBtn", "HOME", LoadSprite("UI/button_orange.png"), Color.white, 24);
            SetAnchors(homeBtn.GetComponent<RectTransform>(), new HomeBounds(0.15f, 0.08f, 0.85f, 0.26f));

            gc.pausePanel = pausePanel;
            EditorUtility.SetDirty(gc);

            var host = EnsureComponent<V5GameHost>(gc.gameObject);
            host.pauseButton = pauseBtn;
            host.resumeButton = resumeBtn;
            host.homeButton = homeBtn;
            host.modeHeaderLabel = modeLbl;
            EditorUtility.SetDirty(host);

            // Keep LoadingPanel & GameoverPanel above PausePanel in sibling order
            if (loadingPanel) loadingPanel.SetAsLastSibling();
            var goPanel = canvas.transform.Find("GameoverPanel");
            if (goPanel) goPanel.SetAsLastSibling();

            EditorSceneManager.SaveScene(scene);
        }
    }
}
