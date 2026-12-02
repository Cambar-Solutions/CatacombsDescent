#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Plays the real scene headless and saves screenshots to Logs/shots so the
    /// look of the game can be reviewed without opening the editor:
    /// one view per level (from its entrance, facing the longest open line of
    /// sight) plus close-ups of a Colgado and the flooded gallery.
    ///   tools\unity.ps1 shots
    /// </summary>
    public static class ScreenshotTour
    {
        const int W = 960, H = 540;
        static IEnumerator _driver;

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Catacombs.unity", OpenSceneMode.Single);
            Directory.CreateDirectory("Logs/shots");
            foreach (var f in Directory.GetFiles("Logs/shots", "*.png")) File.Delete(f);
            _driver = Tour();
            EditorApplication.update += Pump;
            EditorApplication.EnterPlaymode();
        }

        static void Pump()
        {
            try
            {
                if (_driver != null && !_driver.MoveNext()) { _driver = null; Exit(0); }
            }
            catch (System.Exception e) { Debug.LogError("[Shots] " + e); _driver = null; Exit(1); }
        }

        static void Exit(int code)
        {
            EditorApplication.update -= Pump;
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        static IEnumerator Tour()
        {
            while (!Application.isPlaying) yield return null;
            yield return Wait(2f);
            GameManager.Instance?.StartGame();
            yield return Wait(0.5f);

            var builder = Object.FindAnyObjectByType<CatacombsBuilder>();
            var player = GameObject.FindWithTag("Player").transform;
            var cam = player.GetComponentInChildren<Camera>();
            float cs = builder.cellSize;
            // The tour jumps between levels in any order: keep every level (and its
            // athanor, zombies, props) as built instead of sealing and regenerating.
            var director = player.GetComponent<DescentDirector>();
            if (director != null) { director.sealBehind = false; director.mutateBehind = false; }

            for (int i = 0; i < builder.Levels.Count; i++)
            {
                var lv = builder.Levels[i];
                DescentHatch.Teleport(player, lv.EntranceWorld + new Vector3(cs * 0.5f, 0.1f, cs * 0.5f));
                FaceOpenest(player, cam);
                yield return Wait(1.2f);
                Capture(cam, $"level{i}_{lv.Zone}");
                if (i == 0)
                {
                    cam.transform.localRotation = Quaternion.Euler(-80f, 0f, 0f);
                    yield return null;
                    Capture(cam, "level0_up");
                }
            }

            // A Colgado seen from a few metres, in the dark with the lamp on it.
            var hanged = Object.FindObjectsByType<HangedOne>(FindObjectsSortMode.None);
            if (hanged.Length > 0)
            {
                var h = hanged[0].transform;
                foreach (var cand in hanged) if (cand.transform.position.y > h.position.y) h = cand.transform;
                // Stand in the clearest direction from it, up to 3 m away.
                Vector3 eye = h.position + Vector3.up * 1.6f, bestDir = Vector3.forward;
                float bestDist = 0f;
                for (int a = 0; a < 360; a += 30)
                {
                    var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    float dist = Physics.Raycast(eye, d, out var hit, 4f) ? hit.distance : 4f;
                    if (dist > bestDist) { bestDist = dist; bestDir = d; }
                }
                DescentHatch.Teleport(player, h.position + bestDir * Mathf.Min(3f, bestDist - 0.5f) + Vector3.up * 0.1f);
                LookAt(player, cam, h.position + Vector3.up * 1.4f);
                yield return Wait(1.2f);
                Capture(cam, "colgado");
            }

            // A gate and a hiding niche on level 0, seen from the corridor.
            {
                var lv0 = builder.Levels[0];
                var res = lv0.Result;
                if (res.Gates.Count > 0)
                {
                    int gi = res.MainPath.IndexOf(res.Gates[0]);
                    var from = res.MainPath[Mathf.Max(0, gi - 2)];
                    IronGate gate = null;
                    foreach (var g in Object.FindObjectsByType<IronGate>(FindObjectsSortMode.None))
                        if (g.levelIndex == 0 && g.gateIndex == 0) gate = g;
                    if (gate != null) gate.GetType().GetMethod("Slam", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(gate, null);
                    DescentHatch.Teleport(player, CellWorld(builder, lv0, from) + Vector3.up * 0.1f);
                    LookAt(player, cam, CellWorld(builder, lv0, res.Gates[0]) + Vector3.up * 1.2f);
                    // Game time can run slower than real time in batch mode: wait for the bars to land.
                    var bars = gate != null ? gate.transform.Find("Bars") : null;
                    float limit = Time.realtimeSinceStartup + 8f;
                    while (bars != null && bars.localPosition.y > 0.01f && Time.realtimeSinceStartup < limit) yield return null;
                    yield return Wait(0.3f);
                    Capture(cam, "gate");
                }
                if (res.Niches.Count > 0)
                {
                    var n = res.Niches[0];
                    Vector2Int open = n;
                    foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                        if (res.Map.IsWalkable(n.x + d.x, n.y + d.y)) open = n + d * 2;
                    if (!res.Map.IsWalkable(open.x, open.y)) open = (open + n) / 2;
                    DescentHatch.Teleport(player, CellWorld(builder, lv0, open) + Vector3.up * 0.1f);
                    LookAt(player, cam, CellWorld(builder, lv0, n) + Vector3.up * 0.5f);
                    yield return Wait(1f);
                    Capture(cam, "niche");
                }
            }

            // One shot of each kind of mission prop, from the corridor in front of it.
            foreach (var (target, shot) in new (Component, string)[]
            {
                (Object.FindAnyObjectByType<MissionItem>(), "m_item"),
                (Object.FindAnyObjectByType<Athanor>(), "m_athanor"),
                (Object.FindAnyObjectByType<Valve>(), "m_valve"),
                (Object.FindAnyObjectByType<Telephone>(), "m_phone"),
                (Object.FindAnyObjectByType<OilBarrel>(), "p_barrel"),
                (Object.FindAnyObjectByType<CandleFlicker>(), "p_candle"),
                (Object.FindAnyObjectByType<CheckpointMarker>(), "p_checkpoint"),
            })
            {
                if (target == null) continue;
                var tp = target.transform.position;
                int li = 0;
                for (int i = 0; i < builder.Levels.Count; i++) if (tp.y >= builder.Levels[i].TopY - 1.5f) { li = i; break; }
                var lv = builder.Levels[li];
                var tc = builder.WorldToCell(tp);
                Vector2Int stand = tc;
                foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                    if (lv.Result.Map.IsWalkable(tc.x + d.x, tc.y + d.y)) { stand = tc + d; if (lv.Result.Map.IsWalkable(tc.x + 2 * d.x, tc.y + 2 * d.y)) stand = tc + 2 * d; }
                DescentHatch.Teleport(player, CellWorld(builder, lv, stand) + Vector3.up * 0.1f);
                LookAt(player, cam, tp);
                yield return Wait(1f);
                Capture(cam, shot);
                if (target is Athanor ath)
                {
                    // Same view after the Great Work: the fire burning red.
                    for (int s = 0; s < Athanor.Stages.Length; s++) ath.Fill(s);
                    for (int s = 0; s < Athanor.Stages.Length; s++) ath.Pour(ath.VesselFor(s));
                    yield return Wait(1f);
                    Capture(cam, "m_athanor_lit");
                }
            }

            // Scares, captured at their peak.
            var sd = player.GetComponent<ScareDirector>();
            if (sd != null)
            {
                var lv0 = builder.Levels[0];
                DescentHatch.Teleport(player, lv0.EntranceWorld + new Vector3(cs * 0.5f, 0.1f, cs * 0.5f));
                FaceOpenest(player, cam);
                cam.transform.localRotation = Quaternion.identity;
                yield return Wait(0.5f);
                if (sd.Play(ScareKind.FaceLunge, force: true))
                {
                    float lim = Time.realtimeSinceStartup + 6f;
                    while (Time.realtimeSinceStartup < lim)
                    {
                        var a = GameObject.Find("ScareActorF");
                        if (a != null && Vector3.Distance(a.GetComponentInChildren<Animator>().transform.position, cam.transform.position) < 2.2f) break;
                        yield return null;
                    }
                    Capture(cam, "scare_face");
                    while (sd.Busy && Time.realtimeSinceStartup < lim + 6f) yield return null;
                }
                if (sd.Play(ScareKind.HangedDrop, force: true))
                {
                    float lim = Time.realtimeSinceStartup + 12f;
                    while (sd.Busy && Time.realtimeSinceStartup < lim) yield return null;
                    cam.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    yield return Wait(0.3f);
                    Capture(cam, "scare_drop");
                }
            }

            // A ghost face seen from its most visible distance (should float, no black box).
            var faceGo = GameObject.Find("GhostFace");
            if (faceGo != null)
            {
                var ft = faceGo.transform;
                var back = ft.forward; back.y = 0f;
                if (back.sqrMagnitude < 0.01f) back = Vector3.forward;
                DescentHatch.Teleport(player, new Vector3(ft.position.x, ft.position.y - 1.6f, ft.position.z) + back.normalized * 8f);
                LookAt(player, cam, ft.position);
                yield return Wait(1.5f);
                Capture(cam, "ghostface");
            }

            // El Ardiente and El Reflejo, posed 3 m in front of the camera on level 0.
            {
                var lv0 = builder.Levels[0];
                DescentHatch.Teleport(player, lv0.EntranceWorld + new Vector3(cs * 0.5f, 0.1f, cs * 0.5f));
                FaceOpenest(player, cam);
                cam.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                yield return Wait(0.3f);
                Vector3 front = player.position + player.forward * 3f;                Zombie ard = null;
                foreach (var z in Object.FindObjectsByType<Zombie>(FindObjectsSortMode.None)) if (z.kind == ZombieKind.Ardiente) ard = z;
                if (ard != null)
                {
                    ard.enabled = false;
                    var agent = ard.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (agent != null) agent.enabled = false;
                    ard.transform.position = front;
                    var lookA = player.position - front; lookA.y = 0f;
                    ard.transform.rotation = Quaternion.LookRotation(lookA);
                    yield return Wait(1.5f);
                    Capture(cam, "ardiente");
                    ard.gameObject.SetActive(false);
                }

                // An errante where it stands in the labyrinth, 4 m ahead in its corridor.
                Zombie err = null;
                foreach (var z in Object.FindObjectsByType<Zombie>(FindObjectsSortMode.None)) if (z.kind == ZombieKind.Errante && z.levelIndex == 1) err = z;
                if (err != null)
                {
                    err.enabled = false;
                    var ag = err.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    var zp = err.transform.position;
                    Vector3 eye = zp + Vector3.up * 1.2f, bestDir = Vector3.forward;
                    float best = 0f;
                    for (int a = 0; a < 360; a += 30)
                    {
                        var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                        float dd = Physics.Raycast(eye, d, out var rh, 6f) ? rh.distance : 6f;
                        if (dd > best) { best = dd; bestDir = d; }
                    }
                    DescentHatch.Teleport(player, zp + bestDir * Mathf.Min(4f, best - 0.5f) + Vector3.up * 0.1f);
                    err.transform.rotation = Quaternion.LookRotation(bestDir);
                    LookAt(player, cam, zp + Vector3.up * 1.4f);
                    yield return Wait(1.2f);
                    Capture(cam, "errante");
                }

                var boss = Object.FindAnyObjectByType<ReflectionBoss>();
                var reflejo = boss != null ? boss.transform.Find("ElReflejo") : null;
                if (reflejo != null)
                {
                    boss.enabled = false;
                    reflejo.gameObject.SetActive(true);
                    reflejo.position = front;
                    var look = player.position - front; look.y = 0f;
                    reflejo.rotation = Quaternion.LookRotation(look);
                    yield return Wait(1.5f);
                    Capture(cam, "reflejo");
                    reflejo.gameObject.SetActive(false);
                }
            }

            // Flooded gallery: stand in water if any cell is flooded.
            foreach (var lv in builder.Levels)
            {
                if (lv.Zone != Generation.ZoneKind.FloodedGallery) continue;
                var map = lv.Result.Map;
                for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (map[x, y] != Generation.Cell.Water) continue;
                    DescentHatch.Teleport(player, new Vector3((x + 0.5f) * cs, lv.TopY - builder.floodDepth + 0.1f, (y + 0.5f) * cs));
                    FaceOpenest(player, cam);
                    cam.transform.localRotation = Quaternion.Euler(28f, 0f, 0f); // look down at the surface
                    yield return Wait(1.2f);
                    Capture(cam, "water");
                    goto doneWater;
                }
            }
            doneWater:
            Debug.Log("[Shots] done -> Logs/shots");
        }

        static Vector3 CellWorld(CatacombsBuilder b, CatacombsBuilder.LevelRef lv, Vector2Int c)
            => new Vector3((c.x + 0.5f) * b.cellSize, lv.TopY, (c.y + 0.5f) * b.cellSize);

        /// <summary>Yaw toward the longest clear ray so the shot looks down a tunnel, not at a wall.</summary>
        static void FaceOpenest(Transform player, Camera cam)
        {
            float best = -1f, bestYaw = 0f;
            for (int a = 0; a < 360; a += 15)
            {
                var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                float dist = Physics.Raycast(cam.transform.position, d, out var hit, 60f) ? hit.distance : 60f;
                if (dist > best) { best = dist; bestYaw = a; }
            }
            player.rotation = Quaternion.Euler(0f, bestYaw, 0f);
            cam.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        }

        static void LookAt(Transform player, Camera cam, Vector3 target)
        {
            var d = target - cam.transform.position;
            var flat = new Vector3(d.x, 0f, d.z);
            player.rotation = Quaternion.LookRotation(flat.sqrMagnitude > 0.001f ? flat : Vector3.forward);
            float pitch = -Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg;
            cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        static void Capture(Camera cam, string name)
        {
            var rt = RenderTexture.GetTemporary(W, H, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes($"Logs/shots/{name}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Shots] " + name);
        }
    }
}
#endif
