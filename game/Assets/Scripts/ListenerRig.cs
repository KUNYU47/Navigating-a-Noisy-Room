using UnityEngine;

namespace NoisyRoom
{
    /// Child of the player at head height (1.6 m). Holds the AudioListener and the
    /// Steam Audio Listener. Orientation is fixed by default: screen-up (+Z) is forward,
    /// screen-left is the left ear.
    public class ListenerRig : MonoBehaviour
    {
        public float headHeight = 1.6f;
        [Tooltip("Testing only: turn the head toward the walking direction.")]
        public bool rotateWithMovement = false;
        Vector3 lastPos;

        void Start() { lastPos = transform.position; }

        void LateUpdate()
        {
            var p = transform.parent != null ? transform.parent.position : transform.position;
            transform.position = new Vector3(p.x, p.y + headHeight, p.z);
            if (rotateWithMovement)
            {
                var d = transform.position - lastPos; d.y = 0;
                if (d.sqrMagnitude > 1e-6f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 10f * Time.deltaTime);
            }
            else
            {
                transform.rotation = Quaternion.identity;
            }
            lastPos = transform.position;
        }
    }
}
