using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Strike3D
{
    /// <summary>
    /// Runtime-built UGUI interface: tactical HUD (hostiles, health, ammo, score,
    /// minimap, crosshair, hit markers, damage vignette, wave banners and notices)
    /// plus the ready / paused / game-over overlays and buttons.
    /// </summary>
    public class HudController : MonoBehaviour
    {
        // Web palette
        static readonly Color ColCyan = new Color32(76, 201, 240, 255);
        static readonly Color ColOrange = new Color32(255, 138, 92, 255);
        static readonly Color ColAmber = new Color32(255, 209, 102, 255);
        static readonly Color ColPink = new Color32(247, 37, 133, 255);
        static readonly Color ColRed = new Color32(255, 93, 71, 255);
        static readonly Color ColGreen = new Color32(6, 214, 160, 255);
        static readonly Color ColText = new Color32(225, 244, 255, 255);
        static readonly Color ColMuted = new Color32(150, 170, 200, 255);
        static readonly Color ColHostile = new Color32(255, 177, 153, 255);
        static readonly Color ColNotice = new Color32(157, 255, 223, 255);
        static readonly Color ColPanel = new Color(0.027f, 0.039f, 0.075f, 0.78f);
        static readonly Color ColNavy = new Color(0.043f, 0.067f, 0.125f, 1f);

        const float MapW = 144f;
        const float MapH = 150f;

        GameManager game;
        Font font;
        Sprite roundedSprite;
        Sprite circleSprite;
        Sprite triangleSprite;
        Sprite hitMarkerSprite;
        Sprite vignetteSprite;

        // Root objects
        GameObject gameplayRoot;
        GameObject overlayRoot;
        GameObject backdropGo;
        GameObject readyGroup;
        GameObject pausedGroup;
        GameObject overGroup;

        // Gameplay HUD widgets
        Text hostilesText;
        RectTransform healthFillRect;
        Image healthFillImage;
        Text healthValueText;
        Text scoreValueText;
        Text waveValueText;
        Text bestValueText;
        Text ammoValueText;
        Text ammoLabelText;
        RectTransform ammoFillRect;
        Image ammoFillImage;
        Text hintText;

        // Minimap
        RawImage minimapImage;
        Texture2D minimapTexture;
        RectTransform mapContent;
        Image playerMarker;
        readonly List<Image> pickupMarkers = new List<Image>();
        readonly List<Image> enemyMarkers = new List<Image>();

        // Crosshair / hit marker
        RectTransform crosshairRoot;
        Image crosshairLeft, crosshairRight, crosshairTop, crosshairBottom, crosshairDot;
        GameObject hitMarkerGo;
        Image hitMarkerImage;

        // Banners / notices / damage feedback
        GameObject bannerGo;
        CanvasGroup bannerGroup;
        Text bannerText;
        float bannerTimer, bannerTotal;
        GameObject noticeGo;
        CanvasGroup noticeGroup;
        Text noticeText;
        float noticeTimer, noticeTotal;

        Image damageVignetteImage;
        float damageFlash;
        RectTransform damageRing;
        GameObject damageDirGo;
        Image damageDirImage;
        float damageDirTimer, damageDirTotal;

        float hitTimer;
        Color hitColor = Color.white;
        bool hitKill;

        // Overlay texts
        Text readyBestText;
        Text overStatsText;
        Text overNewBestText;
        Text overSubText;
        GameState previousState = GameState.Ready;

        GameObject capturePromptGo;
        CanvasGroup capturePromptGroup;

        // ------------------------------------------------------------------ factory
        public static HudController Create(Transform parent, GameManager owner)
        {
            var go = new GameObject("HUD");
            go.transform.SetParent(parent, false);
            var hud = go.AddComponent<HudController>();
            hud.game = owner;
            hud.Build();
            return hud;
        }

        void Awake()
        {
            // Build() is invoked by Create after the owner reference is assigned.
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            LoadFont();
            CreateSprites();

            // Event system for UI buttons.
            if (EventSystem.current == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.transform.SetParent(transform, false);
                var es = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
                es.sendNavigationEvents = false;
            }
            else
            {
                EventSystem.current.sendNavigationEvents = false;
            }

            // Canvas
            var canvasGo = new GameObject("HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;

            var rootRect = (RectTransform)canvasGo.transform;

            BuildGameplayHud(rootRect);
            BuildOverlay(rootRect);

            RefreshState();
        }

        void LoadFont()
        {
            font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { font = null; }
            if (font == null)
            {
                try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { font = null; }
            }
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "DejaVu Sans", "Liberation Sans" }, 16);
            }
        }

        void CreateSprites()
        {
            roundedSprite = MakeRoundedSprite(16, 64);
            circleSprite = MakeCircleSprite(32);
            triangleSprite = MakeTriangleSprite(32);
            hitMarkerSprite = MakeHitMarkerSprite(64);
            vignetteSprite = MakeVignetteSprite(128);
        }

        // ------------------------------------------------------------------ gameplay HUD
        void BuildGameplayHud(RectTransform root)
        {
            gameplayRoot = NewRect("GameplayHUD", root).gameObject;
            Stretch((RectTransform)gameplayRoot.transform);
            var gp = (RectTransform)gameplayRoot.transform;

            // Damage vignette sits at the back of the HUD.
            damageVignetteImage = NewImage("DamageVignette", gp, vignetteSprite, new Color(0.97f, 0.15f, 0.4f, 0f), false);
            Stretch(damageVignetteImage.rectTransform);

            // ---- Top-left: hostiles badge + health bar
            var hostilesPanel = CreatePanel(gp, "HostilesPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -24f), new Vector2(220f, 40f), ColPanel);
            hostilesText = CreateText(hostilesPanel, "HostilesText", "HOSTILES 00", 18, ColHostile, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(-28f, 0f), FontStyle.Bold, false);

            var healthPanel = CreatePanel(gp, "HealthPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -70f), new Vector2(220f, 28f), ColPanel);
            var healthTrack = CreatePanel(healthPanel, "HealthTrack", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(12f, 0f), new Vector2(144f, 8f), new Color(1f, 1f, 1f, 0.09f));
            var healthFill = NewImage("HealthFill", healthTrack, roundedSprite, ColGreen, false);
            healthFill.type = Image.Type.Sliced;
            healthFillImage = healthFill;
            healthFillRect = healthFill.rectTransform;
            healthFillRect.anchorMin = new Vector2(0f, 0f);
            healthFillRect.anchorMax = new Vector2(1f, 1f);
            healthFillRect.pivot = new Vector2(0f, 0.5f);
            healthFillRect.offsetMin = Vector2.zero;
            healthFillRect.offsetMax = Vector2.zero;

            healthValueText = CreateText(healthPanel, "HealthValue", "100", 15, ColText, TextAnchor.MiddleRight,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(52f, 22f), FontStyle.Bold, false);

            // ---- Top-right: stat strip + minimap
            var statsPanel = CreatePanel(gp, "StatsPanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -24f), new Vector2(258f, 66f), ColPanel);
            scoreValueText = CreateStatColumn(statsPanel, "SCORE", "0", ColText, 0f);
            waveValueText = CreateStatColumn(statsPanel, "WAVE", "01", ColCyan, 0.5f);
            bestValueText = CreateStatColumn(statsPanel, "BEST", "0", ColAmber, 1f);

            var mapPanel = CreatePanel(gp, "MinimapPanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -102f), new Vector2(164f, 170f), ColPanel);
            var mapRect = NewRect("MapContent", mapPanel);
            mapContent = mapRect;
            mapRect.anchorMin = new Vector2(0f, 1f);
            mapRect.anchorMax = new Vector2(0f, 1f);
            mapRect.pivot = new Vector2(0f, 1f);
            mapRect.anchoredPosition = new Vector2(10f, -10f);
            mapRect.sizeDelta = new Vector2(MapW, MapH);

            BuildMinimapTexture();
            var rawGo = NewRect("MapImage", mapRect);
            minimapImage = rawGo.gameObject.AddComponent<RawImage>();
            minimapImage.texture = minimapTexture;
            minimapImage.color = Color.white;
            minimapImage.raycastTarget = false;
            minimapImage.uvRect = new Rect(0f, 0f, 1f, 1f);
            Stretch(minimapImage.rectTransform);

            var pickupLayer = NewRect("PickupMarkers", mapRect);
            Stretch(pickupLayer);
            var enemyLayer = NewRect("EnemyMarkers", mapRect);
            Stretch(enemyLayer);
            var playerGo = NewRect("PlayerMarker", mapRect).gameObject;
            playerMarker = playerGo.AddComponent<Image>();
            playerMarker.sprite = triangleSprite;
            playerMarker.color = ColCyan;
            playerMarker.raycastTarget = false;
            var prt = playerMarker.rectTransform;
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(0f, 0f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(11f, 13f);
            pickupMarkersLayer = pickupLayer;
            enemyMarkersLayer = enemyLayer;

            // A subtle border around the map panel.
            var mapBorder = CreatePanel(mapPanel, "MapOutline", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-2f, -2f), new Color(76f / 255f, 201f / 255f, 240f / 255f, 0.22f));
            mapBorder.transform.SetAsFirstSibling();

            // ---- Bottom-right: ammo panel
            var ammoPanel = CreatePanel(gp, "AmmoPanel", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 24f), new Vector2(258f, 68f), ColPanel);
            ammoLabelText = CreateText(ammoPanel, "AmmoLabel", "AMMO", 13, ColMuted, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(160f, 22f), FontStyle.Bold, false);
            ammoValueText = CreateText(ammoPanel, "AmmoValue", "40 / 40", 22, ColText, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -6f), new Vector2(160f, 28f), FontStyle.Bold, false);
            var ammoTrack = CreatePanel(ammoPanel, "AmmoTrack", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(16f, 14f), new Vector2(226f, 9f), new Color(1f, 1f, 1f, 0.09f));
            var ammoFill = NewImage("AmmoFill", ammoTrack, roundedSprite, ColAmber, false);
            ammoFill.type = Image.Type.Sliced;
            ammoFillImage = ammoFill;
            ammoFillRect = ammoFill.rectTransform;
            ammoFillRect.anchorMin = new Vector2(0f, 0f);
            ammoFillRect.anchorMax = new Vector2(1f, 1f);
            ammoFillRect.pivot = new Vector2(0f, 0.5f);
            ammoFillRect.offsetMin = Vector2.zero;
            ammoFillRect.offsetMax = Vector2.zero;

            // ---- Bottom-left: control hint
            hintText = CreateText(gp, "Hint", "WASD MOVE  ·  SHIFT SPRINT  ·  MOUSE LOOK  ·  LMB / SPACE FIRE  ·  P PAUSE", 12, new Color(0.66f, 0.74f, 0.86f, 0.55f),
                TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 22f), new Vector2(760f, 22f), FontStyle.Normal, false);

            // ---- Crosshair
            var cross = NewRect("Crosshair", gp);
            cross.anchorMin = new Vector2(0.5f, 0.5f);
            cross.anchorMax = new Vector2(0.5f, 0.5f);
            cross.pivot = new Vector2(0.5f, 0.5f);
            cross.anchoredPosition = Vector2.zero;
            cross.sizeDelta = new Vector2(64f, 64f);
            crosshairRoot = cross;

            crosshairLeft = CreateCrossLine(cross, "Left", new Vector2(0f, 0.5f), new Vector2(16f, 2f));
            crosshairRight = CreateCrossLine(cross, "Right", new Vector2(0f, 0.5f), new Vector2(16f, 2f));
            crosshairTop = CreateCrossLine(cross, "Top", new Vector2(0.5f, 0f), new Vector2(2f, 16f));
            crosshairBottom = CreateCrossLine(cross, "Bottom", new Vector2(0.5f, 0f), new Vector2(2f, 16f));

            var dotGo = NewRect("Dot", cross).gameObject;
            crosshairDot = dotGo.AddComponent<Image>();
            crosshairDot.sprite = circleSprite;
            crosshairDot.color = ColText;
            crosshairDot.raycastTarget = false;
            var drt = crosshairDot.rectTransform;
            drt.anchorMin = new Vector2(0.5f, 0.5f);
            drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = Vector2.zero;
            drt.sizeDelta = new Vector2(4f, 4f);

            var hitGo = NewRect("HitMarker", cross).gameObject;
            hitMarkerGo = hitGo;
            hitMarkerImage = hitGo.AddComponent<Image>();
            hitMarkerImage.sprite = hitMarkerSprite;
            hitMarkerImage.color = new Color(1f, 0.82f, 0.4f, 1f);
            hitMarkerImage.raycastTarget = false;
            var hrt = hitMarkerImage.rectTransform;
            hrt.anchorMin = new Vector2(0.5f, 0.5f);
            hrt.anchorMax = new Vector2(0.5f, 0.5f);
            hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.anchoredPosition = Vector2.zero;
            hrt.sizeDelta = new Vector2(46f, 46f);
            hitGo.SetActive(false);

            // ---- Banner + notice
            bannerGo = NewRect("Banner", gp).gameObject;
            var brt = (RectTransform)bannerGo.transform;
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -92f);
            brt.sizeDelta = new Vector2(1400f, 48f);
            bannerGroup = bannerGo.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 1f;
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;
            bannerText = CreateText(bannerGo.transform, "BannerText", "", 30, ColAmber, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, FontStyle.Bold, true);
            bannerGo.SetActive(false);

            noticeGo = NewRect("Notice", gp).gameObject;
            var nrt = (RectTransform)noticeGo.transform;
            nrt.anchorMin = new Vector2(0.5f, 1f);
            nrt.anchorMax = new Vector2(0.5f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0f, -140f);
            nrt.sizeDelta = new Vector2(900f, 30f);
            noticeGroup = noticeGo.AddComponent<CanvasGroup>();
            noticeGroup.alpha = 1f;
            noticeGroup.blocksRaycasts = false;
            noticeGroup.interactable = false;
            noticeText = CreateText(noticeGo.transform, "NoticeText", "", 18, ColNotice, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, FontStyle.Bold, true);
            noticeGo.SetActive(false);

            // ---- Directional damage indicator
            var ring = NewRect("DamageRing", gp);
            ring.anchorMin = new Vector2(0.5f, 0.5f);
            ring.anchorMax = new Vector2(0.5f, 0.5f);
            ring.pivot = new Vector2(0.5f, 0.5f);
            ring.anchoredPosition = Vector2.zero;
            ring.sizeDelta = Vector2.zero;
            damageRing = ring;

            var arrowGo = NewRect("DamageArrow", ring).gameObject;
            damageDirGo = arrowGo;
            damageDirImage = arrowGo.AddComponent<Image>();
            damageDirImage.sprite = triangleSprite;
            damageDirImage.color = new Color(1f, 0.25f, 0.35f, 0f);
            damageDirImage.raycastTarget = false;
            var art = damageDirImage.rectTransform;
            art.anchorMin = new Vector2(0.5f, 0.5f);
            art.anchorMax = new Vector2(0.5f, 0.5f);
            art.pivot = new Vector2(0.5f, 0.5f);
            art.anchoredPosition = new Vector2(0f, 165f);
            art.sizeDelta = new Vector2(24f, 26f);
            damageDirGo.SetActive(false);

            // ---- Cursor capture prompt (shown when playing without pointer lock)
            var promptRect = CreatePanel(gp, "CapturePrompt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -132f), new Vector2(360f, 44f), new Color(0.027f, 0.039f, 0.075f, 0.86f));
            capturePromptGo = promptRect.gameObject;
            capturePromptGroup = capturePromptGo.AddComponent<CanvasGroup>();
            capturePromptGroup.blocksRaycasts = false;
            capturePromptGroup.interactable = false;
            CreateText(promptRect, "CapturePromptText", "CLICK TO CAPTURE MOUSE", 16, ColCyan, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, FontStyle.Bold, false);
            capturePromptGo.SetActive(false);

            gameplayRoot.SetActive(false);
        }

        Transform pickupMarkersLayer;
        Transform enemyMarkersLayer;

        Text CreateStatColumn(Transform parent, string label, string initial, Color valueColor, float xAnchor)
        {
            var holder = NewRect(label + "Column", parent);
            holder.anchorMin = new Vector2(xAnchor, 0f);
            holder.anchorMax = new Vector2(xAnchor, 1f);
            holder.pivot = new Vector2(0.5f, 0.5f);
            holder.anchoredPosition = Vector2.zero;
            holder.sizeDelta = new Vector2(82f, 0f);

            CreateText(holder, "Label", label, 12, ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(0f, 0f), FontStyle.Bold, false);
            return CreateText(holder, "Value", initial, 22, valueColor, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0f, -3f), new Vector2(0f, 0f), FontStyle.Bold, false);
        }

        Image CreateCrossLine(Transform parent, string name, Vector2 pivot, Vector2 size)
        {
            var rt = NewRect("Cross" + name, parent);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = pivot;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = ColText;
            img.raycastTarget = false;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            sh.useGraphicAlpha = true;
            return img;
        }

        void BuildMinimapTexture()
        {
            const int px = 6;
            int w = MapData.Cols * px;
            int h = MapData.Rows * px;
            minimapTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            minimapTexture.name = "Strike3D Minimap";
            minimapTexture.filterMode = FilterMode.Point;
            minimapTexture.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[w * h];
            Color32 colWall = new Color32(88, 110, 152, 255);
            Color32 colEnergy = new Color32(140, 108, 200, 255);
            Color32 colHazard = new Color32(214, 160, 64, 255);
            Color32 colFloor = new Color32(18, 30, 50, 135);
            Color32 colProp = new Color32(104, 118, 142, 255);

            for (int row = 0; row < MapData.Rows; row++)
            {
                for (int col = 0; col < MapData.Cols; col++)
                {
                    char ch = MapData.CharAt(col, row);
                    Color32 c = colFloor;
                    if (ch == '#') c = colWall;
                    else if (ch == '=') c = colEnergy;
                    else if (ch == '%') c = colHazard;
                    else if (MapData.ExtraBlocked.Contains(new Vector2Int(col, row))) c = colProp;

                    int yBase = (MapData.Rows - 1 - row) * px;
                    // Mirror X so the top-down map has the same handedness as the 3D
                    // world (north / -Z points up, east / +X points left).
                    int xBase = (MapData.Cols - 1 - col) * px;
                    for (int dy = 0; dy < px; dy++)
                    {
                        for (int dx = 0; dx < px; dx++)
                        {
                            int idx = (yBase + dy) * w + (xBase + dx);
                            pixels[idx] = c;
                        }
                    }
                }
            }
            minimapTexture.SetPixels32(pixels);
            minimapTexture.Apply(false, false);
        }

        Vector2 CellToMap(Vector2 cell)
        {
            return new Vector2((1f - cell.x / MapData.Cols) * MapW, (1f - cell.y / MapData.Rows) * MapH);
        }

        // ------------------------------------------------------------------ overlays
        void BuildOverlay(RectTransform root)
        {
            overlayRoot = NewRect("Overlay", root).gameObject;
            Stretch((RectTransform)overlayRoot.transform);
            var ov = (RectTransform)overlayRoot.transform;

            var bg = NewRect("Backdrop", ov).gameObject;
            backdropGo = bg;
            var bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(5f / 255f, 8f / 255f, 18f / 255f, 0.78f);
            bgImg.raycastTarget = true;
            Stretch(bgImg.rectTransform);
            // Clicking anywhere on the overlay performs the primary action (deploy / resume / redeploy).
            var bgButton = bg.AddComponent<Button>();
            bgButton.targetGraphic = bgImg;
            bgButton.transition = Selectable.Transition.None;
            var bgNav = bgButton.navigation;
            bgNav.mode = Navigation.Mode.None;
            bgButton.navigation = bgNav;
            bgButton.onClick.AddListener(() =>
            {
                if (GameAudio.Instance != null) GameAudio.Instance.Play(Sfx.UiClick, 0.45f, 1f, 0.02f);
                if (game != null) game.PrimaryAction();
            });

            // ---------------- Ready screen
            readyGroup = NewRect("ReadyGroup", ov).gameObject;
            Stretch((RectTransform)readyGroup.transform);
            var rg = (RectTransform)readyGroup.transform;

            var readyTitle = CreateText(rg, "Title", "STRIKE 3D", 76, ColOrange, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), new Vector2(1300f, 100f), FontStyle.Bold, true);
            readyTitle.gameObject.AddComponent<Outline>().effectColor = new Color(0.1f, 0.02f, 0.01f, 0.55f);

            CreateText(rg, "Story", "Rogue war machines have overrun the neon grid. Clear every wave.", 21, new Color(0.76f, 0.8f, 0.9f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 48f), new Vector2(1300f, 34f), FontStyle.Normal, true);
            CreateText(rg, "DeployHint", "Click / Space / Enter to deploy  ·  Click the arena to capture the mouse", 17, ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(1300f, 28f), FontStyle.Normal, true);
            CreateText(rg, "Controls", "WASD move  ·  Mouse look  ·  LMB / Space fire  ·  Shift sprint  ·  Q / E turn  ·  P pause  ·  R restart", 17, ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(1400f, 28f), FontStyle.Normal, true);

            CreateButton(rg, "DEPLOY", new Vector2(0f, -118f), new Vector2(250f, 58f), ColOrange, ColNavy, () =>
            {
                if (game != null) game.PrimaryAction();
            });

            readyBestText = CreateText(rg, "ReadyBest", "BEST SCORE 0", 16, ColAmber, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(500f, 26f), FontStyle.Bold, true);

            CreateText(rg, "Footer", "UNITY EDITION  ·  TACTICAL ARENA SIMULATION", 12, new Color(0.55f, 0.62f, 0.75f, 0.55f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -242f), new Vector2(800f, 24f), FontStyle.Normal, false);

            // ---------------- Pause screen
            pausedGroup = NewRect("PausedGroup", ov).gameObject;
            Stretch((RectTransform)pausedGroup.transform);
            var pg = (RectTransform)pausedGroup.transform;

            CreateText(pg, "Title", "PAUSED", 66, ColAmber, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 118f), new Vector2(900f, 90f), FontStyle.Bold, true);
            CreateText(pg, "Line1", "Press P, Esc or click anywhere to resume", 20, new Color(0.76f, 0.8f, 0.9f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 42f), new Vector2(1100f, 30f), FontStyle.Normal, true);
            CreateText(pg, "Line2", "R restart  ·  Esc main menu  ·  Shift sprint", 16, ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(900f, 26f), FontStyle.Normal, true);

            CreateButton(pg, "RESUME", new Vector2(-224f, -100f), new Vector2(204f, 56f), ColAmber, ColNavy, () =>
            {
                if (game != null) game.PrimaryAction();
            });
            CreateButton(pg, "RESTART", new Vector2(0f, -100f), new Vector2(204f, 56f), new Color(0.12f, 0.16f, 0.26f, 0.96f), ColText, () =>
            {
                if (game != null) game.RestartRun();
            });
            CreateButton(pg, "MAIN MENU", new Vector2(224f, -100f), new Vector2(204f, 56f), new Color(0.12f, 0.16f, 0.26f, 0.96f), ColText, () =>
            {
                if (game != null) game.ReturnToMenu();
            });

            // ---------------- Game over screen
            overGroup = NewRect("OverGroup", ov).gameObject;
            Stretch((RectTransform)overGroup.transform);
            var og = (RectTransform)overGroup.transform;

            CreateText(og, "Title", "SYSTEM FAILURE", 66, ColPink, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 126f), new Vector2(1300f, 90f), FontStyle.Bold, true);
            overStatsText = CreateText(og, "Stats", "Score 0  ·  Wave 1  ·  Best 0", 24, ColText, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 52f), new Vector2(1300f, 36f), FontStyle.Bold, true);
            overNewBestText = CreateText(og, "NewBest", "NEW BEST!", 17, ColAmber, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(600f, 26f), FontStyle.Bold, true);
            overSubText = CreateText(og, "Sub", "Click / Space / Enter to redeploy  ·  R restart", 17, ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(1100f, 28f), FontStyle.Normal, true);

            CreateButton(og, "REDEPLOY", new Vector2(-132f, -112f), new Vector2(230f, 56f), ColPink, Color.white, () =>
            {
                if (game != null) game.PrimaryAction();
            });
            CreateButton(og, "MAIN MENU", new Vector2(132f, -112f), new Vector2(230f, 56f), new Color(0.12f, 0.16f, 0.26f, 0.96f), ColText, () =>
            {
                if (game != null) game.ReturnToMenu();
            });

            readyGroup.SetActive(false);
            pausedGroup.SetActive(false);
            overGroup.SetActive(false);
            overlayRoot.SetActive(false);
        }

        // ------------------------------------------------------------------ public API
        public void OnStateChanged()
        {
            if (game == null) return;
            GameState state = game.State;
            // Fresh run or returning to the title: clear leftover feedback.
            if (state == GameState.Ready || (state == GameState.Playing && previousState != GameState.Paused))
                ResetTransient();
            previousState = state;
            RefreshState();
        }

        public void RefreshState()
        {
            if (game == null) return;
            GameState state = game.State;
            bool gameplayVisible = state == GameState.Playing || state == GameState.Paused;
            if (gameplayRoot != null) gameplayRoot.SetActive(gameplayVisible);

            bool overlayVisible = state == GameState.Ready || state == GameState.Paused || state == GameState.Over;
            if (overlayRoot != null) overlayRoot.SetActive(overlayVisible);
            if (readyGroup != null) readyGroup.SetActive(state == GameState.Ready);
            if (pausedGroup != null) pausedGroup.SetActive(state == GameState.Paused);
            if (overGroup != null) overGroup.SetActive(state == GameState.Over);

            if (state == GameState.Ready && readyBestText != null)
                readyBestText.text = "BEST SCORE " + FormatNumber(game.BestScore);

            if (state == GameState.Over && overStatsText != null)
            {
                overStatsText.text = "Score " + FormatNumber(game.Score) + "  ·  Wave " + Mathf.Max(1, game.Wave) + "  ·  Best " + FormatNumber(game.BestScore);
                if (overNewBestText != null) overNewBestText.gameObject.SetActive(game.NewBest);
                if (overSubText != null) overSubText.text = "Click / Space / Enter to redeploy  ·  R restart";
            }

            if (gameplayVisible) RefreshDynamic();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void ResetTransient()
        {
            damageFlash = 0f;
            damageDirTimer = 0f;
            hitTimer = 0f;
            bannerTimer = 0f;
            noticeTimer = 0f;
            if (damageVignetteImage != null) damageVignetteImage.color = new Color(0.97f, 0.15f, 0.4f, 0f);
            if (damageDirGo != null) damageDirGo.SetActive(false);
            if (hitMarkerGo != null) hitMarkerGo.SetActive(false);
            if (bannerGo != null) bannerGo.SetActive(false);
            if (noticeGo != null) noticeGo.SetActive(false);
            RefreshDynamic();
        }

        public void ShowBanner(string text, float duration)
        {
            ShowBanner(text, duration, ColAmber);
        }

        public void ShowBanner(string text, float duration, Color color)
        {
            if (bannerGo == null) return;
            bannerText.text = text;
            bannerText.color = color;
            bannerTimer = Mathf.Max(0.05f, duration);
            bannerTotal = bannerTimer;
            bannerGroup.alpha = 1f;
            bannerGo.SetActive(true);
        }

        public void ShowNotice(string text, Color color, float duration = 1.1f)
        {
            if (noticeGo == null) return;
            noticeText.text = text;
            noticeText.color = new Color(color.r, color.g, color.b, 1f);
            noticeTimer = Mathf.Max(0.05f, duration);
            noticeTotal = noticeTimer;
            noticeGroup.alpha = 1f;
            noticeGo.SetActive(true);
        }

        public void ShowHitMarker(bool killed)
        {
            hitTimer = 0.14f;
            hitKill = killed;
            hitColor = killed ? ColRed : ColAmber;
            if (hitMarkerGo != null)
            {
                hitMarkerImage.color = new Color(hitColor.r, hitColor.g, hitColor.b, 1f);
                hitMarkerGo.SetActive(true);
            }
        }

        public void FlashDamage(float amount)
        {
            damageFlash = Mathf.Clamp01(Mathf.Max(damageFlash, amount));
        }

        public void ShowDamageDirection(Vector3 sourcePosition)
        {
            if (damageRing == null || game == null || game.Player == null) return;
            Vector3 d = sourcePosition - game.Player.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            d.Normalize();
            Transform pt = game.Player.transform;
            float relRight = Vector3.Dot(d, pt.right);
            float relForward = Vector3.Dot(d, pt.forward);
            // Arrow sprite points up; positive UI Z rotation is counter-clockwise.
            damageRing.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(relRight, relForward) * Mathf.Rad2Deg);
            damageDirTimer = 0.75f;
            damageDirTotal = 0.75f;
            if (damageDirGo != null)
            {
                damageDirImage.color = new Color(1f, 0.25f, 0.35f, 1f);
                damageDirGo.SetActive(true);
            }
        }

        // ------------------------------------------------------------------ update
        void Update()
        {
            if (game == null) return;
            float dt = Time.deltaTime;
            GameState state = game.State;

            if (state == GameState.Playing)
                TickTransient(dt);

            if (state == GameState.Playing || state == GameState.Paused)
                RefreshDynamic();

            // Prompt to recapture the mouse whenever the cursor is loose during play.
            if (capturePromptGo != null)
            {
                bool show = state == GameState.Playing && Cursor.lockState != CursorLockMode.Locked;
                if (capturePromptGo.activeSelf != show) capturePromptGo.SetActive(show);
                if (show && capturePromptGroup != null)
                    capturePromptGroup.alpha = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 5f);
            }
        }

        void TickTransient(float dt)
        {
            if (damageFlash > 0f)
            {
                damageFlash = Mathf.Max(0f, damageFlash - dt * 1.8f);
                if (damageVignetteImage != null)
                    damageVignetteImage.color = new Color(0.97f, 0.15f, 0.4f, damageFlash * 0.9f);
            }

            if (damageDirTimer > 0f)
            {
                damageDirTimer -= dt;
                if (damageDirTimer <= 0f)
                {
                    damageDirTimer = 0f;
                    if (damageDirGo != null) damageDirGo.SetActive(false);
                }
                else if (damageDirImage != null)
                {
                    float a = Mathf.Clamp01(damageDirTimer / Mathf.Max(0.01f, damageDirTotal));
                    damageDirImage.color = new Color(1f, 0.25f, 0.35f, a);
                }
            }

            if (hitTimer > 0f)
            {
                hitTimer -= dt;
                if (hitTimer <= 0f)
                {
                    hitTimer = 0f;
                    if (hitMarkerGo != null) hitMarkerGo.SetActive(false);
                }
                else if (hitMarkerImage != null)
                {
                    float a = Mathf.Clamp01(hitTimer / 0.14f);
                    hitMarkerImage.color = new Color(hitColor.r, hitColor.g, hitColor.b, a);
                }
            }

            if (bannerTimer > 0f)
            {
                bannerTimer -= dt;
                if (bannerTimer <= 0f)
                {
                    bannerTimer = 0f;
                    if (bannerGo != null) bannerGo.SetActive(false);
                }
                else if (bannerGroup != null)
                {
                    bannerGroup.alpha = Mathf.Clamp01(bannerTimer / 0.4f);
                }
            }

            if (noticeTimer > 0f)
            {
                noticeTimer -= dt;
                if (noticeTimer <= 0f)
                {
                    noticeTimer = 0f;
                    if (noticeGo != null) noticeGo.SetActive(false);
                }
                else if (noticeGroup != null)
                {
                    noticeGroup.alpha = Mathf.Clamp01(noticeTimer / 0.35f);
                }
            }
        }

        void RefreshDynamic()
        {
            if (game == null) return;
            PlayerController player = game.Player;
            if (player == null) return;

            hostilesText.text = "HOSTILES " + Mathf.Max(0, game.Hostiles).ToString("00");
            scoreValueText.text = FormatNumber(game.Score);
            waveValueText.text = Mathf.Max(1, game.Wave).ToString("00");
            bestValueText.text = FormatNumber(Mathf.Max(game.BestScore, game.Score));

            float maxHp = player.MaxHealth;
            float hp = Mathf.Max(0f, player.Health);
            float hfrac = maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f;
            SetBar(healthFillRect, hfrac);
            healthFillImage.color = hp > 55f ? ColGreen : hp > 25f ? ColAmber : ColPink;
            healthValueText.text = Mathf.CeilToInt(hp).ToString();

            WeaponController weapon = player.Weapon;
            float kick = 0f;
            if (weapon != null)
            {
                SetBar(ammoFillRect, weapon.AmmoFraction);
                ammoValueText.text = weapon.Ammo + " / " + WeaponController.MaxAmmo;
                ammoFillImage.color = weapon.Ammo <= 6 ? ColRed : ColAmber;
                ammoLabelText.text = weapon.IsRegenerating ? "AMMO  ·  REGEN" : "AMMO";
                ammoLabelText.color = weapon.IsRegenerating ? ColCyan : ColMuted;
                kick = weapon.KickAmount;
            }

            // Crosshair
            float gap = 7f + kick * 6f;
            const float len = 9f;
            Color crossCol = hitTimer > 0f ? hitColor : ColText;
            crosshairLeft.color = crossCol;
            crosshairRight.color = crossCol;
            crosshairTop.color = crossCol;
            crosshairBottom.color = crossCol;
            crosshairDot.color = crossCol;
            float lineAlpha = 0.92f;
            crosshairLeft.color = new Color(crossCol.r, crossCol.g, crossCol.b, lineAlpha);
            crosshairRight.color = new Color(crossCol.r, crossCol.g, crossCol.b, lineAlpha);
            crosshairTop.color = new Color(crossCol.r, crossCol.g, crossCol.b, lineAlpha);
            crosshairBottom.color = new Color(crossCol.r, crossCol.g, crossCol.b, lineAlpha);
            crosshairDot.color = new Color(crossCol.r, crossCol.g, crossCol.b, 1f);

            float lx = gap + len * 0.5f;
            crosshairLeft.rectTransform.anchoredPosition = new Vector2(-lx, 0f);
            crosshairRight.rectTransform.anchoredPosition = new Vector2(lx, 0f);
            crosshairTop.rectTransform.anchoredPosition = new Vector2(0f, lx);
            crosshairBottom.rectTransform.anchoredPosition = new Vector2(0f, -lx);

            // Player marker
            if (playerMarker != null)
            {
                Vector2 pc = MapData.WorldToCell(player.transform.position);
                playerMarker.rectTransform.anchoredPosition = CellToMap(pc);
                playerMarker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f - player.Yaw);
            }

            UpdateMarkers();
        }

        void UpdateMarkers()
        {
            // Pickups
            int used = 0;
            if (game.Pickups != null)
            {
                for (int i = 0; i < game.Pickups.Count; i++)
                {
                    Pickup p = game.Pickups[i];
                    if (p == null) continue;
                    Image m = GetMarkerAt(pickupMarkers, pickupMarkersLayer, "PickupMarker", used);
                    Vector2 c = MapData.WorldToCell(p.transform.position);
                    m.rectTransform.anchoredPosition = CellToMap(c);
                    m.rectTransform.sizeDelta = new Vector2(6f, 6f);
                    m.color = p.Type == PickupType.Health ? ColGreen : ColAmber;
                    used++;
                }
            }
            for (int i = used; i < pickupMarkers.Count; i++)
                if (pickupMarkers[i].gameObject.activeSelf) pickupMarkers[i].gameObject.SetActive(false);

            // Enemies
            used = 0;
            if (game.Enemies != null)
            {
                for (int i = 0; i < game.Enemies.Count; i++)
                {
                    Enemy e = game.Enemies[i];
                    if (e == null || e.IsDead) continue;
                    Image m = GetMarkerAt(enemyMarkers, enemyMarkersLayer, "EnemyMarker", used);
                    Vector2 c = MapData.WorldToCell(e.transform.position);
                    m.rectTransform.anchoredPosition = CellToMap(c);
                    bool brute = e.Kind == EnemyKind.Brute;
                    float s = brute ? 9f : 7f;
                    m.rectTransform.sizeDelta = new Vector2(s, s);
                    m.color = brute ? ColPink : ColRed;
                    used++;
                }
            }
            for (int i = used; i < enemyMarkers.Count; i++)
                if (enemyMarkers[i].gameObject.activeSelf) enemyMarkers[i].gameObject.SetActive(false);
        }

        Image GetMarkerAt(List<Image> pool, Transform layer, string name, int index)
        {
            while (pool.Count <= index)
            {
                var go = NewRect(name, layer).gameObject;
                var img = go.AddComponent<Image>();
                img.sprite = circleSprite;
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                pool.Add(img);
            }
            Image marker = pool[index];
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);
            return marker;
        }

        void SetBar(RectTransform fill, float value)
        {
            if (fill == null) return;
            float v = Mathf.Clamp01(value);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(v, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            fill.gameObject.SetActive(v > 0.001f);
        }

        static string FormatNumber(int value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ UGUI helpers
        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Image NewImage(string name, Transform parent, Sprite sprite, Color color, bool raycast)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            if (sprite != null) img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        Transform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        Text CreateText(Transform parent, string name, string content, int fontSize, Color color, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta, FontStyle style, bool shadow)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.fontStyle = style;
            txt.text = content;
            txt.raycastTarget = false;
            txt.supportRichText = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            if (shadow)
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
                sh.effectDistance = new Vector2(2f, -2.5f);
                sh.useGraphicAlpha = true;
            }
            return txt;
        }

        Button CreateButton(Transform parent, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, Color textColor, UnityAction onClick)
        {
            var rt = NewRect(label + "Button", parent);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = true;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.92f, 0.84f, 1f);
            cb.pressedColor = new Color(0.78f, 0.78f, 0.82f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            btn.onClick.AddListener(() =>
            {
                if (GameAudio.Instance != null) GameAudio.Instance.Play(Sfx.UiClick, 0.55f, 1f, 0.02f);
                if (onClick != null) onClick.Invoke();
            });

            CreateText(rt, "Label", label, 21, textColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, FontStyle.Bold, false);
            return btn;
        }

        // ------------------------------------------------------------------ sprites
        static Sprite MakeRoundedSprite(int radius, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "HudRoundedRect";
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float qx = Mathf.Clamp(px, r, size - r);
                    float qy = Mathf.Clamp(py, r, size - r);
                    float d = Mathf.Sqrt((px - qx) * (px - qx) + (py - qy) * (py - qy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            var border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static Sprite MakeCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "HudCircle";
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float c = size * 0.5f;
            float r = size * 0.5f - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeTriangleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "HudTriangle";
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float ax = size * 0.5f, ay = size - 2f;
            float bx = 3f, by = 3f;
            float cx = size - 3f, cy = 3f;
            const int ss = 3;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < ss; sy++)
                    {
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float px = x + (sx + 0.5f) / ss;
                            float py = y + (sy + 0.5f) / ss;
                            if (PointInTriangle(px, py, ax, ay, bx, by, cx, cy)) inside++;
                        }
                    }
                    byte alpha = (byte)Mathf.RoundToInt(255f * inside / (ss * ss));
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static bool PointInTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = Sign(px, py, ax, ay, bx, by);
            float d2 = Sign(px, py, bx, by, cx, cy);
            float d3 = Sign(px, py, cx, cy, ax, ay);
            bool hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool hasPos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNeg && hasPos);
        }

        static float Sign(float px, float py, float ax, float ay, float bx, float by)
        {
            return (px - bx) * (ay - by) - (ax - bx) * (py - by);
        }

        static Sprite MakeHitMarkerSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "HudHitMarker";
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float best = 999f;
                    for (int i = 0; i < 4; i++)
                    {
                        float ang = Mathf.PI * 0.25f + i * Mathf.PI * 0.5f;
                        float dx = Mathf.Cos(ang);
                        float dy = Mathf.Sin(ang);
                        float x0 = c + dx * 10f, y0 = c + dy * 10f;
                        float x1 = c + dx * 24f, y1 = c + dy * 24f;
                        float d = DistToSegment(px, py, x0, y0, x1, y1);
                        if (d < best) best = d;
                    }
                    float a = Mathf.Clamp01(2.6f - best);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static float DistToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float wx = px - ax, wy = py - ay;
            float len2 = vx * vx + vy * vy;
            float t = len2 > 0.00001f ? Mathf.Clamp01((wx * vx + wy * vy) / len2) : 0f;
            float qx = ax + vx * t;
            float qy = ay + vy * t;
            float dx = px - qx, dy = py - qy;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static Sprite MakeVignetteSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "HudVignette";
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = Mathf.SmoothStep(0.45f, 1.15f, d);
                    float a = Mathf.Clamp01(t * t);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
