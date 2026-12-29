using UnityEngine;

// GRUDGE - One roll in a straight line, planned before it starts (used by the Roller and by Test Boss 1).
// Full speed first, then an even slow-down while the body lands on its feet. The turn of the body follows the
// distance travelled and a roll is a whole number of turns, so nobody spins in one place. It ends at the wall at the latest.
public class RollMove
{
    public Vector3 Dir { get; private set; }
    public float Spin => 360f * turns * travelled / reach;             // degrees
    public bool IsLanding => elapsed >= seconds;
    public float LandingT => Mathf.Clamp01((elapsed - seconds) / landing);   // 0 to 1
    public bool Done => elapsed >= seconds + landing;

    float reach, speed, seconds, landing, elapsed, travelled;
    int turns;

    // 'speed' x 'time' = the distance, landing included. 'bodySize' = the rolling body in metres: sets how often it turns.
    public RollMove(Vector3 from, Vector3 dir, float speed, float time, float landing, float bodySize, float boundX, float boundZ)
    {
        Dir = dir.normalized;
        this.landing = Mathf.Max(0.05f, landing);
        reach = Mathf.Max(0.1f, Mathf.Min(speed * time, DistanceToWall(from, Dir, boundX, boundZ)));
        seconds = Mathf.Max(0.2f, reach / Mathf.Max(0.1f, speed) - this.landing / 3f);
        this.speed = reach / (seconds + this.landing / 3f);
        turns = Mathf.Max(1, Mathf.RoundToInt(reach / (Mathf.PI * Mathf.Max(0.1f, bodySize))));
    }

    // How far to move this frame
    public Vector3 Step(float dt)
    {
        elapsed += dt;
        float left = 1f - LandingT;
        float metres = IsLanding ? speed * (seconds + landing / 3f * (1f - left * left * left)) : speed * elapsed;
        Vector3 move = Dir * (metres - travelled);
        travelled = metres;
        return move;
    }

    static float DistanceToWall(Vector3 p, Vector3 dir, float boundX, float boundZ)
    {
        float x = Mathf.Abs(dir.x) < 0.001f ? 999f : ((dir.x > 0f ? boundX : -boundX) - p.x) / dir.x;
        float z = Mathf.Abs(dir.z) < 0.001f ? 999f : ((dir.z > 0f ? boundZ : -boundZ) - p.z) / dir.z;
        return Mathf.Max(0f, Mathf.Min(x, z));
    }
}
