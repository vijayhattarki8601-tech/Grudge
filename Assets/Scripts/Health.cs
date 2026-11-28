using UnityEngine;

// GRUDGE - Hit points for the player and enemies.
public class Health : MonoBehaviour
{
    public int maxHP = 30;
    public bool isPlayer;

    public int HP { get; private set; }
    public bool IsDead => HP <= 0;

    public System.Action<int> OnDamaged;   // amount
    public System.Action OnDeath;

    PlayerController player;

    void Awake()
    {
        HP = maxHP;
        player = GetComponent<PlayerController>();
    }

    public void TakeDamage(int amount)
    {
        if (IsDead) return;
        if (isPlayer && player != null && player.IsInvulnerable) return;   // dash i-frames

        HP -= amount;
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
}
