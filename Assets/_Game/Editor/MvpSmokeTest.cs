#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatacombsDescent.EditorTools
{
    /// <summary>
    /// Headless smoke test for the MVP game loop. Enters Play mode on the real
    /// Catacombs scene, lets it run a few frames, and asserts that the core
    /// systems came up and the state machine behaves — all from the CLI, no
    /// manual play required:
    ///
    ///   - GameManager exists and starts in MainMenu (autoStart off).
    ///   - Player, camera, lamp, sanity, crouch all present.
    ///   - StartGame() moves to Playing and locks the cursor / runs time.
    ///   - TriggerGameOver() and TriggerVictory() reach their states.
    ///   - No exceptions are logged during the run.
    ///
    ///   unity run . -- -executeMethod CatacombsDescent.EditorTools.MvpSmokeTest.Run
    ///
    /// Exits 0 on pass, non-zero on any failure (so CI / scripts can gate on it).
    /// </summary>
    public static class MvpSmokeTest
    {
        const string ScenePath = "Assets/_Game/Scenes/Catacombs.unity";
        static int _errorCount;
        static readonly System.Text.StringBuilder _report = new System.Text.StringBuilder();

        public static void Run()
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Pump;
            // Load the scene in the editor, then enter play mode.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            _driver = Driver();
            EditorApplication.EnterPlaymode();
        }

        static IEnumerator _driver;
        static void Pump()
        {
            if (_driver == null) return;
            try
            {
                if (!_driver.MoveNext())
                {
                    _driver = null;
                    EditorApplication.update -= Pump;
                }
            }
            catch (System.Exception e)
            {
                Fail("driver exception: " + e);
                Finish();
            }
        }

        static IEnumerator Driver()
        {
            // Back up the slot the test writes to, restored in Finish().
            _slotPath = System.IO.Path.Combine(Application.persistentDataPath, $"save_{TestSlot + 1}.json");
            _slotBackup = System.IO.File.Exists(_slotPath) ? System.IO.File.ReadAllText(_slotPath) : null;
            _ckPath = System.IO.Path.Combine(Application.persistentDataPath, $"save_{TestSlot + 1}.checkpoint.json");
            _ckBackup = System.IO.File.Exists(_ckPath) ? System.IO.File.ReadAllText(_ckPath) : null;

            // Wait until we're actually in play mode.
            int guard = 0;
            while (!Application.isPlaying && guard++ < 1000) yield return null;
            if (!Application.isPlaying) { Fail("never entered play mode"); Finish(); yield break; }

            // Let Awake/Start run and DescentDirector rebuild the levels.
            for (int i = 0; i < 120; i++) yield return null;

            // --- Presence checks ---
            var gm = GameManager.Instance;
            Check(gm != null, "GameManager.Instance present");
            if (gm != null)
                Check(gm.State == GameState.MainMenu, $"starts in MainMenu (got {gm.State})");

            var player = GameObject.FindWithTag("Player");
            Check(player != null, "Player present");
            Check(Object.FindObjectOfType<OilLamp>() != null, "OilLamp present");
            Check(Object.FindObjectOfType<SanitySystem>() != null, "SanitySystem present");
            Check(Object.FindObjectOfType<CrouchHide>() != null, "CrouchHide present");
            Check(Object.FindObjectOfType<VictoryTrigger>() != null, "VictoryTrigger present");
            Check(Object.FindObjectOfType<GameUI>() != null, "GameUI present");

            var builder = Object.FindObjectOfType<CatacombsBuilder>();
            Check(builder != null, "CatacombsBuilder present");
            if (builder != null)
                Check(builder.Levels != null && builder.Levels.Count > 0,
                      $"levels rebuilt at runtime (count={builder?.Levels?.Count})");

            // --- State machine ---
            if (gm != null)
            {
                gm.StartGame();
                yield return null;
                Check(gm.State == GameState.Playing, $"StartGame -> Playing (got {gm.State})");
                Check(Mathf.Approximately(Time.timeScale, 1f), "time runs while Playing");

                // Let the survival/threat systems tick a few frames while playing.
                for (int i = 0; i < 30; i++) yield return null;

                var sanity = Object.FindObjectOfType<SanitySystem>();
                Check(sanity == null || sanity.Sanity > 0f, "sanity still positive after a few frames");

                gm.PauseGame();
                yield return null;
                Check(gm.State == GameState.Paused, $"PauseGame -> Paused (got {gm.State})");
                Check(Mathf.Approximately(Time.timeScale, 0f), "time frozen while Paused");

                gm.ResumeGame();
                yield return null;
                Check(gm.State == GameState.Playing, "ResumeGame -> Playing");

                // --- Minimap, CC0 props, oil barrels, visible zombies ---
                Check(Object.FindAnyObjectByType<Minimap>() != null, "Minimap present");
                var mm = Object.FindAnyObjectByType<Minimap>();
                if (mm != null)
                {
                    mm.SetFullOpen(true);
                    for (int i = 0; i < 20; i++) yield return null;
                    Check(mm.FullOpen, "M opens the full explored map");
                    mm.SetFullOpen(false);
                }
                Check(Resources.Load<GameObject>("Props/wine_barrel_01") != null, "prop prefabs built in Resources/Props");
                var barrels = Object.FindObjectsByType<OilBarrel>(FindObjectsSortMode.None);
                Check(barrels.Length >= 2, $"oil barrels scattered (count={barrels.Length})");
                var lampForBarrel = Object.FindAnyObjectByType<OilLamp>();
                var barrelUser = player != null ? player.GetComponent<PlayerInteractor>() : null;
                if (barrels.Length > 0 && lampForBarrel != null)
                {
                    float before = lampForBarrel.oil = 0.2f;
                    int uses = barrels[0].uses;
                    barrels[0].Interact(barrelUser);
                    Check(lampForBarrel.Oil > before + 0.3f && barrels[0].uses == uses - 1,
                          $"oil barrel refills the lamp ({before:F2} -> {lampForBarrel.Oil:F2})");
                    lampForBarrel.oil = 1f;
                }
                bool culledBody = false;
                foreach (var z in Object.FindObjectsByType<Zombie>(FindObjectsSortMode.None))
                    foreach (var smr in z.GetComponentsInChildren<SkinnedMeshRenderer>())
                        culledBody |= !smr.updateWhenOffscreen;
                Check(!culledBody, "zombie bodies are never culled while on screen");

                // --- Sanity post-processing, stamina, camera feel ---
                var fx = Object.FindAnyObjectByType<SanityEffects>();
                Check(fx != null, "SanityEffects present");
                Check(player != null && player.GetComponent<Stamina>() != null, "Stamina on Player");
                Check(player != null && player.GetComponent<CameraFeel>() != null, "CameraFeel on Player");
                var camData = Camera.main != null
                    ? UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(Camera.main) : null;
                Check(camData != null && camData.renderPostProcessing, "post-processing enabled on the player camera");
                Check(Resources.Load<UnityEngine.Rendering.VolumeProfile>("SanityVolumeProfile") != null,
                      "SanityVolumeProfile asset in Resources");
                var sanitySys = Object.FindObjectOfType<SanitySystem>();
                if (fx != null && sanitySys != null)
                {
                    float calm = fx.Intensity;
                    sanitySys.sanity = 0.15f;
                    float until = Time.realtimeSinceStartup + 2.5f;
                    while (Time.realtimeSinceStartup < until) yield return null;
                    Check(fx.Intensity > calm + 0.4f, $"low sanity distorts the screen (calm={calm:F2}, low={fx.Intensity:F2})");
                    sanitySys.sanity = 1f;
                }

                // --- GDD gameplay objects (LevelDirector) ---
                int levelCount = builder != null ? builder.Levels.Count : 0;
                var hatches = Object.FindObjectsByType<DescentHatch>(FindObjectsSortMode.None);
                Check(hatches.Length == levelCount - 1, $"one hatch per level exit (got {hatches.Length}, want {levelCount - 1})");
                Check(player != null && player.GetComponent<PlayerInteractor>() != null, "PlayerInteractor on Player");
                int notes = Object.FindObjectsByType<FlamelNote>(FindObjectsSortMode.None).Length;
                Check(notes >= levelCount, $"Flamel notes placed (got {notes})");

                // --- Missions (phase 2) ---
                var m0 = Missions.For(0);
                Check(m0.Objectives.Count == 3 && m0.Descend != null, $"level 1 has 3 objectives ending in the descent (got {m0.Objectives.Count})");
                DescentHatch hatch0 = null;
                foreach (var h in hatches) if (h.fromLevel == 0) hatch0 = h;
                Check(hatch0 != null && hatch0.locked, "level-1 hatch starts sealed");
                IronGate gateA = null, gateB = null;
                foreach (var g in Object.FindObjectsByType<IronGate>(FindObjectsSortMode.None))
                    if (g.levelIndex == 0) { if (g.gateIndex == 0) gateA = g; else gateB = g; }
                Check(gateA != null && gateB != null && !gateA.IsOpen && !gateB.IsOpen, "level-1 gates start closed");

                var items0 = new List<MissionItem>();
                foreach (var it in Object.FindObjectsByType<MissionItem>(FindObjectsSortMode.None))
                    if (it.missions == m0) items0.Add(it);
                Check(items0.Count == 4, $"3 map fragments + 1 key placed on level 1 (got {items0.Count})");
                var who0 = player != null ? player.GetComponent<PlayerInteractor>() : null;
                foreach (var it in items0) if (it.itemName.StartsWith("Fragmento")) it.Interact(who0);
                yield return null;
                Check(gateA != null && gateA.IsOpen && !gateB.IsOpen, "3 fragments open the first gate only");
                foreach (var it in items0) if (it != null && it.itemName.StartsWith("Llave")) it.Interact(who0);
                yield return null;
                Check(gateB != null && gateB.IsOpen, "the guardian's key opens the second gate");
                Check(hatch0 != null && !hatch0.locked, "hatch unlocks once only the descent is left");
                Check(Journal.Instance.Items.Count >= 4, "mission items listed in the diary");

                var athanor = Object.FindAnyObjectByType<Athanor>();
                Check(athanor != null, "Flamel athanor present");
                int flasks = 0;
                foreach (var it in Object.FindObjectsByType<MissionItem>(FindObjectsSortMode.None))
                    foreach (var st in Athanor.Stages) if (it.itemName == st.ingredient) flasks++;
                Check(flasks == 4, $"4 ingredients hidden in the Flamel labyrinth (got {flasks})");
                if (athanor != null)
                {
                    Check(!athanor.Solved, "athanor starts cold");
                    for (int s = 0; s < 4; s++) athanor.Fill(s);
                    var lampA = Object.FindAnyObjectByType<OilLamp>();
                    athanor.Pour(athanor.VesselFor(2)); // azufre first: wrong
                    Check(athanor.Next == 0 && lampA != null && lampA.IsSnuffed, "a wrong ingredient bursts the athanor and snuffs the lamp");
                    float wait = Time.realtimeSinceStartup + 6.3f; // burst cooldown and the snuffed lamp
                    while (Time.realtimeSinceStartup < wait) yield return null;
                    for (int s = 0; s < 4; s++) athanor.Pour(athanor.VesselFor(s));
                    var m1 = Missions.For(1);
                    Check(athanor.Solved && m1.Objectives[1].Done, "the Great Work in order lights the athanor");
                    Check(m1.Current == m1.Objectives[0], "Flamel hatch still waits for the ingredients");
                }
                Check(Object.FindObjectsByType<Valve>(FindObjectsSortMode.None).Length == 3, "3 valves in the flooded gallery");
                Check(Object.FindObjectsByType<Telephone>(FindObjectsSortMode.None).Length == 3, "3 telephones in the infernal levels");
                Check(Object.FindAnyObjectByType<CollapseChase>() != null, "narrow passage has the cave-in chase");

                // --- Scares (phase 4): each one plays where it fits, without errors ---
                var scares = player != null ? player.GetComponent<ScareDirector>() : null;
                Check(scares != null && player.GetComponent<TensionFx>() != null, "ScareDirector and TensionFx on the Player");
                if (scares != null)
                {
                    var lv0s = builder.Levels[0];
                    DescentHatch.Teleport(player.transform, lv0s.EntranceWorld + new Vector3(1f, 0.1f, 1f));
                    // Face the longest open corridor so the lunge has room.
                    var pcam = player.GetComponentInChildren<Camera>();
                    float bestD = 0f, bestYaw = 0f;
                    for (int a = 0; a < 360; a += 15)
                    {
                        var d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                        float dd = Physics.Raycast(pcam.transform.position, d, out var rh, 20f) ? rh.distance : 20f;
                        if (dd > bestD) { bestD = dd; bestYaw = a; }
                    }
                    player.transform.rotation = Quaternion.Euler(0f, bestYaw, 0f);
                    yield return null;
                    var slamp = Object.FindAnyObjectByType<OilLamp>();
                    if (slamp != null) { slamp.isLit = true; slamp.oil = 1f; }
                    foreach (ScareKind k in System.Enum.GetValues(typeof(ScareKind)))
                    {
                        bool played = scares.Play(k, force: true);
                        if (k == ScareKind.LampDies && played)
                        {
                            float lw = Time.realtimeSinceStartup + 3f;
                            bool snuffed = false;
                            while (Time.realtimeSinceStartup < lw && !snuffed) { yield return null; snuffed = slamp.IsSnuffed; }
                            Check(snuffed, "the lamp dies during the LampDies scare");
                        }
                        float sw = Time.realtimeSinceStartup + 15f;
                        while (scares.Busy && Time.realtimeSinceStartup < sw) yield return null;
                        Check(played && !scares.Busy, $"scare {k} plays and finishes (played={played})");
                    }
                }

                // --- Real descent through the level-0 hatch ---
                var interactor = player != null ? player.GetComponent<PlayerInteractor>() : null;
                SaveSystem.ActiveSlot = TestSlot;
                string pickedTitle = null;
                if (interactor != null && builder != null)
                    foreach (var note in Object.FindObjectsByType<FlamelNote>(FindObjectsSortMode.None))
                        if (note.transform.position.y > builder.Levels[0].TopY - 2f)
                        { pickedTitle = note.title; note.Interact(interactor); break; }
                Check(pickedTitle != null, "picked up a level-0 note");
                yield return null;
                if (hatch0 != null && interactor != null && levelCount > 1)
                {
                    hatch0.Interact(interactor);
                    float until = Time.realtimeSinceStartup + 3.5f;
                    while (Time.realtimeSinceStartup < until) yield return null;
                    float y = player.transform.position.y;
                    float top1 = builder.Levels[1].TopY;
                    Check(Mathf.Abs(y - top1) < 0.6f, $"hatch drops player onto level 1 floor (y={y:F2}, level1 top={top1:F2})");
                    // Not boxed in: from chest height, some direction must be open past one cell.
                    float open = 0f;
                    for (int a = 0; a < 360; a += 45)
                    {
                        var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                        var from = player.transform.position + Vector3.up * 1f;
                        open = Mathf.Max(open, Physics.Raycast(from, dir, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 10f);
                    }
                    Check(open > builder.cellSize * 1.2f, $"player can walk away from the landing spot (longest clear ray {open:F1} m)");
                    Check(builder.Levels[1].Sealed, "shaft into level 1 sealed after descending");
                    Check(HudMessage.Fade < 0.01f, "screen fades back in after descent");

                    // --- Checkpoint autosave + Continue (GDD §26) ---
                    var saved = SaveSystem.Load(TestSlot);
                    Check(saved != null && saved.level == 1, $"checkpoint autosaved at level 1 (got {saved?.level})");
                    Check(saved != null && saved.noteTitles.Contains(pickedTitle), "checkpoint stores collected notes");

                    SaveSystem.Pending = saved;
                    float drainNormal = Object.FindAnyObjectByType<OilLamp>()?.drainPerSecond ?? 0f;
                    if (saved != null) saved.difficulty = (int)Difficulty.Explorador;
                    GameManager.StartRequested = true;
                    UnityEngine.SceneManagement.SceneManager.LoadScene(
                        UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
                    for (int i = 0; i < 90; i++) yield return null;

                    gm = GameManager.Instance;
                    builder = Object.FindObjectOfType<CatacombsBuilder>();
                    player = GameObject.FindWithTag("Player");
                    Check(gm != null && gm.State == GameState.Playing, $"Continue starts Playing (got {gm?.State})");
                    float drainNow = Object.FindAnyObjectByType<OilLamp>()?.drainPerSecond ?? 0f;
                    Check(GameSettings.Current == Difficulty.Explorador && drainNormal > 0f
                          && Mathf.Abs(drainNow / drainNormal - 0.6f) < 0.01f,
                          $"save restores difficulty; Explorador drains less oil (x{(drainNormal > 0f ? drainNow / drainNormal : 0f):F2})");
                    Check(player != null && player.GetComponent<GameAudio>() != null, "GameAudio on Player");
                    Check(SoundBank.Get(SoundBank.Zombie).Length >= 5 && SoundBank.Get(SoundBank.StepsStone).Length >= 6
                          && SoundBank.Get(SoundBank.Breath).Length >= 10, "recorded sounds load (zombies, steps, breathing)");
                    GameSettings.Current = Difficulty.Normal;
                    if (player != null && builder != null && builder.Levels.Count > 1)
                    {
                        float yc = player.transform.position.y, t1 = builder.Levels[1].TopY;
                        Check(Mathf.Abs(yc - t1) < 3f, $"Continue resumes at level 1 (y={yc:F1}, top={t1:F1})");
                    }
                    bool restored = false;
                    if (Journal.HasInstance)
                        foreach (var n in Journal.Instance.Notes) if (n.Title == pickedTitle) restored = true;
                    Check(restored, "Continue restores collected notes");

                    // --- Mid-level checkpoints (team patch): count by difficulty, save, restore ---
                    var marks = Object.FindObjectsByType<CheckpointMarker>(FindObjectsSortMode.None);
                    var marks1 = new System.Collections.Generic.List<CheckpointMarker>();
                    int marksBottom = 0;
                    foreach (var mk in marks)
                    {
                        if (mk.levelIndex == 1) marks1.Add(mk);
                        if (mk.levelIndex == builder.Levels.Count - 1) marksBottom++;
                    }
                    int wantMarks = CheckpointSystem.CountFor(Difficulty.Explorador);
                    Check(marks1.Count == wantMarks && marksBottom == 1,
                          $"checkpoints per level follow the difficulty (level 2: {marks1.Count}/{wantMarks}, final chamber: {marksBottom}/1)");
                    bool zombieOnSafeZone = false;
                    foreach (var z in Object.FindObjectsByType<Zombie>(FindObjectsSortMode.None))
                        foreach (var mk in marks)
                            if (z.levelIndex == mk.levelIndex && Vector3.Distance(z.transform.position, mk.transform.position) < builder.cellSize) zombieOnSafeZone = true;
                    Check(!zombieOnSafeZone, "no zombie spawns on a safe zone");
                    Check(SoundBank.Get(SoundBank.Breath).Length >= 19 && SoundBank.Get(SoundBank.DeathCry).Length == 1,
                          "Scarlett's voice loads (19 breaths, 1 death cry)");
                    if (marks1.Count > 0)
                    {
                        var mk = marks1[0];
                        var m1c = Missions.For(1);
                        var first = m1c.Objectives[0];
                        m1c.Progress(first); m1c.Progress(first);
                        CheckpointSystem.SaveAt(mk);
                        var slotSave = SaveSystem.Load(TestSlot);
                        var rec = slotSave != null ? CheckpointSystem.Matching(slotSave) : null;
                        Check(rec != null && rec.level == 1 && rec.objectiveHave[0] == 2,
                              $"walking into a safe zone saves the exact point and progress (have={rec?.objectiveHave?[0]})");
                        first.Have = 0;
                        DescentHatch.Teleport(player.transform, builder.Levels[1].EntranceWorld + new Vector3(1f, 1.2f, 1f));
                        CheckpointSystem.Restore(slotSave, player.transform);
                        yield return null;
                        float dCk = rec != null ? Vector3.Distance(player.transform.position, new Vector3(rec.x, rec.y, rec.z)) : 99f;
                        Check(dCk < 0.6f && first.Have == 2, $"loading puts you back on the checkpoint with its progress (d={dCk:F2} m, have={first.Have})");
                    }
                    bool stillInWorld = false;
                    foreach (var note in Object.FindObjectsByType<FlamelNote>(FindObjectsSortMode.None))
                        if (note.title == pickedTitle) stillInWorld = true;
                    Check(!stillInWorld, "collected note not respawned");
                    if (gm == null) { Finish(); yield break; }

                    // --- Los Colgados: grab only while Restless, then release ---
                    var hanged = Object.FindObjectsByType<HangedOne>(FindObjectsSortMode.None);
                    Check(hanged.Length >= 3, $"Los Colgados placed (got {hanged.Length})");
                    int relics = Object.FindObjectsByType<Relic>(FindObjectsSortMode.None).Length;
                    Check(relics >= 2, $"guarded relics placed (got {relics})");
                    if (hanged.Length > 0 && player != null)
                    {
                        var h = hanged[0];
                        foreach (var cand in hanged) if (cand.transform.position.y > h.transform.position.y) h = cand;
                        var mover = player.GetComponent<CreativePlayer>();
                        var san = player.GetComponent<SanitySystem>();
                        if (san != null) san.sanity = 1f;
                        DescentHatch.Teleport(player.transform, h.transform.position + Vector3.up * 1.2f);
                        float limit = Time.realtimeSinceStartup + 9f;
                        bool sawHold = false, frozenWhileHeld = false;
                        while (Time.realtimeSinceStartup < limit && !sawHold)
                        {
                            yield return null;
                            if (h.State == HangedOne.Phase.Holding) { sawHold = true; frozenWhileHeld = mover != null && mover.frozen; }
                        }
                        Check(sawHold, "Colgado grabs a player standing under it once Restless");
                        Check(frozenWhileHeld, "grabbed player cannot move");
                        Check(san == null || san.sanity < 0.9f, $"grab costs sanity (sanity={san?.sanity:F2})");
                        float rel = Time.realtimeSinceStartup + h.holdSeconds + 1f;
                        while (Time.realtimeSinceStartup < rel) yield return null;
                        Check(mover == null || !mover.frozen, "Colgado releases the player");
                        Check(h.State == HangedOne.Phase.Spent, $"Colgado rests after a grab (got {h.State})");
                    }

                    // --- Zombies (phase 3): NavMesh, sight, noise, catch ---
                    var zs = Object.FindObjectsByType<Zombie>(FindObjectsSortMode.None);
                    int ZCount(int lv, ZombieKind k) { int n = 0; foreach (var z in zs) if (z.levelIndex == lv && z.kind == k) n++; return n; }
                    Check(ZCount(0, ZombieKind.Errante) >= 1 && ZCount(1, ZombieKind.Errante) >= 1, "errantes on levels 1 and 2");
                    Check(ZCount(3, ZombieKind.Ahogado) >= 2 && ZCount(4, ZombieKind.Ardiente) == 1, "ahogados in the gallery, El Ardiente in the infernal levels");
                    Check(ZCount(2, ZombieKind.Errante) == 0, "no zombies in the crawl tunnels");
                var perLevel = new int[builder.Levels.Count];
                foreach (var z in zs) perLevel[z.levelIndex]++;
                Check(zs.Length >= 12, $"the catacombs are crowded (zombies={zs.Length}: {string.Join(",", perLevel)})");
                int nicheCells = 0;
                foreach (var lvr in builder.Levels) nicheCells += lvr.Result.Niches.Count;
                Check(nicheCells >= 25, $"plenty of niches to hide in (niches={nicheCells})");
                    Zombie zt = null;
                    foreach (var z in zs) if (z.levelIndex == 1 && z.kind == ZombieKind.Errante) { zt = z; break; }
                    var lv1 = builder.Levels[1];
                    Check(UnityEngine.AI.NavMesh.SamplePosition(lv1.EntranceWorld + new Vector3(1f, 0f, 1f), out _, 1f, UnityEngine.AI.NavMesh.AllAreas),
                          "NavMesh baked on the level floor");
                    if (zt != null && player != null)
                    {
                        var lamp = Object.FindAnyObjectByType<OilLamp>();
                        if (lamp != null) { lamp.isLit = true; lamp.oil = 1f; }
                        // Out of sight on its level: a noise sends it to investigate.
                        var zc = builder.WorldToCell(zt.transform.position);
                        DescentHatch.Teleport(player.transform, lv1.EntranceWorld + new Vector3(1f, 0.1f, 1f));
                        float w0 = Time.realtimeSinceStartup + 1f;
                        while (Time.realtimeSinceStartup < w0) yield return null;
                        Noise.Emit(zt.transform.position + Vector3.right, 5f);
                        yield return null;
                        Check(zt.Current == Zombie.State.Investigate || zt.Current == Zombie.State.Chase, $"a noise draws a zombie (state {zt.Current})");

                        // In front of it with the lamp lit: it sees, chases and kills.
                        var front = zt.transform.position + zt.transform.forward * 1.6f; // same corridor, no wall between
                        if (!UnityEngine.AI.NavMesh.SamplePosition(front, out var fh, 2f, UnityEngine.AI.NavMesh.AllAreas)) fh.position = zt.transform.position;
                        DescentHatch.Teleport(player.transform, fh.position + Vector3.up * 0.1f);
                        player.transform.rotation = Quaternion.LookRotation(zt.transform.position - fh.position);
                        bool chased = false;
                        float lim = Time.realtimeSinceStartup + 6f;
                        while (Time.realtimeSinceStartup < lim && !chased) { yield return null; chased = zt.Current == Zombie.State.Chase; }
                        Check(chased, $"a zombie that sees a lit player chases (state {zt.Current})");
                        lim = Time.realtimeSinceStartup + 12f;
                        float maxTension = 0f;
                        var tfx = player.GetComponent<TensionFx>();
                        while (Time.realtimeSinceStartup < lim && gm.State != GameState.GameOver)
                        {
                            yield return null;
                            if (tfx != null) maxTension = Mathf.Max(maxTension, tfx.Tension);
                        }
                        Check(maxTension > 0.1f, $"heartbeat tension rises with a zombie on you (max {maxTension:F2})");
                        Check(gm.State == GameState.GameOver && gm.LastReason.Contains("muertos"), $"its touch kills, after the kill camera (state {gm.State}, '{gm.LastReason}')");
                        Check(!DeathSequence.Playing, "kill camera finished");
                        gm.StartGame();
                        yield return null;
                    }

                    // --- El Reflejo: memories -> chase -> acceptance -> victory ---
                    var boss = Object.FindAnyObjectByType<ReflectionBoss>();
                    Check(boss != null && boss.CurrentPhase == ReflectionBoss.Phase.Waiting, "El Reflejo waits in the ritual chamber");
                    if (boss != null && player != null && builder != null)
                    {
                        var san = player.GetComponent<SanitySystem>();
                        if (san != null) san.sanity = 1f;
                        var bottom = builder.Levels[builder.Levels.Count - 1];
                        float cs = builder.cellSize;
                        DescentHatch.Teleport(player.transform, bottom.EntranceWorld + new Vector3(cs * 0.5f, 1.2f, cs * 0.5f));
                        float w = Time.realtimeSinceStartup + 1.5f;
                        while (Time.realtimeSinceStartup < w) yield return null;
                        Check(boss.CurrentPhase == ReflectionBoss.Phase.Memories, $"arrival starts phase 1 (got {boss.CurrentPhase})");
                        Check(gm.State == GameState.Playing, $"arriving at the bottom no longer wins by itself (got {gm.State})");

                        var who = player.GetComponent<PlayerInteractor>();
                        MemoryShard ByOrder(int o) { foreach (var s in boss.Shards) if (s.order == o) return s; return null; }
                        ByOrder(1).Interact(who); // wrong first
                        bool anyRecalled = false;
                        foreach (var s in boss.Shards) anyRecalled |= s.Recalled;
                        var lampB = Object.FindAnyObjectByType<OilLamp>();
                        Check(!anyRecalled && (lampB == null || lampB.IsSnuffed), "wrong memory order resets and snuffs the lamp");
                        for (int o = 0; o < boss.Shards.Count; o++) ByOrder(o).Interact(who);
                        w = Time.realtimeSinceStartup + 2.2f;
                        while (Time.realtimeSinceStartup < w) yield return null;
                        Check(boss.CurrentPhase == ReflectionBoss.Phase.Chase, $"chronological memories start phase 2 (got {boss.CurrentPhase})");

                        foreach (var m in boss.Mirrors) { m.Interact(who); yield return null; }
                        Check(boss.CurrentPhase == ReflectionBoss.Phase.Acceptance, $"three confessions start phase 3 (got {boss.CurrentPhase})");
                        Check(boss.Altar != null && boss.Altar.CanInteract, "Philosopher's Stone altar usable");
                        boss.Altar.Interact(who);
                        w = Time.realtimeSinceStartup + 16f;
                        while (Time.realtimeSinceStartup < w && gm.State != GameState.Victory) yield return null;
                        Check(gm.State == GameState.Victory, $"accepting the guilt wins the game (got {gm.State})");
                        gm.StartGame();
                        yield return null;
                    }
                }
                else Fail("no level-0 hatch / interactor to test descent");

                if (gm.State != GameState.Playing) gm.StartGame();
                yield return null;
                gm.TriggerGameOver("smoke-test");
                yield return null;
                Check(gm.State == GameState.GameOver, $"TriggerGameOver -> GameOver (got {gm.State})");
                Check(gm.LastReason == "smoke-test", "LastReason carries the message");

                // Restart to Playing, then win.
                gm.StartGame();
                yield return null;
                gm.TriggerVictory();
                yield return null;
                Check(gm.State == GameState.Victory, $"TriggerVictory -> Victory (got {gm.State})");
            }

            Finish();
        }

        const int TestSlot = 2;
        static string _slotPath, _slotBackup;
        static string _ckPath, _ckBackup;

        static void Finish()
        {
            try
            {
                if (_slotPath != null)
                {
                    if (_slotBackup != null) System.IO.File.WriteAllText(_slotPath, _slotBackup);
                    else if (System.IO.File.Exists(_slotPath)) System.IO.File.Delete(_slotPath);
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[MvpSmokeTest] could not restore save slot: " + e.Message); }
            try { if (_ckBackup != null) System.IO.File.WriteAllText(_ckPath, _ckBackup); else CheckpointSystem.Clear(TestSlot); }
            catch (System.Exception e) { Debug.LogWarning("[MvpSmokeTest] could not restore checkpoint sidecar: " + e.Message); }

            Check(_errorCount == 0, $"no exceptions during run (errors={_errorCount})");
            bool pass = _passFailOnly;
            Debug.Log("[MvpSmokeTest] REPORT\n" + _report);
            Debug.Log(pass ? "[MvpSmokeTest] RESULT PASS" : "[MvpSmokeTest] RESULT FAIL");
            Application.logMessageReceived -= OnLog;
            EditorApplication.update -= Pump;
            // Exit after a tick so logs flush.
            EditorApplication.delayCall += () => EditorApplication.Exit(pass ? 0 : 1);
        }

        static bool _passFailOnly = true;
        static void Check(bool cond, string label)
        {
            _report.AppendLine((cond ? "  [PASS] " : "  [FAIL] ") + label);
            if (!cond) _passFailOnly = false;
        }

        static void Fail(string msg)
        {
            _report.AppendLine("  [FAIL] " + msg);
            _passFailOnly = false;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error)
            {
                // Unity's own search indexer can throw on a fresh Library; not game code.
                if ((stackTrace != null && stackTrace.Contains("UnityEditor.Search")) ||
                    condition.Contains("UnityEditor.Search")) return;
                // Ignore the benign "reason" game-over log line.
                _errorCount++;
                _report.AppendLine("  [LOG " + type + "] " + condition);
            }
        }
    }
}
#endif
