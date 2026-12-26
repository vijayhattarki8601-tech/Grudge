using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// GRUDGE - The main (start) screen. Matches mockup "1d. Title screen, clean (web)".
// Built entirely in code with uGUI, so it needs no scene or prefab setup:
// GameManager.Start calls MainScreen.Open().
//
// Three sections under a top bar (GRUDGE, coins, settings), centred vertically:
//   LEFT   "You": Inventory, Tricks (stolen from the Nemesis, permanent buffs), Fight stats
//   CENTRE arena number and name, with arrows beside the name to switch arena, and a big chunky PLAY button.
//          Switching arena also changes the Nemesis card on the right (each arena has its own Nemesis).
//   RIGHT  "Your Nemesis": name, rank, next evolution time, what it learned last fight
// Two layouts, picked from the window shape and rebuilt whenever the window changes size:
//   WIDE (landscape, web) as above. TALL (portrait, phones): arena + PLAY on top, a compact
//   Nemesis card, and the left section becomes a bottom tab bar.
//
// Art: icons only, in Assets/Resources/UI/Main (from Tools/UIGen/uigen.py).
// Fonts: Assets/Resources/UI/Fonts (Yatra One + Baloo 2, Latin subsets, SIL OFL).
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

    // Names come from the arena files in Assets/Resources/Arenas.
    static string NemesisName => ArenaManager.Current.nemesisName;
    static string ArenaName => ArenaManager.Current.arenaName;
    static string ArenaLabel => "ARENA " + ArenaManager.Current.number;

    // ---------------- Palette (from the mockup) ----------------
    static readonly Color Bg = Hex(0x1A1726);
    static readonly Color TopBar = Hex(0x12141B, 0.85f);
    static readonly Color Brass = Hex(0xB8893E);
    static readonly Color BrassDark = Hex(0x6B5A3A);
    static readonly Color Parchment = Hex(0xF2E2C0);
    static readonly Color Cream = Hex(0xFFE9B8);
    static readonly Color Sand = Hex(0xE8D3A8);
    static readonly Color TextMain = Hex(0xF2F4F8);
    static readonly Color TextDim = Hex(0xC9CFDB);
    static readonly Color TextMuted = Hex(0x9AA3B5);
    static readonly Color PillBg = Hex(0x151821, 0.9f);
    static readonly Color Cyan = Hex(0x2EC4F0);
    static readonly Color CyanLight = Hex(0x8FE3FF);
    static readonly Color CyanDeep = Hex(0x1A7FA0);
    static readonly Color IconBoxBg = Hex(0x16303C);
    static readonly Color PlayInk = Hex(0x0B1A22);
    static readonly Color CardBorder = Hex(0x3A3328);
    static readonly Color Violet = Hex(0xB04DFF);
    static readonly Color VioletLight = Hex(0xE070FF);
    static readonly Color VioletCard = Hex(0x21142E, 0.92f);
    static readonly Color VioletLine = Hex(0x4A2A66);
    static readonly Color RankChip = Hex(0x3A1650);
    static readonly Color Pink = Hex(0xFF2E97);
    static readonly Color Yellow = Hex(0xFFE14D);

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

    Text coinText, evoText;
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

    void OnCoinsChanged(int total) { if (coinText != null) coinText.text = FormatNum(total); }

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

        // PLAY waits for the mouse button / Space / touch to be let go, so the same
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
        else if ((kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) && Time.unscaledTime - openedAt > 0.3f)
        {
            QueuePlay();
        }
        else if (kb.rightArrowKey.wasPressedThisFrame) SwitchArena(1);
        else if (kb.leftArrowKey.wasPressedThisFrame) SwitchArena(-1);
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
    void QueuePlay()
    {
        if (startQueued) return;
        startQueued = true;   // GrudgeAudio clicks when the run starts
    }

    // Loads the next (+1) or previous (-1) arena behind the menu, and shows its name and Nemesis.
    void SwitchArena(int step)
    {
        if (startQueued || !ArenaManager.Step(step)) return;
        Click();
        Rebuild();
    }

    void OpenDossier()
    {
        Click();
        if (GameManager.I != null) GameManager.I.ShowDossierFromMenu();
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
        coinText = evoText = null;
        for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);

        float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
        tall = sh > sw * 1.05f;
        float scale = tall ? Mathf.Min(sw / 420f, sh / 800f) : Mathf.Min(sh / 720f, sw / 1200f);
        scale = Mathf.Max(0.1f, scale);
        scaler.scaleFactor = scale;
        W = sw / scale;
        H = sh / scale;

        Box(root, "Background", 0, 0, W, H, Bg).raycastTarget = true;   // blocks clicks to the game

        if (tall) BuildTall();
        else BuildWide();

        BuildToast();
        RefreshLive();
    }

    // ---------------- WIDE (landscape / web) ----------------
    void BuildWide()
    {
        const float barH = 72;
        BuildTopBar(barH, 32, 36, 44, 18);

        // All three sections share one vertical centre, between the top bar and the bottom edge.
        float midY = barH + (H - barH) / 2f;

        // LEFT: You
        float leftW = 300;
        var entries = LeftEntries();
        float leftH = 32 + entries.Count * 76 + (entries.Count - 1) * 12;
        float y = midY - leftH / 2f;
        Label(root, "YOU", fExtra, 14, CyanLight, TextAnchor.MiddleLeft, 32, y, leftW, 20);
        y += 32;
        foreach (var e in entries)
        {
            StatCard(root, 32, y, leftW, 76, e);
            y += 76 + 12;
        }

        // RIGHT: Your Nemesis
        float cardW = 310;
        NemesisCard(root, W - 32 - cardW, midY, cardW);

        // CENTRE: arena + PLAY, centred between the two side sections
        float l = 32 + leftW + 24, r = W - 32 - cardW - 24;
        float colW = r - l, cx = (l + r) / 2f;
        const float playH = 112;
        y = midY - (26 + 50 + 32 + playH) / 2f;
        Label(root, ArenaLabel, fSemi, 15, Brass, TextAnchor.MiddleCenter, l, y, colW, 20);
        y += 26;
        Text title = Label(root, ArenaName, fYatra, 44, Parchment, TextAnchor.MiddleCenter, cx - 164, y, 328, 50);
        FitText(title, 28, 44);
        ArenaArrows(root, cx, y + 1, 172, 48);
        y += 50 + 32;
        float pw = Mathf.Min(400f, colW);
        PlayButton(root, cx - pw / 2f, y, pw, playH, 60);
    }

    // ---------------- TALL (portrait / phones) ----------------
    void BuildTall()
    {
        const float barH = 60, tabH = 76;
        BuildTopBar(barH, 14, 28, 40, 15);

        // Bottom tab bar = the "You" section
        Box(root, "TabBar", 0, H - tabH, W, tabH, Hex(0x12141B, 0.96f));
        Box(root, "TabBarLine", 0, H - tabH, W, 2, BrassDark);
        var entries = LeftEntries();
        float tabW = W / entries.Count;
        for (int i = 0; i < entries.Count; i++)
            TabItem(root, i * tabW, H - tabH + 2, tabW, tabH - 2, entries[i]);

        // Compact Nemesis card above the tab bar
        float cardH = 128;
        float cardY = H - tabH - 16 - cardH;
        NemesisCompact(root, 16, cardY, W - 32, cardH);

        // Arena + PLAY, centred in the space between the top bar and the card
        float top = barH + 16, bottom = cardY - 16;
        float pw = Mathf.Min(340f, W - 48f), ph = 96;
        float blockH = 24 + 44 + 24 + ph + 8;
        float y = top + Mathf.Max(0f, (bottom - top - blockH) / 2f);
        Label(root, ArenaLabel, fSemi, 14, Brass, TextAnchor.MiddleCenter, 16, y, W - 32, 20);
        y += 24;
        Text title = Label(root, ArenaName, fYatra, 38, Parchment, TextAnchor.MiddleCenter, W / 2f - 140, y, 280, 44);
        FitText(title, 26, 38);
        ArenaArrows(root, W / 2f, y, 146, 44);
        y += 44 + 24;
        PlayButton(root, (W - pw) / 2f, y, pw, ph, 52);
    }

    // ================= Pieces =================
    // Top bar: GRUDGE on the left, coins and settings on the right.
    void BuildTopBar(float barH, float pad, int titleSize, float pillH, int pillFont)
    {
        Box(root, "TopBar", 0, 0, W, barH, TopBar);
        Box(root, "TopBarLine", 0, barH, W, 2, BrassDark);
        Label(root, "GRUDGE", fYatra, titleSize, Parchment, TextAnchor.MiddleLeft, pad, 0, 400, barH);

        float x = W - pad;
        x -= pillH;
        SettingsButton(root, x, (barH - pillH) / 2f, pillH);
        float cw = tall ? 104 : 130;
        x -= 12 + cw;
        coinText = CoinPill(root, x, (barH - pillH) / 2f, cw, pillH, pillFont);
    }

    Text CoinPill(RectTransform parent, float x, float y, float w, float h, int fontSize)
    {
        Image bg = Panel(parent, "Coins", x, y, w, h, h / 2f, 1, PillBg, Brass);
        float isz = h * 0.5f;
        Icon(bg.rectTransform, "icon_coin", h * 0.36f, (h - isz) / 2f, isz, isz, Color.white);
        float tx = h * 0.36f + isz + 6;
        return Label(bg.rectTransform, FormatNum(CoinWallet.Coins), fExtra, fontSize, Cream, TextAnchor.MiddleLeft, tx, 0, w - tx - 8, h);
    }

    void SettingsButton(RectTransform parent, float x, float y, float size)
    {
        Image b = Panel(parent, "Settings", x, y, size, size, 10, 1, PillBg, BrassDark);
        MakeButton(b, OpenSettings);
        Icon(b.rectTransform, "icon_settings", size * 0.2f, size * 0.2f, size * 0.6f, size * 0.6f, Sand);
    }

    struct Entry
    {
        public string title, sub, icon, shortTitle;
        public Action act;
    }

    List<Entry> LeftEntries()
    {
        NemesisSaveData d = NemesisSave.Data;
        return new List<Entry>
        {
            new Entry { title = "Inventory", shortTitle = "Inventory", sub = "Gear and items", icon = "icon_bag", act = OpenInventory },
            new Entry { title = "Tricks", shortTitle = "Tricks", sub = NemesisSave.StolenTricks.Count + " of " + TrickCount + " stolen · always on", icon = "icon_tricks", act = OpenTricks },
            new Entry { title = "Fight stats", shortTitle = "Stats", sub = NemesisSave.TotalRuns + (NemesisSave.TotalRuns == 1 ? " fight · " : " fights · ") + FormatNum(NemesisSave.TotalKills) + " kills", icon = "icon_stats", act = OpenStats },
        };
    }

    static int TrickCount => Enum.GetValues(typeof(NemesisTrait)).Length;

    void StatCard(RectTransform parent, float x, float y, float w, float h, Entry e)
    {
        Image b = Panel(parent, "Card_" + e.title, x, y, w, h, 12, 2, PillBg, CardBorder);
        MakeButton(b, e.act);
        Image box = Panel(b.rectTransform, "IconBox", 16, (h - 44) / 2f, 44, 44, 10, 1, IconBoxBg, Cyan);
        Icon(box.rectTransform, e.icon, 10, 10, 24, 24, CyanLight);
        Label(b.rectTransform, e.title, fExtra, 20, TextMain, TextAnchor.LowerLeft, 74, 0, w - 84, h / 2f + 2);
        Text sub = Label(b.rectTransform, e.sub, fMedium, 14, TextMuted, TextAnchor.UpperLeft, 74, h / 2f + 2, w - 84, h / 2f - 4);
        FitText(sub, 10, 14);
    }

    void TabItem(RectTransform parent, float x, float y, float w, float h, Entry e)
    {
        Image b = Box(parent, "Tab_" + e.title, x, y, w, h, new Color(0, 0, 0, 0.001f));
        MakeButton(b, e.act);
        Image box = Panel(b.rectTransform, "IconBox", (w - 36) / 2f, 8, 36, 36, 9, 1, IconBoxBg, Cyan);
        Icon(box.rectTransform, e.icon, 8, 8, 20, 20, CyanLight);
        Label(b.rectTransform, e.shortTitle, fSemi, 14, TextDim, TextAnchor.MiddleCenter, 0, 46, w, 22);
    }

    // Arrow buttons beside the arena name. Only the ones that lead somewhere are shown:
    // right = next arena, left = previous arena. 'inner' = distance from the centre to the button.
    void ArenaArrows(RectTransform parent, float cx, float y, float inner, float size)
    {
        if (ArenaManager.HasNext) ArenaArrow(parent, "NextArena", cx + inner, y, size, 1);
        if (ArenaManager.HasPrevious) ArenaArrow(parent, "PreviousArena", cx - inner - size, y, size, -1);
    }

    void ArenaArrow(RectTransform parent, string name, float x, float y, float size, int step)
    {
        Image b = Panel(parent, name, x, y, size, size, 12, 2, PillBg, Brass);
        MakeButton(b, () => SwitchArena(step));
        float pad = size * 0.2f;
        RawImage icon = Icon(b.rectTransform, "icon_chevron", pad, pad, size - 2 * pad, size - 2 * pad, Cream);
        if (step < 0) icon.uvRect = new Rect(1, 0, -1, 1);   // the same arrow, mirrored
    }

    // Big chunky PLAY: cyan, thick brass border, a darker cyan "3D" edge below and a soft glow.
    void PlayButton(RectTransform parent, float x, float y, float w, float h, int fontSize)
    {
        Img(parent, "PlayGlow", x - 30, y - 22, w + 60, h + 60, Glow(30, Hex(0x2EC4F0, 0.35f)));
        Panel(parent, "PlayEdge", x, y + 8, w, h, 24, 0, CyanDeep, CyanDeep);
        Image b = Panel(parent, "Play", x, y, w, h, 24, 5, Cyan, Brass);
        MakeButton(b, QueuePlay);
        Label(b.rectTransform, "PLAY", fExtra, fontSize, PlayInk, TextAnchor.MiddleCenter, 0, 4, w, h);
    }

    // ---------------- Nemesis ----------------
    // The card grows with its text, so it is placed by its vertical centre (midY).
    void NemesisCard(RectTransform parent, float x, float midY, float w)
    {
        NemesisSaveData d = NemesisSave.Data;
        Image card = Panel(parent, "NemesisCard", x, midY, w, 300, 14, 2, VioletCard, Violet);
        card.rectTransform.pivot = new Vector2(0, 0.5f);
        MakeButton(card, OpenDossier).transition = Selectable.Transition.None;   // whole card opens the Dossier
        var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(22, 22, 20, 20);
        v.spacing = 10;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        FlowText(card.transform, "YOUR NEMESIS", fExtra, 13, Pink);

        // Name on the left, rank chip on the right (the name shrinks if the chip is long)
        RectTransform nameRow = FlowRow(card.transform, 40);
        float rowW = w - 44;
        string rank = "Rank " + d.rank + (d.hardened ? " · Hardened" : "");
        Text chipText = Label(nameRow, rank, fExtra, 14, VioletLight, TextAnchor.MiddleCenter, 0, 0, 200, 26);
        float chipW = chipText.preferredWidth + 22;
        Image chip = Panel(nameRow, "Rank", rowW - chipW, 7, chipW, 26, 12, 0, RankChip, RankChip);
        chipText.transform.SetParent(chip.transform, false);
        Place(chipText.rectTransform, 0, 0, chipW, 26);
        Text name = Label(nameRow, NemesisName, fExtra, 34, TextMain, TextAnchor.MiddleLeft, 0, 0, rowW - chipW - 10, 40);
        FitText(name, 16, 34);

        // Next evolution
        FlowBox(card.transform, 1, VioletLine);
        RectTransform evoRow = FlowRow(card.transform, 22);
        Stretch(Label(evoRow, "Next evolution", fMedium, 15, TextDim, TextAnchor.MiddleLeft, 0, 0, 10, 22).rectTransform);
        evoText = Label(evoRow, "", fExtra, 16, TextMain, TextAnchor.MiddleRight, 0, 0, 10, 22);
        Stretch(evoText.rectTransform);

        // Learned from your last fight
        FlowBox(card.transform, 1, VioletLine);
        List<string> lines = d.lastLearnedLines;
        if (d.runs == 0)
        {
            FlowText(card.transform, "Not met yet", fMedium, 14, TextDim);
            FlowText(card.transform, "Survive the waves. It studies how you move, then comes for you.", fMedium, 15, TextMain);
        }
        else if (lines.Count == 0)
        {
            FlowText(card.transform, "Learned from your last fight", fMedium, 14, TextDim);
            FlowText(card.transform, "Nothing yet. It needs a longer fight to read you.", fMedium, 15, TextMain);
        }
        else
        {
            FlowText(card.transform, "Learned from your last fight", fMedium, 14, TextDim);
            int n = Mathf.Min(3, lines.Count);
            for (int i = 0; i < n; i++)
                FlowText(card.transform, HighlightNumbers(lines[i]), fMedium, 15, TextMain).lineSpacing = 0.95f;
        }
    }

    // Phone version: name + rank, next evolution and one learned line. Tap = Dossier.
    void NemesisCompact(RectTransform parent, float x, float y, float w, float h)
    {
        NemesisSaveData d = NemesisSave.Data;
        Image card = Panel(parent, "NemesisCard", x, y, w, h, 14, 2, VioletCard, Violet);
        MakeButton(card, OpenDossier).transition = Selectable.Transition.None;
        RectTransform cr = card.rectTransform;
        float tx = 16, tw = w - 32;
        Label(cr, "YOUR NEMESIS", fExtra, 11, Pink, TextAnchor.MiddleLeft, tx, 10, tw, 16);
        Text name = Label(cr, NemesisName + "  <size=13><color=" + Html(VioletLight) + ">Rank " + d.rank + "</color></size>",
                          fExtra, 21, TextMain, TextAnchor.MiddleLeft, tx, 26, tw, 26);
        FitText(name, 14, 21);
        Label(cr, "Next evolution", fMedium, 13, TextDim, TextAnchor.MiddleLeft, tx, 54, tw, 20);
        evoText = Label(cr, "", fExtra, 14, TextMain, TextAnchor.MiddleRight, tx, 54, tw, 20);
        string learned = d.runs == 0 ? "Not met yet. It studies how you move."
                       : d.lastLearnedLines.Count > 0 ? HighlightNumbers(d.lastLearnedLines[0]) : "It is still reading you.";
        Text lt = Label(cr, learned, fMedium, 13, TextMain, TextAnchor.UpperLeft, tx, 78, tw, h - 86);
        lt.horizontalOverflow = HorizontalWrapMode.Wrap;
        lt.verticalOverflow = VerticalWrapMode.Truncate;
    }

    // "You dashed left 72% of the time" -> the numbers in bold yellow, like the mockup.
    static string HighlightNumbers(string s) =>
        Regex.Replace(s, @"\d+(\.\d+)?%?", m => "<b><color=" + Html(Yellow) + ">" + m.Value + "</color></b>");

    // ================= Live values =================
    void RefreshLive()
    {
        if (coinText != null) coinText.text = FormatNum(CoinWallet.Coins);
        if (evoText != null) evoText.text = NextEvolutionText();
    }

    // It evolves the first time the game opens on a new day after a run (NemesisSave.TryEvolve).
    static string NextEvolutionText()
    {
        NemesisSaveData d = NemesisSave.Data;
        if (d.runs == 0) return "After your first fight";
        if (d.lastPlayDay != NemesisSave.Today) return "Fight today";
        TimeSpan left = DateTime.Now.Date.AddDays(1) - DateTime.Now;
        return left.TotalHours >= 1 ? (int)left.TotalHours + "h " + left.Minutes + "m" : left.Minutes + "m " + left.Seconds + "s";
    }

    static string FormatNum(int c) => c.ToString("N0", CultureInfo.InvariantCulture);

    // ================= Overlays: Inventory, Tricks, Fight stats, Settings =================
    void OpenInventory()
    {
        Click();
        RectTransform p = OpenOverlay("Inventory");
        FlowText(p, "Gear and items will live here. Not decided yet.", fMedium, 16, TextDim);
    }

    void OpenTricks()
    {
        Click();
        NemesisSaveData d = NemesisSave.Data;
        RectTransform p = OpenOverlay("Tricks  " + NemesisSave.StolenTricks.Count + " / " + TrickCount);
        FlowText(p, "Beat your Nemesis to steal one of its tricks. Each one is a permanent buff, on in every run.", fMedium, 15, TextDim);
        foreach (NemesisTrait t in Enum.GetValues(typeof(NemesisTrait)))
        {
            string n = t.ToString();
            if (NemesisSave.StolenTricks.Contains(n)) FlowText(p, NemesisSave.TrickPerk(n), fSemi, 17, CyanLight);
            else FlowText(p, "Locked  ·  beat a Nemesis that is a " + TitleCase(NemesisDirector.TraitName(t)), fMedium, 16, TextMuted);
        }
    }

    void OpenStats()
    {
        Click();
        NemesisSaveData d = NemesisSave.Data;
        RectTransform p = OpenOverlay("Fight stats");
        StatRow(p, "Fights", FormatNum(NemesisSave.TotalRuns));
        StatRow(p, "Enemies killed", FormatNum(NemesisSave.TotalKills));
        StatRow(p, "You beat the Nemesis", FormatNum(NemesisSave.TotalWins));
        StatRow(p, "It beat you", FormatNum(NemesisSave.TotalLosses));
        StatRow(p, "Longest fight", FormatTime(NemesisSave.BestTime));
        StatRow(p, "Tricks stolen", NemesisSave.StolenTricks.Count + " / " + TrickCount);
        if (d.lastBuild.Count > 0)
            FlowText(p, "Last build: " + string.Join(", ", d.lastBuild), fMedium, 14, TextDim);
    }

    static void StatRow(RectTransform parent, string label, string value)
    {
        RectTransform row = FlowRow(parent, 30);
        Stretch(Label(row, label, fMedium, 17, TextDim, TextAnchor.MiddleLeft, 0, 0, 10, 30).rectTransform);
        Stretch(Label(row, value, fExtra, 20, Yellow, TextAnchor.MiddleRight, 0, 0, 10, 30).rectTransform);
    }

    static string FormatTime(float t)
    {
        int s = Mathf.FloorToInt(t);
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

    static string TitleCase(string s) =>
        string.IsNullOrEmpty(s) ? "" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant());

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
        FlowButton(p, "Nemesis Dossier", Violet, VioletLight, b => OpenDossier());
        if (GameManager.ShowDebug)
        {
            FlowText(p, "Testing (editor and development builds only)", fMedium, 13, TextMuted);
            FlowButton(p, "Simulate next day  >>", CardBorder, TextDim, b => { NemesisSave.SimulateNextDay(); Click(); Rebuild(); });
            FlowButton(p, "Reset save", CardBorder, TextDim, b => { NemesisSave.ResetAll(); Click(); Rebuild(); });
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
        float ty = tall ? H - 76 - 64 : H - 80;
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

    // ---------------- Layout helpers for the Nemesis card ----------------
    // An empty row of fixed height inside a VerticalLayoutGroup; children are placed inside it.
    static RectTransform FlowRow(Transform parent, float h)
    {
        var go = new GameObject("Row", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = h;
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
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
