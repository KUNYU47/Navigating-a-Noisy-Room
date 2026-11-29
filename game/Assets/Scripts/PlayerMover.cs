using UnityEngine;

namespace NoisyRoom
{
    /// Top-down movement on the X-Z plane (WASD / arrow keys).
    /// Screen-up is +Z (doc y decreasing), screen-right is +X.
    /// Furniture colliders and invisible keep-out cylinders around each speaker
    /// keep the listener at least 1.2 m from any voice.
    ///
    /// The player also has a facing direction: they turn toward where they walk, at
    /// turnSpeed degrees per second. Hold Shift to turn on the spot without walking.
    /// The sprite shows the facing and ListenerRig turns the ears with it, so a voice
    /// straight ahead of the player is heard in front (both ears), not off to one side.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMover : MonoBehaviour
    {
        public float speed = 2.2f;
        [Tooltip("Degrees per second. Smooth turning keeps the HRTF from jumping when the keys change.")]
        public float turnSpeed = 360f;
        [Tooltip("Facing at the start, in Unity yaw degrees (0 = screen-up / +Z, 90 = screen-right / +X).")]
        public float startYaw = 0f;
        [Tooltip("Top-down sprite; turned to show the facing direction.")]
        public Transform sprite;
        CharacterController cc;
        float groundY;

        /// Facing direction as a Unity yaw angle in degrees: 0 = +Z (screen-up), 90 = +X (screen-right).
        public float FacingYaw { get; private set; }
        /// Head rotation for the listener (yaw only, the head stays level).
        public Quaternion Facing => Quaternion.Euler(0f, FacingYaw, 0f);

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            groundY = transform.position.y;
            FacingYaw = startYaw;
            AddFacingWedge();
            UpdateSprite();
        }

        public Vector3 StartPosition { get; private set; }
        void Start() { StartPosition = transform.position; }

        /// Moves the player back to a position (restart), without the controller fighting it.
        public void Teleport(Vector3 p, float yaw)
        {
            cc.enabled = false; transform.position = p; cc.enabled = true;
            SetFacing(yaw);
        }

        /// A small amber wedge just in front of the sprite, so the facing direction is obvious.
        void AddFacingWedge()
        {
            if (sprite == null || sprite.Find("FacingWedge") != null) return;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // triangle pointing +X (the sprite's facing axis), soft edge
                    float u = (x + 0.5f) / n, v = Mathf.Abs((y + 0.5f) / n - 0.5f) * 2f;
                    float edge = (1f - u) - v;   // > 0 inside
                    float a = Mathf.Clamp01(edge * 10f) * 0.9f;
                    tex.SetPixel(x, y, new Color(1f, 0.7f, 0.28f, a));
                }
            tex.Apply();
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "FacingWedge";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(sprite, false);
            go.transform.localPosition = new Vector3(0.62f, 0f, -0.02f);   // ahead of the head, toward the camera
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(0.3f, 0.32f, 1f);
            var src = sprite.GetComponent<Renderer>();
            var m = new Material(src != null ? src.sharedMaterial.shader : Shader.Find("Unlit/Transparent")) { mainTexture = tex };
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// Turns the player at once (used by tests that teleport the player).
        public void SetFacing(float yaw)
        {
            FacingYaw = Mathf.Repeat(yaw, 360f);
            UpdateSprite();
        }

        void Update()
        {
            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 1f) input.Normalize();
            bool turnOnly = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            // hold Ctrl to walk at half speed for fine positioning
            bool slow = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (!turnOnly) cc.Move(input * speed * (slow ? 0.5f : 1f) * Time.deltaTime);
            if (input.sqrMagnitude > 0.01f)
            {
                float target = Mathf.Atan2(input.x, input.z) * Mathf.Rad2Deg;
                FacingYaw = Mathf.Repeat(Mathf.MoveTowardsAngle(FacingYaw, target, turnSpeed * Time.deltaTime), 360f);
                UpdateSprite();
            }
            // no gravity, stay on the floor plane
            if (Mathf.Abs(transform.position.y - groundY) > 0.001f)
            {
                cc.enabled = false;
                var p = transform.position; p.y = groundY; transform.position = p;
                cc.enabled = true;
            }
        }

        void UpdateSprite()
        {
            // The sprite texture faces +X and is laid flat (x 90); its yaw is atan2(-z, x),
            // which for a facing yaw f (direction sin f, cos f) is f - 90.
            if (sprite != null) sprite.rotation = Quaternion.Euler(90f, FacingYaw - 90f, 0f);
        }
    }
}
