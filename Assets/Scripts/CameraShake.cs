using UnityEngine;

// GRUDGE - Screen shake. Add to the Main Camera. Call CameraShake.Add(0..1).
public class CameraShake : MonoBehaviour
{
    public static CameraShake I { get; private set; }

    public float maxOffset = 0.6f;
    public float recovery = 2.5f;   // how fast the shake fades

    Vector3 basePos;
    float trauma;

    void Awake()
    {
        I = this;
        basePos = transform.localPosition;
    }

    void OnDestroy() { if (I == this) I = null; }

    public static void Add(float amount)
    {
        if (I != null) I.trauma = Mathf.Min(1f, I.trauma + amount);
    }

    void LateUpdate()
    {
        if (trauma <= 0f)
        {
            transform.localPosition = basePos;
            return;
        }
        float s = trauma * trauma * maxOffset;
        transform.localPosition = basePos + new Vector3(Random.Range(-1f, 1f) * s, 0f, Random.Range(-1f, 1f) * s);
        trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * recovery);
    }
}
