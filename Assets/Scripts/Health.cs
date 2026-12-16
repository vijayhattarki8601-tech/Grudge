using UnityEngine;

// GRUDGE - Hit points for the player and enemies.
// The player gets a short invulnerability window after each hit, so a crowd of
// enemies can't melt them in one second (playtest fix, 28 Nov).
public class Health : MonoBehaviour
{
    public int maxHP = 30;
    public bool isPlayer;

    [Tooltip("Player only: seconds of invulnerability after taking a hit.")]
    public float invulnAfterHit = 0.6f;

    public int HP { get; private set; }
    public bool IsDead => HP <= 0;
    public bool IsHitInvulnerable => isPlayer && Time.time < invulnUntil;

    public System.Action<int> OnDamaged;   // amount
    public System.Action OnDeath;

    PlayerController player;
    float invulnUntil;

    void Awake()
    {
        HP = maxHP;
        player = GetComponent<PlayerController>();
    }

    public void TakeDamage(int amount)
    {
        if (IsDead) return;
        if (isPlayer && player != null && player.IsInvulnerable) return;   // dash i-frames
        if (IsHitInvulnerable) return;                                     // post-hit i-frames

        HP -= amount;
        if (isPlayer) invulnUntil = Time.time + invulnAfterHit;
        OnDamaged?.Invoke(amount);

        if (HP <= 0)
        {
            HP = 0;
            OnDeath?.Invoke();
            if (!isPlayer) Destroy(gameObject);
        }
    }

    public void Heal(int amount)
    {
        if (IsDead) return;
        HP = Mathf.Min(maxHP, HP + amount);
    }

    // Revive screen: brings a dead player back with this much HP and a longer
    // invulnerability window. Does not fire OnDamaged or OnDeath.
    public void Revive(int hp, float invulnSeconds)
    {
        HP = Mathf.Clamp(hp, 1, maxHP);
        invulnUntil = Time.time + invulnSeconds;
    }

    // Used by the Nemesis's rank scaling: sets a new max and fills to it.
    public void SetMax(int newMax)
    {
        maxHP = Mathf.Max(1, newMax);
        HP = maxHP;
    }

    // Used by upgrades and stolen tricks.
    public void AddMax(int amount, bool heal)
    {
        maxHP += amount;
        if (heal) HP = Mathf.Min(maxHP, HP + amount);
    }
}
