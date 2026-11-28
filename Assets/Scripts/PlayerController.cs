using UnityEngine;
using UnityEngine.InputSystem;

// GRUDGE - Player movement, mouse aim and dash.
// WASD to move, mouse to aim, Space to dash (short burst, invulnerable while dashing).
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 7f;

    [Header("Dash")]
    public float dashSpeed = 22f;
    public float dashDuration = 0.15f;
    public float dashCooldown = 0.9f;

    // Read by other systems (shooting, and later the Nemesis profile tracker).
    public bool IsDashing { get; private set; }
    public bool IsInvulnerable => IsDashing;
    public Vector3 MoveInput { get; private set; }   // world-space input direction, y = 0, length 0..1
    public Vector3 AimPoint { get; private set; }
    public float DashCooldownRemaining => Mathf.Max(0f, cooldownTimer);

    public System.Action<Vector3> OnDash;            // fires with the dash direction

    CharacterController cc;
    Camera cam;
    float dashTimer;
    float cooldownTimer;
    Vector3 dashDir;
    float fixedY;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        cam = Camera.main;
        fixedY = transform.position.y;
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        // 1. Movement input (WASD)
        Vector3 input = Vector3.zero;
        if (kb.wKey.isPressed) input.z += 1f;
        if (kb.sKey.isPressed) input.z -= 1f;
        if (kb.dKey.isPressed) input.x += 1f;
        if (kb.aKey.isPressed) input.x -= 1f;
        input = Vector3.ClampMagnitude(input, 1f);
        MoveInput = input;

        // 2. Aim: project the mouse onto a horizontal plane at the player's height
        Plane aimPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        if (aimPlane.Raycast(ray, out float enter))
        {
            AimPoint = ray.GetPoint(enter);
            Vector3 look = AimPoint - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(look);
        }

        // 3. Dash (Space): goes in the move direction, or forward if standing still
        cooldownTimer -= Time.deltaTime;
        if (kb.spaceKey.wasPressedThisFrame && cooldownTimer <= 0f && !IsDashing)
        {
            dashDir = input.sqrMagnitude > 0.01f ? input.normalized : transform.forward;
            IsDashing = true;
            dashTimer = dashDuration;
            cooldownTimer = dashCooldown;
            OnDash?.Invoke(dashDir);
        }

        // 4. Move
        Vector3 velocity;
        if (IsDashing)
        {
            velocity = dashDir * dashSpeed;
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f) IsDashing = false;
        }
        else
        {
            velocity = input * moveSpeed;
        }

        cc.Move(velocity * Time.deltaTime);

        // Keep the player on a flat plane (no gravity needed in a top-down arena)
        Vector3 p = transform.position;
        if (!Mathf.Approximately(p.y, fixedY))
        {
            p.y = fixedY;
            cc.enabled = false;
            transform.position = p;
            cc.enabled = true;
        }
    }
}
