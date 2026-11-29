using UnityEngine;

namespace NoisyRoom
{
    /// Child of the player at head height (1.6 m). Holds the AudioListener and the
    /// Steam Audio Listener.
    ///
    /// By default the head turns with the player's facing (PlayerMover.Facing), so
    /// left and right are relative to where the player faces: walk toward a voice and
    /// it comes from straight ahead, in both ears. FixedScreenUp is the old behaviour
    /// (screen-up is always forward, screen-left is always the left ear), kept for A/B tests.
    // Runs in Update after PlayerMover (order 0) and before Steam Audio's LateUpdate reads the
    // listener transform, so the ears never lag the facing by a frame.
    [DefaultExecutionOrder(100)]
    public class ListenerRig : MonoBehaviour
    {
        public enum Orientation { FollowFacing, FixedScreenUp }

        public float headHeight = 1.6f;
        [Tooltip("FollowFacing: ears turn with the player. FixedScreenUp: screen-up is always forward.")]
        public Orientation orientation = Orientation.FollowFacing;
        PlayerMover mover;

        void Awake()
        {
            mover = GetComponentInParent<PlayerMover>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fixedears") >= 0)
                orientation = Orientation.FixedScreenUp;
        }

        void Update() => Apply();
        void Start() => Apply();

        void Apply()
        {
            var p = transform.parent != null ? transform.parent.position : transform.position;
            transform.position = new Vector3(p.x, p.y + headHeight, p.z);
            transform.rotation = orientation == Orientation.FollowFacing && mover != null
                ? mover.Facing
                : Quaternion.identity;
        }
    }
}
