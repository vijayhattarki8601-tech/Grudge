using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Shared base for all enemies: keeps a list of living enemies,
// finds the player, keeps enemies inside the arena and stops them bunching up.
[RequireComponent(typeof(Health))]
public class Enemy : MonoBehaviour
{
    public static readonly List<Enemy> All = new List<Enemy>();
    public static System.Action<Enemy> OnAnyEnemyDied;

    [Header("Arena bounds (half size)")]
    public float boundX = 14.4f;
    public float boundZ = 9.4f;

    // Metres to keep between enemies of this kind when a wave spawns. 0 = anywhere.
    public virtual float SpawnSpacing => 0f;

    protected Transform player;
    protected Health playerHealth;
    protected Health health;

    protected virtual void Awake()
    {
        health = GetComponent<Health>();
        health.OnDeath += () => OnAnyEnemyDied?.Invoke(this);
    }

    protected virtual void OnEnable()  { All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }

    protected virtual void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerHealth = p.GetComponent<Health>();
        }
    }

    // Plays the attack pose on the voxel model, if this enemy has one.
    VoxelSkin skinAnim;
    bool skinLooked;
    protected void PlayAttackAnim()
    {
        if (!skinLooked) { skinAnim = GetComponent<VoxelSkin>(); skinLooked = true; }
        if (skinAnim != null) skinAnim.Attack();
    }

    protected bool CanAct => player != null && !GameManager.IsOver;

    protected Vector3 FlatDirTo(Vector3 target)
    {
        Vector3 d = target - transform.position;
        d.y = 0f;
        return d;
    }

    // Pushes this enemy away from nearby enemies so they don't stack into one blob.
    protected Vector3 Separation(float radius)
    {
        Vector3 push = Vector3.zero;
        foreach (Enemy e in All)
        {
            if (e == this) continue;
            Vector3 d = transform.position - e.transform.position;
            d.y = 0f;
            float m = d.magnitude;
            if (m > 0.001f && m < radius) push += d / m * (1f - m / radius);
        }
        return push;
    }

    protected void ClampToArena()
    {
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(p.x, -boundX, boundX);
        p.z = Mathf.Clamp(p.z, -boundZ, boundZ);
        transform.position = p;
    }
}
