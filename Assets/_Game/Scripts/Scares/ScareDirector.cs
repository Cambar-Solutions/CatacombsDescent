using System.Collections;
using UnityEngine;
using CatacombsDescent.Generation;

namespace CatacombsDescent
{
    public enum ScareKind
    {
        FaceLunge,      // a dead face rushes the camera with a scream
        HangedDrop,     // a body drops from the ceiling on its rope, right in front of you
        LampDies,       // the flame dies; when it comes back someone is standing there
        StepsBehind,    // footsteps follow you and stop when you turn around
        Whisper,        // a breath at your ear
    }

    /// <summary>
    /// Paces the jump scares (docs/PLAN_v0.3.md phase 4). It waits a random
    /// cooldown that shortens with depth, never repeats the last scare, never
    /// interrupts a chase or a death, and only fires where the scare fits (a
    /// long corridor ahead for the lunge, a ceiling for the drop). Each scare
    /// costs a little sanity. Actors are the Asset Store corpses when imported.
    /// </summary>
    public sealed class ScareDirector : MonoBehaviour
    {
        public float firstDelay = 70f;
        public Vector2 cooldownShallow = new Vector2(70f, 110f);
        public Vector2 cooldownDeep = new Vector2(35f, 60f);

        public ScareKind? Last { get; private set; }
        public bool Busy { get; private set; }

        Camera _cam;
        OilLamp _lamp;
        TensionFx _tension;
        CatacombsBuilder _builder;
        float _next;

        void Start()
        {
            _cam = GetComponentInChildren<Camera>();
            _lamp = GetComponentInChildren<OilLamp>();
            _tension = GetComponent<TensionFx>();
            _builder = FindAnyObjectByType<CatacombsBuilder>();
            _next = Time.time + firstDelay;
            Telephone.Answered += OnPhoneAnswered;
        }

        void OnDestroy() => Telephone.Answered -= OnPhoneAnswered;

        // The voice on the line, then her face.
        void OnPhoneAnswered(Telephone phone) => StartCoroutine(After(2.2f, () => Play(ScareKind.FaceLunge, force: true)));

        static IEnumerator After(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }

        void Update()
        {
            if (!GameManager.IsPlaying || Busy || Time.time < _next) return;
            if (DeathSequence.Playing || Journal.IsOpen || (_tension != null && _tension.Tension > 0.3f)) { _next = Time.time + 5f; return; }

            // Cycle through kinds, skipping the last one and those that don't fit here.
            int start = Random.Range(0, 5);
            for (int i = 0; i < 5; i++)
            {
                var kind = (ScareKind)((start + i) % 5);
                if (kind == Last) continue;
                if (Play(kind)) break;
            }
            float depth = _builder != null ? Mathf.Clamp01(Missions.CurrentLevel / 4f) : 0f;
            var range = Vector2.Lerp(cooldownShallow, cooldownDeep, depth);
            _next = Time.time + Random.Range(range.x, range.y);
        }

        /// <summary>Try to play <paramref name="kind"/> now. False if it doesn't fit the spot.</summary>
        public bool Play(ScareKind kind, bool force = false)
        {
            if (_cam == null || (Busy && !force)) return false;
            bool crawling = InCrawlTunnel();
            IEnumerator routine = null;
            switch (kind)
            {
                case ScareKind.FaceLunge:
                    if (!crawling && ClearAhead(5f)) routine = FaceLunge();
                    break;
                case ScareKind.HangedDrop:
                    if (!crawling && ClearAhead(3.5f)) routine = HangedDrop();
                    break;
                case ScareKind.LampDies:
                    if (_lamp != null && _lamp.isLit && ClearAhead(2.8f)) routine = LampDies();
                    break;
                case ScareKind.StepsBehind: routine = StepsBehind(); break;
                case ScareKind.Whisper: routine = Whisper(); break;
            }
            if (routine == null) return false;
            Last = kind;
            StartCoroutine(Wrap(routine));
            return true;
        }

        IEnumerator Wrap(IEnumerator r)
        {
            Busy = true;
            yield return r;
            Busy = false;
        }

        // ------------------------------------------------------------ scares

        IEnumerator FaceLunge()
        {
            var actor = Actor(female: true, 1.7f);
            var cam = _cam.transform;
            Vector3 fwd = Flat(cam.forward);
            // It lunges bent forward: start low and rise so the face ends level with your eyes.
            Vector3 from = cam.position + fwd * 4.5f + Vector3.down * 1.5f;
            Vector3 to = cam.position + fwd * 0.5f + Vector3.down * 1.2f;
            if (actor != null)
            {
                actor.transform.position = from;
                actor.transform.rotation = Quaternion.LookRotation(-fwd);
                actor.Play(ZombieAnimDriver.Attack, 1f, 1.6f);
            }
            GameAudio.Scream(1f);
            CameraFeel.Punch(14f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.28f)
            {
                if (actor != null) actor.transform.position = Vector3.Lerp(from, to, t * t);
                yield return null;
            }
            CameraFeel.Shake(0.9f);
            LoseSanity(0.08f);
            yield return new WaitForSeconds(0.15f);
            Hide(actor);
        }

        IEnumerator HangedDrop()
        {
            var lv = CurrentLevelRef();
            if (lv == null) yield break;
            var cam = _cam.transform;
            Vector3 spot = cam.position + Flat(cam.forward) * 2.6f;
            float ceil = lv.TopY + lv.Ceil;
            var root = new GameObject("FallenHanged");
            root.transform.SetParent(lv.Go.transform, true);
            root.transform.position = new Vector3(spot.x, lv.TopY, spot.z);
            root.transform.rotation = Quaternion.LookRotation(-Flat(cam.forward)); // facing you
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            float rope = 0.4f;
            RenderUtil.Part(PrimitiveType.Cylinder, body, new Vector3(0f, -rope * 0.5f, 0f), new Vector3(0.035f, rope * 0.5f, 0.035f), _builder.clothMaterial);
            var lib = CharacterLibrary.Get();
            var corpse = CharacterLibrary.Spawn(lib != null ? lib.maleZombie : null, body, 1.8f);
            if (corpse != null)
            {
                corpse.transform.localPosition = new Vector3(0f, -rope - 0.1f - 1.8f, 0f);
                corpse.autoLocomotion = false;
                corpse.enabled = false;
                var pose = corpse.gameObject.AddComponent<HangedPose>();
                pose.neckAnchorLocal = new Vector3(0f, -rope - 0.05f, 0f);
                pose.agitation = 1f;
            }
            else RenderUtil.Part(PrimitiveType.Capsule, body, new Vector3(0f, -rope - 0.9f, 0f), new Vector3(0.4f, 0.8f, 0.3f), _builder.clothMaterial);

            // Falls from inside the ceiling and stops dead when the rope snaps tight.
            float startY = ceil + 2.2f, endY = ceil;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                body.position = new Vector3(spot.x, Mathf.Lerp(startY, endY, t * t), spot.z);
                yield return null;
            }
            body.position = new Vector3(spot.x, endY, spot.z);
            GameAudio.At(SoundBank.BoneCrack, body.position, 1f); // the neck snaps on the rope
            GameAudio.Sting(0.9f);
            CameraFeel.Shake(0.7f);
            CameraFeel.Punch(10f);
            LoseSanity(0.07f);
            // It keeps swinging, then goes still: it stays there.
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                body.localRotation = Quaternion.Euler(Mathf.Sin(t * 3f) * 25f * Mathf.Exp(-t * 0.6f), 0f, 0f);
                yield return null;
            }
            var hp = root.GetComponentInChildren<HangedPose>();
            if (hp != null) hp.agitation = 0f;
        }

        IEnumerator LampDies()
        {
            // Sputter, then out.
            for (int i = 0; i < 5; i++)
            {
                _lamp.Snuff(0.06f);
                yield return new WaitForSeconds(Random.Range(0.08f, 0.2f));
            }
            _lamp.Snuff(2.4f);
            GameAudio.WhisperAt(_cam.transform.position + _cam.transform.right * 0.4f, 0.6f);
            yield return new WaitForSeconds(1.6f);

            var actor = Actor(female: false, 1.85f);
            var cam = _cam.transform;
            Vector3 fwd = Flat(cam.forward);
            if (actor != null)
            {
                actor.transform.position = cam.position + fwd * 2.1f + Vector3.down * 1.55f;
                actor.transform.rotation = Quaternion.LookRotation(-fwd);
                actor.Play(ZombieAnimDriver.Idle, 0f, 0.05f);
            }
            while (_lamp.IsSnuffed) yield return null;
            GameAudio.Scream(0.9f);
            CameraFeel.Punch(12f);
            CameraFeel.Shake(0.5f);
            LoseSanity(0.1f);
            yield return new WaitForSeconds(0.7f);
            _lamp.Snuff(0.25f); // a last blink and it's gone
            yield return new WaitForSeconds(0.1f);
            Hide(actor);
        }

        IEnumerator StepsBehind()
        {
            var cam = _cam.transform;
            float yaw0 = cam.eulerAngles.y;
            for (int i = 0; i < 9; i++)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(cam.eulerAngles.y, yaw0)) > 110f) break; // you turned: nothing there
                Vector3 behind = cam.position - Flat(cam.forward) * Mathf.Lerp(6f, 2f, i / 8f) + Vector3.down * 1.5f;
                GameAudio.StepAt(behind, Mathf.Lerp(0.3f, 0.8f, i / 8f));
                yield return new WaitForSeconds(0.55f);
            }
            LoseSanity(0.04f);
        }

        IEnumerator Whisper()
        {
            var cam = _cam.transform;
            GameAudio.WhisperAt(cam.position + cam.right * (Random.value < 0.5f ? 0.3f : -0.3f), 1f);
            CameraFeel.Shake(0.15f);
            LoseSanity(0.03f);
            yield return new WaitForSeconds(2f);
        }

        // ------------------------------------------------------------ helpers

        ZombieAnimDriver _maleActor, _femaleActor;

        /// <summary>A reusable scare actor (hidden between scares).</summary>
        ZombieAnimDriver Actor(bool female, float height)
        {
            ref var slot = ref female ? ref _femaleActor : ref _maleActor;
            if (slot == null)
            {
                var lib = CharacterLibrary.Get();
                var holder = new GameObject(female ? "ScareActorF" : "ScareActorM").transform;
                slot = CharacterLibrary.Spawn(lib == null ? null : female ? lib.femaleZombie : lib.maleZombie, holder, height);
                if (slot == null) { Destroy(holder.gameObject); return null; }
                slot.autoLocomotion = false;
                if (!female) CharacterLibrary.Tint(slot.gameObject, new Color(0.05f, 0.05f, 0.06f), 0.4f);
            }
            slot.transform.parent.gameObject.SetActive(true);
            return slot;
        }

        static void Hide(ZombieAnimDriver actor) { if (actor != null) actor.transform.parent.gameObject.SetActive(false); }

        bool ClearAhead(float distance)
        {
            var cam = _cam.transform;
            Vector3 dir = Flat(cam.forward);
            Vector3 o = cam.position + Vector3.down * 0.6f;
            return !Physics.SphereCast(o, 0.35f, dir, out _, distance, ~0, QueryTriggerInteraction.Ignore);
        }

        bool InCrawlTunnel()
        {
            var lv = CurrentLevelRef();
            if (lv == null) return false;
            var c = _builder.WorldToCell(transform.position);
            return lv.Result.Map.InBounds(c.x, c.y) && lv.Result.Map[c.x, c.y] == Cell.Crawl;
        }

        CatacombsBuilder.LevelRef CurrentLevelRef()
        {
            if (_builder == null || _builder.Levels.Count == 0) return null;
            return _builder.Levels[Mathf.Clamp(Missions.CurrentLevel, 0, _builder.Levels.Count - 1)];
        }

        void LoseSanity(float amount)
        {
            var s = GetComponent<SanitySystem>();
            if (s != null) s.sanity = Mathf.Max(0.05f, s.sanity - amount); // scares frighten, they don't kill
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward; }
    }
}
