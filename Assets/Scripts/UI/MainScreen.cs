using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// GRUDGE - The main (start) screen, Indian style. Built entirely in code with uGUI,
// so it needs no scene or prefab setup: GameManager.Start calls MainScreen.Open().
//
// Two layouts, picked from the window shape and rebuilt whenever the window changes size:
//   WIDE (landscape, web): top bar, marigold toran, left menu, arena + big Fight in the
//        middle, Nemesis card on the right.
//   TALL (portrait, phones): same parts; the left menu becomes a bottom tab bar and the
//        Nemesis card shrinks to one line above Fight.
//
// Art: Assets/Resources/UI/Main (made by Tools/UIGen/uigen.py). Fonts: Assets/Resources/UI/Fonts
// (Yatra One + Baloo 2, Latin subsets, SIL OFL). The Devanagari title बैर is a pre-shaped image,
// because Unity's text renderers don't shape Indic scripts.
// WebGL-safe: no threads, no file access; the save is PlayerPrefs (NemesisSave, CoinWallet).
public class MainScreen : MonoBehaviour
{
    public static MainScreen I { get; private set; }
    public static bool IsOpen => I != null;

    public static void Open()
    {
        if (I != null) return;
        new GameObject("MainScreen").AddComponent<MainScreen>();
    }

    public static void Close()
    {
        if (I != null) Destroy(I.gameObject);
        I = null;
    }

    // ---------------- Palette (from the approved mockup) ----------------
    static readonly Color Bg = Hex(0x1A1726);
    static readonly Color TopBar = Hex(0x12141B, 0.85f);
    static readonly Color Brass = Hex(0xB8893E);
    static readonly Color BrassDark = Hex(0x6B5A3A);
    static readonly Color Gold = Hex(0xE0B040);
    static readonly Color Parchment = Hex(0xF2E2C0);
    static readonly Color Cream = Hex(0xFFE9B8);
    static readonly Color Sand = Hex(0xE8D3A8);
    static readonly Color TextMain = Hex(0xF2F4F8);
    static readonly Color TextDim = Hex(0xC9CFDB);
    static readonly Color TextMuted = Hex(0x9AA3B5);
    static readonly Color PillBg = Hex(0x151821, 0.9f);
    static readonly Color Cyan = Hex(0x2EC4F0);
    static readonly Color CyanLight = Hex(0x8FE3FF);
    static readonly Color FightInk = Hex(0x0B1A22);
    static readonly Color NavSelBg = Hex(0x3A2E1C);
    static readonly Color NavBorder = Hex(0x3A3328);
    static readonly Color Violet = Hex(0xB04DFF);
    static readonly Color VioletLight = Hex(0xE070FF);
    static readonly Color VioletCard = Hex(0x21142E, 0.92f);
    static readonly Color VioletLine = Hex(0x4A2A66);
    static readonly Color Pink = Hex(0xFF2E97);
    static readonly Color Yellow = Hex(0xFFE14D);
    static readonly Color PortraitBg = Hex(0x22394A);
    static readonly Color Mandala = Hex(0xC9A87C, 0.12f);

    static Color Hex(int rgb, float a = 1f) =>
        new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

    static string Html(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    // ---------------- Assets ----------------
    static Font fYatra, fMedium, fSemi, fExtra;
    static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    static void LoadFonts()
    {
        if (fSemi != null) return;
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        fYatra = Resources.Load<Font>("UI/Fonts/YatraOne-Latin") ?? fallback;
        fMedium = Resources.Load<Font>("UI/Fonts/Baloo2-Medium") ?? fallback;
        fSemi = Resources.Load<Font>("UI/Fonts/Baloo2-SemiBold") ?? fallback;
        fExtra = Resources.Load<Font>("UI/Fonts/Baloo2-ExtraBold") ?? fallback;
    }

    static Texture2D Tex(string name)
    {
        if (textures.TryGetValue(name, out Texture2D t) && t != null) return t;
        t = Resources.Load<Texture2D>("UI/Main/" + name);
        if (t == null) Debug.LogWarning("MainScreen: missing texture UI/Main/" + name);
        textures[name] = t;
        return t;
    }

    // ---------------- State ----------------
    Canvas canvas;
    CanvasScaler scaler;
    RectTransform root;
    int builtW, builtH;
    bool tall;
    float W, H;   // canvas size in layout units

    Text dayText, timerText, coinText, tricksText;
    GameObject overlay;
    RectTransform toast;
    Text toastText;
    CanvasGroup toastGroup;
    float toastTimer;
    float nextRefresh;
    float openedAt;
    bool startQueued;

    void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;
        LoadFonts();
        EnsureEventSystem();

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.referencePixelsPerUnit = 100f;
        gameObject.AddComponent<GraphicRaycaster>();

        root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;

        openedAt = Time.unscaledTime;
        Rebuild();
    }

    void OnEnable() { CoinWallet.OnChanged += OnCoinsChanged; }
    void OnDisable() { CoinWallet.OnChanged -= OnCoinsChanged; }
    void OnDestroy() { if (I == this) I = null; }

    void OnCoinsChanged(int total) { if (coinText != null) coinText.text = FormatCoins(total); }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        // The project uses the Input System package only, so the UI needs its input module.
        var module = es.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    void Update()
    {
        GameManager gm = GameManager.I;
        if (gm == null || !gm.InDossier) { Close(); return; }

        // Fight waits for the mouse button / Space / touch to be let go, so the same
        // press doesn't also fire the first arrow or a dash when the run starts.
        if (startQueued)
        {
            if (!AnyPressHeld()) { startQueued = false; gm.StartRun(); }
            return;
        }

        if (Screen.width != builtW || Screen.height != builtH) Rebuild();

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 1f;
            RefreshLive();
        }

        if (toastTimer > 0f)
        {
            toastTimer -= Time.unscaledDeltaTime;
            if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01(toastTimer / 0.4f);
            if (toastTimer <= 0f && toast != null) toast.gameObject.SetActive(false);
        }

        var kb = Keyboard.current;
        if (kb == null) return;
        if (overlay != null)
        {
            if (kb.escapeKey.wasPressedThisFrame) CloseOverlay();
        }
        else if (kb.spaceKey.wasPressedThisFrame && Time.unscaledTime - openedAt > 0.3f)
        {
            QueueFight();
        }
    }

    static bool AnyPressHeld()
    {
        var m = Mouse.current;
        if (m != null && (m.leftButton.isPressed || m.rightButton.isPressed)) return true;
        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.isPressed || kb.enterKey.isPressed)) return true;
        var ts = Touchscreen.current;
        if (ts != null && ts.primaryTouch.press.isPressed) return true;
        return false;
    }

    // ================= Actions =================
    void QueueFight()
    {
        if (startQueued) return;
        startQueued = true;
    }

    void OpenDossier()
    {
        Click();
        if (GameManager.I != null) GameManager.I.ShowDossierFromMenu();
    }

    void OpenRivals()
    {
        Click();
        ShowToast("Rivals is coming soon: a roster of every Nemesis you've faced.");
    }

    static void Click()
    {
        if (GrudgeAudio.I != null) GrudgeAudio.I.Play("sfx_click", 0.6f);
    }

    // ================= Build =================
    void Rebuild()
    {
        builtW = Screen.width;
        builtH = Screen.height;
        overlay = null;
        for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);

        float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
        tall = sh > sw * 1.05f;
        float scale = tall ? Mathf.Min(sw / 420f, sh / 760f) : Mathf.Min(sh / 720f, sw / 1120f);
        scale = Mathf.Max(0.1f, scale);
        scaler.scaleFactor = scale;
        W = sw / scale;
        H = sh / scale;

        // Background + mandala
        Box(root, "Background", 0, 0, W, H, Bg).raycastTarget = true;   // blocks clicks to the game

        if (tall) BuildTall();
        else BuildWide();

        BuildToast();
        RefreshLive();
    }

    // ---------------- WIDE (landscape / web) ----------------
    void BuildWide()
    {
        float midY = (H - 720f) * 0.5f;   // extra height goes above and below the centre block
        Icon(root, "mandala", W / 2f - 450f, 410f + midY - 450f, 900f, 900f, Mandala);

        // Top bar
        Box(root, "TopBar", 0, 0, W, 76, TopBar);
        Box(root, "TopBarLine", 0, 76, W, 2, BrassDark);
        Portrait(root, 32, 12, 52);
        dayText = Label(root, "Day 1", fExtra, 19, TextMain, TextAnchor.MiddleLeft, 98, 12, 280, 26);
        timerText = Label(root, "", fMedium, 14, TextDim, TextAnchor.MiddleLeft, 98, 38, 300, 22);
        Title(root, W / 2f, 38, 38, 26);

        float x = W - 32;
        x -= 44; SettingsButton(root, x, 16, 44);
        x -= 14; float tw = 104; x -= tw; tricksText = Pill(root, x, 16, tw, 44, "icon_tricks", CyanLight, Cyan, CyanLight, 18, OpenTricks);
        x -= 14; float cw = 140; x -= cw; coinText = Pill(root, x, 16, cw, 44, "icon_coin", Color.white, Brass, Cream, 18, null);

        Toran(root, 80);

        // Left menu
        string[] names = { "Fight", "Tricks", "Dossier", "Rivals" };
        string[] icons = { "icon_gada", "icon_tricks", "icon_dossier", "icon_lock" };
        Action[] acts = { null, OpenTricks, OpenDossier, OpenRivals };
        for (int i = 0; i < 4; i++)
            NavItem(root, 32, 136 + i * 68, 230, 56, names[i], icons[i], i == 0, i == 3, acts[i]);

        // Nemesis card (right)
        float cardW = 300;
        NemesisCard(root, W - 32 - cardW, 136, cardW);

        // Centre: arena + Fight
        float leftEdge = 262 + 24, rightEdge = W - 32 - cardW - 24;
        float colW = Mathf.Min(600f, rightEdge - leftEdge);
        float cx = Mathf.Clamp(W / 2f, leftEdge + colW / 2f, rightEdge - colW / 2f);
        float y = 150 + midY;
        Icon(root, "icon_gada_big", cx - 44, y, 88, 88, Brass);
        Label(root, "ARENA 1", fSemi, 16, Brass, TextAnchor.MiddleCenter, cx - colW / 2f, y + 100, colW, 24);
        Text title = Label(root, "Sun Courtyard", fYatra, 64, Parchment, TextAnchor.MiddleCenter, cx - colW / 2f, y + 126, colW, 80);
        FitText(title, 36, 64);
        Label(root, Subtitle(), fMedium, 18, TextDim, TextAnchor.MiddleCenter, cx - colW / 2f, y + 208, colW, 28);

        float fw = Mathf.Min(420f, colW);
        FightButton(root, cx - fw / 2f, 430 + midY, fw, 112, 56, "Click or press Space");
    }

    // ---------------- TALL (portrait / phones) ----------------
    void BuildTall()
    {
        const float tabH = 72;
        Icon(root, "mandala", W / 2f - 300f, H * 0.36f - 300f, 600f, 600f, Mandala);

        // Top bar
        Box(root, "TopBar", 0, 0, W, 64, TopBar);
        Box(root, "TopBarLine", 0, 64, W, 2, BrassDark);
        Portrait(root, 14, 10, 44);
        dayText = Label(root, "Day 1", fExtra, 17, TextMain, TextAnchor.MiddleLeft, 66, 9, 100, 24);
        timerText = Label(root, "", fMedium, 12, TextDim, TextAnchor.MiddleLeft, 66, 32, 102, 20);
        FitText(timerText, 9, 12);   // the coin pill starts right after it on narrow phones

        float x = W - 14;
        x -= 44; SettingsButton(root, x, 10, 44);
        x -= 8; float tw = 76; x -= tw; tricksText = Pill(root, x, 14, tw, 36, "icon_tricks", CyanLight, Cyan, CyanLight, 15, OpenTricks);
        x -= 8; float cw = 96; x -= cw; coinText = Pill(root, x, 14, cw, 36, "icon_coin", Color.white, Brass, Cream, 15, null);

        Title(root, W / 2f, 92, 32, 22);
        Toran(root, 118);

        // Bottom tab bar (the left menu on web)
        Box(root, "TabBar", 0, H - tabH, W, tabH, Hex(0x12141B, 0.96f));
        Box(root, "TabBarLine", 0, H - tabH, W, 2, BrassDark);
        string[] names = { "Fight", "Tricks", "Dossier", "Rivals" };
        string[] icons = { "icon_gada", "icon_tricks", "icon_dossier", "icon_lock" };
        Action[] acts = { null, OpenTricks, OpenDossier, OpenRivals };
        float tabW = W / 4f;
        for (int i = 0; i < 4; i++)
            TabItem(root, i * tabW, H - tabH + 2, tabW, tabH - 2, names[i], icons[i], i == 0, i == 3, acts[i]);

        // Fight block, sitting above the tab bar
        float fw = Mathf.Min(340f, W - 48f);
        float fh = 100f;
        float fightY = H - tabH - 28 - fh;
        float archH = fw * 132f / 1050f;
        FightButton(root, (W - fw) / 2f, fightY - archH + 4, fw, fh, 50, "Tap to start");

        // One-line Nemesis card above Fight
        float cardY = fightY - archH - 16 - 60;
        NemesisLine(root, 24, cardY, W - 48, 60);

        // Arena block, centred in the space left between the toran and the Nemesis line
        float top = 150, bottom = cardY - 12;
        float blockH = 64 + 10 + 22 + 6 + 56 + 4 + 24;
        float y = top + Mathf.Max(0f, (bottom - top - blockH) / 2f);
        Icon(root, "icon_gada_big", W / 2f - 32, y, 64, 64, Brass);
        y += 74;
        Label(root, "ARENA 1", fSemi, 14, Brass, TextAnchor.MiddleCenter, 16, y, W - 32, 22);
        y += 28;
        Text title = Label(root, "Sun Courtyard", fYatra, 46, Parchment, TextAnchor.MiddleCenter, 16, y, W - 32, 56);
        FitText(title, 30, 46);
        y += 60;
        Label(root, Subtitle(), fMedium, 16, TextDim, TextAnchor.MiddleCenter, 16, y, W - 32, 24);
    }

    // ================= Pieces =================
    string Subtitle()
    {
        int waves = GameManager.I != null && GameManager.I.spawner != null ? GameManager.I.spawner.TotalWaves : 4;
        return waves + " waves, then your Nemesis";
    }

    void Portrait(RectTransform parent, float x, float y, float size)
    {
        Image frame = Panel(parent, "Portrait", x, y, size, size, 10, 2, PortraitBg, Brass);
        float ph = size * 0.88f, pw = ph * 120f / 164f;
        Icon(frame.rectTransform, "portrait_arjuna", (size - pw) / 2f, (size - ph) / 2f, pw, ph, Color.white);
    }

    // "GRUDGE बैर", centred on cx (the pair together, not just the English word)
    void Title(RectTransform parent, float cx, float cy, int size, float bairH)
    {
        Text t = Label(parent, "GRUDGE", fYatra, size, Parchment, TextAnchor.MiddleLeft, 0, 0, 400, size * 1.4f);
        float tw = t.preferredWidth;
        Texture2D bt = Tex("title_bair");
        float bw = bt != null ? bairH * bt.width / (float)bt.height : 0f;
        float gap = size * 0.25f;
        float total = tw + gap + bw;
        float x0 = cx - total / 2f;
        Place(t.rectTransform, x0, cy - size * 0.7f, tw + 4, size * 1.4f);
        if (bt != null) Icon(parent, "title_bair", x0 + tw + gap, cy - bairH * 0.55f, bw, bairH, Brass);
    }

    void Toran(RectTransform parent, float y)
    {
        Texture2D t = Tex("toran_tile");
        if (t == null) return;
        RawImage ri = Icon(parent, "toran_tile", 0, y, W, 28, new Color(1, 1, 1, 0.8f));
        ri.uvRect = new Rect(0, 0, W / 40f, 1);
    }

    Text Pill(RectTransform parent, float x, float y, float w, float h, string icon, Color iconTint, Color border, Color textColor, int fontSize, Action onClick)
    {
        Image bg = Panel(parent, "Pill_" + icon, x, y, w, h, h / 2f, 1, PillBg, border);
        if (onClick != null) MakeButton(bg, onClick);
        float isz = h * 0.5f;
        Icon(bg.rectTransform, icon, h * 0.36f, (h - isz) / 2f, isz, isz, iconTint);
        return Label(bg.rectTransform, "", fExtra, fontSize, textColor, TextAnchor.MiddleLeft, h * 0.36f + isz + 6, 0, w - (h * 0.36f + isz + 6) - 8, h);
    }

    void SettingsButton(RectTransform parent, float x, float y, float size)
    {
        Image b = Panel(parent, "Settings", x, y, size, size, 10, 1, PillBg, BrassDark);
        MakeButton(b, OpenSettings);
        Icon(b.rectTransform, "icon_settings", size * 0.2f, size * 0.2f, size * 0.6f, size * 0.6f, Sand);
    }

    void NavItem(RectTransform parent, float x, float y, float w, float h, string name, string icon, bool selected, bool locked, Action onClick)
    {
        Image b = Panel(parent, "Nav_" + name, x, y, w, h, 12, 2, selected ? NavSelBg : new Color(0, 0, 0, 0.001f), selected ? Gold : NavBorder);
        if (onClick != null) MakeButton(b, onClick);
        Icon(b.rectTransform, icon, 18, (h - 26) / 2f, 26, 26, locked ? TextMuted : Sand);
        Label(b.rectTransform, name, fSemi, 19, selected ? Cream : (locked ? TextMuted : TextDim), TextAnchor.MiddleLeft, 58, 0, w - 66, h);
    }

    void TabItem(RectTransform parent, float x, float y, float w, float h, string name, string icon, bool selected, bool locked, Action onClick)
    {
        Image b = Box(parent, "Tab_" + name, x, y, w, h, new Color(0, 0, 0, 0.001f));
        if (onClick != null) MakeButton(b, onClick);
        if (selected) Panel(b.rectTransform, "Sel", 8, 6, w - 16, h - 12, 12, 2, NavSelBg, Gold).raycastTarget = false;
        Color ink = selected ? Cream : (locked ? TextMuted : TextDim);
        Icon(b.rectTransform, icon, (w - 26) / 2f, 12, 26, 26, locked ? TextMuted : (selected ? Gold : Sand));
        Label(b.rectTransform, name, fSemi, 14, ink, TextAnchor.MiddleCenter, 0, 40, w, 22);
    }

    void FightButton(RectTransform parent, float x, float y, float w, float h, int fontSize, string hint)
    {
        float archH = w * 132f / 1050f;
        float by = y + archH - 4;
        // Cyan glow behind the button
        Image glow = Img(parent, "FightGlow", x - 30, by - 20, w + 60, h + 50, Glow(30, Hex(0x2EC4F0, 0.35f)));
        glow.raycastTarget = false;
        // The button: cyan, brass sides and bottom, rounded bottom corners (it hangs under the arch)
        Image b = Img(parent, "Fight", x, by, w, h, Rounded(18, 4, Cyan, Brass, false, false));
        MakeButton(b, QueueFight);   // GrudgeAudio already clicks when the run starts
        Label(b.rectTransform, "Fight", fExtra, fontSize, FightInk, TextAnchor.MiddleCenter, 0, h * 0.1f, w, fontSize * 1.2f);
        Text sub = Label(b.rectTransform, hint, fSemi, 15, FightInk, TextAnchor.MiddleCenter, 0, h * 0.1f + fontSize * 1.1f, w, 22);
        sub.color = new Color(FightInk.r, FightInk.g, FightInk.b, 0.85f);
        // Temple arch on top
        Icon(parent, "arch", x, y, w, archH, Brass);
    }

    void NemesisCard(RectTransform parent, float x, float y, float w)
    {
        NemesisSaveData d = NemesisSave.Data;
        Image card = Panel(parent, "NemesisCard", x, y, w, 300, 14, 2, VioletCard, Violet);
        var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(24, 24, 22, 22);
        v.spacing = 10;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = card.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        FlowText(card.transform, "YOUR NEMESIS", fExtra, 13, Pink);
        FlowText(card.transform, "Duryodhana", fExtra, 30, TextMain);
        FlowText(card.transform, NemesisStats(d), fMedium, 15, TextDim);

        FlowBox(card.transform, 1, VioletLine);
        GetNews(d, out string head, out string big, out string body);
        FlowText(card.transform, head, fMedium, 14, TextDim);
        if (!string.IsNullOrEmpty(big)) FlowText(card.transform, big, fExtra, 22, VioletLight);
        if (!string.IsNullOrEmpty(body)) FlowText(card.transform, body, fMedium, 15, TextMain);

        // "What it saw" opens the Dossier
        var btnGo = new GameObject("WhatItSaw", typeof(RectTransform));
        btnGo.transform.SetParent(card.transform, false);
        Image bimg = btnGo.AddComponent<Image>();
        bimg.sprite = Rounded(10, 1, new Color(0, 0, 0, 0.001f), Violet);
        bimg.type = Image.Type.Sliced;
        btnGo.AddComponent<LayoutElement>().minHeight = 44;
        MakeButton(bimg, OpenDossier);
        RectTransform br = bimg.rectTransform;
        // "eye + label" centred as a pair: both anchored to the middle of the button
        RectTransform eye = Icon(br, "icon_eye", 0, 0, 20, 20, VioletLight).rectTransform;
        eye.anchorMin = eye.anchorMax = new Vector2(0.5f, 0.5f);
        eye.pivot = new Vector2(0.5f, 0.5f);
        eye.anchoredPosition = new Vector2(-52, 0);
        Text bl = Label(br, "What it saw", fSemi, 16, VioletLight, TextAnchor.MiddleCenter, 0, 0, 120, 30);
        RectTransform blr = bl.rectTransform;
        blr.anchorMin = blr.anchorMax = new Vector2(0.5f, 0.5f);
        blr.pivot = new Vector2(0.5f, 0.5f);
        blr.anchoredPosition = new Vector2(14, 0);
    }

    // Phone version of the Nemesis card: one tappable line, opens the Dossier.
    void NemesisLine(RectTransform parent, float x, float y, float w, float h)
    {
        NemesisSaveData d = NemesisSave.Data;
        Image card = Panel(parent, "NemesisLine", x, y, w, h, 12, 2, VioletCard, Violet);
        MakeButton(card, OpenDossier);
        Label(card.rectTransform, "YOUR NEMESIS", fExtra, 11, Pink, TextAnchor.MiddleLeft, 16, 7, w - 60, 18);
        string line = "Duryodhana  ·  Rank " + d.rank;
        if (NemesisSave.EvolvedToday) line += "  ·  <color=" + Html(VioletLight) + ">New: " + TitleCase(d.evolvedTonight) + "</color>";
        else if (d.runs == 0) line += "  ·  <color=" + Html(TextDim) + ">Not met yet</color>";
        Text t = Label(card.rectTransform, line, fSemi, 17, TextMain, TextAnchor.MiddleLeft, 16, 24, w - 60, 28);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        FitText(t, 12, 17);
        Icon(card.rectTransform, "icon_chevron", w - 38, (h - 22) / 2f, 22, 22, VioletLight);
    }

    static string NemesisStats(NemesisSaveData d)
    {
        string s = "Rank " + d.rank;
        if (d.hardened) s += " · Hardened";
        if (d.runs > 0) s += " · You " + d.youBeatIt + ", It " + d.beatYou;
        return s;
    }

    static void GetNews(NemesisSaveData d, out string head, out string big, out string body)
    {
        if (d.runs == 0)
        {
            head = "Not met yet";
            big = "Watching";
            body = "Survive the waves. It studies how you move, then comes for you.";
        }
        else if (NemesisSave.EvolvedToday)
        {
            head = "New overnight";
            big = TitleCase(d.evolvedTonight);
            body = d.evolvedReason;
        }
        else if (d.lastLearnedLines.Count > 0)
        {
            head = "Learned last run";
            big = null;
            body = d.lastLearnedLines[0] + ".";
        }
        else
        {
            head = "Last run";
            big = null;
            body = "It is still studying you.";
        }
    }

    static string TitleCase(string s) =>
        string.IsNullOrEmpty(s) ? "" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant());

    // ================= Live values =================
    void RefreshLive()
    {
        NemesisSaveData d = NemesisSave.Data;
        if (coinText != null) coinText.text = FormatCoins(CoinWallet.Coins);
        if (tricksText != null) tricksText.text = d.stolenTricks.Count + " / " + Enum.GetValues(typeof(NemesisTrait)).Length;
        if (dayText != null) dayText.text = "Day " + NemesisSave.DayNumber;
        if (timerText != null)
        {
            string hl = Html(TextMain);
            if (d.runs == 0) timerText.text = tall ? "Fight to meet it" : "Fight to meet your Nemesis";
            else if (d.lastPlayDay == NemesisSave.Today)
            {
                // It evolves the first time the game opens on a new day after a run.
                TimeSpan left = DateTime.Now.Date.AddDays(1) - DateTime.Now;
                string tl = left.TotalHours >= 1 ? (int)left.TotalHours + "h " + left.Minutes + "m" : left.Minutes + "m " + left.Seconds + "s";
                timerText.text = (tall ? "Evolves in " : "Next evolution in ") + "<color=" + hl + ">" + tl + "</color>";
            }
            else timerText.text = tall ? "Fight to teach it" : "Fight today, it learns tonight";
        }
    }

    static string FormatCoins(int c) => c.ToString("N0", CultureInfo.InvariantCulture);

    // ================= Overlays: Tricks, Settings =================
    void OpenTricks()
    {
        Click();
        NemesisSaveData d = NemesisSave.Data;
        RectTransform p = OpenOverlay("Stolen tricks  " + d.stolenTricks.Count + " / " + Enum.GetValues(typeof(NemesisTrait)).Length);
        FlowText(p, "Beat your Nemesis to steal one of its tricks. Each one makes every run a little stronger.", fMedium, 15, TextDim);
        foreach (NemesisTrait t in Enum.GetValues(typeof(NemesisTrait)))
        {
            string n = t.ToString();
            bool have = d.stolenTricks.Contains(n);
            if (have) FlowText(p, NemesisSave.TrickPerk(n), fSemi, 17, CyanLight);
            else FlowText(p, "Locked  ·  beat a Nemesis that is a " + TitleCase(NemesisDirector.TraitName(t)), fMedium, 16, TextMuted);
        }
    }

    void OpenSettings()
    {
        Click();
        RectTransform p = OpenOverlay("Settings");
        FlowButton(p, "Sound: " + (GameManager.Muted ? "Off" : "On") + "   (M)", Brass, Cream, b =>
        {
            GameManager.Muted = !GameManager.Muted;
            b.text = "Sound: " + (GameManager.Muted ? "Off" : "On") + "   (M)";
            Click();
        });
        if (GameManager.ShowDebug)
        {
            FlowText(p, "Testing (editor and development builds only)", fMedium, 13, TextMuted);
            FlowButton(p, "Simulate next day  >>", NavBorder, TextDim, b => { NemesisSave.SimulateNextDay(); Click(); Rebuild(); });
            FlowButton(p, "Reset save", NavBorder, TextDim, b => { NemesisSave.ResetAll(); Click(); Rebuild(); });
        }
        FlowText(p, "Controls: WASD move · Mouse aim · Hold left-click shoot · Space dash", fMedium, 14, TextDim);
    }

    RectTransform OpenOverlay(string title)
    {
        CloseOverlay();
        // Overlay holds a dimmer (click = close) and, as a SIBLING, the panel, so clicks on the
        // panel don't bubble up to the dimmer's button.
        var ovGo = new GameObject("Overlay", typeof(RectTransform));
        ovGo.transform.SetParent(root, false);
        RectTransform ov = Place((RectTransform)ovGo.transform, 0, 0, W, H);
        overlay = ov.gameObject;
        Image dim = Box(ov, "Dim", 0, 0, W, H, new Color(0, 0, 0, 0.6f));
        MakeButton(dim, CloseOverlay).transition = Selectable.Transition.None;

        float pw = Mathf.Min(480f, W - 32f);
        Image panel = Panel(ov, "Panel", (W - pw) / 2f, 0, pw, 200, 14, 2, Hex(0x1E1A2C, 0.98f), Brass);
        RectTransform pr = panel.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
        pr.pivot = new Vector2(0.5f, 0.5f);
        pr.anchoredPosition = Vector2.zero;
        var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(24, 24, 20, 24);
        v.spacing = 12;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        panel.raycastTarget = true;   // clicks on the panel don't close it

        FlowText(panel.transform, title, fYatra, 30, Parchment);

        // Close (X), top right, outside the layout
        var closeGo = new GameObject("Close", typeof(RectTransform));
        closeGo.transform.SetParent(panel.transform, false);
        closeGo.AddComponent<LayoutElement>().ignoreLayout = true;
        Image ci = closeGo.AddComponent<Image>();
        ci.color = new Color(0, 0, 0, 0.001f);
        RectTransform cr = ci.rectTransform;
        cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(1, 1);
        cr.sizeDelta = new Vector2(44, 44);
        cr.anchoredPosition = new Vector2(-8, -8);
        MakeButton(ci, () => { Click(); CloseOverlay(); });
        Icon(cr, "icon_close", 11, 11, 22, 22, Sand);
        return pr;
    }

    void CloseOverlay()
    {
        if (overlay != null) Destroy(overlay);
        overlay = null;
    }

    void BuildToast()
    {
        float tw = Mathf.Min(560f, W - 32f);
        float ty = tall ? H - 72 - 64 : H - 80;
        Image bg = Panel(root, "Toast", (W - tw) / 2f, ty, tw, 48, 12, 1, Hex(0x151821, 0.95f), Brass);
        bg.raycastTarget = false;
        toast = bg.rectTransform;
        toastGroup = bg.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastText = Label(toast, "", fSemi, 16, Cream, TextAnchor.MiddleCenter, 12, 0, tw - 24, 48);
        toast.gameObject.SetActive(false);
        toastTimer = 0f;
    }

    void ShowToast(string msg)
    {
        if (toast == null) return;
        toastText.text = msg;
        toast.gameObject.SetActive(true);
        toast.SetAsLastSibling();
        toastGroup.alpha = 1f;
        toastTimer = 2.6f;
    }

    // ================= uGUI helpers =================
    // Positions are in layout units from the parent's TOP-LEFT corner (like the mockup's CSS).
    static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static T Make<T>(Transform parent, string name) where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.AddComponent<T>();
    }

    static Image Box(RectTransform parent, string name, float x, float y, float w, float h, Color c)
    {
        Image img = Make<Image>(parent, name);
        img.color = c;
        img.raycastTarget = false;
        Place(img.rectTransform, x, y, w, h);
        return img;
    }

    static Image Img(RectTransform parent, string name, float x, float y, float w, float h, Sprite s)
    {
        Image img = Make<Image>(parent, name);
        img.sprite = s;
        img.type = Image.Type.Sliced;
        img.raycastTarget = false;
        Place(img.rectTransform, x, y, w, h);
        return img;
    }

    static Image Panel(RectTransform parent, string name, float x, float y, float w, float h, float radius, float border, Color fill, Color borderColor)
    {
        return Img(parent, name, x, y, w, h, Rounded(Mathf.RoundToInt(radius), Mathf.RoundToInt(border), fill, borderColor, true, true));
    }

    static RawImage Icon(RectTransform parent, string tex, float x, float y, float w, float h, Color tint)
    {
        RawImage ri = Make<RawImage>(parent, tex);
        ri.texture = Tex(tex);
        ri.color = tint;
        ri.raycastTarget = false;
        if (ri.texture == null) ri.enabled = false;
        Place(ri.rectTransform, x, y, w, h);
        return ri;
    }

    static Text Label(RectTransform parent, string s, Font f, int size, Color c, TextAnchor a, float x, float y, float w, float h)
    {
        Text t = Make<Text>(parent, "Text");
        SetupText(t, s, f, size, c, a);
        Place(t.rectTransform, x, y, w, h);
        return t;
    }

    static void SetupText(Text t, string s, Font f, int size, Color c, TextAnchor a)
    {
        t.font = f;
        t.fontSize = size;
        t.color = c;
        t.alignment = a;
        t.text = s;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 0.9f;
    }

    // Shrinks a single line of text to fit its box (on narrow windows).
    static void FitText(Text t, int min, int max)
    {
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = min;
        t.resizeTextMaxSize = max;
    }

    // Text inside a VerticalLayoutGroup: wraps to the panel width, height from its content.
    static Text FlowText(Transform parent, string s, Font f, int size, Color c)
    {
        Text t = Make<Text>(parent, "Text");
        SetupText(t, s, f, size, c, TextAnchor.UpperLeft);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.lineSpacing = 1f;
        return t;
    }

    static Image FlowBox(Transform parent, float h, Color c)
    {
        Image img = Make<Image>(parent, "Line");
        img.color = c;
        img.raycastTarget = false;
        var le = img.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = h;
        return img;
    }

    static void FlowButton(Transform parent, string label, Color border, Color ink, Action<Text> onClick)
    {
        Image img = Make<Image>(parent, "Button");
        img.sprite = Rounded(10, 1, Hex(0x151821, 0.9f), border);
        img.type = Image.Type.Sliced;
        var le = img.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 48;
        Text t = Make<Text>(img.transform, "Text");
        SetupText(t, label, fSemi, 18, ink, TextAnchor.MiddleCenter);
        RectTransform tr = t.rectTransform;
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = tr.offsetMax = Vector2.zero;
        MakeButton(img, () => onClick(t));
    }

    static Button MakeButton(Image target, Action onClick)
    {
        target.raycastTarget = true;
        Button b = target.gameObject.AddComponent<Button>();
        b.targetGraphic = target;
        ColorBlock cb = b.colors;
        cb.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        cb.highlightedColor = Color.white;
        cb.selectedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        cb.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        var nav = b.navigation;
        nav.mode = Navigation.Mode.None;   // Space must start the fight, not "click" a focused button
        b.navigation = nav;
        if (onClick != null) b.onClick.AddListener(() => onClick());
        return b;
    }

    // ================= Procedural rounded-rect sprites (9-sliced) =================
    const int SS = 2;   // texels per layout unit: crisp on high-DPI screens

    // A rounded rectangle with an optional border. roundTop/borderTop = false gives square top
    // corners with no top border (the Fight button hangs under the arch).
    static Sprite Rounded(int radius, int border, Color fill, Color borderColor, bool roundTop = true, bool borderTop = true)
    {
        string key = "r" + radius + "_" + border + "_" + fill + "_" + borderColor + "_" + roundTop + borderTop;
        if (sprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int R = radius * SS, B = border * SS;
        int size = 2 * (R + B) + 6;
        var tex = NewTex(size);
        var px = new Color32[size * size];
        float half = size / 2f - 1f;   // outer edge 1 texel inside the texture
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float pxp = x + 0.5f - size / 2f, pyp = y + 0.5f - size / 2f;
                bool top = pyp > 0f;   // texture y goes up
                float r = (top && !roundTop) ? 0f : R;
                float sd = BoxSD(pxp, pyp, half, half, r);
                float aOuter = Mathf.Clamp01(0.5f - sd);
                Color c = fill;
                if (B > 0)
                {
                    float ih = half - B, iyOff = (!borderTop) ? B * 0.5f : 0f, ihy = (!borderTop) ? half - B * 0.5f : ih;
                    float ri = (top && !roundTop) ? 0f : Mathf.Max(0f, R - B);
                    float sdi = BoxSD(pxp, pyp - iyOff, ih, ihy, ri);
                    float inner = Mathf.Clamp01(0.5f - sdi);
                    c = Color.Lerp(borderColor, fill, inner);
                }
                c.a *= aOuter;
                px[y * size + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        int edge = R + B + 2;
        Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f * SS, 0,
                                 SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
        s.hideFlags = HideFlags.DontUnloadUnusedAsset;
        sprites[key] = s;
        return s;
    }

    // Soft glow: a rounded box whose edge fades out over `feather` units.
    static Sprite Glow(int feather, Color c)
    {
        string key = "g" + feather + "_" + c;
        if (sprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;
        int F = feather * SS;
        int size = 4 * F + 6;
        var tex = NewTex(size);
        var px = new Color32[size * size];
        float half = size / 2f - F - 1f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float sd = BoxSD(x + 0.5f - size / 2f, y + 0.5f - size / 2f, half, half, F * 0.6f);
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-F, F, sd));
                Color o = c;
                o.a *= a;
                px[y * size + x] = o;
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        int edge = 2 * F + 2;
        Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f * SS, 0,
                                 SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
        s.hideFlags = HideFlags.DontUnloadUnusedAsset;
        sprites[key] = s;
        return s;
    }

    static Texture2D NewTex(int size)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return t;
    }

    // Signed distance from point (x, y) to a box of half-size (hx, hy) with corner radius r.
    static float BoxSD(float x, float y, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x) - (hx - r), qy = Mathf.Abs(y) - (hy - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }
}
