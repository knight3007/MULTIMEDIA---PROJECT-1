using System.Collections;
using System.Collections.Generic;
using MP1.Background;
using MP1.Content;
using MP1.Core;
using MP1.Dev;
using MP1.Library;
using MP1.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MP1.Game
{
    /// <summary>
    /// G-006 Meteor Defense scene. Vocabulary comes only from <see cref="LearningSession.EligibleItems"/>; rules live in
    /// <see cref="MeteorDefenseSession"/>, scheduling in <see cref="VocabularyDeck"/>, targeting in
    /// <see cref="TargetSelector"/> and answer comparison in <see cref="AnswerChecker"/>. This class only wires them to
    /// sprites, input and UI. Pause uses timeScale 0 plus AudioListener.pause.
    /// </summary>
    public class MeteorDefenseController : MonoBehaviour
    {
        /// <summary>Optional override set before the scene loads (tests, dev switches).</summary>
        public static GameConfig ConfigOverride;

        [Header("Tuning (provisional, G-007 will own this)")]
        [SerializeField] GameConfig config = new GameConfig();

        [Header("Art")]
        [SerializeField] Sprite[] meteorSprites;
        [SerializeField] Sprite wardenSprite, mothershipSprite;
        [SerializeField] Sprite[] escortSprites;
        [SerializeField] Sprite shipSprite, flameSprite, shieldSprite, laserSprite, reticleSprite, labelSprite, hpSprite;
        [SerializeField] Material particleMaterial, lineMaterial;
        // R8 console look (all optional): glow flashes, chip outlines, lock-on brackets, plain bar sprite.
        [SerializeField] Sprite glowSprite, edgeSprite, cornersSprite, barSprite;
        [SerializeField] Sprite jamOrbSprite, jamSparkSprite, jamBoltSprite;
        [SerializeField] Sprite powerShieldSprite, powerBubbleSprite, powerRecallSprite, powerGuardSprite, powerSparkSprite;
        [SerializeField] Material glowMaterial;
        [SerializeField] Color[] meteorAuras;   // glow colour per meteorSprites entry
        LineRenderer defenseGlow;
        SpriteRenderer engineGlow;
        float engineBase = 1f;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] AudioClip laserClip, hitClip, destroyClip, breachClip, loseClip;
        [SerializeField] AudioClip jamClip, jamFireClip, alarmClip, powerClip;

        [Header("Scene")]
        [SerializeField] GalaxyBackground background;
        [SerializeField] TMP_InputField input;
        [SerializeField] TMP_Text scoreText, progressText, headerText, modeText, toastText, endTitle, endStats, errorText, menuLabel, helpText, waveText, comboText, waveBanner;
        [SerializeField] RectTransform hpRow;
        [SerializeField] Image accuracyRing;
        [SerializeField] GameObject pausePanel, endPanel, errorPanel;
        [SerializeField] ResultsView resultsView;   // R8b animated charts; endStats keeps the D-049 text for tests and logs
        [SerializeField] Button pauseButton, backButton, resumeButton, restartButton, menuButton, endReplay, endLibrary, endMenu, errorLibrary, endReview;

        const float DefenseY = -3.3f, ShipY = -4.25f;

        public MeteorDefenseSession Session { get; private set; }
        public VocabularyDeck Deck { get; private set; }
        public List<MeteorView> Active { get; } = new List<MeteorView>();
        public int Target { get; private set; } = -1;
        public string StartError { get; private set; }
        public LearningMode Mode => LearningSession.Mode;
        public AudioSource Speech => speech;
        public LearningItem LastSpoken { get; private set; }
        public GameConfig Config => config;

        // ---------- R-004 S6 adaptive pressure, telemetry (D-082) ----------
        public AdaptivePressure Pressure { get; private set; }
        readonly List<double> responseSeconds = new List<double>();
        readonly List<string> grantedPowerUps = new List<string>();
        readonly List<string> usedPowerUps = new List<string>();
        bool slowVocabulary;
        bool noJam;
        int flashLevelAtStart;

        readonly Dictionary<int, string> drafts = new Dictionary<int, string>();
        readonly Dictionary<string, LearningItem> items = new Dictionary<string, LearningItem>();
        int seed;
        readonly List<Image> hpIcons = new List<Image>();
        Transform ship;
        SpriteRenderer shield;
        ParticleSystem burst;
        AudioSource speech, sfx;
        float spawnTimer, toastUntil;
        bool menuConfirm;
        // G-007-R2 combat: bounded laser pool, rate-limited SFX, IME-safe evaluation.
        const int LaserPoolSize = 10, MaxLasersPerInput = 3;
        readonly List<SpriteRenderer> laserPool = new List<SpriteRenderer>();
        readonly List<float> laserUntil = new List<float>();
        float lastLaserSfx;
        bool pendingEval, wasComposing, completedThisFrame;
        bool pendingJamCandidate;
        /// <summary>Simulated IME composition for tests and dev runs; null = read the real Input.compositionString.</summary>
        public string TestComposition;
        string Composition => TestComposition ?? Input.compositionString;
        public int LasersFired { get; private set; }
        public Transform Ship => ship;
        // G-008: waves (D-046), one-slot pronunciation queue + per-session clip cache (D-048), results/history (D-049/D-050).
        SpeechSlot<LearningItem> speechSlot;
        readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
        bool speechLoading, waveWaiting;
        System.DateTime startedUtc;
        public int SpeechesStarted { get; private set; }
        public int PostponedSpawns { get; private set; }
        public bool SpeechPending => speechSlot != null && speechSlot.HasPending;
        public int SpeechReplaced => speechSlot?.Replaced ?? 0;
        public int SpeechDropped => speechSlot?.Dropped ?? 0;
        public bool WaveBannerVisible => waveBanner != null && waveBanner.gameObject.activeSelf;
        public string HistoryError { get; private set; }
        public string HistoryPath { get; private set; }
        /// <summary>Dev/test override for the history file (null = persistentDataPath).</summary>
        public static string HistoryPathOverride;

        IEnumerator Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            config = (ConfigOverride ?? GameConfig.Selected).Clone();
            slowVocabulary = GameSettings.SlowVocabulary;
            noJam = DevArgs.Has(DevCommandLine.Args, "-g011NoJam");
            flashLevelAtStart = GameSettings.FlashLevel;
            if (slowVocabulary)
            {
                config.BaseFallSeconds *= 1.3f; config.SecondsPerExtraUnit *= 1.3f;
                config.MaxExtraSeconds *= 1.3f; config.BossSeconds *= 1.3f;
            }
            WireButtons();
            pausePanel.SetActive(false);
            endPanel.SetActive(false);
            toastText.gameObject.SetActive(false);
            errorPanel.SetActive(false);
            StartError = GameEntry.WhyCannotStart(config);
            if (StartError != null) { ShowError(StartError); yield break; }

            foreach (var it in GameCompatibility.Check(LearningSession.EligibleItems, config, Mode).Usable) items[it.ItemId] = it;
            if (DevArgs.Has(DevCommandLine.Args, "-g006Invincible")) config.DevInvincible = true;
            if (DevArgs.Get(DevCommandLine.Args, "-g010WaveEvent") is string fe && System.Enum.TryParse(fe, true, out RunEvent fev)) ForceWaveEvent = fev;
            if (DevArgs.Get(DevCommandLine.Args, "-g010Boss") is string fb)
            {
                if (fb.Equals("Warden", System.StringComparison.OrdinalIgnoreCase)) ForceBoss = BossKind.CometWarden;
                else if (System.Enum.TryParse(fb, true, out BossKind forced)) ForceBoss = forced;
            }
            seed = Mathf.RoundToInt(DevArgs.GetFloat(DevCommandLine.Args, "-g006Seed", System.Environment.TickCount & 0x7fffffff));
            var weak = new List<string>();
            foreach (var id in items.Keys) if (MasteryStore.IsWeak(LearningSession.Pack.PackId, id, LearningModes.Id(Mode))) weak.Add(id);
            Deck = new VocabularyDeck(items.Keys, seed, config.ItemsPerWave, config.SessionSpawns, weak);
            Session = new MeteorDefenseSession(config);
            Pressure = config.Adaptive ? new AdaptivePressure(Mode == LearningMode.JapaneseToVietnamese ? 1.9 : 1.2) : null;
            Session.HoldVictory = config.Bosses;
            director = config.Events ? new EventDirector(seed, Session.WaveCount) : null;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.volume = 0.35f;
            speech = gameObject.AddComponent<AudioSource>(); speech.playOnAwake = false; speech.volume = 1f;
            speechSlot = new SpeechSlot<LearningItem>(config.SpeechStaleSeconds);
            foreach (var it in items.Values) StartCoroutine(Preload(it));
            startedUtc = System.DateTime.UtcNow;
            BuildShip();
            BuildDefenseLine();
            burst = BuildBurst();
            BuildHp();
            BuildChoiceOverlay();
            BuildPowerVisuals();
            // shortcut: digits are power keys 1-4 and never typed; a pack word with a digit cannot be answered. Upgrade if a pack ever needs digits.
            input.onValidateInput += (t, i, c) => c == '\t' || c >= '0' && c <= '9' ? '\0' : c;
            input.onValueChanged.AddListener(OnTyped);
            Input.imeCompositionMode = IMECompositionMode.On;
            headerText.text = $"METEOR DEFENSE · {LearningModes.Label(Mode)} · pack v{LearningSession.Pack.PackVersion}\n<size=85%><color=#B8C9D5>{GameLabels.Summary(config)}{(slowVocabulary ? " · chậm từ vựng" : "")}</color></size>";
            string lang = Mode == LearningMode.EnglishToVietnamese ? "tiếng Anh" : "tiếng Nhật (IME)";
            RefreshTargetLine();
            helpText.text = GameLabels.TargetHelp(config.Targeting) + " · Esc tạm dừng · F2 giảm chuyển động";
            SetPlaceholder();
            spawnTimer = config.FirstSpawnDelay;
            Session.Start();
            ShowWaveBanner(1);
            Time.timeScale = DevTimeScale;
            MeteorDefenseDevBot.AttachIfRequested(this);
            // Dev capture only: -g010Grant ShieldCell,ComboGuard grants power-ups when the session starts.
            if (DevArgs.Get(DevCommandLine.Args, "-g010Grant") is string grants)
                foreach (var g in grants.Split(',')) if (System.Enum.TryParse(g.Trim(), true, out PowerUp gp)) Grant(gp);
            input.ActivateInputField();
            RefreshHud();
            Debug.Log($"G006_SESSION start mode={LearningModes.Id(Mode)} pack={LearningSession.Pack.PackId} v{LearningSession.Pack.PackVersion} items={items.Count} seed={seed} spawns={config.SessionSpawns} hp={config.StartingHp} difficulty={config.Difficulty} hint={config.Hint} answer={config.Answer} targeting={config.Targeting}");
        }

        void ShowError(string message)
        {
            errorPanel.SetActive(true);
            errorText.text = message;
            input.gameObject.SetActive(false);
            EventSystem.current.SetSelectedGameObject(errorLibrary.gameObject);
        }

        void SetPlaceholder()
        {
            ((TMP_Text)input.placeholder).text = config.Targeting == TargetingMode.Manual && Target < 0 ? "Nhấn Tab để chọn mục tiêu"
                : Mode == LearningMode.EnglishToVietnamese ? "Gõ từ tiếng Anh…" : "Nhập bằng IME tiếng Nhật…";
        }

        void WireButtons()
        {
            pauseButton.onClick.AddListener(Pause);
            backButton.onClick.AddListener(Back);
            resumeButton.onClick.AddListener(Resume);
            restartButton.onClick.AddListener(Restart);
            menuButton.onClick.AddListener(MenuFromPause);
            endReplay.onClick.AddListener(Restart);
            if (endReview != null) endReview.onClick.AddListener(OpenReview);
            endLibrary.onClick.AddListener(() => Leave("VocabularyLibrary"));
            endMenu.onClick.AddListener(() => Leave("VocabularyLibrary"));
            errorLibrary.onClick.AddListener(() => Leave("VocabularyLibrary"));
        }

        void Update()
        {
            if (!MotionSettings.Reduced)
            {
                float t = Time.unscaledTime;
                if (defenseGlow != null) { var c = defenseGlow.startColor; c.a = 0.2f + 0.1f * Mathf.Sin(t * 2.2f); defenseGlow.startColor = defenseGlow.endColor = c; }   // shield hum
                if (engineGlow != null) engineGlow.transform.localScale = Vector3.one * engineBase * (1f + 0.1f * Mathf.Sin(t * 29f) + 0.06f * Mathf.Sin(t * 47f));
            }
            if (Session == null) return;
            AnimatePowerVisuals();
            string composition = Composition;
            bool free = ImeGate.ShortcutAllowed(composition);
            bool composedLastFrame = wasComposing;
            wasComposing = !free;
            completedThisFrame = false;
            if (free && Input.GetKeyDown(KeyCode.Escape))
            {
                if (Session.State == SessionState.Playing) Pause();
                else if (Session.State == SessionState.Paused) Resume();
            }
            PumpSpeech();
            if (Session.State != SessionState.Playing) return;
            if (free && !choosing)
                for (int key = 1; key <= 4; key++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + key - 1) || Input.GetKeyDown(KeyCode.Keypad1 + key - 1)) PressPowerKeyForTests(key);

            Session.Tick(Time.unscaledDeltaTime);
            if (Pressure != null)
            {
                int steps = Pressure.Steps;
                bool relief = Pressure.Tick(Session.ActiveSeconds, Session.Combo);
                if (steps != Pressure.Steps) Debug.Log($"G010_ADAPT factor={Pressure.Factor:F2} step={Pressure.Steps} relief={relief}");
                if (relief && director != null && activeEvent == RunEvent.None && !BossActive && !choosing) StartQuiet(true);
            }
            if (Session.AtWaveBoundary && !waveWaiting)
            {
                waveWaiting = true;
                spawnTimer = config.WavePauseSeconds; // scaled time: Pause freezes the transition
                ShowWaveBanner(Session.NextWave + 1);
                OnWaveBoundary();
                Debug.Log($"G008_WAVE cleared={Session.WavesStarted} next={Session.NextWave + 1}");
            }
            spawnTimer -= Time.deltaTime;
            UpdateEvents();
            UpdatePowerUps();
            UpdateBoss();
            UpdateJamShots();
            if (finalVignette != null) finalVignette.color = new Color(1f, 0.12f, 0.04f,
                (MotionSettings.Reduced ? 0.18f : 0.15f + 0.25f * (0.5f - 0.5f * Mathf.Cos(Time.time * 2f * Mathf.PI / 1.6f))) * Mathf.Max(0.4f, GameSettings.FlashScale));
            bool jamNow = JamActive;
            if (jamNow || jamHud) RefreshHud();   // countdown while jammed, one last refresh when it ends
            jamHud = jamNow;
            if (spawnTimer <= 0f && !choosing && !BossActive) TrySpawn();
            CheckBreaches();
            if (Session.State != SessionState.Playing) return;
            UpdateTarget();
            // Text committed while an IME composition was open is evaluated once the composition closes.
            if (pendingEval && free && !choosing)
            {
                pendingEval = false;
                if (JamShots.IsShot(Target)) TypeShot(input.text);
                else if (!(pendingJamCandidate && input.text.Length == 1 && KillJamShot(input.text[0])) && View(Target) is MeteorView pv) Evaluate(pv, input.text);   // no matching shot: the letter is part of the word
                pendingJamCandidate = false;
            }
            AimShip();
            if (choosing) { if (input.text.Length > 0) input.SetTextWithoutNotify(""); return; }
            if (free && Input.GetKeyDown(KeyCode.Tab)) CycleTarget();
            // Enter that confirmed an IME composition, or that follows an automatic kill, never submits again.
            if (free && !composedLastFrame && !completedThisFrame && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) Submit(input.text);
            if (toastText.gameObject.activeSelf && Time.unscaledTime > toastUntil) toastText.gameObject.SetActive(false);
            if (!input.isFocused && free && !pausePanel.activeSelf) input.ActivateInputField();
        }

        // ---------- spawning, movement outcome ----------

        void TrySpawn()
        {
            spawnTimer = 0.5f; // retry soon if postponed
            if (BossActive || !Session.CanSpawn || Active.FindAll(a => !a.Pod).Count >= MaxNow) return;
            var onScreen = OnScreen();
            string id = Deck.Next(onScreen);
            if (id == null) return;
            var item = items[id];
            // Puzzle seed from session seed + spawn number: stable for this meteor, reproducible from the logged seed.
            var puzzle = config.Answer == AnswerMode.FillInTheBlank ? BlankPuzzle.Create(item.SourceText, config.HiddenRatio, seed * 31 + Session.Spawned) : null;
            var view = CreateView(item, puzzle);
            kindRng ??= new System.Random(seed * 7 + 3);
            double roll = kindRng.NextDouble();   // always drawn, so events do not shift later rolls
            bool cue = echoCuesLeft > 0 && Deck.LastWasEcho;
            bool recall = !cue && recallLeft > 0 && IsWeakWord(id);
            if (cue || recall) { view.Cue = true; view.Tag = cue ? "VỌNG" : "ĐÈN NHỚ"; view.Bind(item, config, puzzle, ""); if (recall) AddRecallGlow(view); }
            int kind = drifterOnly || cue || recall ? 0 : config.KindFor(Session.NextWave, roll / (kindBoost * (FinalWave ? GameConfig.FinalWaveKindBoost : 1f)));
            LearningItem shield = null;
            if (kind == 1)
            {
                onScreen.Add(id);
                string sid = Deck.Extra(onScreen, s => Units(items[s].SourceText) <= (Mode == LearningMode.JapaneseToVietnamese ? 4 : 8)   /* short shield words: quick to break */);
                if (sid != null && SetStage(view, items[sid], "KHIÊN", 7777)) shield = items[sid];
            }
            if (kind == 2) { view.Splitter = true; view.Tag = "TÁCH ĐÔI"; view.Bind(view.Item, config, view.Puzzle, ""); }
            float spawnY = SpawnLayout.SpawnY(Camera.main.orthographicSize, view.StackTop);
            float x = PickLane(view, spawnY);
            if (float.IsNaN(x)) { Destroy(view.gameObject); Deck.Requeue(id); PostponedSpawns++; Debug.Log($"G007_DEFER item={id} cycle={Deck.LastIssuedCycle} reason=no_lane requeued=true"); return; } // no lane fits: postpone, spec §4
            int wave = Session.NextWave;
            int meteorId = Session.Spawn(id);
            if (waveWaiting || Session.Spawned == 1) { waveWaiting = false; if (waveBanner != null) waveBanner.gameObject.SetActive(false); }
            view.Id = meteorId;
            view.SpawnOrder = meteorId;
            if (shield != null) { Session.SetShield(meteorId, shield.ItemId); AddShieldRing(view); }
            if (view.Splitter) Session.MarkSplitter(meteorId);
            if (cue) echoCuesLeft--;
            if (recall) { recallLeft--; Session.MarkAssisted(meteorId); }
            if (showerLive) { showerIds.Add(meteorId); showerSpawned++; }
            view.name = $"Meteor_{meteorId}_{id}";
            Debug.Log($"G007_SPAWN n={Session.Spawned} meteor={meteorId} item={id} cycle={Deck.LastIssuedCycle} wave={wave + 1} active={Active.Count + 1} kind={(shield != null ? "shielded" : view.Splitter ? "splitter" : "drifter")}{(shield != null ? " shield=" + shield.ItemId : "")}");
            view.transform.position = new Vector3(x, spawnY, 0f);
            StartCoroutine(FadeIn(view, 0.25f));
            view.FallSpeed = (spawnY - DefenseY - view.Radius) / config.FallSeconds(view.Item.SourceText, wave) * (float)(Pressure?.Factor ?? 1.0);
            view.SpawnedAt = Time.time;
            view.SpeedScale = BubbleActive ? BubbleScale : 1f;
            SetBubbleTint(view, BubbleActive);
            Active.Add(view);
            spawnTimer = config.SpawnInterval(wave) * spawnFactor * (FinalWave ? GameConfig.FinalWaveSpawnFactor : 1f) / (float)(Pressure?.Factor ?? 1.0);
            AfterSpawn();
            RefreshHud();
        }

        float PickLane(MeteorView view, float spawnY)
        {
            var cam = Camera.main;
            float halfW = cam.orthographicSize * cam.aspect;
            var lanes = new float[5];
            // Lanes are clamped per meteor so a long label never leaves the screen; overlap is then checked on these xs.
            for (int l = 0; l < lanes.Length; l++)
                lanes[l] = SpawnLayout.ClampX(Mathf.Lerp(-halfW + 2.4f, halfW - 2.4f, l / (float)(lanes.Length - 1)), halfW, view.LabelWidth);
            var occupants = new List<LaneOccupant>(Active.Count);
            foreach (var m in Active) occupants.Add(new LaneOccupant(m.transform.position.x, m.transform.position.y, m.LabelWidth));
            int lane = LaneChooser.Choose(lanes, view.LabelWidth, occupants, spawnY, () => Random.value);
            return lane < 0 ? float.NaN : lanes[lane];
        }

        void CheckBreaches()
        {
            // Spawn order makes concurrent breaches deterministic (spec §4).
            for (int i = 0; i < Active.Count && Session.State == SessionState.Playing; i++)
            {
                var m = Active[i];
                if (m.Pod)
                {
                    if (m.BossPart && boss != null && boss.Kind == BossKind.Leviathan) continue;
                    float edge = Camera.main.orthographicSize * Camera.main.aspect + 1.5f;
                    if ((m.DriftX >= 0f ? m.transform.position.x < edge : m.transform.position.x > -edge) || !Session.RegisterEscape(m.Id)) continue;
                    if (m.BossPart) { Session.RegisterBossMiss(m.Id); boss.PassMissed(); bossParts.Remove(m); UfoEscaped(m); }
                    Active.RemoveAt(i--);
                    drafts.Remove(m.Id);
                    if (m.Id == Target) { Target = -1; input.SetTextWithoutNotify(""); }
                    Destroy(m.gameObject);
                    if (m.BossPart) { AfterWardenPass(); RefreshHud(); continue; }
                    Toast("Tàu đã rời đi · không mất gì", new Color32(184, 201, 213, 255));
                    Debug.Log($"G010_EVENT escape pod={m.Id}");
                    RefreshHud();
                    continue;
                }
                if (m.BottomY > DefenseY) continue;
                int blocksBefore = Session.ShieldBlocks;
                int guardsBefore = Session.ComboGuards;
                if (!Session.RegisterBreach(m.Id)) continue;
                if (Session.ShieldBlocks > blocksBefore) BlockFlash(m.transform.position);
                if (Pressure != null) Pressure.Record(Session.ActiveSeconds, false, 0);
                Deck.Echo(m.Core.ItemId, config.EchoSpacing);
                OnBreachEvent(m);
                Active.RemoveAt(i--);
                drafts.Remove(m.Id);
                if (m.Id == Target) { Target = -1; input.SetTextWithoutNotify(""); }
                StartCoroutine(FadeOut(m, 0.25f));
                var w = m.Core;
                if (m.Fragment)
                {
                    StartJam(m.transform.position, "fragment");
                    Toast($"Mảnh “{w.Meaning}” lọt qua · NHIỄU {JamShots.JamSeconds:0.#} giây · đáp án: {w.SourceText}{(w.Reading != null ? $" ({w.Reading})" : "")}", new Color32(240, 200, 140, 255));
                }
                else
                {
                    StartCoroutine(FlashShield());
                    if (damageRoutine != null) StopCoroutine(damageRoutine);
                    damageRoutine = StartCoroutine(DamageFeedback());
                    if (breachClip) sfx.PlayOneShot(breachClip, 0.4f);
                    Toast($"“{w.Meaning}” chạm phòng tuyến · {(Session.ShieldBlocks > blocksBefore ? "Ô KHIÊN đã chặn" : "−1 HP")} · đáp án: {w.SourceText}{(w.Reading != null ? $" ({w.Reading})" : "")}", new Color32(240, 180, 106, 255));
                }
                if (guardsBefore > Session.ComboGuards) GuardSaved();
                Debug.Log($"G006_EVENT breach meteor={m.Id} item={w.ItemId} hp={Session.Hp} fragment={m.Fragment}");
                RefreshHud();
            }
            if (Session.IsOver) EndSession();
        }

        // ---------- targeting ----------

        List<TargetCandidate> Candidates()
        {
            var list = new List<TargetCandidate>(Active.Count + jamShots.Count);
            foreach (var m in Active) list.Add(new TargetCandidate(m.Id, m.SpawnOrder, m.BottomY - DefenseY));
            foreach (var shot in jamShots) list.Add(new TargetCandidate(JamShots.TargetId(shot.Id), JamShots.TargetId(shot.Id), shot.transform.position.y - DefenseY));
            return list;
        }

        void UpdateTarget()
        {
            bool typing = Target >= 0 && !string.IsNullOrEmpty(DraftOf(Target));
            int next = TargetSelector.Resolve(Target, Candidates(), config.Targeting, typing);
            if (next != Target)
            {
                if (Target >= 0 && Active.Exists(m => m.Id == Target)) drafts[Target] = input.text; // Auto switch keeps any draft
                SetTarget(next);
            }
        }

        void CycleTarget()
        {
            if (!TargetSelector.TabAllowed(config.Targeting)) return;
            if (View(Target) != null) drafts[Target] = input.text; // keep the partial answer on its own meteor
            SetTarget(TargetSelector.Cycle(Target, Candidates()));
        }

        void SetTarget(int id)
        {
            Target = id;
            foreach (var m in Active) m.SetSelected(m.Id == id);
            foreach (var shot in jamShots) shot.SetSelected(JamShots.TargetId(shot.Id) == id);
            input.SetTextWithoutNotify(View(id) != null && drafts.TryGetValue(id, out var d) ? d : "");
            input.caretPosition = input.text.Length;
            SetPlaceholder();
            RefreshTargetLine();
        }

        void OnTyped(string text)
        {
            if (choosing) { input.SetTextWithoutNotify(""); return; }
            bool first = string.IsNullOrEmpty(Target < 0 ? input.text.Substring(0, Mathf.Max(0, input.text.Length - 1)) : DraftOf(Target));
            if (JamShots.IsShot(Target)) { TypeShot(text); return; }
            if (Session != null && Session.State == SessionState.Playing && text.Length == 1 && first &&
                ImeGate.ShortcutAllowed(Composition) && KillJamShot(text[0])) return;
            if (Target < 0) { if (text.Length > 0) input.SetTextWithoutNotify(""); return; } // Manual with no target: nothing to type into
            drafts[Target] = text;
            var m = View(Target);
            if (m == null) return;
            m.SetDraft(text);
            RefreshTargetLine();
            if (!ImeGate.ShortcutAllowed(Composition)) { pendingEval = true; pendingJamCandidate = first; return; } // unfinished IME text deals no damage
            Evaluate(m, text);
        }

        MeteorView View(int id) => JamShots.IsShot(id) ? null : Active.Find(m => m.Id == id);

        JamShotView Shot(int id) => jamShots.Find(s => JamShots.TargetId(s.Id) == id);

        void TypeShot(string text)
        {
            if (Session?.State != SessionState.Playing) return;
            if (!ImeGate.ShortcutAllowed(Composition)) { pendingEval = true; pendingJamCandidate = true; return; }
            var shot = Shot(Target);
            if (shot == null) { input.SetTextWithoutNotify(""); return; }
            if (text.Length == 1 && char.ToLowerInvariant(text[0]) == shot.Character) KillJamShot(shot);
            else { shot.FlashWrong(); input.SetTextWithoutNotify(""); }
        }

        void RefreshTargetLine()
        {
            if (modeText == null || config == null) return;
            var m = View(Target);
            var shot = Shot(Target);
            int typed = m == null ? 0 : Units(DraftOf(m.Id));
            int total = m == null ? 0 : m.Puzzle != null ? m.Puzzle.HiddenCount : Units(m.Item.SourceText);
            modeText.text = JamShots.TargetLine(m != null ? config.ClueFor(m.Item) : null, typed, total,
                shot != null ? shot.Character : '\0', config.Answer == AnswerMode.FillInTheBlank,
                Mode == LearningMode.JapaneseToVietnamese, Session == null || Session.WavesStarted <= 1, JamActive);
        }

        // ---------- answers ----------

        /// <summary>
        /// G-007-R2 (D-044): each newly confirmed answer unit fires a laser at this meteor and advances its damage;
        /// a wrong unit flashes without damage; the last correct unit destroys it without Enter, after the
        /// full-answer validator agrees.
        /// </summary>
        void Evaluate(MeteorView m, string text)
        {
            if (Session.State != SessionState.Playing || m.Combat == null) return;
            if (CoreLocked(m)) return;
            var step = m.Combat.Update(text);
            if (step.NewHits > 0)
            {
                Session.RegisterHits(m.Id, step.NewHits);
                for (int i = 0; i < Mathf.Min(step.NewHits, MaxLasersPerInput); i++) FireLaser(m, i * 0.12f);
                m.SetProgress(m.Combat.Fraction);
                m.Shake();
                Debug.Log($"G007_COMBAT hit meteor={m.Id} hits={m.Combat.Hits}/{m.Combat.Required}");
            }
            if (step.Error)
            {
                m.FlashWrong(0.35f);
                m.Shake(0.12f);
                Session.RegisterTypo(m.Id);
                if (hitClip) sfx.PlayOneShot(hitClip, 0.15f);
                Debug.Log($"G007_COMBAT miss meteor={m.Id}");
            }
            if (step.Complete && Accepts(m, text)) Resolve(m);
        }

        bool Accepts(MeteorView m, string text) =>
            m.Puzzle != null ? m.Puzzle.Matches(text, m.Item.SourceText, Mode) : AnswerChecker.Matches(text, m.Item.SourceText, Mode);

        /// <summary>The single place a meteor is destroyed by an answer: score once, effects, speech, retarget.</summary>
        bool Resolve(MeteorView m)
        {
            if (Session.IsShielded(m.Id)) return BreakShield(m);
            if (!Session.ResolveCorrect(m.Id)) return false;
            completedThisFrame = true;
            if (!m.Pod && !m.BossPart)
            {
                double seconds = Mathf.Max(0f, Time.time - m.SpawnedAt);
                responseSeconds.Add(seconds);
                if (Pressure != null) Pressure.Record(Session.ActiveSeconds, true, seconds);
            }
            Active.Remove(m);
            drafts.Remove(m.Id);
            if (Target == m.Id) { Target = -1; input.SetTextWithoutNotify(""); }
            if (m.Splitter) SpawnFragments(m);   // before Destroyed, which stops the parent
            if (!m.Pod) Remember(true);
            if (showerIds.Remove(m.Id)) showerCleared++;
            if (SparkActive) ChainSparkFrom(m);
            StartCoroutine(Destroyed(m, Session.LastPoints));
            PlaySpeech(m.Item);
            Toast(Session.Combo > 1 ? $"CHÍNH XÁC · +{Session.LastPoints} · COMBO ×{Session.Combo}" : $"CHÍNH XÁC · +{Session.LastPoints}", new Color32(131, 226, 177, 255));
            if (m.BossPart) BossAnswered(m);
            else if (m.Pod) PodReward(m);
            Debug.Log($"G006_EVENT correct meteor={m.Id} item={m.Item.ItemId} score={Session.Score} points={Session.LastPoints} combo={Session.Combo} t={Time.realtimeSinceStartup:F2}");
            RefreshHud();
            if (Session.IsOver) EndSession();
            else UpdateTarget();
            return true;
        }

        // ---------- R-004 S5 bosses (D-081) ----------

        public static BossKind? ForceBoss;
        BossFight boss;
        MeteorView bossBody;
        readonly List<MeteorView> bossParts = new List<MeteorView>();
        readonly List<JamShotView> jamShots = new List<JamShotView>();
        int nextJamId, jamShotsFired, jamShotsKilled, jams;
        float nextJamFire, jamUntil, nextGlitch;
        bool jamHud;
        [SerializeField] Sprite vignetteSprite;
        Image[] scanlines;
        Image finalVignette;
        public bool FinalWave { get; private set; }
        int wardenShots;
        Image jamOverlay;
        public IReadOnlyList<JamShotView> JamShotsOnScreen => jamShots;
        public bool JamActive => Time.time < jamUntil;
        bool wardenStarted, leviathanStarted, forcedBossStarted;
        float nextBossPass;
        public BossFight Boss => boss;
        public bool BossActive => boss != null && boss.Phase != BossPhase.Defeated;
        public MeteorView BossBody => bossBody;
        public IReadOnlyList<MeteorView> BossParts => bossParts;

        /// <summary>Starts a boss immediately; used at its scheduled boundary and by PlayMode tests.</summary>
        public void StartBoss(BossKind kind)
        {
            if (Session == null || Session.State != SessionState.Playing || BossActive) return;
            if (kind == BossKind.Leviathan) StopFinalWave();
            boss = new BossFight(kind);
            bossParts.Clear();
            nextJamFire = Time.time + JamShots.NextFireDelay(config.Difficulty, slowVocabulary);
            if (kind == BossKind.CometWarden)
            {
                wardenStarted = true;
                nextBossPass = Time.time;
                SpawnWardenPass();
                Banner("UFO CANH GÁC 1/4", "4 lượt băng qua · gõ đủ cả 4", "FF6B9B", 1.5f);
            }
            else
            {
                leviathanStarted = true;
                Session.HoldVictory = true;
                BuildBossBody();
                if (bossBody == null) return;
                for (int i = 0; i < 3; i++)
                {
                    var node = SpawnBossPart($"GIÁP {i + 1}/3", new Vector2((i - 1) * 3f, i == 1 ? -2.2f : 0.3f));
                    if (node == null) boss.NodeKilled();
                    else
                    {
                        if (escortSprites != null && i < escortSprites.Length) Dress(node, escortSprites[i], 1.1f, Color.white);
                        StartCoroutine(FadeIn(node, 0.2f));
                    }
                }
                Banner("TÀU MẸ LEXICON", "phá giáp", "FF6B9B", 1.5f);
                if (boss.Phase == BossPhase.Core) StartBossCore();
            }
            Debug.Log($"G010_BOSS start kind={kind}");
            RefreshHud();
        }

        void Dress(MeteorView m, Sprite art, float size, Color tint)
        {
            if (art == null) return;
            m.Sprite.sprite = art;
            var bounds = art.bounds.size;
            m.SpriteRoot.localScale = Vector3.one * (size / Mathf.Max(bounds.x, bounds.y));
            m.SpriteRoot.localRotation = Quaternion.identity;
            m.Spin = 0f;
            m.Sprite.color = m.BaseTint = tint;
            if (m.Aura != null) m.Aura.enabled = false;
        }

        MeteorView SpawnBossPart(string tag, Vector2 offset)
        {
            string word = Deck.Extra(OnScreen());
            if (word == null) return null;
            var item = items[word];
            var puzzle = config.Answer == AnswerMode.FillInTheBlank ? BlankPuzzle.Create(item.SourceText, config.HiddenRatio, seed * 31 + Session.Spawned + 1200 + bossParts.Count) : null;
            if (config.Answer == AnswerMode.FillInTheBlank && puzzle == null) return null;
            var m = CreateView(item, puzzle);
            int id = Session.SpawnPod(word);
            if (id < 0) { Destroy(m.gameObject); return null; }
            m.Id = id; m.SpawnOrder = id; m.Pod = true; m.BossPart = true;
            m.Tag = tag; m.Bind(item, config, puzzle, "");
            m.name = $"BossPart_{id}_{word}";
            m.FallSpeed = 0f; m.DriftX = 0f;
            m.SpeedScale = BubbleActive ? BubbleScale : 1f;
            m.transform.position = bossBody != null ? bossBody.transform.position + (Vector3)offset : Vector3.zero;
            if (bossBody != null) m.transform.SetParent(bossBody.transform, true);
            Active.Add(m); bossParts.Add(m);
            return m;
        }

        void SpawnWardenPass()
        {
            if (boss == null || boss.Phase != BossPhase.Passes) return;
            int pass = 5 - boss.PassesLeft;
            var m = SpawnBossPart($"UFO CANH GÁC {pass}/4", Vector2.zero);
            if (m == null) { boss.PassMissed(); AfterWardenPass(); return; }
            if (pass > 1) Banner($"UFO CANH GÁC {pass}/4", "gõ tên để chặn", "FF6B9B", 1f);
            float halfW = Camera.main.orthographicSize * Camera.main.aspect;
            bool right = pass % 2 == 1;
            m.transform.position = new Vector3(right ? -halfW - 1f : halfW + 1f, 0.6f, 0f);
            m.DriftX = (right ? 1f : -1f) * (2f * halfW + 2.5f) / (boss.NextPassSeconds(slowVocabulary ? 7.8f : 6f) * (Mode == LearningMode.JapaneseToVietnamese ? GameConfig.JapaneseBossFactor : 1f));
            wardenShots = 0;
            Dress(m, wardenSprite, 1.5f, Color.white);
            StartCoroutine(FadeIn(m, 0.2f));
            RefreshHud();
        }

        void AfterWardenPass()
        {
            if (boss.Phase == BossPhase.Defeated)
            {
                ClearJamShots();
                if (boss.Won) { Session.AddBonus(Mathf.RoundToInt(400f * config.ScoreMultiplier)); Grant(RollPowerUp()); }
                Session.CountBoss();
                Banner("UFO CANH GÁC", boss.Won ? "đã đánh bại · thưởng sức mạnh" : "đã rời quỹ đạo", "FF6B9B", 1.5f);
                Debug.Log($"G010_BOSS end kind=CometWarden won={boss.Won}");
                spawnTimer = 1f;
            }
            else nextBossPass = Time.time + 0.6f;
        }

        void BuildBossBody()
        {
            LearningItem item = null;
            foreach (var value in items.Values) { item = value; break; }
            if (item == null) { Session.ReleaseVictory(); boss = null; return; }
            bossBody = CreateView(item, null);
            bossBody.name = "LeviathanBody";
            bossBody.Combat = null;
            foreach (var sr in bossBody.GetComponentsInChildren<SpriteRenderer>()) if (sr != bossBody.Sprite && sr != bossBody.Aura) sr.enabled = false;
            foreach (var label in bossBody.GetComponentsInChildren<TextMeshPro>()) label.enabled = false;
            Dress(bossBody, mothershipSprite, 2.8f, Color.white);
            bossBody.Radius = mothershipSprite != null ? 1.4f * mothershipSprite.bounds.size.y / Mathf.Max(mothershipSprite.bounds.size.x, mothershipSprite.bounds.size.y) : 1.4f;
            if (mothershipSprite == null) bossBody.SpriteRoot.localScale = Vector3.one * (2.8f / Mathf.Max(bossBody.Sprite.sprite.bounds.size.x, bossBody.Sprite.sprite.bounds.size.y));
            float y = Camera.main.orthographicSize - 3.4f;   // low enough that the node labels clear the HUD
            bossBody.transform.position = new Vector3(0f, y, 0f);
            bossBody.FallSpeed = (y - DefenseY - bossBody.Radius) / (config.BossSeconds * (Mode == LearningMode.JapaneseToVietnamese ? GameConfig.JapaneseBossFactor : 1f));
            bossBody.SpeedScale = BubbleActive ? BubbleScale : 1f;
        }

        void StartBossCore()
        {
            Banner("TÀU MẸ LEXICON", "lõi mở", "FF6B9B", 1.2f);
            Debug.Log("G010_BOSS phase=Core");
            SpawnNextCoreWord();
        }

        void SpawnNextCoreWord()
        {
            if (boss.Phase != BossPhase.Core && boss.Phase != BossPhase.Support) return;
            string tag = boss.Phase == BossPhase.Support ? "LÕI CUỐI" : $"LÕI {4 - boss.CoreWordsLeft}/3";
            var core = SpawnBossPart(tag, Vector2.zero);
            if (core != null)
            {
                Dress(core, glowSprite, 1.3f, new Color32(255, 107, 155, 255));
                if (glowSprite != null && glowMaterial != null) core.Sprite.sharedMaterial = glowMaterial;
                StartCoroutine(FadeIn(core, 0.2f));
                return;
            }
            // A pack with no suitable extra word cannot hold the run hostage.
            if (boss.Phase == BossPhase.Core)
            {
                boss.CoreWordAnswered();
                if (boss.Phase == BossPhase.Support) StartSupport(); else SpawnNextCoreWord();
            }
            else FinishLeviathan(false);
        }

        void StartSupport()
        {
            Banner("TÀU MẸ LEXICON", "tàu hộ tống", "FF6B9B", 1.2f);
            Debug.Log("G010_BOSS phase=Support");
            for (int i = 0; i < 2; i++)
            {
                string word = Deck.Extra(OnScreen());
                if (word == null) continue;
                var item = items[word];
                var puzzle = config.Answer == AnswerMode.FillInTheBlank ? BlankPuzzle.Create(item.SourceText, config.HiddenRatio, seed * 31 + Session.Spawned + 1400 + i) : null;
                if (config.Answer == AnswerMode.FillInTheBlank && puzzle == null) continue;
                var m = CreateView(item, puzzle);
                int id = Session.SpawnFragment(word);
                if (id < 0) { Destroy(m.gameObject); continue; }
                m.Id = id; m.SpawnOrder = id; m.Fragment = true; m.Tag = "HỘ TỐNG";
                m.Bind(item, config, puzzle, "");
                Sprite escort = escortSprites != null && escortSprites.Length > 0 ? escortSprites[i % escortSprites.Length] : null;
                if (escort != null) Dress(m, escort, 1f, Color.white);
                else m.SpriteRoot.localScale *= 0.6f;
                m.Radius *= 0.6f;
                m.transform.position = bossBody.transform.position + new Vector3(i == 0 ? -3.2f : 3.2f, -1.4f, 0f);   // clear of the final core label
                m.FallSpeed = (Camera.main.orthographicSize - DefenseY) / config.FallSeconds(item.SourceText, Session.NextWave) * GameConfig.FragmentSpeedFactor;
                m.SpeedScale = BubbleActive ? BubbleScale : 1f;
                m.SpawnedAt = Time.time;
                Active.Add(m); StartCoroutine(FadeIn(m, 0.2f));
            }
            SpawnNextCoreWord();
        }

        void BossAnswered(MeteorView m)
        {
            bossParts.Remove(m);
            if (boss.Kind == BossKind.CometWarden) { boss.PassAnswered(); AfterWardenPass(); return; }
            if (boss.Phase == BossPhase.Nodes)
            {
                boss.NodeKilled();
                if (boss.Phase == BossPhase.Core) StartBossCore();
            }
            else if (boss.Phase == BossPhase.Core)
            {
                boss.CoreWordAnswered();
                if (boss.Phase == BossPhase.Support) StartSupport(); else SpawnNextCoreWord();
            }
            else if (boss.Phase == BossPhase.Support) { boss.FinalWordAnswered(); FinishLeviathan(true); }
        }

        void FinishLeviathan(bool won)
        {
            ClearJamShots();
            if (won) { Session.AddBonus(Mathf.RoundToInt(1000f * config.ScoreMultiplier)); Session.CountBoss(); }
            if (bossBody != null) { StartCoroutine(Destroyed(bossBody, won ? Mathf.RoundToInt(1000f * config.ScoreMultiplier) : 0)); bossBody = null; }
            Banner("TÀU MẸ LEXICON", won ? "đã bị đánh bại" : "không còn từ phù hợp", "FF6B9B", 2f);
            Debug.Log($"G010_BOSS end kind=Leviathan won={won}");
            boss = won ? boss : null;
            Session.ReleaseVictory();
        }

        bool IsBossCore(MeteorView m) => m.BossPart && boss != null && boss.Kind == BossKind.Leviathan && (boss.Phase == BossPhase.Core || boss.Phase == BossPhase.Support) && m.Tag.StartsWith("LÕI");
        bool CoreLocked(MeteorView m) => IsBossCore(m) && !boss.CoreOpen(Time.time);

        void FireJamShot(Vector3 from)
        {
            if (noJam || !config.Bosses || jamShots.Count >= JamShots.MaxOnScreen || (jamOrbSprite == null && laserSprite == null)) return;
            var occupied = new HashSet<char>();
            foreach (var shot in jamShots) occupied.Add(shot.Character);
            var initials = new HashSet<char>();
            foreach (var m in Active) if (!string.IsNullOrEmpty(m.Item?.SourceText)) initials.Add(char.ToLowerInvariant(m.Item.SourceText[0]));
            char c = JamShots.PickChar(seed + nextJamId * 17, Mode == LearningMode.JapaneseToVietnamese, occupied, initials);
            if (c == '\0') return;
            var root = new GameObject($"JamShot_{++nextJamId}_{c}");
            root.transform.SetParent(transform, false);
            root.transform.position = from + Vector3.down * 1.1f;   // below the firing node's answer box
            var shotView = root.AddComponent<JamShotView>();
            shotView.Character = c; shotView.Id = nextJamId;
            shotView.Speed = (root.transform.position.y - DefenseY) / JamShots.TravelSeconds(config.Difficulty, slowVocabulary);
            shotView.SpeedScale = BubbleActive ? BubbleScale : 1f;
            var orbArt = jamOrbSprite != null ? jamOrbSprite : laserSprite;
            var orb = NewSprite("JamOrb", root.transform, orbArt, 18);
            orb.color = new Color32(255, 79, 216, 255);
            orb.transform.localScale = Vector3.one / Mathf.Max(orbArt.bounds.size.x, orbArt.bounds.size.y);
            shotView.Orb = orb;
            if (glowSprite != null)
            {
                var glow = NewSprite("JamGlow", root.transform, glowSprite, 17);
                glow.color = new Color(1f, 0.31f, 0.85f, 0.5f);
                glow.transform.localScale = Vector3.one * (1.4f / glowSprite.bounds.size.x);
                shotView.Glow = glow; shotView.GlowBase = 1.4f / glowSprite.bounds.size.x;
                var disc = NewSprite("JamDisc", root.transform, glowSprite, 19);
                disc.color = new Color(0.02f, 0.01f, 0.08f, 0.9f);
                disc.transform.localScale = Vector3.one * (0.55f / glowSprite.bounds.size.x);
                for (int i = 1; i <= 3; i++)
                {
                    var dot = NewSprite("JamTrail", root.transform, glowSprite, 16);
                    dot.transform.localPosition = Vector3.up * (0.5f + i * 0.22f);
                    dot.transform.localScale = Vector3.one * ((0.4f - i * 0.07f) / glowSprite.bounds.size.x);
                    dot.color = new Color(1f, 0.31f, 0.85f, 0.35f - i * 0.08f);
                }
            }
            if (jamSparkSprite != null)
            {
                shotView.Spark = NewSprite("JamSpark", root.transform, jamSparkSprite, 20);
                shotView.Spark.transform.localScale = Vector3.one * (1.1f / jamSparkSprite.bounds.size.x);
            }
            if (reticleSprite != null)
            {
                shotView.Reticle = NewSprite("JamReticle", root.transform, reticleSprite, 21);
                shotView.Reticle.transform.localScale = Vector3.one * (1.5f / reticleSprite.bounds.size.x);
                shotView.Reticle.color = new Color32(255, 79, 216, 255);
                shotView.Reticle.enabled = false;
            }
            var label = NewText("JamChar", c.ToString(), 6f, Color.white, 22);
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            if (!MotionSettings.Reduced) StartCoroutine(Flash(from, 1.5f, new Color32(255, 79, 216, 255), 0.15f));
            if (jamFireClip) sfx.PlayOneShot(jamFireClip, 0.35f);
            jamShots.Add(shotView);
            jamShotsFired++;
        }

        bool KillJamShot(char c)
        {
            JamShotView best = null;
            foreach (var shot in jamShots)
                if (shot.Character == char.ToLowerInvariant(c) && (best == null || shot.transform.position.y < best.transform.position.y)) best = shot;
            if (best == null) return false;
            return KillJamShot(best);
        }

        bool KillJamShot(JamShotView best)
        {
            jamShots.Remove(best);
            if (hitClip) sfx.PlayOneShot(hitClip, 0.2f);
            if (!MotionSettings.Reduced) { burst.transform.position = best.transform.position; burst.Emit(new ParticleSystem.EmitParams { startColor = new Color32(255, 79, 216, 255) }, 20); StartCoroutine(Flash(best.transform.position, 1.3f, new Color32(255, 79, 216, 255), 0.2f)); }
            Session.AddBonus(Mathf.RoundToInt(10f * config.ScoreMultiplier));
            jamShotsKilled++;
            Debug.Log($"G011_JAM kill char={best.Character} shot={best.Id}");
            Destroy(best.gameObject);
            if (JamShots.TargetId(best.Id) == Target) SetTarget(-1);
            else if (View(Target) != null) { drafts[Target] = ""; View(Target).SetDraft(""); input.SetTextWithoutNotify(""); }
            else input.SetTextWithoutNotify("");
            UpdateTarget();
            RefreshHud();
            return true;
        }

        /// <summary>Owner (2026-12-01): letting the UFO through must hurt. The pass already counts as a missed word and drops a combo tier; it also jams and flashes, no HP.</summary>
        void UfoEscaped(MeteorView m)
        {
            StartJam(new Vector3(Mathf.Clamp(m.transform.position.x, -6f, 6f), DefenseY, 0f), "ufo");
            if (damageRoutine != null) StopCoroutine(damageRoutine);
            damageRoutine = StartCoroutine(DamageFeedback());
            if (breachClip) sfx.PlayOneShot(breachClip, 0.4f);
            Toast($"UFO THOÁT · NHIỄU {JamShots.JamSeconds:0.#} giây · mất bậc combo · đáp án: {m.Item.SourceText}", new Color32(255, 107, 155, 255));
            Debug.Log($"G010_BOSS escape pass ufo={m.Id}");
        }

        void StartJam(Vector3 at, string source)
        {
            jamUntil = Time.time + JamShots.JamSeconds;
            jams++;
            Debug.Log($"G011_JAM hit source={source}");
            if (jamClip) sfx.PlayOneShot(jamClip, 0.5f);
            if (!MotionSettings.Reduced && GameSettings.FlashScale > 0f)
            {
                if (jamSparkSprite != null) StartCoroutine(JamImpact(at, jamSparkSprite, 1.6f));
                if (jamBoltSprite != null)
                    for (int i = 0; i < Mathf.Min(3, Active.Count); i++)
                        StartCoroutine(JamImpact(Active[Random.Range(0, Active.Count)].transform.position, jamBoltSprite, 2f));
                StartCoroutine(JamShake());
            }
        }

        IEnumerator JamImpact(Vector3 at, Sprite sprite, float size)
        {
            var r = NewSprite("JamImpact", transform, sprite, 35);
            r.transform.position = at;
            r.transform.localScale = Vector3.one * (size / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            for (float t = 0; t < 0.25f; t += Time.deltaTime)
            {
                r.color = new Color(1f, 0.31f, 0.85f, (1f - t / 0.25f) * GameSettings.FlashScale);
                yield return null;
            }
            Destroy(r.gameObject);
        }

        IEnumerator JamShake()
        {
            var cam = Camera.main;
            if (cam == null) yield break;
            var home = cam.transform.position;
            for (float t = 0; t < 0.15f; t += Time.deltaTime)
            {
                cam.transform.position = home + (Vector3)(Random.insideUnitCircle * 0.04f * GameSettings.FlashScale);
                yield return null;
            }
            cam.transform.position = home;
        }

        void UpdateJamShots()
        {
            float scale = BubbleActive ? BubbleScale : 1f;
            for (int i = jamShots.Count - 1; i >= 0; i--)
            {
                var shot = jamShots[i];
                shot.SpeedScale = scale;
                if (shot.transform.position.y > DefenseY) continue;
                jamShots.RemoveAt(i);
                if (Target == JamShots.TargetId(shot.Id)) { Target = -1; input.SetTextWithoutNotify(""); UpdateTarget(); }
                StartJam(shot.transform.position, "shot");
                Destroy(shot.gameObject);
                Toast($"NHIỄU TÍN HIỆU · {JamShots.JamSeconds:0.#} giây", new Color32(255, 79, 216, 255));
            }
            bool active = JamActive;
            foreach (var m in Active) m.SetJammed(active);
            if (active && Time.time >= nextGlitch && !MotionSettings.Reduced && GameSettings.FlashScale > 0f)
            {
                nextGlitch = Time.time + 0.12f;
                foreach (var m in Active) m.GlitchClue();
                if (scanlines != null) foreach (var bar in scanlines) bar.rectTransform.anchoredPosition = new Vector2(0, Random.Range(-350f, 350f));
            }
            if (jamOverlay == null && active)
            {
                var canvas = input.GetComponentInParent<Canvas>().rootCanvas;
                var go = new GameObject("JamOverlay", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(canvas.transform, false);
                rt.SetAsFirstSibling();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                jamOverlay = go.GetComponent<Image>();
                jamOverlay.raycastTarget = false;
                scanlines = new Image[3];
                for (int j = 0; j < scanlines.Length; j++)
                {
                    var line = new GameObject("JamScanline", typeof(RectTransform), typeof(Image));
                    line.transform.SetParent(rt, false);
                    var lr = (RectTransform)line.transform;
                    lr.anchorMin = new Vector2(0, 0.5f); lr.anchorMax = new Vector2(1, 0.5f);
                    lr.sizeDelta = new Vector2(0, 2);
                    scanlines[j] = line.GetComponent<Image>(); scanlines[j].raycastTarget = false;
                    scanlines[j].color = new Color(1f, 0.31f, 0.85f, 0.2f);
                }
            }
            if (jamOverlay != null)
            {
                jamOverlay.enabled = active;
                jamOverlay.color = new Color(0.55f, 0.08f, 0.5f, MotionSettings.Reduced || GameSettings.FlashScale == 0f ? 0.08f : Random.Range(0.04f, 0.12f) * GameSettings.FlashScale);
                foreach (var bar in scanlines) bar.enabled = active && !MotionSettings.Reduced && GameSettings.FlashScale > 0f;
            }
        }

        void ClearJamShots()
        {
            foreach (var shot in jamShots) if (shot != null) Destroy(shot.gameObject);
            jamShots.Clear();
            jamUntil = 0f;
            foreach (var m in Active) m.SetJammed(false);
            if (jamOverlay != null) jamOverlay.enabled = false;
            if (scanlines != null) foreach (var bar in scanlines) bar.enabled = false;
        }

        void UpdateBoss()
        {
            if (config.Bosses && !leviathanStarted && !BossActive && Session.Spawned >= Session.SessionSpawns && Session.ActiveCount == 0) StartBoss(BossKind.Leviathan);
            if (!BossActive) return;
            if (boss.Kind == BossKind.CometWarden)
            {
                if (wardenShots < 2 && bossParts.Count > 0)
                {
                    float third = Camera.main.orthographicSize * Camera.main.aspect / 3f;
                    float crossing = bossParts[0].DriftX > 0f ? (wardenShots == 0 ? -third : third) : (wardenShots == 0 ? third : -third);
                    if (bossParts[0].DriftX > 0f ? bossParts[0].transform.position.x >= crossing : bossParts[0].transform.position.x <= crossing)
                    { wardenShots++; FireJamShot(bossParts[0].transform.position); }
                }
                if (bossParts.Count == 0 && Time.time >= nextBossPass) SpawnWardenPass();
                return;
            }
            if (bossBody == null) return;
            if (Time.time >= nextJamFire)
            {
                var nodes = bossParts.FindAll(p => p != null && p.Tag.StartsWith("GIÁP"));
                FireJamShot(nodes.Count > 0 ? nodes[Random.Range(0, nodes.Count)].transform.position : bossBody.transform.position);
                nextJamFire = Time.time + JamShots.NextFireDelay(config.Difficulty, slowVocabulary);
            }
            bossBody.SpeedScale = BubbleActive ? BubbleScale : 1f;
            foreach (var part in bossParts)
            {
                if (part == null) continue;
                if (part.Tag == "LÕI ĐÓNG" && boss.CoreOpen(Time.time)) { part.Tag = boss.Phase == BossPhase.Support ? "LÕI CUỐI" : $"LÕI {4 - boss.CoreWordsLeft}/3"; part.Bind(part.Item, config, part.Puzzle, ""); }
                if (glowSprite != null && part.Sprite.sprite == glowSprite && part.Tag.StartsWith("LÕI"))
                {
                    part.Sprite.color = part.BaseTint = part.Tag == "LÕI ĐÓNG" ? Color.gray : new Color32(255, 107, 155, 255);
                    float pulse = MotionSettings.Reduced ? 1f : 1f + 0.06f * Mathf.Sin(Time.time * 3f);
                    part.SpriteRoot.localScale = Vector3.one * (1.3f * pulse / Mathf.Max(glowSprite.bounds.size.x, glowSprite.bounds.size.y));
                }
            }
            if (bossBody.BottomY > DefenseY) return;
            int blocks = Session.ShieldBlocks;
            bool hurt = Session.BossHit();
            StartCoroutine(FlashShield());
            if (Session.ShieldBlocks > blocks) BlockFlash(bossBody.transform.position);
            if (damageRoutine != null) StopCoroutine(damageRoutine);
            damageRoutine = StartCoroutine(DamageFeedback());
            if (breachClip) sfx.PlayOneShot(breachClip, 0.4f);
            bossBody.transform.position += Vector3.up * 2.5f;
            Toast(Session.ShieldBlocks > blocks ? "Ô KHIÊN đã chặn Leviathan" : "LEVIATHAN chạm phòng tuyến · −1 HP", new Color32(240, 180, 106, 255));
            Debug.Log($"G010_BOSS hit hp={Session.Hp} hurt={hurt}");
            RefreshHud();
        }

        // ---------- R-004 S3 run events (D-079) ----------

        /// <summary>Tests and dev runs: force this wave event at every wave from the second (null = director decides).</summary>
        public static RunEvent? ForceWaveEvent;
        EventDirector director;
        RunEvent waveEvent = RunEvent.None, activeEvent = RunEvent.None;
        float eventStart, eventUntil, spawnFactor = 1f, kindBoost = 1f, choiceLeft;
        /// <summary>Owner request: the game runs at this fraction of its speed while the Eclipse choice is open; the 6 s countdown is real time.</summary>
        public const float EclipseSlow = 0.25f, EclipseChoiceSeconds = 6f;
        int capOverride = -1, missesThisWave, echoCuesLeft, showerSpawned, showerCleared;
        bool drifterOnly, showerLive, choosing;
        GameObject choiceOverlay;
        CanvasGroup choiceCanvas;
        readonly Image[] choiceBorders = new Image[2];
        readonly Button[] choiceButtons = new Button[2];
        Image choiceBar;
        TMP_Text choiceCountdown;
        Coroutine choiceRoutine;
        public bool ChoiceOverlayVisible => choiceOverlay != null && choiceOverlay.activeSelf;
        public Button SafeChoiceButton => choiceButtons[0];
        public Button DarkChoiceButton => choiceButtons[1];
        readonly HashSet<int> showerIds = new HashSet<int>();
        readonly Queue<bool> recent = new Queue<bool>();
        Coroutine bannerRoutine, waveFade;
        public EventDirector Director => director;
        public RunEvent ActiveEvent => activeEvent;
        public bool Choosing => choosing;
        public float BannerAlpha => waveBanner != null && waveBanner.gameObject.activeSelf ? waveBanner.alpha : 0f;
        public string BannerText => waveBanner != null ? waveBanner.text : "";
        public int EchoCuesLeft => echoCuesLeft;
        int MaxNow => (capOverride > 0 ? capOverride : config.MaxConcurrent) + (FinalWave ? GameConfig.FinalWaveCapBonus : 0);

        static string EventName(RunEvent e)
        {
            switch (e)
            {
                case RunEvent.QuietOrbit: return "QUỸ ĐẠO TĨNH";
                case RunEvent.MemoryEcho: return "VỌNG KÝ ỨC";
                case RunEvent.MeteorShower: return "MƯA SAO BĂNG";
                case RunEvent.RescueBeacon: return "TÍN HIỆU CỨU HỘ";
                case RunEvent.SupplyCache: return "TIẾP TẾ";
                case RunEvent.Eclipse: return "NHẬT THỰC";
                default: return "";
            }
        }

        void Remember(bool ok)
        {
            recent.Enqueue(ok);
            while (recent.Count > EventDirector.RecentWindow) recent.Dequeue();
        }

        void Banner(string title, string sub, string hex, float seconds)
        {
            if (waveBanner == null) return;
            waveBanner.text = $"<color=#{hex}>{title}</color>" + (string.IsNullOrEmpty(sub) ? "" : $"\n<size=45%>{sub}</size>");
            waveBanner.gameObject.SetActive(true);
            waveBanner.alpha = 1f;
            if (waveFade != null) { StopCoroutine(waveFade); waveFade = null; }   // an event banner replaces the wave banner's fade
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = seconds > 0f ? StartCoroutine(BannerLife(seconds)) : null;
        }

        IEnumerator BannerLife(float seconds)
        {
            if (!MotionSettings.Reduced) for (float t = 0; t < 0.2f; t += Time.unscaledDeltaTime) { waveBanner.alpha = t / 0.2f; yield return null; }
            waveBanner.alpha = 1f;
            yield return new WaitForSecondsRealtime(seconds);
            if (!MotionSettings.Reduced) for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { waveBanner.alpha = 1f - t / 0.25f; yield return null; }
            waveBanner.gameObject.SetActive(false);
            bannerRoutine = null;
        }

        /// <summary>Called once when a wave boundary is reached: clears the last wave's modifiers and plans the next wave's event.</summary>
        void OnWaveBoundary()
        {
            int w = Session.NextWave;
            bool wardenBoundary = config.Bosses && !wardenStarted && Session.WaveCount >= 3 && w == 2;
            if (config.Bosses && !BossActive && (wardenBoundary || ForceBoss.HasValue && !forcedBossStarted))
            {
                if (ForceBoss.HasValue && !forcedBossStarted) { forcedBossStarted = true; StartBoss(ForceBoss.Value); }
                else StartBoss(BossKind.CometWarden);
            }
            if (director == null) return;
            if (activeEvent == RunEvent.MeteorShower) EndShower();
            Session.ScoreFactor = 1.0; kindBoost = 1f;
            missesThisWave = 0;
            waveEvent = ForceWaveEvent.HasValue && w > 0 && (ForceWaveEvent.Value != RunEvent.Eclipse || !(wardenBoundary || BossActive)) ? ForceWaveEvent.Value : director.PlanWave(w, wardenBoundary || BossActive);
            Debug.Log($"G010_EVENT plan wave={w + 1} event={waveEvent}");
            if (waveEvent == RunEvent.Eclipse)
            {
                waveEvent = RunEvent.None;
                choosing = true;
                input.SetTextWithoutNotify("");
                choiceLeft = EclipseChoiceSeconds;
                Time.timeScale = DevTimeScale * EclipseSlow;
                choiceOverlay.SetActive(true);
                choiceCanvas.alpha = 1f;
                Banner("NHẬT THỰC", "Chọn quỹ đạo cho đợt tới\n<color=#83E2B1><b>1</b> · An toàn</color> — nhịp thường, điểm ×1\n<color=#C9A0FF><b>2</b> · Vùng tối</color> — từ hay sai quay lại, thiên thạch khó, điểm ×1.5\n<size=36%><color=#B8C9D5>Tự chọn An toàn sau 6 giây</color></size>", "FFC46B", 0f);
                waveBanner.gameObject.SetActive(false);   // the choice cards carry the prompt now
                Debug.Log("G010_EVENT start=Eclipse");
            }
        }

        /// <summary>Eclipse choice: Dark Side brings back every weak word of this run, doubles the special meteors and scores ×1.5.</summary>
        public void Choose(bool dark)
        {
            if (!choosing) return;
            choosing = false;
            input.SetTextWithoutNotify("");
            if (choiceRoutine != null) StopCoroutine(choiceRoutine);
            StartCoroutine(RestoreTimeScale());
            if (MotionSettings.Reduced) choiceOverlay.SetActive(false);
            else choiceRoutine = StartCoroutine(HideChoice(dark));
            Session.ScoreFactor = dark ? 1.5 : 1.0;
            kindBoost = dark ? 2f : 1f;
            if (dark) foreach (var kv in Session.Items) if (kv.Value.Weak && items.ContainsKey(kv.Key)) Deck.Echo(kv.Key, 1);
            Banner(dark ? "VÙNG TỐI" : "QUỸ ĐẠO AN TOÀN", dark ? "điểm ×1.5 · từ hay sai quay lại" : "đợt tới giữ nhịp thường", dark ? "C9A0FF" : "83E2B1", 1.2f);
            spawnTimer = 1f;
            Debug.Log($"G010_EVENT choice={(dark ? "dark" : "safe")}");
        }

        void StartQuiet(bool forced)
        {
            if (forced) director.StartQuiet(Session.ActiveSeconds);
            activeEvent = RunEvent.QuietOrbit;
            eventUntil = Time.time + (float)EventDirector.QuietSeconds;
            spawnFactor = 1.6f; capOverride = 2; drifterOnly = true;
            Session.ProtectCombo = true;
            Banner("QUỸ ĐẠO TĨNH", "nhịp chậm lại · trượt không mất combo", "83E2B1", 1.2f);
            Debug.Log($"G010_EVENT start=QuietOrbit forced={forced}");
        }

        void StartShower()
        {
            activeEvent = RunEvent.MeteorShower;
            showerLive = false;
            showerSpawned = showerCleared = 0;
            showerIds.Clear();
            eventStart = Time.time + (float)EventDirector.ShowerTelegraph;
            eventUntil = eventStart + (float)EventDirector.ShowerSeconds;
            Banner("MƯA SAO BĂNG", "2 giây nữa · thiên thạch dày đặc · phá trên 80% để nhận thưởng", "FF9B6B", 1.4f);
            Debug.Log("G010_EVENT start=MeteorShower");
        }

        void EndShower()
        {
            bool cleared = showerSpawned > 0 && showerCleared >= 0.8f * showerSpawned;
            Debug.Log($"G010_EVENT end=MeteorShower spawned={showerSpawned} cleared={showerCleared}");
            ResetModifiers();
            if (cleared)
            {
                int bonus = Mathf.RoundToInt(300 * config.ScoreMultiplier);
                Session.AddBonus(bonus);
                Toast($"MƯA SAO BĂNG ĐÃ QUA · phá {showerCleared}/{showerSpawned} · +{bonus}", new Color32(255, 196, 107, 255));
            }
            if (Session.State != SessionState.Playing) return;
            StartQuiet(true);
            SpawnPod(RunEvent.SupplyCache);
        }

        void ResetModifiers()
        {
            activeEvent = RunEvent.None;
            showerLive = false;
            spawnFactor = 1f; capOverride = -1; drifterOnly = false;
            Session.ProtectCombo = false;
        }

        void UpdateEvents()
        {
            if (director == null) return;
            if (choosing)
            {
                UpdateChoiceVisuals();
                if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) Choose(true);
                else if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1) || (choiceLeft -= Time.unscaledDeltaTime) <= 0f) Choose(false);
                return;
            }
            if (activeEvent == RunEvent.MeteorShower)
            {
                if (!showerLive && Time.time >= eventStart)
                {
                    showerLive = true;
                    spawnFactor = 0.5f; capOverride = config.MaxConcurrent + 1; drifterOnly = true;
                    spawnTimer = Mathf.Min(spawnTimer, 0.3f);
                    StartCoroutine(Debris());
                }
                if (showerLive && Time.time >= eventUntil) EndShower();
            }
            else if (activeEvent == RunEvent.QuietOrbit)
            {
                if (Time.time >= eventUntil) { ResetModifiers(); Debug.Log("G010_EVENT end=QuietOrbit"); }
            }
            else if (!Session.AtWaveBoundary && director.WantsQuiet(recent, Session.ActiveSeconds)) StartQuiet(false);
        }

        /// <summary>Wave events that start inside a wave: the Beacon after the wave's 2nd spawn, the Shower after its 3rd.</summary>
        void AfterSpawn()
        {
            if (director == null) return;
            int inWave = (Session.Spawned - 1) % System.Math.Max(1, config.ItemsPerWave);
            if (waveEvent == RunEvent.RescueBeacon && inWave >= 1) { waveEvent = RunEvent.None; SpawnPod(RunEvent.RescueBeacon); }
            else if (waveEvent == RunEvent.MeteorShower && inWave >= 2 && activeEvent == RunEvent.None) { waveEvent = RunEvent.None; StartShower(); }
        }

        void OnBreachEvent(MeteorView m)
        {
            Remember(false);
            if (director == null || m.Fragment) return;
            missesThisWave++;
            if (director.WantsMemoryEcho(Session.WavesStarted - 1, missesThisWave, Deck.PendingEchoes))
            {
                echoCuesLeft = EventDirector.EchoCueCount;
                Banner("VỌNG KÝ ỨC", "từ vừa trượt sẽ quay lại kèm gợi ý", "59D8FF", 1.2f);
                Debug.Log("G010_EVENT start=MemoryEcho");
            }
        }

        /// <summary>Rescue Beacon (2 words, +1 HP) or Supply Cache (1 word, +1 HP; a power-up from S4): a pod crossing the screen.</summary>
        void SpawnPod(RunEvent kind)
        {
            if (Session.State != SessionState.Playing) return;
            bool beacon = kind == RunEvent.RescueBeacon;
            var onScreen = OnScreen();
            string coreId = Deck.Extra(onScreen);
            if (coreId == null) return;
            onScreen.Add(coreId);
            string shieldId = beacon ? Deck.Extra(onScreen) : null;
            var core = items[coreId];
            bool fill = config.Answer == AnswerMode.FillInTheBlank;
            var puzzle = fill ? BlankPuzzle.Create(core.SourceText, config.HiddenRatio, seed * 31 + Session.Spawned + 900) : null;
            if (fill && puzzle == null) return;
            var v = CreateView(core, puzzle);
            int id = Session.SpawnPod(coreId);
            if (id < 0) { Destroy(v.gameObject); return; }
            string tag = beacon ? "CỨU HỘ" : "TIẾP TẾ";
            v.Id = id; v.SpawnOrder = id; v.Pod = true; v.name = $"Pod_{id}_{coreId}";
            v.Tag = tag; v.Bind(core, config, puzzle, "");
            if (shieldId != null && SetStage(v, items[shieldId], tag + " 1/2", 901)) Session.SetShield(id, shieldId);
            if (v.Aura != null) Destroy(v.Aura.gameObject);
            v.Sprite.sprite = shipSprite;
            v.Sprite.color = v.BaseTint = new Color(0.6f, 1f, 0.82f);
            v.SpriteRoot.localScale = Vector3.one * 0.75f;
            v.SpriteRoot.localRotation = Quaternion.Euler(0, 0, -90f);
            v.Spin = 0f; v.FallSpeed = 0f;
            var cam = Camera.main;
            float halfW = cam.orthographicSize * cam.aspect;
            float seconds = beacon ? EventDirector.BeaconSeconds : EventDirector.CacheSeconds;
            v.transform.position = new Vector3(-halfW - 1f, 1.1f, 0f);
            v.DriftX = (2f * halfW + 2.5f) / seconds;
            StartCoroutine(FadeIn(v, 0.2f));
            Active.Add(v);
            Banner(EventName(kind), beacon ? "gõ 2 từ trên tàu trước khi nó rời đi · Tab để nhắm" : "gõ 1 từ để nhận tiếp tế · Tab để nhắm", "83E2B1", 1.2f);
            if (kind == RunEvent.SupplyCache) director.RecordCache();
            Debug.Log($"G010_EVENT start={kind} pod={id} item={coreId} shield={shieldId}");
        }

        void PodReward(MeteorView m)
        {
            Session.CountRescue();
            bool cache = m.Tag == "TIẾP TẾ";
            if (!cache && Session.Heal()) Toast("TÀU CỨU HỘ AN TOÀN · +1 HP", new Color32(131, 226, 177, 255));
            else
            {
                var p = RollPowerUp();
                Grant(p);
            }
            Debug.Log($"G010_EVENT reward pod={m.Id} hp={Session.Hp} score={Session.Score}");
        }

        IEnumerator Debris()
        {
            var cam = Camera.main;
            float halfW = cam.orthographicSize * cam.aspect, top = cam.orthographicSize;
            while (showerLive && Session.State == SessionState.Playing)
            {
                var d = NewSprite("Debris", transform, meteorSprites[Random.Range(0, meteorSprites.Length)], 4);
                d.color = new Color(1f, 0.85f, 0.7f, 0.8f);
                d.transform.localScale = Vector3.one * (Random.Range(0.35f, 0.6f) / Mathf.Max(0.01f, d.sprite.bounds.size.x));   // world size 0.35-0.6
                d.transform.position = new Vector3(Random.Range(-halfW, halfW + 4f), top + 1f, 0f);
                StartCoroutine(Streak(d, new Vector3(-3f, -6.5f, 0f) * Random.Range(0.8f, 1.2f)));
                yield return new WaitForSeconds(MotionSettings.Reduced ? 3f : 0.6f);
            }
        }

        IEnumerator Streak(SpriteRenderer d, Vector3 velocity)
        {
            for (float t = 0; t < 2.5f && d != null; t += Time.deltaTime)
            {
                d.transform.position += velocity * Time.deltaTime;
                d.transform.Rotate(0, 0, 120f * Time.deltaTime);
                yield return null;
            }
            if (d != null) Destroy(d.gameObject);
        }

        // ---------- R-004 S4 power-ups (D-080) ----------

        public const float BubbleSeconds = 6f, BubbleScale = 0.65f, SparkSeconds = 6f;
        public const int RecallCharges = 2;
        System.Random powerRng;
        float bubbleUntil, sparkUntil, hudTick;
        int recallLeft;
        readonly PowerSlots powerSlots = new PowerSlots();
        readonly float[] powerPulseUntil = new float[5];
        public int Stored(PowerUp p) => powerSlots.Stored(p);
        public int RecallLeft => recallLeft;
        public bool BubbleActive => Time.time < bubbleUntil;
        public bool SparkActive => Time.time < sparkUntil;

        static string PowerName(PowerUp p)
        {
            switch (p)
            {
                case PowerUp.ShieldCell: return "Ô KHIÊN";
                case PowerUp.TimeBubble: return "CHẬM";
                case PowerUp.RecallBeacon: return "ĐÈN NHỚ";
                case PowerUp.ComboGuard: return "GIỮ COMBO";
                default: return "TIA NỐI";
            }
        }

        static string PowerHelp(PowerUp p)
        {
            switch (p)
            {
                case PowerUp.ShieldCell: return "chặn 1 lần chạm phòng tuyến";
                case PowerUp.TimeBubble: return "mọi thứ chậm 35% trong 6 giây";
                case PowerUp.RecallBeacon: return "2 từ hay sai tiếp theo có gợi ý (75% điểm)";
                case PowerUp.ComboGuard: return "lần trượt tới không tụt combo";
                default: return "6 giây: mỗi từ đúng phá khiên thiên thạch gần nhất";
            }
        }

        /// <summary>A random power-up from the seeded roll; full stores are skipped.</summary>
        public PowerUp RollPowerUp()
        {
            powerRng ??= new System.Random(seed * 17 + 11);
            var pool = new List<PowerUp>();
            foreach (PowerUp p in System.Enum.GetValues(typeof(PowerUp)))
            {
                if (p == PowerUp.ShieldCell && Session.ShieldCells >= MeteorDefenseSession.MaxShieldCells) continue;
                if (p != PowerUp.ShieldCell && Stored(p) >= PowerSlots.MaxStored) continue;
                pool.Add(p);
            }
            return pool.Count == 0 ? PowerUp.TimeBubble : pool[powerRng.Next(pool.Count)];
        }

        /// <summary>Shield Cells apply automatically; the four other powers are stored for keys 1-4.</summary>
        public void Grant(PowerUp p)
        {
            if (Session == null || Session.State != SessionState.Playing) return;
            if (p == PowerUp.ShieldCell)
            {
                if (!Session.GrantShieldCell()) return;
            }
            else if (p >= PowerUp.TimeBubble && p <= PowerUp.ChainSpark)
            {
                if (!powerSlots.Store(p)) { Toast($"Ô {PowerName(p)} đã đầy", PowerColor(p)); Debug.Log($"G010_POWER refused={p} full"); return; }
                powerPulseUntil[(int)p] = Time.unscaledTime + 0.35f;
            }
            else return;
            grantedPowerUps.Add(p.ToString());
            Color color = PowerColor(p);
            Banner(PowerName(p), p == PowerUp.ShieldCell ? PowerHelp(p) : $"đã cất vào ô {(int)p} · nhấn {(int)p} để dùng", ColorUtility.ToHtmlStringRGB(color), 1.2f);
            if (powerClip) sfx.PlayOneShot(powerClip, 0.5f);
            StartCoroutine(PowerPop(p, color));
            if (ship != null && !MotionSettings.Reduced) StartCoroutine(Flash(ship.position, 2.2f, color, 0.35f));
            if (burst != null && GameSettings.FlashScale > 0f) { burst.transform.position = ship.position; var main = burst.main; color.a = GameSettings.FlashScale; main.startColor = color; burst.Emit(24); }
            Debug.Log($"G010_POWER grant={p} shieldCells={Session.ShieldCells} guards={Session.ComboGuards} recall={recallLeft}");
            RefreshHud();
        }

        public bool UsePower(PowerUp p)
        {
            if (Session?.State != SessionState.Playing || choosing || !ImeGate.ShortcutAllowed(Composition) || Stored(p) == 0) return false;
            switch (p)
            {
                case PowerUp.TimeBubble: bubbleUntil = Time.time + BubbleSeconds; break;
                case PowerUp.RecallBeacon:
                    if (recallLeft > 0) return false;
                    recallLeft = RecallCharges; break;
                case PowerUp.ComboGuard:
                    if (!Session.GrantComboGuard()) { Toast("GIỮ COMBO đang hoạt động", PowerColor(p)); return false; }
                    break;
                case PowerUp.ChainSpark: sparkUntil = Time.time + SparkSeconds; break;
                default: return false;
            }
            powerSlots.Spend(p);
            powerPulseUntil[(int)p] = Time.unscaledTime + 0.35f;
            usedPowerUps.Add(p.ToString());
            Debug.Log($"G010_POWER use={p}");
            RefreshHud();
            return true;
        }

        public bool PressPowerKeyForTests(int key) => key >= 1 && key <= 4 && UsePower((PowerUp)key);

        void UpdatePowerUps()
        {
            float scale = BubbleActive ? BubbleScale : 1f;
            foreach (var m in Active) { m.SpeedScale = scale; SetBubbleTint(m, BubbleActive); }
            SyncPowerVisuals();
            if ((BubbleActive || SparkActive || bubbleUntil > 0f || sparkUntil > 0f) && Time.unscaledTime >= hudTick)
            {
                hudTick = Time.unscaledTime + 0.1f;
                if (!BubbleActive) bubbleUntil = 0f;
                if (!SparkActive) sparkUntil = 0f;
                RefreshHud();
            }
        }

        string PowerStatus()
        {
            var parts = new List<string>();
            if (Session.ShieldCells > 0) parts.Add($"Ô KHIÊN ×{Session.ShieldCells}");
            if (Session.ComboGuards > 0) parts.Add("GIỮ COMBO");
            if (recallLeft > 0) parts.Add($"ĐÈN NHỚ ×{recallLeft}");
            if (BubbleActive) parts.Add($"CHẬM {Mathf.CeilToInt(bubbleUntil - Time.time)}s");
            if (SparkActive) parts.Add($"TIA NỐI {Mathf.CeilToInt(sparkUntil - Time.time)}s");
            return parts.Count == 0 ? "" : " · <color=#59D8FF>" + string.Join(" · ", parts) + "</color>";
        }

        bool IsWeakWord(string id) => Deck.IsWeak(id) || (Session.Items.TryGetValue(id, out var r) && r.Weak);

        /// <summary>Chain Spark: after a kill, the nearest other shielded meteor (not a pod) loses its shield for free.</summary>
        void ChainSparkFrom(MeteorView source)
        {
            MeteorView best = null;
            float bestD = float.MaxValue;
            foreach (var m in Active)
            {
                if (m == source || m.Pod || !Session.IsShielded(m.Id)) continue;
                float d = (m.transform.position - source.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = m; }
            }
            if (best == null || !Session.StripShield(best.Id)) return;
            SetStage(best, best.Core, null, 0, best.CorePuzzle);
            drafts[best.Id] = "";
            if (Target == best.Id) input.SetTextWithoutNotify("");
            if (best.ShieldRing != null) { Destroy(best.ShieldRing.gameObject); best.ShieldRing = null; }
            FireLaser(best, 0.05f);
            if (jamBoltSprite != null) StartCoroutine(SparkBolt(source.SpriteRoot.position, best.SpriteRoot.position));
            if (!MotionSettings.Reduced) StartCoroutine(Flash(best.SpriteRoot.position, 2.2f, new Color(0.5f, 0.9f, 1f), 0.3f));
            Debug.Log($"G010_POWER spark meteor={best.Id}");
        }

        // ---------- R-004 S2 meteor kinds (D-078) ----------

        System.Random kindRng;

        static int Units(string s) => string.IsNullOrEmpty(s) ? 0 : new System.Globalization.StringInfo(s).LengthInTextElements;

        HashSet<string> OnScreen()
        {
            var set = new HashSet<string>();
            foreach (var m in Active) { set.Add(m.Item.ItemId); set.Add(m.Core.ItemId); }
            return set;
        }

        /// <summary>Makes <paramref name="it"/> the word to type on this meteor. False when Fill mode cannot blank it.</summary>
        bool SetStage(MeteorView m, LearningItem it, string tag, int salt, BlankPuzzle puzzle = null)
        {
            bool fill = config.Answer == AnswerMode.FillInTheBlank;
            if (fill && puzzle == null) puzzle = BlankPuzzle.Create(it.SourceText, config.HiddenRatio, seed * 31 + Session.Spawned + salt);
            if (fill && puzzle == null) return false;
            m.Combat = TypingCombat.For(it.SourceText, fill ? puzzle : null, Mode);
            m.Tag = tag;
            m.Bind(it, config, fill ? puzzle : null, "");
            m.SetProgress(0f);
            return true;
        }

        void AddShieldRing(MeteorView m)
        {
            var sprite = glowSprite != null ? glowSprite : reticleSprite;
            m.ShieldRing = NewSprite("Shield", m.transform, sprite, 11);
            if (glowMaterial != null && sprite == glowSprite) m.ShieldRing.sharedMaterial = glowMaterial;
            m.ShieldRing.color = new Color(0.45f, 0.85f, 1f, 0.55f);
            m.ShieldRing.transform.localScale = Vector3.one * (2.1f / sprite.bounds.size.x);
        }

        bool BreakShield(MeteorView m)
        {
            var shieldItem = m.Item;
            if (!Session.BreakShield(m.Id)) return false;
            completedThisFrame = true;
            SetStage(m, m.Core, m.Pod ? "CỨU HỘ 2/2" : null, 0, m.CorePuzzle);
            drafts[m.Id] = "";
            if (Target == m.Id) input.SetTextWithoutNotify("");
            if (m.ShieldRing != null) { Destroy(m.ShieldRing.gameObject); m.ShieldRing = null; }
            FireLaser(m, 0f);
            if (!MotionSettings.Reduced) StartCoroutine(Flash(m.SpriteRoot.position, 2.4f, new Color(0.5f, 0.9f, 1f), 0.3f));
            StartCoroutine(Popup($"+{Session.LastPoints}", m.SpriteRoot.position));
            if (hitClip) sfx.PlayOneShot(hitClip, 0.3f);
            PlaySpeech(shieldItem);
            Toast($"KHIÊN VỠ · +{Session.LastPoints} · giờ gõ từ của thiên thạch", new Color32(140, 220, 255, 255));
            Debug.Log($"G010_SHIELD break meteor={m.Id} shield={shieldItem.ItemId} core={m.Core.ItemId} score={Session.Score}");
            RefreshHud();
            return true;
        }

        /// <summary>Two smaller, slower fragments with two other words; then the victory check the splitter skipped.</summary>
        void SpawnFragments(MeteorView parent)
        {
            var onScreen = OnScreen();
            onScreen.Add(parent.Core.ItemId);
            var cam = Camera.main;
            float halfW = cam.orthographicSize * cam.aspect;
            Vector3 at = parent.transform.position;
            for (int k = 0; k < 2; k++)
            {
                string fid = Deck.Extra(onScreen);
                if (fid == null) break;
                onScreen.Add(fid);
                var it = items[fid];
                var puzzle = config.Answer == AnswerMode.FillInTheBlank ? BlankPuzzle.Create(it.SourceText, config.HiddenRatio, seed * 31 + Session.Spawned + 500 + k) : null;
                if (config.Answer == AnswerMode.FillInTheBlank && puzzle == null) continue;
                var v = CreateView(it, puzzle);
                int id = Session.SpawnFragment(fid);
                if (id < 0) { Destroy(v.gameObject); break; }
                v.Id = id; v.SpawnOrder = id; v.Fragment = true; v.name = $"Fragment_{id}_{fid}";
                v.Tag = "MẢNH"; v.Bind(it, config, puzzle, "");
                v.SpriteRoot.localScale *= 0.6f; v.Radius *= 0.6f;
                float x = SpawnLayout.ClampX(at.x + (k == 0 ? -2f : 2f), halfW, v.LabelWidth);
                v.transform.position = new Vector3(x, at.y + (k == 0 ? 0.6f : -0.6f), 0f);
                v.FallSpeed = parent.FallSpeed * GameConfig.FragmentSpeedFactor;
                v.SpawnedAt = Time.time;
                StartCoroutine(FadeIn(v, 0.2f));
                Active.Add(v);
                Debug.Log($"G010_FRAGMENT meteor={id} item={fid} parent={parent.Id}");
            }
            Session.Settle();
        }

        /// <summary>Validates an answer for the locked meteor only (Enter). Public for automated tests.</summary>
        public bool Submit(string text)
        {
            if (Session == null || Session.State != SessionState.Playing || choosing || Target < 0) return false;
            var m = View(Target);
            if (m == null) return false;
            if (CoreLocked(m)) { Toast("LÕI ĐÓNG · chờ 2 giây", new Color32(255, 155, 155, 255)); return false; }
            if (string.IsNullOrWhiteSpace(text)) { Toast("Gõ đáp án: mỗi chữ đúng là một phát bắn", new Color32(184, 201, 213, 255)); return false; }
            if (Accepts(m, text)) return Resolve(m);
            int guardsBefore = Session.ComboGuards;
            Session.RegisterWrong(m.Id);
            bool guardSaved = guardsBefore > Session.ComboGuards;
            if (IsBossCore(m)) { boss.CloseCore(Time.time); m.Tag = "LÕI ĐÓNG"; m.Bind(m.Item, config, m.Puzzle, ""); if (glowSprite != null && m.Sprite.sprite == glowSprite) m.Sprite.color = m.BaseTint = Color.gray; }
            m.FlashWrong();
            m.Shake(0.12f);
            if (hitClip) sfx.PlayOneShot(hitClip, 0.25f);
            Toast($"Chưa đúng với “{m.Item.Meaning}” · sửa chữ sai rồi gõ tiếp", new Color32(255, 155, 155, 255));
            if (guardSaved) GuardSaved();
            Debug.Log($"G006_EVENT wrong meteor={m.Id} item={m.Item.ItemId}");
            RefreshHud();
            return false;
        }

        Vector3 Nose => ship.position + ship.up * 0.55f;

        /// <summary>Ship turns toward the current target (snaps with reduced motion); straight up when there is none.</summary>
        void AimShip()
        {
            var t = View(Target);
            var shot = Shot(Target);
            Vector3 dir = t != null ? (t.SpriteRoot.position - ship.position) : shot != null ? shot.transform.position - ship.position : Vector3.up;
            float angle = Mathf.Clamp(Vector2.SignedAngle(Vector2.up, dir), -75f, 75f);
            var want = Quaternion.Euler(0, 0, angle);
            ship.rotation = MotionSettings.Reduced ? want : Quaternion.RotateTowards(ship.rotation, want, 540f * Time.deltaTime);
        }

        /// <summary>
        /// One cosmetic shot from a fixed pool (oldest reused), so rapid typing shows separate beams without unbounded
        /// objects. Damage is already applied by <see cref="TypingCombat"/>; a beam never touches another meteor.
        /// </summary>
        void FireLaser(MeteorView m, float delay)
        {
            LasersFired++;
            int slot = 0;
            for (int i = 1; i < laserPool.Count; i++) if (laserUntil[i] < laserUntil[slot]) slot = i;
            if (laserPool.Count < LaserPoolSize && (laserPool.Count == 0 || laserUntil[slot] > Time.time))
            {
                var sr = NewSprite("Laser", transform, laserSprite, 14);
                sr.enabled = false;
                laserPool.Add(sr); laserUntil.Add(0f);
                slot = laserPool.Count - 1;
            }
            laserUntil[slot] = Time.time + delay + 0.12f;
            StartCoroutine(Beam(laserPool[slot], m, delay, 0.8f, 0.12f));
            if (laserClip && Time.unscaledTime - lastLaserSfx > 0.06f)
            {
                lastLaserSfx = Time.unscaledTime;
                sfx.PlayOneShot(laserClip, speech != null && speech.isPlaying ? 0.06f : 0.18f); // never louder than speech
            }
        }

        IEnumerator Beam(SpriteRenderer laser, MeteorView m, float delay, float width, float life)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (m == null || !m.gameObject.activeInHierarchy) { laser.enabled = false; yield break; } // target gone: cosmetic only
            Vector3 from = Nose, to = m.SpriteRoot.position, d = to - from;
            laser.transform.position = from + d / 2f;
            laser.transform.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            laser.transform.localScale = new Vector3(width, d.magnitude / laserSprite.bounds.size.y, 1f);
            laser.enabled = true;
            burst.transform.position = to;
            if (!MotionSettings.Reduced) { burst.Emit(5); StartCoroutine(Flash(to, 1.1f, new Color(1f, 0.45f, 0.35f), 0.18f)); }
            for (float t = 0; t < life; t += Time.deltaTime) { laser.color = new Color(1, 1, 1, 1 - t / life); yield return null; }
            laser.enabled = false;
        }

        /// <summary>Additive glow that swells and fades where a shot lands (cosmetic; skipped under F2).</summary>
        IEnumerator Flash(Vector3 at, float size, Color color, float life)
        {
            if (glowSprite == null || GameSettings.FlashScale == 0f) yield break;
            var sr = NewSprite("Flash", transform, glowSprite, 31);
            if (glowMaterial != null) sr.sharedMaterial = glowMaterial;
            sr.transform.position = at;
            float baseScale = size / glowSprite.bounds.size.x;
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                float k = t / life;
                sr.transform.localScale = Vector3.one * baseScale * (0.4f + 0.6f * Mathf.Sqrt(k));
                sr.color = new Color(color.r, color.g, color.b, (1f - k) * GameSettings.FlashScale);
                yield return null;
            }
            Destroy(sr.gameObject);
        }

        IEnumerator Destroyed(MeteorView m, int points)
        {
            Vector3 to = m.SpriteRoot.position;
            m.FallSpeed = 0f;
            var beam = NewSprite("FinalLaser", transform, laserSprite, 14);
            StartCoroutine(Beam(beam, m, 0f, 1.8f, 0.2f)); // stronger final shot
            if (laserClip) sfx.PlayOneShot(laserClip, 0.3f);
            yield return new WaitForSeconds(0.08f);
            if (destroyClip) sfx.PlayOneShot(destroyClip, speech != null && speech.isPlaying ? 0.12f : 0.3f);
            burst.transform.position = to;
            if (!MotionSettings.Reduced) { burst.Emit(40); StartCoroutine(HitShake()); StartCoroutine(Flash(to, 3.2f, new Color(1f, 0.72f, 0.4f), 0.4f)); }
            StartCoroutine(Popup($"+{points}", to));
            background.Pulse();
            m.gameObject.SetActive(false);
            yield return new WaitForSeconds(0.2f);
            Destroy(beam.gameObject);
            Destroy(m.gameObject);
        }

        /// <summary>
        /// D-048: one pending slot. Idle plays now; while a word plays only the newest waits, and it plays after the
        /// current word only if requested less than SpeechStaleSeconds ago. Clips come from the per-session cache.
        /// </summary>
        void PlaySpeech(LearningItem item)
        {
            var now = speechSlot.Request(item, Time.time, SpeechBusy);
            if (now != null) StartSpeech(now);
        }

        bool SpeechBusy => speechLoading || (speech != null && speech.isPlaying);

        void PumpSpeech()
        {
            if (speechSlot == null || Session.State == SessionState.Paused) return;
            var next = speechSlot.Poll(Time.time, SpeechBusy);
            if (next != null) StartSpeech(next);
        }

        void StartSpeech(LearningItem item)
        {
            if (clipCache.TryGetValue(item.ItemId, out var cached)) { Speak(item, cached, 0d); return; }
            speechLoading = true;
            StartCoroutine(PackMediaLoader.LoadClip(LearningSession.Pack, item.Audio, (clip, err, ms) =>
            {
                speechLoading = false;
                if (clip == null) { Toast($"Không phát được âm thanh: {err}", new Color32(255, 155, 155, 255)); return; }
                if (speech == null) { Destroy(clip); return; }
                if (clipCache.TryGetValue(item.ItemId, out var other)) { Destroy(clip); clip = other; } else clipCache[item.ItemId] = clip;
                Speak(item, clip, ms);
            }));
        }

        void Speak(LearningItem item, AudioClip clip, double ms)
        {
            speech.Stop();
            speech.clip = clip;
            speech.Play();
            LastSpoken = item;
            SpeechesStarted++;
            Debug.Log($"G006_MEDIA speech item={item.ItemId} mode={LearningModes.Id(Mode)} length={clip.length:F2}s ms={ms:F1} t={Time.realtimeSinceStartup:F2}");
        }

        /// <summary>Loads each usable item's selected-language clip once per session, so answers never decode audio.</summary>
        IEnumerator Preload(LearningItem item)
        {
            yield return PackMediaLoader.LoadClip(LearningSession.Pack, item.Audio, (clip, err, ms) =>
            {
                if (clip == null) return; // reported when the word is spoken
                if (this == null || clipCache.ContainsKey(item.ItemId)) { Destroy(clip); return; }
                clipCache[item.ItemId] = clip;
            });
        }

        public bool ClipCached(string itemId) => clipCache.ContainsKey(itemId);

        // ---------- session flow ----------

        public void Pause()
        {
            if (Session?.State != SessionState.Playing) return;
            Session.Pause();
            Time.timeScale = 0f;
            AudioListener.pause = true;
            menuConfirm = false;
            menuLabel.text = "Về Main Menu";
            pausePanel.SetActive(true);
            input.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }

        public void Resume()
        {
            if (Session?.State != SessionState.Paused) return;
            Session.Resume();
            Time.timeScale = choosing ? DevTimeScale * EclipseSlow : DevTimeScale;
            AudioListener.pause = false;
            pausePanel.SetActive(false);
            input.ActivateInputField();
        }

        public void Restart() => Leave("MeteorDefense");

        void MenuFromPause()
        {
            if (!menuConfirm) { menuConfirm = true; menuLabel.text = "Nhấn lần nữa để bỏ ván và về Thư viện"; return; }
            Session?.Abandon();
            SaveHistory(); // spec §6: abandoned sessions are recorded as abandoned
            Leave("VocabularyLibrary");
        }

        /// <summary>Visible Back: during play it pauses instead of ending the session; after the end it returns to the library.</summary>
        void Back()
        {
            if (Session == null || Session.IsOver) { Leave("VocabularyLibrary"); return; }
            if (Session.State == SessionState.Playing) Pause();
        }

        void Leave(string scene)
        {
            StopFinalWave();
            ClearPowerVisuals();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneNav.Load(scene);
        }

        void EndSession()
        {
            ClearJamShots();
            StopFinalWave();
            ClearPowerVisuals();
            input.DeactivateInputField();
            input.interactable = false;
            if (bossBody != null) { StartCoroutine(FadeOut(bossBody, 0.4f)); bossBody = null; }
            foreach (var m in Active) StartCoroutine(FadeOut(m, 0.4f));
            Active.Clear();
            bossParts.Clear();
            Target = -1;
            if (waveBanner != null) waveBanner.gameObject.SetActive(false);
            bool win = Session.State == SessionState.Victory;
            if (!win && loseClip) sfx.PlayOneShot(loseClip, 0.5f);
            endTitle.text = win ? "<color=#83E2B1>CHIẾN THẮNG</color>" : "<color=#FF9B9B>PHÒNG TUYẾN THẤT THỦ</color>";
            endStats.text = ResultsText();
            if (accuracyRing != null) StartCoroutine(AnimateAccuracy(Session.WordAccuracy.HasValue ? (float)Session.WordAccuracy.Value : 0f));
            if (GetComponent<MeteorDefenseDevBot>() == null)
                foreach (var kv in Session.Items) if (kv.Value.Missed > 0)
                    try { MasteryStore.Mark(LearningSession.Pack.PackId, kv.Key, LearningModes.Id(Mode), false); }
                    catch (System.Exception ex) { Debug.LogWarning("Mastery save: " + ex.Message); }
            var weak = WeakItemIds();
            if (endReview != null)
            {
                endReview.interactable = weak.Count > 0;
                endReview.GetComponentInChildren<TMP_Text>().text = weak.Count > 0 ? $"Ôn {weak.Count} từ cần ôn" : "Không có từ cần ôn";
            }
            endPanel.SetActive(true);
            if (resultsView != null) { endStats.gameObject.SetActive(false); resultsView.Show(ResultsData(win)); }
            EventSystem.current.SetSelectedGameObject(endReview != null && endReview.interactable ? endReview.gameObject : endReplay.gameObject);
            RefreshHud();
            SaveHistory();
            Debug.Log($"G006_SESSION end state={Session.State} score={Session.Score} correct={Session.Correct} wrong={Session.WrongAttempts} missed={Session.Missed} hp={Session.Hp} maxCombo={Session.MaxCombo} typos={Session.Typos} hits={Session.HitUnits} waves={Session.WavesStarted}/{Session.WaveCount} usable={items.Count} seen={Session.UniqueSeen} uniqueCorrect={Session.UniqueCorrect} review={Session.ReviewCount} seconds={Session.ActiveSeconds:F1} speeches={SpeechesStarted} speechReplaced={speechSlot?.Replaced} speechDropped={speechSlot?.Dropped} history={(HistoryError ?? "ok")}");
        }

        static string Percent(double? v) => v.HasValue ? $"{v.Value * 100:0}%" : "—";

        /// <summary>D-049 results: word-level outcomes and character-level typing shown separately; words deduplicated by item.</summary>
        public string ResultsText()
        {
            var s = Session;
            var t = System.TimeSpan.FromSeconds(s.ActiveSeconds);
            string text =
                $"Điểm: <b>{s.Score:N0}</b>   Combo cao nhất: <b>×{s.MaxCombo}</b>\n" +
                $"Từ đúng: <b>{s.Correct}</b>   Bỏ lỡ: <b>{s.Missed}</b>   Enter sai: <b>{s.WrongAttempts}</b>   Gõ sai chữ: <b>{s.Typos}</b>\n" +
                $"Chính xác theo từ: <b>{Percent(s.WordAccuracy)}</b>   Chính xác khi gõ: <b>{Percent(s.TypingAccuracy)}</b>\n" +
                $"Đợt {Mathf.Max(1, s.WavesStarted)} / {s.WaveCount} · đã xử lý {s.MainResolved} / {config.SessionSpawns} · HP {s.Hp} / {config.StartingHp} · {(int)t.TotalMinutes:00}:{t.Seconds:00}\n" +
                $"Từ vựng: gặp <b>{s.UniqueSeen} / {items.Count}</b> ({Percent(MeteorDefenseSession.Coverage(s.UniqueSeen, items.Count))}) · trả lời đúng <b>{s.UniqueCorrect}</b> · cần ôn <b>{s.ReviewCount}</b>" +
                (items.Count > config.SessionSpawns ? $" <size=80%>(pack lớn hơn ván {config.SessionSpawns} lượt)</size>\n" : "\n") +
                $"<size=80%><color=#B8C9D5>{LearningModes.Label(Mode)} · {GameLabels.Summary(config)}</color></size>\n";
            var missed = WeakItemIds().FindAll(id => s.Items[id].Missed > 0);
            if (missed.Count == 0) return text + "<size=85%>Không có từ bỏ lỡ.</size>";
            var parts = new List<string>();
            foreach (var id in missed)
            {
                if (parts.Count == 8) break;
                var r = s.Items[id];
                var why = new List<string>();
                if (r.Missed > 0) why.Add($"lỡ ×{r.Missed}");
                if (r.WrongEnter > 0) why.Add($"Enter sai ×{r.WrongEnter}");
                if (r.Typos > 0) why.Add($"gõ sai {r.Typos}");
                var item = items[id];
                parts.Add($"{item.SourceText}{(string.IsNullOrEmpty(item.Reading) ? "" : $" [{item.Reading}]")} — {item.Meaning} ({string.Join(", ", why)})");
            }
            string more = missed.Count > parts.Count ? $" +{missed.Count - parts.Count}" : "";
            return text + $"<size=85%>Từ bỏ lỡ ({missed.Count}): <noparse>{string.Join(" · ", parts)}</noparse>{more}</size>";
        }

        public ResultsView Results => resultsView;

        ResultsView.Data ResultsData(bool win)
        {
            var s = Session;
            var d = new ResultsView.Data
            {
                Win = win, Score = s.Score, MaxCombo = s.MaxCombo, Hp = s.Hp, HpMax = config.StartingHp,
                Correct = s.Correct, Missed = s.Missed, WrongEnter = s.WrongAttempts, Typos = s.Typos,
                Seen = s.UniqueSeen, Total = items.Count, Spawns = config.SessionSpawns,
                WordAccuracy = s.WordAccuracy, TypingAccuracy = s.TypingAccuracy, Coverage = MeteorDefenseSession.Coverage(s.UniqueSeen, items.Count),
                Seconds = (float)s.ActiveSeconds,
                Summary = $"{LearningModes.Label(Mode)} · {GameLabels.Summary(config)} · Đợt {Mathf.Max(1, s.WavesStarted)} / {s.WaveCount}",
            };
            foreach (var id in WeakItemIds())
            {
                var r = s.Items[id]; var it = items[id];
                d.Words.Add(new ResultsView.WordRow
                {
                    Label = it.SourceText + (string.IsNullOrEmpty(it.Reading) ? "" : $" [{it.Reading}]") + " — " + it.Meaning,
                    Missed = r.Missed, WrongEnter = r.WrongEnter, Typos = r.Typos,
                });
            }
            return d;
        }

        /// <summary>Missed, wrong Enter or mistyped items (owner O3), each once, in first-seen order of the session.</summary>
        public List<string> WeakItemIds()
        {
            var list = new List<string>();
            if (Session == null) return list;
            foreach (var kv in Session.Items) if (kv.Value.Weak && items.ContainsKey(kv.Key)) list.Add(kv.Key);
            return list;
        }

        void OpenReview()
        {
            var weak = WeakItemIds();
            if (weak.Count == 0) return;
            VocabularyPreviewController.ReviewItemIds = new HashSet<string>(weak);
            Leave("VocabularyPreview");
        }

        bool historySaved;

        /// <summary>D-050: one local JSON line per finished or abandoned session; a failure is shown, never blocking.</summary>
        void SaveHistory()
        {
            if (historySaved || Session == null || !Session.IsOver) return;
            historySaved = true;
            HistoryPath = LearningHistory.Target(HistoryPathOverride, GetComponent<MeteorDefenseDevBot>() != null);
            if (HistoryPath == null) { HistoryError = "skipped (dev bot)"; return; } // bot runs are not learning
            var rec = LearningHistory.From(Session, Mode, LearningSession.Pack.PackId, LearningSession.Pack.PackVersion, seed, startedUtc, System.DateTime.UtcNow, items.Count);
            rec.response_median_ms = Mathf.RoundToInt((float)(AdaptivePressure.Median(responseSeconds) * 1000));
            rec.response_p90_ms = Mathf.RoundToInt((float)(AdaptivePressure.Percentile(responseSeconds, 0.9) * 1000));
            rec.breaches = Session.Missed; rec.assisted = Session.AssistedCorrect;
            rec.shield_breaks = Session.ShieldBreaks; rec.fragments = Session.Fragments;
            rec.pods_rescued = Session.PodsRescued; rec.shield_blocks = Session.ShieldBlocks; rec.bosses_defeated = Session.BossesDefeated;
            rec.jam_shots_fired = jamShotsFired; rec.jam_shots_killed = jamShotsKilled; rec.jams = jams;
            if (director != null) rec.events = director.History.ConvertAll(e => e.ToString()).ToArray();
            rec.power_ups = grantedPowerUps.ToArray();
            rec.power_ups_used = usedPowerUps.ToArray();
            for (int i = 1; i <= 4; i++) rec.power_ups_unused += Stored((PowerUp)i);
            rec.pressure_min = (float)(Pressure?.MinFactorSeen ?? 1.0);
            rec.pressure_max = (float)(Pressure?.MaxFactorSeen ?? 1.0);
            rec.pressure_end = (float)(Pressure?.Factor ?? 1.0);
            rec.slow_vocabulary = slowVocabulary; rec.flash_level = flashLevelAtStart;
            HistoryError = LearningHistory.Append(rec, HistoryPath);
            if (HistoryError != null) Toast("Không lưu được lịch sử học (ván vẫn hợp lệ)", new Color32(240, 180, 106, 255));
        }

        void StartFinalWave(int wave)
        {
            if (FinalWave) return;
            FinalWave = true;
            if (alarmClip && sfx) sfx.PlayOneShot(alarmClip, 0.5f);
            MusicPlayer.Instance?.SetPitch(1.06f);
            Debug.Log($"G011_FINAL start wave={wave}");
            var canvas = input.GetComponentInParent<Canvas>().rootCanvas;
            var go = new GameObject("FinalVignette", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.transform, false); rt.SetAsFirstSibling();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            finalVignette = go.GetComponent<Image>(); finalVignette.raycastTarget = false;
            finalVignette.sprite = vignetteSprite;   // red edges only, the play field stays clear
        }

        void StopFinalWave()
        {
            FinalWave = false;
            if (finalVignette != null) { Destroy(finalVignette.gameObject); finalVignette = null; }
            MusicPlayer.Instance?.SetPitch(1f);
        }

        void ShowWaveBanner(int wave)
        {
            if (waveBanner == null) return;
            if (JamShots.IsFinalWave(wave, Session.WaveCount)) StartFinalWave(wave);
            waveBanner.text = FinalWave ? "<color=#FF6B4A>ĐỢT CUỐI</color>\n<size=50%><color=#FF6B4A>bão thiên thạch · giữ vững phòng tuyến</color></size>"
                : $"ĐỢT {wave} / {Session.WaveCount}" + (wave > 1 ? "\n<size=50%>thiên thạch rơi nhanh hơn</size>" : "");
            waveBanner.gameObject.SetActive(true);
            if (waveFade != null) StopCoroutine(waveFade);
            waveFade = StartCoroutine(FadeWaveBanner());
        }

        IEnumerator FadeWaveBanner()
        {
            if (MotionSettings.Reduced) yield break;
            waveBanner.alpha = 0f;
            for (float t = 0; t < 0.2f; t += Time.unscaledDeltaTime) { waveBanner.alpha = t / 0.2f; yield return null; }
            waveBanner.alpha = 1f;
            yield return new WaitForSecondsRealtime(0.6f);
            for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { waveBanner.alpha = 1f - t / 0.25f; yield return null; }
            waveBanner.alpha = 0f;
        }

        IEnumerator AnimateAccuracy(float value)
        {
            accuracyRing.fillAmount = MotionSettings.Reduced ? value : 0f;
            if (MotionSettings.Reduced) yield break;
            for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime) { accuracyRing.fillAmount = value * Mathf.Clamp01(t / 0.5f); yield return null; }
            accuracyRing.fillAmount = value;
        }

        IEnumerator HitShake()
        {
            var cam = Camera.main;
            if (cam == null) yield break;
            Vector3 home = cam.transform.position;
            for (float t = 0; t < 0.08f; t += Time.unscaledDeltaTime)
            {
                if (MotionSettings.Reduced) break;
                cam.transform.position = home + (Vector3)(Random.insideUnitCircle * 0.06f);
                yield return null;
            }
            cam.transform.position = home;
        }

        // ---------- HUD and visuals ----------

        void RefreshHud()
        {
            scoreText.text = $"ĐIỂM\n<size=140%>{Session.Score:N0}</size>";
            if (waveText != null) waveText.text = (FinalWave ? "<color=#FF6B4A>ĐỢT CUỐI</color>" : $"ĐỢT {Mathf.Max(1, Session.WavesStarted)} / {Session.WaveCount}") + (activeEvent != RunEvent.None ? $" · <color=#FFC46B>{EventName(activeEvent)}</color>" : Session.ScoreFactor > 1.0 ? " · <color=#C9A0FF>VÙNG TỐI ×1.5</color>" : "") + (BossActive ? " · <color=#FF6B9B>BOSS</color>" : "");
            if (comboText != null) comboText.text = (Session.ComboGuards > 0 ? "<color=#FFC46B>◆</color> " : "") + (Session.Combo > 1 ? $"COMBO ×{Session.Combo}" : "<color=#6E8698>COMBO —</color>") + (Session.MaxCombo > 1 ? $" <size=80%><color=#B8C9D5>· cao nhất ×{Session.MaxCombo}</color></size>" : "") + (JamActive ? $" · <color=#FF4FD8>NHIỄU {Mathf.Max(0f, jamUntil - Time.time):0.0}s</color>" : "");
            RefreshTargetLine();
            progressText.text = $"TIẾN ĐỘ\n<size=140%>{Session.MainResolved} / {config.SessionSpawns}</size>";
            for (int i = 0; i < hpIcons.Count; i++) hpIcons[i].color = i < Session.Hp ? Color.white : new Color(1, 1, 1, 0.18f);
            SyncPowerVisuals();
        }

        void Toast(string message, Color color)
        {
            toastText.text = $"<noparse>{message}</noparse>";
            toastText.color = color;
            toastText.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 2f;
        }

        IEnumerator Popup(string text, Vector3 at)
        {
            var t = NewText("ScorePopup", text, 4f, new Color32(248, 223, 158, 255), 40);
            t.transform.position = at + Vector3.up * 0.4f;
            float life = MotionSettings.Reduced ? 0.35f : 0.8f;
            for (float e = 0; e < life; e += Time.deltaTime)
            {
                if (!MotionSettings.Reduced) t.transform.position += Vector3.up * (1.2f * Time.deltaTime);
                t.alpha = 1f - e / life;
                yield return null;
            }
            Destroy(t.gameObject);
        }

        IEnumerator FadeOut(MeteorView m, float seconds)
        {
            if (m == null) yield break;
            m.FallSpeed = 0f;
            var renderers = m.GetComponentsInChildren<SpriteRenderer>();
            var texts = m.GetComponentsInChildren<TextMeshPro>();
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                float a = 1f - t / seconds;
                foreach (var r in renderers) if (r) { var c = r.color; c.a = Mathf.Min(c.a, a); r.color = c; }
                foreach (var x in texts) if (x) x.alpha = a;
                yield return null;
            }
            if (m) Destroy(m.gameObject);
        }

        // G-008 owner request: red screen flash and a light shake when a meteor hits the defense line.
        Image damageFlash;
        Coroutine damageRoutine;
        Vector3 cameraHome;
        bool cameraHomeSet;
        public float DamageFlashAlpha => damageFlash != null ? damageFlash.color.a : 0f;
        public bool CameraShaken => cameraHomeSet && Camera.main != null && Camera.main.transform.position != cameraHome;

        /// <summary>Red overlay under the HUD (first child of the canvas) fading out, plus a short decaying camera shake; reduced motion: softer flash, no shake.</summary>
        IEnumerator DamageFeedback()
        {
            var cam = Camera.main;
            if (cam != null && !cameraHomeSet) { cameraHome = cam.transform.position; cameraHomeSet = true; }
            if (damageFlash == null)
            {
                var canvas = input.GetComponentInParent<Canvas>().rootCanvas;
                var go = new GameObject("DamageFlash", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(canvas.transform, false);
                rt.SetAsFirstSibling();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                damageFlash = go.GetComponent<Image>();
                damageFlash.raycastTarget = false;
            }
            bool reduced = MotionSettings.Reduced;
            float peak = reduced ? 0.14f : 0.26f, life = 0.4f, shakeTime = reduced ? 0f : 0.25f, amp = 0.12f;
            damageFlash.enabled = GameSettings.FlashScale > 0f;
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                damageFlash.color = new Color(0.9f, 0.08f, 0.06f, peak * GameSettings.FlashScale * (1f - t / life));
                if (cam != null)
                    cam.transform.position = t < shakeTime
                        ? cameraHome + (Vector3)(Random.insideUnitCircle * amp * (1f - t / shakeTime))
                        : cameraHome;
                yield return null;
            }
            damageFlash.color = Color.clear;
            damageFlash.enabled = false;
            if (cam != null) cam.transform.position = cameraHome;
            damageRoutine = null;
        }

        IEnumerator FlashShield()
        {
            if (GameSettings.FlashScale == 0f) yield break;
            shield.enabled = true;
            for (float t = 0; t < 0.45f; t += Time.deltaTime) { shield.color = new Color(1, 1, 1, 0.8f * GameSettings.FlashScale * (1 - t / 0.45f)); yield return null; }
            shield.enabled = false;
        }

        IEnumerator FadeIn(MeteorView m, float seconds)
        {
            var renderers = m.GetComponentsInChildren<SpriteRenderer>();
            var texts = m.GetComponentsInChildren<TextMeshPro>();
            var full = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) full[i] = renderers[i].color;
            for (float t = 0; t < seconds && m; t += Time.deltaTime)
            {
                float a = MotionSettings.Reduced ? 1f : t / seconds;
                for (int i = 0; i < renderers.Length; i++) if (renderers[i]) { var c = full[i]; c.a *= a; renderers[i].color = c; }
                foreach (var x in texts) if (x) x.alpha = a;
                yield return null;
            }
            if (!m) yield break;
            for (int i = 0; i < renderers.Length; i++) if (renderers[i] && renderers[i] != m.AnswerBg && renderers[i] != m.ClueBg) renderers[i].color = full[i];
            foreach (var x in texts) if (x) x.alpha = 1f;
            m.SetSelected(m.Id == Target); // repaint label backgrounds with their live state colours
            if (m.Combat != null) m.SetProgress(m.Combat.Fraction); // keep damage tint from hits during the fade
        }

        // R8b: generated cel-shaded meteors (Tools/gen_meteors.py), six kinds with a glow per sprite.
        // On-screen size and hit radius stay about the same, so difficulty only comes from GameConfig.
        void ApplyVariant(MeteorView m)
        {
            int i = Random.Range(0, meteorSprites.Length);
            m.Sprite.sprite = meteorSprites[i];
            var b = meteorSprites[i].bounds.size;
            float rootScale = 1.35f / Mathf.Max(b.x, b.y);
            m.SpriteRoot.localScale = Vector3.one * rootScale;
            m.SpriteRoot.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            Color aura = meteorAuras != null && i < meteorAuras.Length ? meteorAuras[i] : Color.clear;
            if (aura.a <= 0f || glowSprite == null) return;
            m.Aura = NewSprite("Aura", m.SpriteRoot, glowSprite, 9);
            if (glowMaterial != null) m.Aura.sharedMaterial = glowMaterial;
            m.Aura.color = aura;
            m.Aura.transform.localScale = Vector3.one * (2.4f / (rootScale * glowSprite.bounds.size.x));
        }

        MeteorView CreateView(LearningItem item, BlankPuzzle puzzle)
        {
            var root = new GameObject("Meteor");
            root.transform.SetParent(transform, false);
            var m = root.AddComponent<MeteorView>();
            m.SpriteRoot = new GameObject("SpriteRoot").transform;
            m.SpriteRoot.SetParent(root.transform, false);
            m.Sprite = m.SpriteRoot.gameObject.AddComponent<SpriteRenderer>();
            m.Sprite.sprite = meteorSprites[Random.Range(0, meteorSprites.Length)];
            m.Sprite.sortingOrder = 10;
            m.SpriteRoot.localScale = Vector3.one * 1.15f;
            ApplyVariant(m);
            m.Reticle = NewSprite("Reticle", root.transform, reticleSprite, 9);
            m.ReticleBase = 1.9f / reticleSprite.bounds.size.x;   // tick ring about 1.9 units across, whatever the sprite's pixel size
            m.Reticle.transform.localScale = Vector3.one * m.ReticleBase;
            m.Reticle.color = new Color(0.55f, 0.92f, 1f, 0.7f);
            m.Reticle.enabled = false;
            if (cornersSprite != null)
            {
                m.LockOn = NewSprite("LockOn", root.transform, cornersSprite, 9);
                m.LockOn.drawMode = SpriteDrawMode.Sliced; m.LockOn.size = Vector2.one * 1.6f;
                m.LockOn.color = new Color(0.55f, 0.92f, 1f, 1f);
                m.LockOn.enabled = false;
            }
            m.ClueBg = NewLabelBg("ClueBg", root.transform, new Vector3(0, 1.05f, 0));
            m.ClueEdge = NewEdge("ClueEdge", root.transform, new Vector3(0, 1.05f, 0));
            m.Clue = NewText("Clue", "", 3f, new Color32(243, 238, 224, 255), 21);
            m.Clue.transform.SetParent(root.transform, false);
            m.Clue.transform.localPosition = new Vector3(0, 1.05f, 0);
            m.AnswerBg = NewLabelBg("AnswerBg", root.transform, new Vector3(0, -1.0f, 0));
            m.AnswerEdge = NewEdge("AnswerEdge", root.transform, new Vector3(0, -1.0f, 0));
            m.Answer = NewText("Answer", "", 3.4f, new Color32(223, 249, 255, 255), 21);
            m.Answer.transform.SetParent(root.transform, false);
            m.Answer.transform.localPosition = new Vector3(0, -1.0f, 0);
            // Damage bar between clue and rock: dark track plus cyan fill (D-044).
            m.BarBg = NewSprite("DamageBarBg", root.transform, barSprite != null ? barSprite : labelSprite, 20);
            m.BarBg.color = new Color(0.02f, 0.06f, 0.1f, 0.85f);
            m.BarFill = NewSprite("DamageBarFill", root.transform, barSprite != null ? barSprite : labelSprite, 21);
            m.BarFill.color = new Color32(89, 216, 255, 255);
            m.SetBar(m.BarBg, MeteorView.BarWidth, false);
            m.SetProgress(0f);
            m.Combat = TypingCombat.For(item.SourceText, puzzle, Mode);
            m.Core = item; m.CorePuzzle = puzzle;
            m.Spin = Random.Range(-30f, 30f);
            m.Bind(item, config, puzzle, "");
            return m;
        }

        void BuildShip()
        {
            ship = NewSprite("Ship", transform, shipSprite, 15).transform;
            ship.position = new Vector3(0, ShipY, 0);
            ship.localScale = Vector3.one * 0.9f;
            var flame = NewSprite("Flame", ship, flameSprite, 14);
            flame.transform.localPosition = new Vector3(0, -0.62f, 0);
            flame.transform.localRotation = Quaternion.Euler(0, 0, 180);
            if (glowSprite != null)   // R8: warm engine glow under the exhaust, like the menu ship
            {
                engineGlow = NewSprite("EngineGlow", ship, glowSprite, 13);
                if (glowMaterial != null) engineGlow.sharedMaterial = glowMaterial;
                engineGlow.transform.localPosition = new Vector3(0, -0.7f, 0);
                engineGlow.color = new Color(1f, 0.5f, 0.2f, 0.9f);
                engineBase = 1.0f / glowSprite.bounds.size.x;   // about one unit across, under the exhaust
                engineGlow.transform.localScale = Vector3.one * engineBase;
            }
            shield = NewSprite("Shield", ship, shieldSprite, 16);
            shield.enabled = false;
        }

        void BuildDefenseLine()
        {
            var line = new GameObject("DefenseLine").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.positionCount = 2;
            float halfW = Camera.main.orthographicSize * Camera.main.aspect;
            line.SetPositions(new[] { new Vector3(-halfW, DefenseY, 0), new Vector3(halfW, DefenseY, 0) });
            line.widthMultiplier = 0.03f;
            line.material = lineMaterial;
            line.startColor = line.endColor = new Color32(89, 216, 255, 150);
            line.sortingOrder = 5;
            if (glowMaterial == null) return;
            defenseGlow = new GameObject("DefenseGlow").AddComponent<LineRenderer>();   // soft band so the shield line reads as energy, not a hairline
            defenseGlow.transform.SetParent(transform, false);
            defenseGlow.positionCount = 2;
            defenseGlow.SetPositions(new[] { new Vector3(-halfW, DefenseY, 0), new Vector3(halfW, DefenseY, 0) });
            defenseGlow.widthMultiplier = 0.32f;
            defenseGlow.sharedMaterial = glowMaterial;
            defenseGlow.startColor = defenseGlow.endColor = new Color(0.35f, 0.85f, 1f, 0.25f);
            defenseGlow.sortingOrder = 4;
        }

        void BuildHp()
        {
            for (int i = 0; i < config.StartingHp; i++)
            {
                var go = new GameObject($"HP_{i}", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(hpRow, false);
                var img = go.GetComponent<Image>();
                img.sprite = hpSprite; img.preserveAspect = true; img.raycastTarget = false;
                ((RectTransform)go.transform).sizeDelta = new Vector2(38, 30);
                hpIcons.Add(img);
            }
        }

        ParticleSystem BuildBurst()
        {
            var go = new GameObject("DestroyBurst");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color32(184, 249, 255, 255), new Color32(248, 223, 158, 255));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var emission = ps.emission; emission.rateOverTime = 0;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = particleMaterial;
            r.sortingOrder = 30;
            return ps;
        }

        SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = sprite; sr.sortingOrder = order;
            return sr;
        }

        SpriteRenderer NewLabelBg(string name, Transform parent, Vector3 pos)
        {
            var sr = NewSprite(name, parent, labelSprite, 20);
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.transform.localPosition = pos;
            return sr;
        }

        SpriteRenderer NewEdge(string name, Transform parent, Vector3 pos)
        {
            if (edgeSprite == null) return null;
            var sr = NewSprite(name, parent, edgeSprite, 20);
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.transform.localPosition = pos + new Vector3(0, 0, -0.01f);
            return sr;
        }

        TextMeshPro NewText(string name, string text, float size, Color color, int order)
        {
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(8f, 1f);
            t.sortingOrder = order;
            return t;
        }

        void OnDestroy()
        {
            MusicPlayer.Instance?.SetPitch(1f);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            foreach (var c in clipCache.Values) if (c != null) Destroy(c);
            clipCache.Clear();
        }


        static Color PowerColor(PowerUp p)
        {
            switch (p)
            {
                case PowerUp.ShieldCell: return new Color32(89, 216, 255, 255);
                case PowerUp.TimeBubble: return new Color32(143, 184, 255, 255);
                case PowerUp.RecallBeacon: return new Color32(255, 213, 107, 255);
                case PowerUp.ComboGuard: return new Color32(255, 196, 107, 255);
                default: return new Color32(125, 249, 255, 255);
            }
        }

        static RectTransform UiRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position; rt.sizeDelta = size;
            return rt;
        }

        Image UiImage(string name, Transform parent, Vector2 position, Vector2 size, Color color, Sprite sprite = null)
        {
            var rt = UiRect(name, parent, position, size);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite != null ? sprite : barSprite; image.color = color; image.raycastTarget = false;   // smoke test: every Image has a sprite
            if (sprite != null) image.type = Image.Type.Sliced;
            return image;
        }

        TMP_Text UiText(string name, Transform parent, string value, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var rt = UiRect(name, parent, position, size);
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.fontSize = fontSize; label.text = value; label.color = color;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
            return label;
        }

        void BuildChoiceOverlay()
        {
            var canvas = input.GetComponentInParent<Canvas>().rootCanvas;
            choiceOverlay = UiRect("EclipseChoiceOverlay", canvas.transform, Vector2.zero, Vector2.zero).gameObject;
            var full = (RectTransform)choiceOverlay.transform;
            full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one; full.offsetMin = full.offsetMax = Vector2.zero;
            choiceCanvas = choiceOverlay.AddComponent<CanvasGroup>();
            UiImage("Dim", full, Vector2.zero, Vector2.zero, new Color(0.015f, 0.025f, 0.07f, 0.55f)).rectTransform.anchorMin = Vector2.zero;
            var dim = (RectTransform)full.GetChild(0); dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
            UiText("ChoiceTitle", full, "NHẬT THỰC · CHỌN QUỸ ĐẠO", new Vector2(0, 180), new Vector2(1000, 75), 40, new Color32(255, 196, 107, 255));
            for (int i = 0; i < 2; i++)
            {
                bool dark = i == 1; Color color = dark ? new Color32(201, 160, 255, 255) : new Color32(131, 226, 177, 255);
                var card = UiImage(dark ? "DarkChoiceCard" : "SafeChoiceCard", full, new Vector2(dark ? 230 : -230, 20), new Vector2(420, 220), new Color(0.06f, 0.09f, 0.16f, 0.98f), labelSprite);
                choiceBorders[i] = UiImage("Border", card.transform, Vector2.zero, new Vector2(430, 230), color, edgeSprite != null ? edgeSprite : labelSprite);
                choiceBorders[i].transform.SetAsFirstSibling();
                card.transform.SetAsLastSibling();
                var button = card.gameObject.AddComponent<Button>(); button.targetGraphic = card;
                var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f); colors.pressedColor = color; button.colors = colors;
                button.onClick.AddListener(() => Choose(dark)); choiceButtons[i] = button;
                UiImage("KeyCap", card.transform, new Vector2(-150, 42), new Vector2(72, 72), color, labelSprite);
                UiText("Key", card.transform, dark ? "2" : "1", new Vector2(-150, 42), new Vector2(72, 72), 42, new Color(0.04f, 0.06f, 0.12f));
                UiText("Name", card.transform, dark ? "VÙNG TỐI" : "AN TOÀN", new Vector2(42, 47), new Vector2(280, 60), 31, color);
                UiText("Description", card.transform, dark ? "từ hay sai quay lại\nthiên thạch khó · điểm ×1.5" : "nhịp thường · điểm ×1", new Vector2(0, -48), new Vector2(380, 76), 23, Color.white);
                if (!dark) UiText("DefaultTag", card.transform, "MẶC ĐỊNH", new Vector2(130, -90), new Vector2(140, 34), 16, color);
            }
            UiText("ChoiceHelp", full, "Nhấn phím <b>1</b> hoặc <b>2</b> · hoặc bấm vào thẻ", new Vector2(0, -143), new Vector2(950, 45), 23, Color.white);
            UiImage("CountdownTrack", full, new Vector2(0, -183), new Vector2(520, 7), new Color(0.3f, 0.38f, 0.48f));
            choiceBar = UiImage("CountdownFill", full, new Vector2(0, -183), new Vector2(520, 7), new Color32(255, 196, 107, 255));
            choiceBar.type = Image.Type.Filled; choiceBar.fillMethod = Image.FillMethod.Horizontal;
            choiceCountdown = UiText("ChoiceCountdown", full, "tự chọn An toàn sau 6s", new Vector2(0, -216), new Vector2(600, 40), 19, new Color32(184, 201, 213, 255));
            choiceOverlay.SetActive(false);
        }

        void UpdateChoiceVisuals()
        {
            float left = Mathf.Max(0f, choiceLeft);
            choiceBar.fillAmount = left / EclipseChoiceSeconds;
            int seconds = Mathf.CeilToInt(left);
            if (choiceSeconds != seconds) { choiceSeconds = seconds; choiceCountdown.text = $"tự chọn An toàn sau {seconds}s"; }
            for (int i = 0; i < 2; i++)
            {
                var c = choiceBorders[i].color;
                c.a = MotionSettings.Reduced ? 0.85f : Mathf.Lerp(0.6f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (2f * Mathf.PI / 1.2f)));
                choiceBorders[i].color = c;
            }
        }
        int choiceSeconds = -1;

        /// <summary>Back to full speed over 0.3 s of real time; a pause during the ramp ends it (Resume restores the speed).</summary>
        IEnumerator RestoreTimeScale()
        {
            float from = Time.timeScale;
            for (float t = 0f; t < 0.3f && !MotionSettings.Reduced; t += Time.unscaledDeltaTime)
            {
                if (Session == null || Session.State != SessionState.Playing || choosing) yield break;
                Time.timeScale = Mathf.Lerp(from, DevTimeScale, t / 0.3f);
                yield return null;
            }
            if (Session != null && Session.State == SessionState.Playing && !choosing) Time.timeScale = DevTimeScale;
        }

        IEnumerator HideChoice(bool dark)
        {
            int chosen = dark ? 1 : 0;
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                choiceButtons[chosen].transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Min(1f, t / 0.25f));
                var border = choiceBorders[chosen].color; border.a = Mathf.Clamp01(0.6f + (1f - t / 0.25f) * 0.4f * GameSettings.FlashScale); choiceBorders[chosen].color = border;
                choiceButtons[1 - chosen].targetGraphic.color = new Color(0.06f, 0.09f, 0.16f, 1f - Mathf.Clamp01(t / 0.25f));
                choiceCanvas.alpha = 1f - Mathf.Clamp01((t - 0.25f) / 0.1f) * GameSettings.FlashScale;
                yield return null;
            }
            choiceOverlay.SetActive(false);
            choiceCanvas.alpha = 1f;
            foreach (var button in choiceButtons) { button.transform.localScale = Vector3.one; button.targetGraphic.color = new Color(0.06f, 0.09f, 0.16f, 0.98f); }
            choiceRoutine = null;
        }

        GameObject powerHud;
        GameObject pickupVisual;
        SpriteRenderer activeBolt;
        bool powerVisualsEnded;
        readonly TMP_Text[] powerLabels = new TMP_Text[5];
        readonly Image[] powerDrains = new Image[5];
        readonly Image[] powerSlotImages = new Image[5];
        readonly Image[] powerSlotFrames = new Image[5];
        LineRenderer shieldBarrier;
        SpriteRenderer guardRing, sparkAura, bubbleRing;
        Image bubbleOverlay;
        TMP_Text shieldPips;
        Image shieldSlotIcon;
        int shownCells = -1;
        readonly int[] shownStored = { -1, -1, -1, -1, -1 };
        public int ActivePowerChips => Session == null ? 0 : (Session.ShieldCells > 0 ? 1 : 0) + (BubbleActive ? 1 : 0) + (recallLeft > 0 ? 1 : 0) + (Session.ComboGuards > 0 ? 1 : 0) + (SparkActive ? 1 : 0);
        public bool ShieldBarrierVisible => shieldBarrier != null && shieldBarrier.enabled;
        public bool BubbleOverlayVisible => bubbleOverlay != null && bubbleOverlay.enabled;

        void BuildPowerVisuals()
        {
            var canvas = input.GetComponentInParent<Canvas>().rootCanvas;
            powerHud = UiRect("PowerSlots", canvas.transform, Vector2.zero, Vector2.zero).gameObject;
            var hud = (RectTransform)powerHud.transform;
            hud.anchorMin = hud.anchorMax = new Vector2(0.5f, 0f); hud.anchoredPosition = new Vector2(300, 140);   // bottom band, right of the ship, above the help line
            for (int i = 1; i <= 4; i++)
            {
                var chip = UiImage($"PowerSlot{i}", hud, new Vector2((i - 2.5f) * 94, 0), new Vector2(84, 84), new Color(0.04f, 0.08f, 0.14f, 0.92f), labelSprite);
                powerSlotFrames[i] = chip;
                Sprite icon = i == 1 ? powerBubbleSprite : i == 2 ? powerRecallSprite : i == 3 ? powerGuardSprite : powerSparkSprite;
                powerSlotImages[i] = UiImage("Icon", chip.transform, Vector2.zero, new Vector2(62, 62), Color.white, icon);
                powerSlotImages[i].preserveAspect = true;
                powerSlotImages[i].type = Image.Type.Simple;
                powerLabels[i] = UiText("Count", chip.transform, "", new Vector2(25, -27), new Vector2(42, 25), 18, Color.white);
                UiText("Key", chip.transform, i.ToString(), new Vector2(-29, 29), new Vector2(24, 24), 18, Color.white);
                powerDrains[i] = UiImage("Drain", chip.transform, new Vector2(0, -40), new Vector2(76, 3), PowerColor((PowerUp)i));
                powerDrains[i].type = Image.Type.Filled; powerDrains[i].fillMethod = Image.FillMethod.Horizontal;
            }
            shieldBarrier = new GameObject("ShieldBarrier").AddComponent<LineRenderer>();
            shieldBarrier.transform.SetParent(transform, false); shieldBarrier.positionCount = 2;
            float halfW = Camera.main.orthographicSize * Camera.main.aspect;
            shieldBarrier.SetPosition(0, new Vector3(-halfW, DefenseY + 0.08f)); shieldBarrier.SetPosition(1, new Vector3(halfW, DefenseY + 0.08f));
            shieldBarrier.widthMultiplier = 0.28f; shieldBarrier.sharedMaterial = glowMaterial != null ? glowMaterial : lineMaterial;
            shieldBarrier.sortingOrder = 7; shieldBarrier.enabled = false;
            shieldPips = UiText("ShieldPips", hud, "", new Vector2(258, -14), new Vector2(60, 40), 22, PowerColor(PowerUp.ShieldCell));
            shieldSlotIcon = UiImage("ShieldIcon", hud, new Vector2(222, 10), new Vector2(40, 40), Color.white, powerShieldSprite);
            shieldSlotIcon.type = Image.Type.Simple; shieldSlotIcon.preserveAspect = true;
            shieldPips.gameObject.SetActive(false);
            guardRing = PowerSprite("GuardRing", reticleSprite != null ? reticleSprite : glowSprite, PowerColor(PowerUp.ComboGuard), 2.2f);
            sparkAura = PowerSprite("SparkAura", jamSparkSprite, PowerColor(PowerUp.ChainSpark), 1.8f);
            bubbleRing = PowerSprite("BubbleRing", glowSprite, PowerColor(PowerUp.TimeBubble), 2.7f);
            if (bubbleRing) bubbleRing.color = new Color(0.56f, 0.72f, 1f, 0.35f);
            var bg = UiRect("BubbleOverlay", canvas.transform, Vector2.zero, Vector2.zero);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero; bg.SetAsFirstSibling();
            bubbleOverlay = bg.gameObject.AddComponent<Image>(); bubbleOverlay.sprite = barSprite; bubbleOverlay.color = new Color(0.3f, 0.5f, 1f, 0.18f); bubbleOverlay.raycastTarget = false; bubbleOverlay.enabled = false;
        }

        SpriteRenderer PowerSprite(string name, Sprite sprite, Color color, float size)
        {
            if (sprite == null) return null;
            var sr = NewSprite(name, ship, sprite, 18); sr.color = color;
            sr.transform.localScale = Vector3.one * (size / sprite.bounds.size.x);
            sr.enabled = false;
            return sr;
        }

        void SyncPowerVisuals()
        {
            if (Session == null || powerHud == null || powerVisualsEnded) return;
            if (shownCells != Session.ShieldCells) { shownCells = Session.ShieldCells; shieldPips.text = $"×{shownCells}"; }
            for (int i = 1; i <= 4; i++)
            {
                bool pulse = Time.unscaledTime < powerPulseUntil[i];
                int stored = Stored((PowerUp)i);
                if (shownStored[i] != stored) { shownStored[i] = stored; powerLabels[i].text = stored > 0 ? $"×{stored}" : ""; }   // no string per frame
                powerSlotImages[i].color = new Color(1f, 1f, 1f, stored > 0 ? 1f : 0.35f);
                powerSlotFrames[i].color = Color.Lerp(new Color(0.04f, 0.08f, 0.14f, 0.92f), PowerColor((PowerUp)i), pulse ? 0.35f * GameSettings.FlashScale : 0f);
                powerSlotImages[i].transform.parent.localScale = Vector3.one * (!MotionSettings.Reduced && pulse ? 1.08f : 1f);
            }
            powerDrains[1].fillAmount = Mathf.Clamp01((bubbleUntil - Time.time) / BubbleSeconds);
            powerDrains[2].fillAmount = recallLeft / (float)RecallCharges;
            powerDrains[3].fillAmount = Session.ComboGuards;
            powerDrains[4].fillAmount = Mathf.Clamp01((sparkUntil - Time.time) / SparkSeconds);
            shieldBarrier.enabled = Session.ShieldCells > 0; shieldPips.gameObject.SetActive(Session.ShieldCells > 0); shieldSlotIcon.enabled = Session.ShieldCells > 0;
            bubbleOverlay.enabled = BubbleActive;
            if (guardRing) guardRing.enabled = Session.ComboGuards > 0;
            if (sparkAura) sparkAura.enabled = SparkActive;
            if (bubbleRing) bubbleRing.enabled = BubbleActive;
        }

        void AnimatePowerVisuals()
        {
            if (Session == null || powerHud == null) return;
            if (shieldBarrier.enabled) { var c = PowerColor(PowerUp.ShieldCell); c.a = MotionSettings.Reduced ? 0.35f : 0.3f + 0.1f * Mathf.Sin(Time.time * 2f); shieldBarrier.startColor = shieldBarrier.endColor = c; }
            if (bubbleRing && bubbleRing.enabled) bubbleRing.transform.localScale = Vector3.one * ((MotionSettings.Reduced ? 2.7f : 2.7f + Mathf.Repeat(Time.time * 0.5f, 1f)) / bubbleRing.sprite.bounds.size.x);
            if (guardRing && guardRing.enabled && !MotionSettings.Reduced) guardRing.transform.Rotate(0f, 0f, 35f * Time.deltaTime);
            if (sparkAura && sparkAura.enabled) sparkAura.color = new Color(0.49f, 0.98f, 1f, MotionSettings.Reduced ? 0.45f : 0.35f + 0.25f * Mathf.Sin(Time.time * 20f));   // the ship must stay readable
            if (!MotionSettings.Reduced) foreach (var m in Active) if (m != null && m.RecallGlow != null) { var c = m.RecallGlow.color; c.a = 0.45f + 0.25f * Mathf.Sin(Time.time * 3f); m.RecallGlow.color = c; }
        }

        void SetBubbleTint(MeteorView m, bool active)
        {
            if (m == null || m.Sprite == null) return;
            if (m.BubbleTinted == active) return;
            m.BubbleTinted = active;
            if (m.Combat != null) m.SetProgress(m.Combat.Fraction);
        }

        void AddRecallGlow(MeteorView m)
        {
            if (glowSprite == null) return;
            var glow = NewSprite("RecallGlow", m.SpriteRoot, glowSprite, 9);
            glow.color = new Color(1f, 0.83f, 0.42f, 0.65f);
            glow.transform.localScale = Vector3.one * (2.5f / (m.SpriteRoot.localScale.x * glowSprite.bounds.size.x));
            m.RecallGlow = glow;
        }

        void BlockFlash(Vector3 at)
        {
            if (shieldBarrier != null && GameSettings.FlashScale > 0f) StartCoroutine(BarrierFlash(at));
            if (burst != null && GameSettings.FlashScale > 0f) { burst.transform.position = at; var main = burst.main; var color = PowerColor(PowerUp.ShieldCell); color.a = GameSettings.FlashScale; main.startColor = color; burst.Emit(18); }
        }

        IEnumerator BarrierFlash(Vector3 at)
        {
            if (!MotionSettings.Reduced) StartCoroutine(Flash(at, 2f, PowerColor(PowerUp.ShieldCell), 0.25f));
            for (float t = 0; t < 0.25f; t += Time.deltaTime)
            {
                if (shieldBarrier == null || !shieldBarrier.enabled) yield break;
                var c = PowerColor(PowerUp.ShieldCell); c.a = (1f - t / 0.25f) * GameSettings.FlashScale;
                shieldBarrier.startColor = shieldBarrier.endColor = c;
                yield return null;
            }
        }

        void GuardSaved()
        {
            Toast("GIỮ COMBO đã bảo vệ chuỗi", PowerColor(PowerUp.ComboGuard));
            if (guardRing && !MotionSettings.Reduced && GameSettings.FlashScale > 0f) StartCoroutine(Flash(ship.position, 2.3f, PowerColor(PowerUp.ComboGuard), 0.25f));
        }

        IEnumerator SparkBolt(Vector3 from, Vector3 to)
        {
            if (activeBolt) Destroy(activeBolt.gameObject);
            var bolt = NewSprite("ChainBolt", transform, jamBoltSprite, 25);
            activeBolt = bolt;
            Vector3 d = to - from; bolt.transform.position = (from + to) * 0.5f;
            bolt.transform.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            bolt.transform.localScale = new Vector3(0.35f, d.magnitude / jamBoltSprite.bounds.size.y, 1f);
            var color = PowerColor(PowerUp.ChainSpark); color.a = GameSettings.FlashScale; bolt.color = color;
            yield return new WaitForSeconds(0.25f);
            if (bolt) Destroy(bolt.gameObject);
            if (activeBolt == bolt) activeBolt = null;
        }

        IEnumerator PowerPop(PowerUp p, Color color)
        {
            var canvas = input.GetComponentInParent<Canvas>().rootCanvas;
            if (pickupVisual) Destroy(pickupVisual);
            var root = UiRect("PowerPickup", canvas.transform, new Vector2(0, -160), new Vector2(170, 170));
            pickupVisual = root.gameObject;
            var fade = root.gameObject.AddComponent<CanvasGroup>();
            var ring = UiImage("Ring", root, Vector2.zero, new Vector2(170, 170), color, glowSprite);
            Sprite icon = p == PowerUp.ShieldCell ? powerShieldSprite : p == PowerUp.TimeBubble ? powerBubbleSprite : p == PowerUp.RecallBeacon ? powerRecallSprite : p == PowerUp.ComboGuard ? powerGuardSprite : powerSparkSprite;
            var iconImage = UiImage("Icon", root, Vector2.zero, new Vector2(100, 100), color, icon);
            iconImage.type = Image.Type.Simple; iconImage.preserveAspect = true;
            UiText("Name", root, PowerName(p), new Vector2(0, -105), new Vector2(420, 40), 28, color);
            for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
            {
                if (!root) yield break;   // a newer pickup replaced this one
                float k = Mathf.Clamp01(t / 0.4f);
                root.localScale = Vector3.one * (MotionSettings.Reduced ? 1f : k < 0.5f ? Mathf.Lerp(0.6f, 1.2f, k * 2f) : Mathf.Lerp(1.2f, 1f, (k - 0.5f) * 2f));
                ring.color = new Color(color.r, color.g, color.b, (1f - Mathf.Clamp01((t - 0.4f) / 0.8f)) * GameSettings.FlashScale);
                fade.alpha = MotionSettings.Reduced ? 1f : 1f - Mathf.Clamp01((t - 0.4f) / 0.8f);
                yield return null;
            }
            if (root) { if (pickupVisual == root.gameObject) pickupVisual = null; Destroy(root.gameObject); }
        }

        void ClearPowerVisuals()
        {
            powerVisualsEnded = true;
            if (pickupVisual) Destroy(pickupVisual);
            if (activeBolt) Destroy(activeBolt.gameObject);
            choosing = false; if (choiceOverlay) choiceOverlay.SetActive(false);
            bubbleUntil = sparkUntil = 0f; recallLeft = 0;
            if (shieldBarrier) shieldBarrier.enabled = false;
            if (bubbleOverlay) bubbleOverlay.enabled = false;
            if (guardRing) guardRing.enabled = false;
            if (sparkAura) sparkAura.enabled = false;
            if (bubbleRing) bubbleRing.enabled = false;
            if (powerHud) powerHud.SetActive(false);
            if (shieldPips) shieldPips.gameObject.SetActive(false);
            foreach (var m in Active) SetBubbleTint(m, false);
        }

        // ---------- test hooks (automated verification only) ----------

        /// <summary>Spawns immediately, bypassing the timer. Test/dev use only.</summary>
        public void SpawnNow() { spawnTimer = 0f; TrySpawn(); }

        /// <summary>Moves a meteor onto the defense line. Test/dev use only.</summary>
        public void ForceToLine(MeteorView m) => m.transform.position = new Vector3(m.transform.position.x, DefenseY + m.Radius - 0.01f, 0f);

        public void SelectTarget(int id) => SetTarget(id);
        /// <summary>Puts text in the answer field as if typed (fires the per-meteor draft update).</summary>
        public void TypeDraft(string text) => input.text = text;
        public string CurrentInput => input.text;
        /// <summary>Dev switch -g006TimeScale (verification runs only); 1 in normal play.</summary>
        static float DevTimeScale => Mathf.Clamp(DevArgs.GetFloat(DevCommandLine.Args, "-g006TimeScale", 1f), 0.1f, 8f);
        public void TabForTests() => CycleTarget();
        public string DraftOf(int id) => drafts.TryGetValue(id, out var d) ? d : "";
        public bool PausePanelVisible => pausePanel.activeSelf;
        public bool EndPanelVisible => endPanel.activeSelf;
        public bool ErrorPanelVisible => errorPanel.activeSelf;
    }
}
