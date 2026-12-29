using UnityEngine;

// GRUDGE - The look of the round bombs that Test Boss 1 spits. Bullet.cs still moves them and does the damage.
// The ball grows as it leaves the mouth, sinks to the height it flies at, and tumbles.
[DefaultExecutionOrder(-200)]
public class SpitBall : MonoBehaviour
{
    public string model = "BossBall";
    [Tooltip("Width of the ball in metres. The part that hurts is a little smaller (the Sphere Collider).")]
    public float size = 0.75f;
    [Tooltip("Degrees per second.")]
    public float tumble = 300f;
    public Color glow = new Color32(0xB0, 0x4D, 0xFF, 0xFF);
    public float glowIntensity = 0.7f;

    const float GrowTime = 0.12f, SinkTime = 0.4f;

    Transform ball;
    float age, scale, startHeight;

    void Awake()
    {
        VoxelModel.Data d = VoxelModel.Load(model);
        if (d == null) return;                       // keep the plain sphere
        ball = VoxelModel.Build(model, transform);
        foreach (MeshRenderer r in GetComponents<MeshRenderer>()) r.enabled = false;
        float width = 2f * VoxelModel.Height(d) - d.voxelSize;       // the model's middle voxel sits at 0, so Height is only the top half
        scale = size / Mathf.Max(0.01f, width) / Mathf.Max(0.0001f, transform.lossyScale.x);
        ball.localScale = Vector3.one * scale * 0.4f;

        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_EmissionColor", glow * glowIntensity);
        foreach (Renderer r in ball.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(mpb);
    }

    // 'metres' = how far above its flying height the mouth is
    public void StartAbove(float metres)
    {
        startHeight = metres;
        Place();
    }

    void Update()
    {
        age += Time.deltaTime;
        Place();
    }

    void Place()
    {
        if (ball == null) return;
        ball.localScale = Vector3.one * scale * Mathf.Lerp(0.4f, 1f, age / GrowTime);
        ball.position = transform.position + Vector3.up * (startHeight * (1f - Mathf.SmoothStep(0f, 1f, age / SinkTime)));
        ball.localRotation = Quaternion.Euler(tumble * age, 0f, 0f);
    }
}
