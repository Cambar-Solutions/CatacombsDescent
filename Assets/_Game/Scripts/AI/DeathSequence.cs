using System.Collections;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// The kill camera: when something catches the player, control is taken
    /// away, the view snaps to the killer's face with a zoom and a violent
    /// shake, the screen floods red, and only then does the game-over screen
    /// appear. One at a time; <see cref="Playing"/> stops other threats.
    /// </summary>
    public sealed class DeathSequence : MonoBehaviour
    {
        public static bool Playing { get; private set; }
        float _red;
        Texture2D _tex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Playing = false;

        /// <summary>Kill the player, looking at <paramref name="face"/>.</summary>
        public static void Play(Vector3 face, string reason)
        {
            if (Playing || !GameManager.IsPlaying) return;
            var player = GameObject.FindWithTag("Player");
            if (player == null) { GameManager.Instance?.TriggerGameOver(reason); return; }
            var seq = player.GetComponent<DeathSequence>() ?? player.AddComponent<DeathSequence>();
            seq.StartCoroutine(seq.Run(face, reason));
        }

        IEnumerator Run(Vector3 face, string reason)
        {
            Playing = true;
            var mover = GetComponent<CreativePlayer>();
            if (mover != null) mover.enabled = false;
            var cam = GetComponentInChildren<Camera>();
            // Scarlett's own cry; the synthesised scream only if the clip is missing.
            if (!SoundBank.PlayAt(SoundBank.DeathCry, transform.position + Vector3.up * 1.4f, 1f)) GameAudio.Scream(1f);
            CameraFeel.Shake(1f);

            if (cam != null)
            {
                Quaternion from = cam.transform.rotation;
                Quaternion to = Quaternion.LookRotation(face - cam.transform.position);
                float fov = cam.fieldOfView;
                Time.timeScale = 0.35f; // the instant it gets you lasts a little too long
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.3f)
                {
                    cam.transform.rotation = Quaternion.Slerp(from, to, t);
                    cam.fieldOfView = Mathf.Lerp(fov, fov * 0.6f, t);
                    yield return null;
                }
                Time.timeScale = 1f;
                for (float t = 0f; t < 1.4f; t += Time.deltaTime)
                {
                    cam.transform.rotation = Quaternion.LookRotation(face - cam.transform.position);
                    _red = Mathf.Clamp01(t / 1.2f) * 0.85f;
                    yield return null;
                }
                cam.fieldOfView = fov;
            }
            GameManager.Instance?.TriggerGameOver(reason);
            _red = 0f;
            if (mover != null) mover.enabled = true;
            Playing = false;
        }

        void OnGUI()
        {
            if (_red <= 0.001f) return;
            if (_tex == null) { _tex = new Texture2D(1, 1); _tex.SetPixel(0, 0, new Color(0.45f, 0f, 0f)); _tex.Apply(); }
            var prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _red);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _tex);
            GUI.color = prev;
        }
    }
}
