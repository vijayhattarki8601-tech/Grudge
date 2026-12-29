using System.Collections.Generic;
using UnityEngine;

// GRUDGE - The voxel body of someone who can roll (the Roller and Test Boss 1). It walks, crouches, tucks into
// a ball, turns with the roll and unfolds back onto its feet. The model needs knees: parts shinL and shinR.
public class RollingBody
{
    // The pose while standing, in degrees (negative = the limb goes forward and up). Change these for other poses.
    public float torso = 14f, head = -8f, arms = -15f, forearms = -55f, knees;

    public readonly Dictionary<string, Transform> Parts = new Dictionary<string, Transform>();
    public readonly Renderer[] Renderers;

    const float CentreHeight = 0.4f;      // the middle of the standing body, as a part of its height
    const float TuckTime = 0.12f;         // seconds to go from standing to a ball

    readonly Transform enemy, body, pivot, model;
    readonly float height, ballSize, standingCentre;
    readonly Vector3 modelHome, tuckedShift;
    Vector3 lastPos;
    float tuck, walk, walkPhase, legYaw;

    // 'tuckedCentre' = the middle of the rolled-up body (height, forward), as a part of its height
    public RollingBody(Transform enemy, string modelName, float height, float ballSize, Vector2 tuckedCentre)
    {
        this.enemy = enemy;
        this.height = height;
        this.ballSize = ballSize;
        body = EnemyBody.Build(enemy, modelName, height, Parts);
        Renderers = body.GetComponentsInChildren<Renderer>();
        lastPos = enemy.position;

        // A joint in the middle of the body, so the roll turns around it
        standingCentre = height * CentreHeight;
        pivot = new GameObject("pivot").transform;
        pivot.SetParent(body, false);
        pivot.localPosition = new Vector3(0f, standingCentre, 0f);
        if (Parts.TryGetValue("torso", out Transform t))
        {
            model = t.parent;
            model.SetParent(pivot, true);
            modelHome = model.localPosition;
        }
        // Rolled up, the middle is further forward. It is moved onto the joint, or the roll wobbles and jerks.
        tuckedShift = new Vector3(0f, height * tuckedCentre.x - standingCentre, height * tuckedCentre.y);
    }

    // Call every frame after moving. 'crouch': 0 = standing, 0.5 = ready to roll. 'roll' = the roll in progress, or null.
    // 'shake' = degrees to lean sideways.
    public void Animate(float dt, float crouch, RollMove roll, float hopHeight = 0f, float shake = 0f)
    {
        float hop = 0f, spin = 0f;
        if (roll == null) tuck = Mathf.MoveTowards(tuck, crouch, dt / TuckTime);
        else
        {
            float t = roll.LandingT;
            tuck = roll.IsLanding ? 1f - Mathf.SmoothStep(0f, 1f, t * 1.15f) : Mathf.MoveTowards(tuck, 1f, dt / TuckTime);
            hop = 4f * hopHeight * t * (1f - t);
            spin = roll.Spin;
        }

        body.position = new Vector3(enemy.position.x, 0f, enemy.position.z);     // feet on the floor, also when the enemy swells
        body.localRotation = Quaternion.Euler(0f, 0f, shake);
        pivot.localPosition = new Vector3(0f, Mathf.Lerp(standingCentre - (1f - Mathf.Cos(knees * 0.5f * Mathf.Deg2Rad)) * height * 0.3f, ballSize * 0.5f, tuck) + hop, 0f);
        pivot.localRotation = Quaternion.Euler(spin, 0f, 0f);
        if (model) model.localPosition = modelHome - tuckedShift * (tuck * tuck);

        // Legs step with the distance walked and point where he walks
        Vector3 moved = Quaternion.Inverse(enemy.rotation) * (enemy.position - lastPos);
        moved.y = 0f;
        lastPos = enemy.position;
        float speed = dt > 0f ? moved.magnitude / dt : 0f;
        bool walking = roll == null && speed > 0.3f;
        walk = Mathf.MoveTowards(walk, walking ? 1f : 0f, dt / 0.15f);
        float way = 1f, yaw = 0f;
        if (walking)
        {
            yaw = Mathf.Atan2(moved.x, moved.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(yaw) > 95f) { yaw -= 180f * Mathf.Sign(yaw); way = -1f; }     // backwards
            walkPhase += way * moved.magnitude * 10.9f / height;
        }
        legYaw = Mathf.MoveTowards(legYaw, yaw, 500f * dt) * (1f - tuck);

        float amount = walk * (1f - tuck), swing = Mathf.Sin(walkPhase) * 28f * amount;
        float bendL = Mathf.Max(0f, Mathf.Cos(walkPhase)) * 35f * amount, bendR = Mathf.Max(0f, -Mathf.Cos(walkPhase)) * 35f * amount;

        Bend("torso", torso, 75f);
        Bend("head", head, 90f);
        Bend("legL", -swing - knees * 0.5f, -132f, legYaw);
        Bend("legR", swing - knees * 0.5f, -132f, legYaw);
        Bend("shinL", bendL + knees, 125f);
        Bend("shinR", bendR + knees, 125f);
        Bend("armL", arms + swing, -70f);
        Bend("armR", arms - swing, -70f);
        Bend("foreL", forearms, -50f);
        Bend("foreR", forearms, -50f);
    }

    void Bend(string part, float standing, float tucked, float yaw = 0f)
    {
        if (Parts.TryGetValue(part, out Transform t))
            t.localRotation = Quaternion.Euler(Mathf.Lerp(standing, tucked, tuck), yaw, 0f);
    }
}
