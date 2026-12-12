using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Puts a voxel model on a character and animates it.
//  - Legs face where you MOVE, the upper body faces where you AIM (walking backwards
//    plays the walk in reverse instead of moonwalking). The body turns smoothly.
//  - Arms have elbows (upper arm + forearm), so poses read clearly from the top-down camera.
//  - Bow:   archer stance (side-on), bow arm at the target, string hand reaches to the quiver,
//           nocks, draws back to the shoulder, releases. An arrow sits in the hand until the release.
//  - Sword: shield up, sword raised over the head, then slashed down.
//  - Mace:  gada raised behind the head during the telegraph, then slammed into the floor.
//  - The gameplay object's telegraph "swell" (Gunner, Nemesis) shows as the draw / raise pose.
// The model lives in its own object that follows the character, so non-uniform scales on
// the old primitive (e.g. the Gunner's 1 x 1.6 x 1) can't stretch it.
[DefaultExecutionOrder(-200)]
public class VoxelSkin : MonoBehaviour
{
    public enum Style { Auto, Bow, Sword, Mace }

    [Tooltip("Model name in Assets/Resources/Voxels (e.g. Arjuna, KauravaSwordsman, KauravaArcher, Duryodhana)")]
    public string model = "Arjuna";
    [Tooltip("World height of the model in metres.")]
    public float height = 1.8f;
    [Tooltip("World Y of the floor.")]
    public float groundY = 0f;
    public bool hidePrimitives = true;
    public Style style = Style.Auto;

    [Header("Movement")]
    [Tooltip("How fast the body turns toward the aim (degrees per second).")]
    public float turnSpeed = 900f;
    public float strideDegrees = 35f;
    public float stepsPerMetre = 1.1f;
    public float bobHeight = 0.04f;
    [Tooltip("How far the legs can twist away from the aim before switching to a backwards walk.")]
    public float maxLegTwist = 70f;

    [Header("Attack")]
    [Tooltip("Seconds the aim pose is held after the last shot.")]
    public float aimHold = 0.45f;
    public float attackTime = 0.28f;
    [Tooltip("Bow: how far the body turns side-on when aiming (degrees).")]
    public float archerStance = 50f;

    [Header("Bow shot (quiver, nock, draw, release)")]
    [Tooltip("Arrow shown in the hand while nocking and drawing. Empty = pick from the model.")]
    public string handArrowModel = "";
    [Tooltip("Below this time between shots, skip the reach to the quiver on most shots so fast fire still reads.")]
    public float fullCycleMinInterval = 0.3f;
    [Tooltip("At fast fire rates, reach to the quiver every N shots.")]
    public int quiverEveryNShots = 4;

    public Renderer[] Renderers { get; private set; } = new Renderer[0];

    Transform skin, lowerBody, legL, legR, armL, armR, foreL, foreR, torso, head, bow, handArrow;
    Vector3 lastPos, torsoBase, baseRootScale;
    float k, phase, moveAmount, legYaw, aim, lastAttackTime = -99f, sinceAttack = 99f;
    float walkDir = 1f, handArrowOffset, handLocalY = -0.25f;
    int shotCount;
    PlayerShooter shooter;

    void Awake()
    {
        if (hidePrimitives)
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;

        var parts = new Dictionary<string, Transform>();
        skin = VoxelModel.Build(model, null, parts);
        if (skin == null)
        {
            // Model missing: show the old primitives again so the game is still playable
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>()) r.enabled = true;
            enabled = false;
            return;
        }
        skin.name = "VoxelSkin_" + name;

        VoxelModel.Data d = VoxelModel.Load(model);
        k = height / Mathf.Max(0.01f, VoxelModel.Height(d));
        baseRootScale = transform.localScale;

        parts.TryGetValue("legL", out legL);
        parts.TryGetValue("legR", out legR);
        parts.TryGetValue("armL", out armL);
        parts.TryGetValue("armR", out armR);
        parts.TryGetValue("foreL", out foreL);
        parts.TryGetValue("foreR", out foreR);
        parts.TryGetValue("torso", out torso);
        parts.TryGetValue("head", out head);
        parts.TryGetValue("bow", out bow);
        if (torso) torsoBase = torso.localPosition;

        // A hip joint for the legs, so they can turn toward the move direction on their own
        if (legL || legR)
        {
            lowerBody = new GameObject("lowerBody").transform;
            lowerBody.SetParent(skin, false);
            float hipY = legL ? legL.localPosition.y : legR.localPosition.y;
            lowerBody.localPosition = new Vector3(0f, hipY, 0f);
            if (legL) legL.SetParent(lowerBody, true);
            if (legR) legR.SetParent(lowerBody, true);
        }

        if (style == Style.Auto)
            style = bow ? Style.Bow : model.Contains("Duryodhana") ? Style.Mace : Style.Sword;

        if (style == Style.Bow) BuildHandArrow(d);
        Renderers = skin.GetComponentsInChildren<Renderer>(true);
        shooter = GetComponent<PlayerShooter>();
        if (shooter != null) shooter.OnFire += Attack;   // the player's shots play the bow release
        lastPos = transform.position;
        Follow(1f, true);
    }

    void OnEnable() { if (skin) skin.gameObject.SetActive(true); }
    void OnDisable() { if (skin) skin.gameObject.SetActive(false); }

    void OnDestroy()
    {
        if (shooter != null) shooter.OnFire -= Attack;
        if (skin) Destroy(skin.gameObject);
    }

    // The arrow in the string hand. It is placed in world space every frame: nock at the
    // string hand, pointing where the character aims.
    void BuildHandArrow(VoxelModel.Data d)
    {
        string m = !string.IsNullOrEmpty(handArrowModel) ? handArrowModel : model == "Arjuna" ? "ArrowPlayer" : "ArrowRed";
        VoxelModel.Data ad = VoxelModel.Load(m);
        handArrow = VoxelModel.Build(m, skin);
        if (handArrow == null || ad == null) return;
        int minZ = int.MaxValue;
        foreach (VoxelModel.Part p in ad.parts)
            for (int i = 2; i < p.voxels.Length; i += 4) minZ = Mathf.Min(minZ, p.voxels[i]);
        handArrowOffset = -minZ * ad.voxelSize;   // distance from the arrow's origin back to its nock
        foreach (VoxelModel.Part p in d.parts)     // the hand = bottom of the right forearm
        {
            if (p.name != "foreR") continue;
            int minY = int.MaxValue;
            for (int i = 1; i < p.voxels.Length; i += 4) minY = Mathf.Min(minY, p.voxels[i]);
            handLocalY = (minY + 0.5f - p.pivot[1]) * d.voxelSize;
        }
        handArrow.gameObject.SetActive(false);
    }

    // Call when the character shoots or strikes.
    public void Attack()
    {
        shotCount++;
        lastAttackTime = Time.time;
        sinceAttack = 0f;
    }

    // Keeps the model on the character: position, smooth turn, and the telegraph swell.
    void Follow(float dt, bool snap)
    {
        Vector3 p = transform.position;
        skin.position = new Vector3(p.x, groundY, p.z);

        Vector3 f = transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude > 0.0001f)
        {
            Quaternion target = Quaternion.LookRotation(f);
            skin.rotation = snap ? target : Quaternion.RotateTowards(skin.rotation, target, turnSpeed * dt);
        }
        skin.localScale = Vector3.one * k * Swell;
    }

    float Swell => baseRootScale.x > 0.0001f ? transform.localScale.x / baseRootScale.x : 1f;
    bool Telegraphing => Swell > 1.05f;

    static Quaternion Q(float x, float y = 0f, float z = 0f) => Quaternion.Euler(x, y, z);

    void LateUpdate()
    {
        if (skin == null) return;
        float dt = Time.deltaTime;
        Follow(dt, false);
        if (dt <= 0f) return;

        // ---------- Legs: walk toward the movement, upper body keeps the aim
        Vector3 delta = transform.position - lastPos;
        delta.y = 0f;
        lastPos = transform.position;
        float speed = delta.magnitude / dt;
        moveAmount = Mathf.MoveTowards(moveAmount, Mathf.Clamp01(speed / 3f), dt * 6f);

        float targetYaw = 0f;
        if (speed > 0.3f)
        {
            Vector3 local = Quaternion.Inverse(skin.rotation) * delta;
            float ang = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;   // 0 = forward, 180 = backwards
            if (Mathf.Abs(ang) > 90f + 10f * walkDir)                   // small hysteresis
            {
                walkDir = -1f;
                targetYaw = ang - 180f * Mathf.Sign(ang);
            }
            else
            {
                walkDir = 1f;
                targetYaw = ang;
            }
            targetYaw = Mathf.Clamp(targetYaw, -maxLegTwist, maxLegTwist);
        }

        sinceAttack += dt;
        bool inCombat = Time.time - lastAttackTime < aimHold || Telegraphing;
        aim = Mathf.MoveTowards(aim, inCombat ? 1f : 0f, dt * 10f);

        // Archers turn side-on while aiming; the legs keep pointing where they walk
        float stance = style == Style.Bow ? archerStance * aim : 0f;
        legYaw = Mathf.MoveTowardsAngle(legYaw, targetYaw - stance * 0.5f, 600f * dt);
        if (lowerBody) lowerBody.localRotation = Q(0f, legYaw + stance * 0.5f);

        phase += walkDir * delta.magnitude * stepsPerMetre * Mathf.PI * 2f / Mathf.Max(0.01f, height / 1.8f);
        float swing = Mathf.Sin(phase) * strideDegrees * moveAmount;
        if (legL) legL.localRotation = Q(swing);
        if (legR) legR.localRotation = Q(-swing);

        float bob = Mathf.Abs(Mathf.Sin(phase)) * moveAmount * bobHeight / Mathf.Max(0.01f, skin.lossyScale.y);
        Quaternion torsoRot = Q(0f, legYaw * 0.25f * (1f - aim) + stance);
        Quaternion headRot = Q(0f, -stance);
        float armSwing = swing * (1f - aim);

        // Rest arms: swing with the walk, elbows slightly bent
        Quaternion upL = Q(-armSwing * 0.6f), upR = Q(armSwing * 0.6f);
        Quaternion loL = Q(-10f - Mathf.Max(0f, armSwing) * 0.5f), loR = Q(-10f - Mathf.Max(0f, -armSwing) * 0.5f);
        bool arrowVisible = false;

        switch (style)
        {
            case Style.Bow: PoseBow(ref upL, ref loL, ref upR, ref loR, ref arrowVisible); break;
            case Style.Sword: PoseSword(ref upL, ref loL, ref upR, ref loR); break;
            case Style.Mace: PoseMace(ref upL, ref loL, ref upR, ref loR, ref torsoRot); break;
        }

        if (torso)
        {
            torso.localPosition = torsoBase + Vector3.up * bob;
            torso.localRotation = torsoRot;
        }
        if (head) head.localRotation = headRot;
        if (armL) armL.localRotation = upL;
        if (foreL) foreL.localRotation = loL;
        if (armR) armR.localRotation = upR;
        if (foreR) foreR.localRotation = loR;

        if (handArrow)
        {
            handArrow.gameObject.SetActive(arrowVisible);
            if (arrowVisible && foreR)
            {
                // Nock at the string hand, pointing where the character aims
                Vector3 hand = foreR.TransformPoint(new Vector3(0f, handLocalY, 0f));
                Quaternion r = Quaternion.LookRotation(skin.forward);
                handArrow.position = hand + r * Vector3.forward * handArrowOffset * k;
                handArrow.rotation = r;
            }
        }
    }

    // ---------------- Bow
    // Poses are in the torso's frame. With the side-on stance (torso turned by archerStance),
    // "the target" in torso space is turned back by -archerStance.
    void PoseBow(ref Quaternion upL, ref Quaternion loL, ref Quaternion upR, ref Quaternion loR, ref bool arrowVisible)
    {
        float s = archerStance;
        Quaternion bowArm = Q(0f, -s) * Q(-90f);                       // left arm straight at the target
        Quaternion nock = Q(0f, -s - 22f) * Q(-90f);                   // right hand forward to the bow
        Quaternion drawUp = Q(0f, 180f - s) * Q(-90f);                 // right elbow back along the arrow line
        Quaternion drawLo = Q(0f, 0f, 150f);                           // forearm folded: hand at the shoulder
        Quaternion quiverUp = Q(-170f), quiverLo = Q(-70f);            // hand over the shoulder into the quiver
        Quaternion looseUp = Q(0f, 180f - s) * Q(-90f), looseLo = Q(0f, 0f, 100f);   // fingers flick open

        float interval = shooter != null ? 1f / Mathf.Max(0.1f, shooter.fireRate) : 0.9f;
        bool fullCycle = interval >= fullCycleMinInterval || (shotCount % Mathf.Max(1, quiverEveryNShots)) == 0;
        float c = Mathf.Clamp01(sinceAttack / interval);

        Quaternion u, l;
        if (sinceAttack < 0.07f)
        {
            float t = sinceAttack / 0.07f;                              // release snap
            u = Quaternion.Slerp(drawUp, looseUp, t); l = Quaternion.Slerp(drawLo, looseLo, t);
        }
        else if (shooter == null && Telegraphing)
        {
            u = drawUp; l = drawLo; arrowVisible = true;               // enemy archer: drawn during the telegraph
        }
        else if (shooter == null && c >= 1f)
        {
            u = nock; l = Quaternion.identity; arrowVisible = true;    // enemy archer waits nocked
        }
        else if (fullCycle)
        {
            if (c < 0.35f) { float t = Ease(c / 0.35f); u = Quaternion.Slerp(looseUp, quiverUp, t); l = Quaternion.Slerp(looseLo, quiverLo, t); arrowVisible = c > 0.25f; }
            else if (c < 0.6f) { float t = Ease((c - 0.35f) / 0.25f); u = Quaternion.Slerp(quiverUp, nock, t); l = Quaternion.Slerp(quiverLo, Quaternion.identity, t); arrowVisible = true; }
            else { float t = Ease((c - 0.6f) / 0.4f); u = Quaternion.Slerp(nock, drawUp, t); l = Quaternion.Slerp(Quaternion.identity, drawLo, t); arrowVisible = true; }
        }
        else
        {
            if (c < 0.4f) { float t = Ease(c / 0.4f); u = Quaternion.Slerp(looseUp, nock, t); l = Quaternion.Slerp(looseLo, Quaternion.identity, t); arrowVisible = c > 0.2f; }
            else { float t = Ease((c - 0.4f) / 0.6f); u = Quaternion.Slerp(nock, drawUp, t); l = Quaternion.Slerp(Quaternion.identity, drawLo, t); arrowVisible = true; }
        }

        upL = Quaternion.Slerp(upL, bowArm, aim);
        loL = Quaternion.Slerp(loL, Quaternion.identity, aim);
        upR = Quaternion.Slerp(upR, u, aim);
        loR = Quaternion.Slerp(loR, l, aim);
        if (bow) bow.localRotation = Quaternion.Slerp(Quaternion.identity, Q(88f) * Q(0f, 0f, -90f), aim);
        arrowVisible &= aim > 0.5f;
    }

    // ---------------- Sword: shield up, sword raised over the head, then slashed down and across
    void PoseSword(ref Quaternion upL, ref Quaternion loL, ref Quaternion upR, ref Quaternion loR)
    {
        upL = Quaternion.Slerp(upL, Q(-50f, 20f), aim);                // shield arm up in front
        loL = Quaternion.Slerp(loL, Q(-60f), aim);

        float t = sinceAttack / attackTime;
        Quaternion raisedU = Q(-165f, 15f), raisedL = Q(-60f);
        Quaternion struckU = Q(-55f, -40f), struckL = Q(-10f);
        if (t < 1f)
        {
            if (t < 0.35f) { float e = Ease(t / 0.35f); upR = Quaternion.Slerp(upR, raisedU, e); loR = Quaternion.Slerp(loR, raisedL, e); }
            else { float e = Ease((t - 0.35f) / 0.65f); upR = Quaternion.Slerp(raisedU, struckU, e); loR = Quaternion.Slerp(raisedL, struckL, e); }
        }
        else if (aim > 0f)
        {
            float hold = aim * Mathf.Clamp01(2f - t);
            upR = Quaternion.Slerp(upR, struckU, hold);
            loR = Quaternion.Slerp(loR, struckL, hold);
        }
    }

    // ---------------- Mace: raise the gada behind the head (telegraph), slam it into the floor (attack)
    void PoseMace(ref Quaternion upL, ref Quaternion loL, ref Quaternion upR, ref Quaternion loR, ref Quaternion torsoRot)
    {
        Quaternion raisedU = Q(-170f), raisedL = Q(35f), raisedUL = Q(-170f, 15f);
        Quaternion slamU = Q(-65f), slamL = Q(70f), slamUL = Q(-65f, 15f);
        float t = sinceAttack / attackTime;

        if (t < 1.6f)
        {
            // Slam: fast down, hold on the floor a moment, then recover
            float down = Mathf.SmoothStep(0f, 1f, t * 3f);
            float recover = Mathf.Clamp01((t - 1f) / 0.6f);
            Quaternion u = Quaternion.Slerp(Quaternion.Slerp(raisedU, slamU, down), upR, recover);
            Quaternion l = Quaternion.Slerp(Quaternion.Slerp(raisedL, slamL, down), loR, recover);
            Quaternion ul = Quaternion.Slerp(Quaternion.Slerp(raisedUL, slamUL, down), upL, recover);
            upR = u; loR = l; upL = ul; loL = l;
            torsoRot = torsoRot * Q(Mathf.Lerp(-10f, 25f, down) * (1f - recover));
        }
        else if (Telegraphing)
        {
            upR = Quaternion.Slerp(upR, raisedU, aim);
            loR = Quaternion.Slerp(loR, raisedL, aim);
            upL = Quaternion.Slerp(upL, raisedUL, aim);
            loL = Quaternion.Slerp(loL, raisedL, aim);
            torsoRot = torsoRot * Q(-10f * aim);
        }
    }

    static float Ease(float t) => t * t * (3f - 2f * t);
}
