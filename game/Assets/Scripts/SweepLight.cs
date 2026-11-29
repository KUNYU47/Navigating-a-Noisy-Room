using UnityEngine;

namespace NoisyRoom
{
    /// Dance-room spot that sweeps slowly over the floor (one full circle per `period` seconds).
    /// Constant brightness: it never pulses or flashes, and it has nothing to do with the conversations.
    public class SweepLight : MonoBehaviour
    {
        public float period = 20f, tilt = 22f, phase;

        void Update()
        {
            float a = (Time.time / period + phase / (2 * Mathf.PI)) * 360f;
            transform.rotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(90f - tilt, 0f, 0f);
        }
    }
}
