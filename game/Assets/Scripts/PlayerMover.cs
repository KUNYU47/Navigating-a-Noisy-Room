using UnityEngine;

namespace NoisyRoom
{
    /// Top-down movement on the X-Z plane (WASD / arrow keys).
    /// Screen-up is +Z (doc y decreasing), screen-right is +X.
    /// Furniture colliders and invisible keep-out cylinders around each speaker
    /// keep the listener at least 1.2 m from any voice.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMover : MonoBehaviour
    {
        public float speed = 2.2f;
        [Tooltip("Top-down sprite; turned to face the walking direction (visual only, the listener stays fixed).")]
        public Transform sprite;
        CharacterController cc;
        float groundY;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            groundY = transform.position.y;
        }

        void Update()
        {
            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 1f) input.Normalize();
            cc.Move(input * speed * Time.deltaTime);
            if (sprite != null && input.sqrMagnitude > 0.01f)
                sprite.rotation = Quaternion.Euler(90f, Mathf.Atan2(-input.z, input.x) * Mathf.Rad2Deg, 0f);
            // no gravity, stay on the floor plane
            if (Mathf.Abs(transform.position.y - groundY) > 0.001f)
            {
                cc.enabled = false;
                var p = transform.position; p.y = groundY; transform.position = p;
                cc.enabled = true;
            }
        }
    }
}
