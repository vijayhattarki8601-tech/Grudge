using UnityEngine;

// GRUDGE - Arena 2's melee enemy. Walks up slowly, stops and raises its axe while a red lane shows
// where it will go, then rushes down that lane. It can't turn mid-rush, so sidestep, then punish
// it while it recovers.
public class EnemyBrute : Enemy
{
    enum State { Walk, WindUp, Rush, Recover }

    public float speed = 2.6f;
    [Tooltip("Starts the rush when the player is this close (m).")]
    public float rushRange = 7f;
    [Tooltip("Warning time before the rush.")]
    public float windUpTime = 0.65f;
    public float rushSpeed = 15f;
    public float rushTime = 0.5f;
    [Tooltip("Stands still this long after a rush: the player's chance to hit back.")]
    public float recoverTime = 0.9f;

    [Header("Damage")]
    public int rushDamage = 15;
    [Tooltip("Touching it when it isn't rushing.")]
    public int contactDamage = 6;
    public float contactRange = 1.2f;
    public float contactCooldown = 0.8f;

    [Header("Warning lane")]
    public float laneWidth = 0.9f;
    public Color laneColor = new Color(0.608f, 0.067f, 0.118f);   // same cherry red as the spawn ring

    State state;
    float timer, nextHitTime;
    Vector3 rushDir, baseScale;
    GameObject lane;

    protected override void Start()
    {
        base.Start();
        baseScale = transform.localScale;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        HideLane();
    }

    void Update()
    {
        if (!CanAct) { HideLane(); return; }

        Vector3 to = FlatDirTo(player.position);
        timer -= Time.deltaTime;

        switch (state)
        {
            case State.Walk:
                Vector3 dir = to.normalized + Separation(1.8f) * 1.2f;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f) transform.position += dir.normalized * speed * Time.deltaTime;
                Face(to);
                if (timer <= 0f && to.magnitude < rushRange) StartWindUp(to);
                break;

            case State.WindUp:
                if (timer <= 0f)
                {
                    HideLane();
                    transform.localScale = baseScale;
                    PlayAttackAnim();
                    Enter(State.Rush, rushTime);
                }
                break;

            case State.Rush:
                transform.position += rushDir * rushSpeed * Time.deltaTime;
                if (timer <= 0f) Enter(State.Recover, recoverTime);
                break;

            case State.Recover:
                if (timer <= 0f) Enter(State.Walk, 0.4f);
                break;
        }

        ClampToArena();

        if (FlatDirTo(player.position).magnitude < contactRange && Time.time >= nextHitTime)
        {
            nextHitTime = Time.time + contactCooldown;
            if (playerHealth != null) playerHealth.TakeDamage(state == State.Rush ? rushDamage : contactDamage);
        }
    }

    void Enter(State s, float seconds)
    {
        state = s;
        timer = seconds;
    }

    void StartWindUp(Vector3 to)
    {
        rushDir = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
        Face(rushDir);
        transform.localScale = baseScale * 1.15f;   // the swell also makes VoxelSkin raise the axe
        ShowLane();
        Enter(State.WindUp, windUpTime);
    }

    void Face(Vector3 d)
    {
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }

    // A flat strip on the floor, from the Brute to where the rush ends (cut off at the walls).
    void ShowLane()
    {
        HideLane();
        Vector3 from = transform.position;
        Vector3 end = from + rushDir * rushSpeed * rushTime;
        end.x = Mathf.Clamp(end.x, -boundX, boundX);
        end.z = Mathf.Clamp(end.z, -boundZ, boundZ);
        Vector3 d = end - from;
        d.y = 0f;
        if (d.magnitude < 0.2f) return;

        lane = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(lane.GetComponent<Collider>());
        lane.name = "RushLane";
        lane.transform.position = new Vector3(from.x + d.x * 0.5f, 0.02f, from.z + d.z * 0.5f);
        lane.transform.rotation = Quaternion.LookRotation(d);
        lane.transform.localScale = new Vector3(laneWidth, 0.01f, d.magnitude);
        Renderer r = lane.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.material.color = laneColor;
    }

    void HideLane()
    {
        if (lane != null) Destroy(lane);
        lane = null;
    }
}
