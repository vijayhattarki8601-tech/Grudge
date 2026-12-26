using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// GRUDGE - After each wave: pause and pick 1 of 3 upgrades (click a card, or press 1 / 2 / 3).
public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager I { get; private set; }
    public bool Choosing { get; private set; }
    public readonly List<string> Picked = new List<string>();

    class Upgrade
    {
        public string name, desc;
        public System.Action apply;
        public System.Func<bool> available;
    }

    readonly List<Upgrade> pool = new List<Upgrade>();
    readonly Upgrade[] offer = new Upgrade[3];

    PlayerController pc;
    PlayerShooter ps;
    Health ph;
    GUIStyle cardStyle, titleStyle;

    static readonly Color UiPanel = new Color32(0x15, 0x18, 0x21, 240);
    static readonly Color UiHighlight = new Color32(0xFF, 0xE1, 0x4D, 255);

    void Awake() { I = this; }
    void OnDestroy() { if (I == this) I = null; }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            pc = p.GetComponent<PlayerController>();
            ps = p.GetComponent<PlayerShooter>();
            ph = p.GetComponent<Health>();
        }
        BuildPool();

        WaveSpawner spawner = FindFirstObjectByType<WaveSpawner>();
        if (spawner != null) spawner.OnWaveCleared += _ => Offer();
    }

    void BuildPool()
    {
        pool.Add(new Upgrade { name = "Rapid Fire", desc = "+25% fire rate", apply = () => ps.fireRate *= 1.25f });
        pool.Add(new Upgrade { name = "Heavy Rounds", desc = "+4 bullet damage", apply = () => ps.damage += 4 });
        pool.Add(new Upgrade { name = "Split Shot", desc = "+1 bullet per shot", apply = () => ps.projectiles += 1, available = () => ps.projectiles < 4 });
        pool.Add(new Upgrade { name = "Swift Feet", desc = "+15% move speed", apply = () => pc.moveSpeed *= 1.15f });
        pool.Add(new Upgrade { name = "Quick Dash", desc = "Dash recharges 25% faster", apply = () => pc.dashCooldown *= 0.75f });
        pool.Add(new Upgrade { name = "Vitality", desc = "+25 max HP and heal 25", apply = () => ph.AddMax(25, true) });
        pool.Add(new Upgrade { name = "Long Barrel", desc = "+30% bullet speed", apply = () => ps.bulletSpeed *= 1.3f });
    }

    void Offer()
    {
        if (GameManager.IsOver || pc == null || ps == null || ph == null) return;
        if (GameManager.IsDowned) { StartCoroutine(OfferAfterRevive()); return; }   // rare: died as the wave ended

        var candidates = new List<Upgrade>();
        foreach (Upgrade u in pool) if (u.available == null || u.available()) candidates.Add(u);
        for (int i = 0; i < 3; i++)
        {
            int k = Random.Range(0, candidates.Count);
            offer[i] = candidates[k];
            candidates.RemoveAt(k);
        }

        Choosing = true;
        Time.timeScale = 0f;
        CoinWallet.Save();   // the game is paused here, so a slow disk write is not felt
        pc.enabled = false;
        ps.enabled = false;
    }

    System.Collections.IEnumerator OfferAfterRevive()
    {
        while (GameManager.IsDowned) yield return null;
        Offer();
    }

    void Choose(int i)
    {
        if (!Choosing) return;
        offer[i].apply();
        Picked.Add(offer[i].name);
        Choosing = false;
        Time.timeScale = 1f;
        if (!GameManager.IsOver)
        {
            pc.enabled = true;
            ps.enabled = true;
        }
    }

    void Update()
    {
        if (!Choosing) return;
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.digit1Key.wasPressedThisFrame) Choose(0);
        else if (kb.digit2Key.wasPressedThisFrame) Choose(1);
        else if (kb.digit3Key.wasPressedThisFrame) Choose(2);
    }

    void OnGUI()
    {
        if (!Choosing) return;
        GUI.depth = -10;
        float s = Screen.height / 600f;

        if (cardStyle == null)
        {
            cardStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(16 * s), wordWrap = true, richText = true };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(26 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            titleStyle.normal.textColor = UiHighlight;
        }

        Color old = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.55f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;

        GUI.Label(new Rect(0, Screen.height * 0.22f, Screen.width, 40 * s), "PICK AN UPGRADE", titleStyle);

        float w = 200 * s, h = 150 * s, gap = 24 * s;
        float x0 = (Screen.width - (3 * w + 2 * gap)) / 2f, y = Screen.height * 0.34f;
        for (int i = 0; i < 3; i++)
        {
            Rect r = new Rect(x0 + i * (w + gap), y, w, h);
            string label = "<b>" + offer[i].name + "</b>\n\n" + offer[i].desc + "\n\n[" + (i + 1) + "]";
            if (GUI.Button(r, label, cardStyle)) Choose(i);
        }
    }
}
