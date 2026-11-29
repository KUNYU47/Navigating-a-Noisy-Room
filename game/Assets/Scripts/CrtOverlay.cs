using UnityEngine;

namespace NoisyRoom
{
    /// Installs the CRT monitor post-process (CrtEffect) on every camera and sets the warm
    /// near-black background colour. Added automatically to every scene; F3 toggles the CRT effect.
    /// The old scanlines drawn over the whole screen (UI included) are gone: the effect now sits on
    /// the camera image only, so the amber terminal UI stays crisp.
    public class CrtOverlay : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindFirstObjectByType<CrtOverlay>() != null) return;
            new GameObject("CrtOverlay").AddComponent<CrtOverlay>();
        }

        void Start()
        {
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                cam.backgroundColor = RetroStyle.Ink;
                if (cam.GetComponent<CrtEffect>() == null) cam.gameObject.AddComponent<CrtEffect>();
            }
        }

        void Update() { if (Input.GetKeyDown(KeyCode.F3)) CrtEffect.Enabled = !CrtEffect.Enabled; }
    }
}
