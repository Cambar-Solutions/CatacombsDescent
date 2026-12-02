using System;
using System.Collections;
using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// Lives on a level's root: runs <see cref="onEnter"/> the first time the
    /// player is in this level (e.g. the first telephone starts ringing) and
    /// hosts level-bound coroutines such as the water draining.
    /// </summary>
    public sealed class LevelMissionRunner : MonoBehaviour
    {
        public int levelIndex;
        public Action onEnter;
        bool _entered;

        void Update()
        {
            if (_entered || !GameManager.IsPlaying || Missions.CurrentLevel != levelIndex) return;
            _entered = true;
            onEnter?.Invoke();
        }

        /// <summary>Lower <paramref name="t"/> by <paramref name="depth"/> metres over <paramref name="seconds"/>.</summary>
        public void Sink(Transform t, float depth, float seconds)
        {
            if (t != null) StartCoroutine(SinkRoutine(t, depth, seconds));
        }

        static IEnumerator SinkRoutine(Transform t, float depth, float seconds)
        {
            Vector3 from = t.localPosition, to = from + Vector3.down * depth;
            for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                t.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }
            t.localPosition = to;
        }
    }
}
