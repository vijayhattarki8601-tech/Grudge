using System.Collections;
using UnityEngine;

// GRUDGE - Arena 2's Nemesis (placeholder name "Test Boss 1"): a hooded archer.
// It reads the player exactly like the first Nemesis (same traits, learned from your habits),
// but attacks with arrows instead of the gada:
//  - Every attack:     a fan of arrows at where the model thinks you'll BE, then a second fan at its
//                      second guess, which covers "I'll dodge the other way".
//  - Every 3rd attack: it blinks to another spot. A violet ring shows where it will appear.
//  - Closer:           the charge ends in a ring of arrows in all directions.
//  - Dash Punisher:    one fast arrow at the spot where your dash lands.
//  - Corner Flusher:   bombs, same as the first Nemesis.
public class TestBoss1 : Nemesis
{
    [Header("Arrow volleys")]
    public int fanArrows = 5;
    [Tooltip("Width of the whole fan (degrees).")]
    public float fanAngle = 50f;
    [Tooltip("Seconds between the first and the second fan.")]
    public float secondFanDelay = 0.35f;
    [Tooltip("Arrows in the second fan (first guess wrong? this one covers the second guess). 0 = no second fan.")]
    public int secondFanArrows = 3;
    [Tooltip("Extra arrows per fan below half HP.")]
    public int enragedExtraArrows = 2;
    public int ringArrows = 14;
    [Tooltip("Height the arrows fly at. The player is about 2 m tall.")]
    public float arrowHeight = 1f;

    [Header("Blink")]
    [Tooltip("Blinks after every Nth attack. 0 = never.")]
    public int blinkEvery = 3;
    [Tooltip("Seconds the violet ring shows before it appears there.")]
    public float blinkWarning = 0.6f;
    [Tooltip("Never appears closer to the player than this (m).")]
    public float blinkMinDistance = 6f;

    bool planned;
    int attacks;
    GameObject blinkRing;
    protected override bool HasPlannedAttack => planned;

    bool Enraged => Health.HP < Health.maxHP * 0.5f;

    // Bow drawn: lock the direction it faces, so the player can see the shot coming.
    protected override void PlanSlam(float secondsToSlam, bool enraged)
    {
        planned = true;
        Vector3 d = FlatDirTo(Guess(false));
        slamFacing = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
    }

    protected override void CancelPendingSlam() { planned = false; }

    protected override void Slam()
    {
        planned = false;
        slamFacing = Vector3.zero;
        lastSlamTime = Time.time;
        attacks++;
        PlayAttackAnim();
        Fan(Guess(false), fanArrows + (Enraged ? enragedExtraArrows : 0));
        if (secondFanArrows > 0) StartCoroutine(SecondFan());
        if (blinkEvery > 0 && attacks % blinkEvery == 0) StartCoroutine(Blink());
    }

    IEnumerator SecondFan()
    {
        yield return new WaitForSeconds(secondFanDelay);
        if (!CanAct) yield break;
        PlayAttackAnim();
        Fan(Guess(true), secondFanArrows + (Enraged ? enragedExtraArrows : 0));
    }

    // Where the player will be when an arrow gets there.
    Vector3 Guess(bool second)
    {
        PlayProfile p = PlayProfile.I;
        if (p == null) return player.position;
        float travel = FlatDirTo(player.position).magnitude / Mathf.Max(1f, bulletSpeed);
        return second ? p.PredictPositionAlt(travel) : p.PredictPosition(travel);
    }

    void Fan(Vector3 target, int arrows)
    {
        Vector3 d = FlatDirTo(target);
        if (d.sqrMagnitude < 0.01f) d = transform.forward;
        for (int i = 0; i < arrows; i++)
        {
            float a = arrows == 1 ? 0f : Mathf.Lerp(-fanAngle * 0.5f, fanAngle * 0.5f, i / (float)(arrows - 1));
            Shoot(Quaternion.Euler(0f, a, 0f) * d, bulletSpeed);
        }
    }

    void Shoot(Vector3 dir, float speed)
    {
        if (bulletPrefab == null) return;
        dir.y = 0f;
        dir.Normalize();
        Vector3 from = transform.position + dir * 1.2f;
        from.y = arrowHeight;
        Instantiate(bulletPrefab, from, Quaternion.LookRotation(dir)).Init(speed, bulletDamage, false);
    }

    // Closer: the charge ends here
    protected override void RingSlam(bool enraged)
    {
        lastSlamTime = Time.time;
        PlayAttackAnim();
        int n = Mathf.Max(4, ringArrows);
        float offset = Random.Range(0f, 360f / n);
        for (int i = 0; i < n; i++)
            Shoot(Quaternion.Euler(0f, offset + i * 360f / n, 0f) * Vector3.forward, bulletSpeed * 0.8f);
    }

    // Dash Punisher: timed so the arrow arrives just after the dash ends
    protected override IEnumerator Punish(Vector3 dir)
    {
        Vector3 landing = player.position + dir * pc.dashSpeed * pc.dashDuration;
        landing.x = Mathf.Clamp(landing.x, -14.3f, 14.3f);
        landing.z = Mathf.Clamp(landing.z, -9.3f, 9.3f);

        float speed = bulletSpeed * punishBulletSpeedMult;
        float wait = pc.dashDuration + 0.05f - FlatDirTo(landing).magnitude / Mathf.Max(1f, speed);
        if (wait > 0f) yield return new WaitForSeconds(wait);
        if (!CanAct || TooCloseToSlam()) yield break;
        Vector3 d = FlatDirTo(landing);
        if (d.sqrMagnitude < 0.01f) yield break;
        PlayAttackAnim();
        Shoot(d, speed);
    }

    IEnumerator Blink()
    {
        yield return new WaitForSeconds(secondFanDelay + 0.1f);
        if (!CanAct) yield break;

        Vector3 spot = transform.position;
        for (int tries = 0; tries < 30; tries++)
        {
            var p = new Vector3(Random.Range(-12f, 12f), transform.position.y, Random.Range(-7f, 7f));
            if (FlatDistance(p, player.position) < blinkMinDistance || FlatDistance(p, transform.position) < 5f) continue;
            spot = p;
            break;
        }
        if (spot == transform.position) yield break;

        blinkRing = SpawnRing.Create("BlinkRing", new Vector3(spot.x, 0.03f, spot.z), 1.1f, 0.8f, 0.05f,
            new Color32(0xB0, 0x4D, 0xFF, 0xFF), new Color32(0xE0, 0x70, 0xFF, 0xFF));
        yield return new WaitForSeconds(blinkWarning);
        Destroy(blinkRing);
        // Stay put if it is charging, or if the player walked onto the ring
        if (CanAct && !IsCharging && FlatDistance(spot, player.position) > 2.5f) transform.position = spot;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (blinkRing != null) Destroy(blinkRing);
    }
}
