using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using MP1.Content;
using MP1.Core;
using MP1.Dev;
using MP1.Pipeline;
using MP1.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MP1.Library
{
    /// <summary>
    /// G-004 Vocabulary Library (S02): discovers local packs, shows real counts and validation state, and selects a
    /// pack + learning mode into <see cref="LearningSession"/>. Packs are parsed once per session and cached.
    /// </summary>
    public class VocabularyLibraryController : MonoBehaviour
    {
        public sealed class Entry
        {
            public string ManifestPath;
            public PackLoadResult Load;
            public PackReport Report;
            public double LoadMs;
            public string DisplayName;
            public bool Imported;
            public string JobId;   // R9: imported packs key their planet and NEW badge on the import job
            public System.DateTime Created;
        }

        [SerializeField] RectTransform listContent;
        [SerializeField] Button rowTemplate;
        [SerializeField] TMP_Text listState, detailTitle, detailStatus, detailCounts, detailMeta, dropHint;
        [SerializeField] Button englishButton, japaneseButton, reviewButton, openButton, rescanButton, showAllButton, playEnglishButton, playJapaneseButton;
        [SerializeField] TMP_Text playHint;
        [SerializeField] TMP_InputField pathInput;
        [SerializeField] TMP_InputField renameInput;   // R10: rename the locked pack in place
        [SerializeField] Button renameButton, titleButton;
        bool renaming; int renameEndFrame = -10;
        [SerializeField] Button importButton, activeJobButton, promoteButton;
        [SerializeField] TMP_Text importStatus;
        [SerializeField] Sprite[] planetSprites;
        [SerializeField] GameObject detailDrawer, drawerActions, drawerPlanet;
        [SerializeField] Image rescanSpinner;
        [SerializeField] AudioClip moveSound, lockSound;
        AudioSource sfx;
        int focusIndex;
        Button backButton;
        float scanShownUntil;
        [SerializeField] Image formingPlanet, formingRing;
        [SerializeField] RectTransform jobFill;   // R10 import progress inside the job button
        [SerializeField] Image jobFillImage;
        [SerializeField] Button learnButton, playButton;
        [SerializeField] Image detailPlanet;
        [SerializeField] Sprite routeDot;
        LearningMode drawerMode = LearningMode.EnglishToVietnamese;
        readonly List<GameObject> lines = new List<GameObject>();
        float nextJobRefresh;

        static Sprite lineSprite;
        static Sprite LineSprite => lineSprite != null ? lineSprite : lineSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        public static readonly Color RowColor = new Color32(16, 40, 60, 255);
        public static readonly Color SelectedRowColor = new Color32(22, 98, 122, 255);
        public static List<Entry> Cache { get; private set; }
        /// <summary>Owner choice (G-004-R1): hide broken/unusable packs by default instead of deleting run evidence.</summary>
        public static bool ShowAll;
        public static string SelectAfterRescan;
        public static void InvalidateCache() => Cache = null;
        public static bool IsFixture(Entry e) => PackAudience.IsDeveloperFixture(e.Load.Pack, e.ManifestPath);
        /// <summary>Default view (D-035/D-036): only packs with gameplay-eligible items that are not developer fixtures.</summary>
        public static bool Usable(Entry e) => e.Report != null && e.Report.EligibleEnglish + e.Report.EligibleJapanese > 0 && !IsFixture(e);
        static Entry selected;
        Task<List<Entry>> scan;
        Task<Entry> opening;
        readonly List<Button> rows = new List<Button>();
        readonly List<Entry> rowEntries = new List<Entry>();

        public static string RepoRoot => MediaPaths.FindUpwards(Application.dataPath, Path.Combine("tests", "fixtures", "b001", "content_pack_states.json"), File.Exists) is string p
            ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(p), "..", "..", "..")) : null;

        /// <summary>User drop folder plus, when run from the repository, the folders that already hold packs.</summary>
        public static List<string> SearchRoots()
        {
            var roots = new List<string> { Path.Combine(Application.persistentDataPath, "ContentPacks") };
            if (DevArgs.Get(DevCommandLine.Args, "-contentPackRoot") is string extra) roots.Add(extra);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (Directory.Exists(Path.Combine(project, "ContentPackFixtures"))) roots.Add(Path.Combine(project, "ContentPackFixtures"));
            // A standalone build sits in <project>/Builds/<name>/: its data folder is one level deeper.
            string buildProject = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            if (Directory.Exists(Path.Combine(buildProject, "ContentPackFixtures"))) roots.Add(Path.Combine(buildProject, "ContentPackFixtures"));
            if (RepoRoot is string repo)
                foreach (var d in new[] { "reports", "docker-output", Path.Combine("tests", "fixtures", "b001") }) roots.Add(Path.Combine(repo, d));
            if (PipelineServices.OutputRoot is string output && !roots.Exists(root => Path.GetFullPath(output).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, System.StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFullPath(output), Path.GetFullPath(root), System.StringComparison.OrdinalIgnoreCase))) roots.Add(output);
            return roots;
        }

        static Entry LoadEntry(string manifest)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var e = new Entry { ManifestPath = manifest, Load = ContentPackReader.Load(manifest), Created = File.Exists(manifest) ? File.GetLastWriteTimeUtc(manifest) : default };
            if (e.Load.Ok) e.Report = PackEligibility.Evaluate(e.Load.Pack);
            e.LoadMs = sw.Elapsed.TotalMilliseconds;
            return e;
        }

        void Start()
        {
            importButton.onClick.AddListener(() => SceneNav.Load("ImportExcel"));
            activeJobButton.onClick.AddListener(() => SceneNav.Load("PipelineJob"));
            promoteButton.onClick.AddListener(() => { if (selected != null) { PackReviewController.ManifestPath = selected.ManifestPath; SceneNav.Load("PackReview"); } });
            englishButton.onClick.AddListener(() => SetDrawerMode(LearningMode.EnglishToVietnamese));
            japaneseButton.onClick.AddListener(() => SetDrawerMode(LearningMode.JapaneseToVietnamese));
            learnButton.onClick.AddListener(() => OpenPreview(drawerMode, false));
            playButton.onClick.AddListener(() => PlayGame(drawerMode));
            reviewButton.onClick.AddListener(() => OpenPreview(LearningMode.EnglishToVietnamese, true));
            openButton.onClick.AddListener(OpenTypedPath);
            if (renameButton != null) renameButton.onClick.AddListener(BeginRename);
            if (titleButton != null) titleButton.onClick.AddListener(BeginRename);
            if (renameInput != null) renameInput.onEndEdit.AddListener(_ => EndRename());
            rescanButton.onClick.AddListener(() => { if (scan != null || Time.unscaledTime < scanShownUntil) return; Cache = null; StartScan(); });   // one scan at a time
            showAllButton.onClick.AddListener(() => { ShowAll = !ShowAll; ShowList(); });
            playEnglishButton.onClick.AddListener(() => PlayGame(LearningMode.EnglishToVietnamese));
            playJapaneseButton.onClick.AddListener(() => PlayGame(LearningMode.JapaneseToVietnamese));
            rowTemplate.gameObject.SetActive(false);
            backButton = GameObject.Find("BackButton")?.GetComponent<Button>();
            foreach (var b in NavButtons()) if (b != null) b.navigation = new Navigation { mode = Navigation.Mode.None };   // arrows follow the screen map in Navigate()
            dropHint.text = $"Thư mục pack của người dùng: <noparse>{Path.Combine(Application.persistentDataPath, "ContentPacks")}</noparse>";
            if (Cache == null) StartScan(); else ShowList();
            ShowDetail(selected);
            CheckImport();
        }

        async void CheckImport()
        {
            importStatus.text = "Đang kiểm tra khả năng nhập Excel…";
            var env = await PipelineServices.Bridge().CheckEnvironment();
            if (!this) return;
            // D-069: Docker Desktop is off while idle; ImportExcel starts it on demand, so that state must not block import.
            bool idle = env.Reason == DockerBridge.DesktopNotRunning;
            importButton.interactable = env.Ok || idle;
            importStatus.text = env.Ok ? "Có thể nhập Excel." : idle ? "Có thể nhập Excel · AI đang tắt, sẽ tự bật khi nhập." : env.Reason; // the reason tells the player what to fix (e.g. install Docker)
            Debug.Log($"G009_ENV ok={env.Ok} reason={env.Reason}"); // build verification: which prerequisite is missing
            activeJobButton.interactable = PipelineServices.Jobs().Active() != null;
            UpdateJobPlanet();
        }

        void StartScan()
        {
            listState.text = "Đang quét bộ từ…";
            scanShownUntil = Time.unscaledTime + 0.9f;   // keep the loading state visible long enough to read, even for a fast scan
            ClearRows();
            var roots = SearchRoots();
            string auto = DevArgs.Get(DevCommandLine.Args, "-g004Pack");
            string starterSource = Application.isEditor ? null : StarterPacks.Source, userPacks = roots[0];   // editor and tests keep the dev library as is
            scan = Task.Run(() =>
            {
                try { int n = starterSource == null ? 0 : StarterPacks.Install(starterSource, userPacks); if (n > 0) Debug.Log($"STARTER_PACKS installed={n}"); }
                catch (System.Exception e) { Debug.LogWarning("STARTER_PACKS failed: " + e.Message); }   // the Library still opens
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var manifests = PackDiscovery.Find(roots);
                if (auto != null && PackDiscovery.ResolveUserPath(auto) is string a && !manifests.Contains(a)) manifests.Insert(0, a);
                var list = new List<Entry>();
                foreach (var m in manifests) list.Add(LoadEntry(m));
                Debug.Log($"G004_PERF scan manifests={manifests.Count} totalMs={sw.Elapsed.TotalMilliseconds:F0}");
                return list;
            });
        }

        void Update()
        {
            bool loading = scan != null || Time.unscaledTime < scanShownUntil;
            if (rescanSpinner != null)
            {
                rescanSpinner.gameObject.SetActive(loading);
                if (loading && !MotionSettings.Reduced) rescanSpinner.transform.Rotate(0, 0, -360f * Time.unscaledDeltaTime);
            }
            if (loading && rescanButton.GetComponent<ButtonFx>() is ButtonFx fx) fx.Pulse();   // shimmer runs inside the button while scanning
            SetLabel(rescanButton, loading ? "      Đang quét…" : "Quét lại");
            if (Time.unscaledTime >= nextJobRefresh) { nextJobRefresh = Time.unscaledTime + 1f; UpdateJobPlanet(); }
            if (jobFill != null && activeJobButton.gameObject.activeSelf)
            {
                float w = ((RectTransform)activeJobButton.transform).rect.width;
                jobShown = MotionSettings.Reduced ? jobTarget : Mathf.Lerp(jobShown, jobTarget, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
                jobFill.sizeDelta = new Vector2(w * jobShown, 0);
                if (jobFillImage != null) jobFillImage.color = new Color(0.35f, 0.85f, 1f, MotionSettings.Reduced ? 0.6f : 0.5f + 0.15f * Mathf.Sin(Time.unscaledTime * 4f));
            }
            if (formingPlanet != null && formingPlanet.gameObject.activeSelf)
                formingPlanet.transform.localScale = Vector3.one * (MotionSettings.Reduced ? 1f : 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 3f));
            // Owner R7c: arrows scan the chart (focus + tick), Enter locks the focused planet, Enter again opens its flashcards.
            // Only while focus is on the chart, so arrows still walk the buttons when one of them has focus.
            var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool onChart = current == null || current.GetComponent<PlanetNode>() != null;
            bool onNav = current != null && current.GetComponent<Button>() is Button cb && System.Array.IndexOf(NavButtons(), cb) >= 0;
            if (renaming) SceneNav.BlockEscapeFrame = Time.frameCount + 1;   // Esc cancels the rename, it does not leave the Library
            if (!pathInput.isFocused && !renaming && Time.frameCount > renameEndFrame + 1 && (onChart || onNav))
            {
                var d = Input.GetKeyDown(KeyCode.UpArrow) ? Vector2Int.up : Input.GetKeyDown(KeyCode.DownArrow) ? Vector2Int.down
                      : Input.GetKeyDown(KeyCode.LeftArrow) ? Vector2Int.left : Input.GetKeyDown(KeyCode.RightArrow) ? Vector2Int.right : Vector2Int.zero;
                if (d != Vector2Int.zero) Navigate(current, d);
                if (current == null && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) Confirm();   // a focused row gets Enter through Submit instead
            }
            if (scan != null && scan.IsCompleted)
            {
                Cache = scan.IsFaulted ? new List<Entry>() : scan.Result;
                if (scan.IsFaulted) Debug.LogException(scan.Exception);
                scan = null;
                foreach (var e in Cache) Debug.Log($"G004_PERF pack={Short(e)} state={e.Load.State} items={e.Report?.Total ?? 0} ready={e.Report?.Ready ?? 0} en={e.Report?.EligibleEnglish ?? 0} ja={e.Report?.EligibleJapanese ?? 0} loadMs={e.LoadMs:F1}");
                ShowList();
                AutoSelect();
                if (SelectAfterRescan != null)
                {
                    var target = Cache.Find(c => string.Equals(c.ManifestPath, SelectAfterRescan, System.StringComparison.OrdinalIgnoreCase));
                    if (target != null) Select(target);
                    SelectAfterRescan = null;
                }
            }
            if (opening != null && opening.IsCompleted)
            {
                var e = opening.Result;
                var jobs = PipelineServices.Jobs().All();
                e.DisplayName = DisplayName(e, jobs, PipelineServices.OutputRoot);
                var ij = ImportFor(e, jobs, PipelineServices.OutputRoot); e.Imported = ij != null; e.JobId = ij?.job_id;
                e.DisplayName = CustomName(e) ?? e.DisplayName;
                opening = null;
                if (!Cache.Exists(c => string.Equals(c.ManifestPath, e.ManifestPath, System.StringComparison.OrdinalIgnoreCase))) Cache.Insert(0, e);
                ShowList();
                Select(e);
            }
        }

        void AutoSelect()
        {
            string auto = DevArgs.Get(DevCommandLine.Args, "-g004Pack");
            if (auto == null || !(PackDiscovery.ResolveUserPath(auto) is string m)) return;
            var e = Cache.Find(c => string.Equals(c.ManifestPath, m, System.StringComparison.OrdinalIgnoreCase));
            if (e == null) return;
            Select(e);
            OpenDrawer();   // -g004Pack: show the selected pack like a click would
            string preview = DevArgs.Get(DevCommandLine.Args, "-g004Preview");
            var mode = string.Equals(DevArgs.Get(DevCommandLine.Args, "-g004Mode"), "JA", System.StringComparison.OrdinalIgnoreCase) ? LearningMode.JapaneseToVietnamese : LearningMode.EnglishToVietnamese;
            if (preview != null && e.Report != null) OpenPreview(mode, preview == "review");
            string play = DevArgs.Get(DevCommandLine.Args, "-g006Play");
            if (play != null && e.Report != null) PlayGame(string.Equals(play, "JA", System.StringComparison.OrdinalIgnoreCase) ? LearningMode.JapaneseToVietnamese : LearningMode.EnglishToVietnamese);
        }

        void OpenTypedPath()
        {
            string m = PackDiscovery.ResolveUserPath(pathInput.text);
            if (m == null) { listState.text = "Không thấy manifest content_pack*.json tại đường dẫn này (hoặc thư mục có nhiều manifest)."; return; }
            listState.text = "Đang mở pack…";
            opening = Task.Run(() => LoadEntry(m));
        }

        void ClearRows()
        {
            foreach (var r in rows) Destroy(r.gameObject);
            foreach (var line in lines) Destroy(line);
            lines.Clear();
            rows.Clear();
            rowEntries.Clear();
        }

        void ShowList()
        {
            ClearRows();
            if (Cache == null) return;
            NameEntries(Cache, PipelineServices.Jobs().All(), PipelineServices.OutputRoot);
            int usable = Cache.FindAll(Usable).Count, hidden = Cache.FindAll(e => !Usable(e) && !e.Imported).Count;
            SetLabel(showAllButton, ShowAll ? "Chỉ hiện bộ từ sẵn sàng" : "Hiện tất cả bộ từ");
            listState.text = Cache.Count == 0 ? "Chưa có bộ từ nào. Hãy nhập từ Excel để bắt đầu."
                : ShowAll ? $"{Cache.Count} bộ từ"
                : usable == 0 ? "Chưa có bộ từ nào sẵn sàng để học."
                : $"{usable} bộ từ sẵn sàng để học.";
            // Chart rule (owner R7): newest pack at the top, flying down the route; planet size grows with word count.
            var ordered = new List<Entry>(Cache);
            ordered.Sort((a, b) => b.Created != a.Created ? b.Created.CompareTo(a.Created) : string.CompareOrdinal(a.ManifestPath, b.ManifestPath));
            foreach (var e in ordered)
            {
                if (!ShowAll && !Usable(e) && !e.Imported && e != selected) continue;
                var row = Instantiate(rowTemplate, listContent);
                row.gameObject.SetActive(true);
                row.name = "PackRow";
                row.GetComponentInChildren<TMP_Text>().text = RowText(e);
                int index = rows.Count;
                var rt = (RectTransform)row.transform;
                rt.anchoredPosition = PlanetPosition(index);
                if (row.transform.Find("Planet") is Transform planet)
                {
                    var image = planet.GetComponent<Image>();
                    image.sprite = PlanetFor(PlanetKey(e), planetSprites);
                    image.color = Usable(e) ? Color.white : new Color(1, 1, 1, 0.4f);
                }
                var entry = e;
                int rowIndex = index;
                if (row.transform.Find("NewBadge") is Transform badge) badge.gameObject.SetActive(IsNew(e));
                row.onClick.AddListener(() => { focusIndex = rowIndex; if (EnterHeld()) Confirm(); else { Select(entry); OpenDrawer(); Play(lockSound); Seen(entry); } });
                row.navigation = new Navigation { mode = Navigation.Mode.None };   // the chart handles arrows itself
                if (row.GetComponent<PlanetNode>() is PlanetNode node) { int seed = PlanetIndex(PlanetKey(e), 997); node.Setup(PlanetSize(e), seed, seed % 3 == 0); }
                rows.Add(row);
                rowEntries.Add(entry);
                if (index > 0) lines.Add(Route(PlanetPosition(index - 1) + NodeCenter, PlanetPosition(index) + NodeCenter));
            }
            listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, Mathf.Max(700, rows.Count * RowStep + 80));
            if (rows.Count > 0) EventSystem.current.SetSelectedGameObject(rows[Mathf.Max(0, rowEntries.IndexOf(selected))].gameObject);   // focus follows the locked target
            MarkSelected();
        }

        public static int PlanetIndex(string packId, int count)
        {
            if (count <= 0) return -1;
            unchecked { uint hash = 2166136261; foreach (char c in packId ?? "") { hash ^= c; hash *= 16777619; } return (int)(hash % count); }
        }

        const string NamePrefix = "mp1.pack_name:";
        public static string CustomName(Entry e) { string n = PlayerPrefs.GetString(NamePrefix + PlanetKey(e), ""); return n.Length > 0 ? n : null; }

        /// <summary>Owner name for a pack: trimmed, one line, no markup brackets, at most 48 characters; empty restores the default.</summary>
        public static string CleanName(string raw)
        {
            var b = new StringBuilder();
            foreach (char c in raw ?? "") if (!char.IsControl(c) && c != '<' && c != '>') b.Append(c);
            string n = b.ToString().Trim();
            return n.Length > 48 ? n.Substring(0, 48).TrimEnd() : n;
        }

        void BeginRename()
        {
            if (selected == null || renameInput == null || renaming) return;
            renaming = true;
            renameInput.gameObject.SetActive(true);
            detailTitle.gameObject.SetActive(false);
            renameInput.text = selected.DisplayName ?? Short(selected);
            renameInput.ActivateInputField(); renameInput.Select();
        }

        void EndRename()
        {
            if (!renaming) return;
            renaming = false; renameEndFrame = Time.frameCount;   // the Enter that saved must not also open the flashcards
            string name = CleanName(renameInput.text), key = NamePrefix + PlanetKey(selected);
            var jobs = PipelineServices.Jobs().All();
            if (name.Length == 0 || name == DisplayName(selected, jobs, PipelineServices.OutputRoot)) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, name);
            PlayerPrefs.Save();
            selected.DisplayName = CustomName(selected) ?? DisplayName(selected, jobs, PipelineServices.OutputRoot);
            if (PlayerPrefs.GetString("LastPackManifest", "") == selected.ManifestPath) PlayerPrefs.SetString("LastPackName", selected.DisplayName);   // menu "Tiếp tục" follows the new name
            renameInput.gameObject.SetActive(false);
            detailTitle.gameObject.SetActive(true);
            ShowDetail(selected); MarkSelected();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void RenameSelected(string name) { BeginRename(); renameInput.text = name; EndRename(); }

        public static string PlanetKey(Entry e) => e.JobId ?? e.Load.Pack?.PackId ?? e.ManifestPath;

        // R9: a freshly imported planet is NEW until the player locks onto it once (kept across sessions).
        const string SeenKey = "mp1.seen_imports";
        static HashSet<string> SeenSet() => new HashSet<string>(PlayerPrefs.GetString(SeenKey, "").Split('|'));
        public static bool IsNew(Entry e) => e.Imported && e.JobId != null && !SeenSet().Contains(e.JobId);

        void Seen(Entry e)
        {
            if (!IsNew(e)) return;
            var set = SeenSet(); set.Add(e.JobId); set.Remove("");
            PlayerPrefs.SetString(SeenKey, string.Join("|", set)); PlayerPrefs.Save();
            int at = rowEntries.IndexOf(e);
            if (at >= 0 && rows[at].transform.Find("NewBadge") is Transform badge) badge.gameObject.SetActive(false);
            MarkSelected();
        }

        public static Sprite PlanetFor(string packId, Sprite[] sprites) => sprites == null || sprites.Length == 0 ? null : sprites[PlanetSlot(packId, sprites.Length)];

        // R10: each pack keeps one planet for good; a new pack takes the first sprite no other pack holds (owner: no duplicates).
        const string PlanetSlotsKey = "mp1.planet_slots";

        public static int PlanetSlot(string key, int count)
        {
            if (count <= 0) return -1;
            key = (key ?? "").Replace('\n', ' ').Replace('\t', ' ');
            var slots = new Dictionary<string, int>();
            foreach (var line in PlayerPrefs.GetString(PlanetSlotsKey, "").Split('\n'))
            {
                var parts = line.Split('\t');
                if (parts.Length == 2 && int.TryParse(parts[1], out int v)) slots[parts[0]] = v;
            }
            if (slots.TryGetValue(key, out int slot) && slot >= 0 && slot < count) return slot;
            var used = new HashSet<int>(slots.Values);
            int start = PlanetIndex(key, count);
            slot = start;
            for (int k = 0; k < count; k++) if (!used.Contains((start + k) % count)) { slot = (start + k) % count; break; }   // all taken: reuse the hash slot
            slots[key] = slot;
            var text = new StringBuilder();
            foreach (var kv in slots) text.Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
            PlayerPrefs.SetString(PlanetSlotsKey, text.ToString()); PlayerPrefs.Save();
            return slot;
        }
        const float RowStep = 200f;
        static readonly Vector2 NodeCenter = new Vector2(100, -100);   // planet centre inside a PackRow
        static Vector2 PlanetPosition(int index) => new Vector2(index % 2 == 0 ? 40 : 420, -30 - index * RowStep);   // zig-zag flight route

        static float PlanetSize(Entry e) => Mathf.Lerp(104, 168, Mathf.InverseLerp(5, 60, e.Report?.Total ?? 0));

        /// <summary>Dotted route between two planets; the container keeps the ConstellationLine name the tests look for.</summary>
        GameObject Route(Vector2 from, Vector2 to)
        {
            var line = new GameObject("ConstellationLine", typeof(RectTransform));
            line.transform.SetParent(listContent, false); line.transform.SetAsFirstSibling();
            var rect = (RectTransform)line.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            float length = Vector2.Distance(from, to);
            int dots = Mathf.FloorToInt(length / 22f);
            for (int k = 1; k < dots; k++)
            {
                var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                dot.transform.SetParent(line.transform, false);
                dot.sprite = routeDot != null ? routeDot : LineSprite; dot.raycastTarget = false;
                float t = k / (float)dots;
                dot.color = new Color(0.35f, 0.85f, 1f, 0.18f + 0.3f * Mathf.Sin(t * Mathf.PI));   // brighter mid-route, fading into each planet's halo
                var r = dot.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.sizeDelta = new Vector2(7, 7);
                r.anchoredPosition = Vector2.Lerp(from, to, t);
            }
            return line;
        }

        /// <summary>Arrow keys: move the scan focus along the route without locking (tick on every step).</summary>
        public void MovePlanet(int delta)
        {
            if (rows.Count == 0) return;
            int from = EventSystem.current.currentSelectedGameObject is GameObject g && rows.FindIndex(r => r.gameObject == g) is int f && f >= 0 ? f : Mathf.Max(0, rowEntries.IndexOf(selected));
            focusIndex = Mathf.Clamp(from + delta, 0, rows.Count - 1);
            if (focusIndex != from) Play(moveSound);
            EventSystem.current.SetSelectedGameObject(rows[focusIndex].gameObject);
            var scroll = listContent.GetComponentInParent<ScrollRect>();
            if (scroll != null && rows.Count > 1) scroll.verticalNormalizedPosition = 1f - focusIndex / (float)(rows.Count - 1);
        }

        /// <summary>Enter: lock the focused planet; Enter on the planet already locked opens its flashcards.</summary>
        public void Confirm()
        {
            if (rows.Count == 0) return;
            var entry = rowEntries[Mathf.Clamp(focusIndex, 0, rows.Count - 1)];
            if (entry == selected && learnButton.interactable) { Play(lockSound); OpenPreview(drawerMode, false); return; }
            Select(entry);
            OpenDrawer();
            Play(lockSound);
            Seen(entry);
        }

        Button[] NavButtons() => new[] { backButton, importButton, activeJobButton, rescanButton, englishButton, japaneseButton, learnButton, playButton };

        static bool CanFocus(Button b) => b != null && b.gameObject.activeInHierarchy && b.interactable;

        bool FocusFirst(params Button[] options)
        {
            foreach (var b in options) if (CanFocus(b)) { EventSystem.current.SetSelectedGameObject(b.gameObject); return true; }
            return false;
        }

        bool FocusChart()
        {
            if (rows.Count == 0) return false;
            focusIndex = Mathf.Clamp(focusIndex, 0, rows.Count - 1);
            Play(moveSound);
            EventSystem.current.SetSelectedGameObject(rows[focusIndex].gameObject);
            return true;
        }

        /// <summary>
        /// Owner R7d keyboard map. Chart: up/down along the route, up from the top planet to Rescan, right into the target
        /// console. Header: Back · Import · Job left/right, down into the chart or console. Console: EN|JA over Learn over Play,
        /// left back to the chart. Disabled or hidden buttons are skipped.
        /// </summary>
        public void Navigate(GameObject current, Vector2Int d)
        {
            if (current == null || current.GetComponent<PlanetNode>() != null)
            {
                int row = current == null ? -1 : rows.FindIndex(r => r.gameObject == current);
                if (d.y > 0 && row <= 0) { FocusFirst(rescanButton, backButton); return; }
                if (d.y != 0) { MovePlanet(-d.y); return; }
                if (d.x > 0) FocusFirst(learnButton, englishButton, japaneseButton, playButton, importButton);
                else FocusFirst(backButton);
                return;
            }
            var c = current.GetComponent<Button>();
            if (c == backButton) { if (d.x > 0) FocusFirst(importButton, activeJobButton); else if (d.y < 0) { if (!FocusFirst(rescanButton)) FocusChart(); } }
            else if (c == importButton) { if (d.x < 0) FocusFirst(backButton); else if (d.x > 0) FocusFirst(activeJobButton); else if (d.y < 0) { if (!FocusFirst(englishButton, japaneseButton, learnButton, playButton)) FocusChart(); } }
            else if (c == activeJobButton) { if (d.x < 0) FocusFirst(importButton, backButton); else if (d.y < 0) { if (!FocusFirst(japaneseButton, englishButton, learnButton, playButton)) FocusChart(); } }
            else if (c == rescanButton) { if (d.y < 0) FocusChart(); else if (d.y > 0) FocusFirst(backButton); else if (d.x > 0) FocusFirst(englishButton, learnButton, importButton); else if (d.x < 0) FocusChart(); }
            else if (c == englishButton) { if (d.x > 0) FocusFirst(japaneseButton); else if (d.x < 0) FocusChart(); else if (d.y < 0) FocusFirst(learnButton, playButton); else FocusFirst(importButton); }
            else if (c == japaneseButton) { if (d.x < 0) FocusFirst(englishButton); else if (d.y < 0) FocusFirst(learnButton, playButton); else if (d.y > 0) FocusFirst(activeJobButton, importButton); }
            else if (c == learnButton) { if (d.y > 0) FocusFirst(englishButton, japaneseButton); else if (d.y < 0) FocusFirst(playButton); else if (d.x < 0) FocusChart(); }
            else if (c == playButton) { if (d.y > 0) FocusFirst(learnButton, englishButton, japaneseButton); else if (d.x < 0) FocusChart(); }
        }

        static bool EnterHeld() => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

        void Play(AudioClip clip)
        {
            if (clip == null) return;
            if (sfx == null) { sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.volume = 0.4f; }
            sfx.PlayOneShot(clip);
        }

        float jobTarget, jobShown, nextJobPoll;
        bool polling;

        /// <summary>R10: the Library refreshes the job state itself, so a finished job stops showing as running here.</summary>
        async void PollJob(ImportJob job)
        {
            if (polling || job == null || Time.unscaledTime < nextJobPoll) return;
            polling = true; nextJobPoll = Time.unscaledTime + 5f;
            try { await new JobMonitor(PipelineServices.Bridge(), PipelineServices.Jobs(), PipelineServices.OutputRoot).Refresh(job); }
            catch (System.Exception e) { Debug.LogWarning("Library job poll: " + e.Message); }
            finally { polling = false; }
        }

        void UpdateJobPlanet()
        {
            var job = PipelineServices.Jobs().Active();
            PollJob(job);
            activeJobButton.gameObject.SetActive(job != null);   // R10: no job, no button
            activeJobButton.interactable = job != null;
            if (formingPlanet != null) formingPlanet.gameObject.SetActive(job != null);
            if (job == null) return;
            var progress = !string.IsNullOrEmpty(PipelineServices.OutputRoot) && !string.IsNullOrEmpty(job.run_id) && DockerBridge.ValidRunDir(job.run_id)
                ? RunProgress.Read(Path.Combine(PipelineServices.OutputRoot, job.run_id)) : null;
            int total = Mathf.Max(1, progress?.Total > 0 ? progress.Total : job.item_count);
            float fraction = progress == null ? 0f : progress.Fraction(total);
            SetLabel(activeJobButton, $"Đang tạo bộ từ · {Mathf.RoundToInt(fraction * 100)}%");
            if (formingRing != null) formingRing.fillAmount = fraction;
            jobTarget = fraction;
        }

        static string Short(Entry e)
        {
            string folder = Path.GetFileName(Path.GetDirectoryName(e.ManifestPath));
            // A named folder (starter packs, packs a player dropped in) is the name; pipeline folders are content_pack*.
            if (e.Load.Pack == null || !folder.StartsWith("content_pack", System.StringComparison.OrdinalIgnoreCase)) return folder;
            return $"{e.Load.Pack.PackId.Substring(0, 13)}… v{e.Load.Pack.PackVersion}";
        }

        public static string DisplayName(Entry e, List<ImportJob> jobs, string outputRoot)
        {
            var job = ImportFor(e, jobs, outputRoot);
            if (job == null || string.IsNullOrEmpty(job.workbook_name)) return Short(e);
            string name = Path.GetFileNameWithoutExtension(job.workbook_name);
            int duplicates = jobs.FindAll(j => string.Equals(Path.GetFileNameWithoutExtension(j.workbook_name), name, System.StringComparison.OrdinalIgnoreCase)).Count;
            return duplicates > 1 && System.DateTime.TryParse(job.started_utc, out var started)
                ? name + " · " + started.ToLocalTime().ToString("dd/MM HH:mm") : name;
        }

        static void NameEntries(List<Entry> entries, List<ImportJob> jobs, string outputRoot)
        {
            foreach (var entry in entries)
            {
                entry.DisplayName = DisplayName(entry, jobs, outputRoot);
                var ij = ImportFor(entry, jobs, outputRoot); entry.Imported = ij != null; entry.JobId = ij?.job_id;
                entry.DisplayName = CustomName(entry) ?? entry.DisplayName;
            }
        }

        static ImportJob ImportFor(Entry e, List<ImportJob> jobs, string outputRoot)
        {
            if (string.IsNullOrEmpty(outputRoot)) return null;
            string root = Path.GetFullPath(outputRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string path = Path.GetFullPath(e.ManifestPath);
            if (!path.StartsWith(root, System.StringComparison.OrdinalIgnoreCase)) return null;
            string run = path.Substring(root.Length).Split(Path.DirectorySeparatorChar)[0];
            return jobs.Find(j => j.run_id == run && run.StartsWith("run-", System.StringComparison.Ordinal));
        }

        static string Where(Entry e)
        {
            string repo = RepoRoot, p = e.ManifestPath;
            return repo != null && p.StartsWith(repo, System.StringComparison.OrdinalIgnoreCase) ? p.Substring(repo.Length).TrimStart('\\', '/').Replace('\\', '/') : p;
        }

        static string StateLabel(Entry e)
        {
            switch (e.Load.State)
            {
                case PackLoadState.MissingManifest: return "<color=#FF9B9B>Không đọc được manifest</color>";
                case PackLoadState.Malformed: return "<color=#FF9B9B>Manifest lỗi JSON</color>";
                case PackLoadState.UnsupportedVersion: return "<color=#F2D4A7>Phiên bản chưa hỗ trợ</color>";
                case PackLoadState.Invalid: return "<color=#FF9B9B>Manifest không hợp lệ</color>";
            }
            switch (e.Report.Summary)
            {
                case PackSummary.Valid: return "<color=#83E2B1>Hợp lệ · có mục dùng được</color>";
                case PackSummary.MissingMedia: return "<color=#F2D4A7>Thiếu hoặc hỏng media</color>";
                default: return "<color=#F2D4A7>Hợp lệ · 0 mục dùng được cho game</color>";
            }
        }

        static string RowText(Entry e)
        {
            var r = e.Report;
            if (r == null) return $"<b><noparse>{e.DisplayName ?? Short(e)}</noparse></b>\nKhông mở được bộ từ";
            var mode = r.EligibleEnglish > 0 ? LearningMode.EnglishToVietnamese : LearningMode.JapaneseToVietnamese;
            int total = mode == LearningMode.EnglishToVietnamese ? r.EligibleEnglish : r.EligibleJapanese;
            int known = Game.MasteryStore.KnownCount(r.Pack.PackId, LearningModes.Id(mode), r.Items.FindAll(it => it.EligibleFor(mode)).ConvertAll(it => it.Item.ItemId));
            return $"<b><noparse>{e.DisplayName ?? Short(e)}</noparse></b>\n{known}/{total} từ đã thuộc";
        }

        public void Select(Entry e)
        {
            bool wasListed = rowEntries.Contains(e);
            selected = e;
            if (!wasListed && Cache != null) ShowList(); // a hidden pack opened by path or switch stays visible
            MarkSelected();
            int at = rowEntries.IndexOf(e);
            if (at >= 0) focusIndex = at;
            if (at >= 0 && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(rows[at].gameObject);   // only the locked target shows lock-on brackets
            ShowDetail(e);
        }

        public void OpenDrawer()
        {
            if (selected != null && detailDrawer != null) detailDrawer.SetActive(true);
        }

        void ShowDetail(Entry e)
        {
            bool has = e?.Report != null;
            string output = PipelineServices.OutputRoot;
            promoteButton.interactable = has && e.Report.Items.Exists(i => i.Item.Status == "needs_review" && i.Item.TechnicalIntegrity == "pass") && output != null &&
                Path.GetFullPath(e.ManifestPath).StartsWith(Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, System.StringComparison.OrdinalIgnoreCase);
            englishButton.interactable = has && e.Report.EligibleEnglish > 0;
            japaneseButton.interactable = has && e.Report.EligibleJapanese > 0;
            if (has && (drawerMode == LearningMode.EnglishToVietnamese ? e.Report.EligibleEnglish == 0 : e.Report.EligibleJapanese == 0))
                drawerMode = e.Report.EligibleEnglish > 0 ? LearningMode.EnglishToVietnamese : LearningMode.JapaneseToVietnamese;
            UpdateDrawerActions();
            reviewButton.interactable = has;
            UpdatePlay(e);
            if (drawerActions != null) drawerActions.SetActive(e != null);
            if (drawerPlanet != null) drawerPlanet.SetActive(e != null);
            if (e == null)
            {
                // Owner R7b: the target console stays on screen and explains what to do before anything is locked.
                detailTitle.text = "Chưa khóa mục tiêu";
                detailStatus.text = "<color=#8FB3C8>Đang chờ lệnh…</color>";
                detailCounts.text = "Chọn một hành tinh trên bản đồ sao để xem bộ từ và bắt đầu học.\n\n" +
                    "<color=#59D8FF>›</color> Rê chuột để quét hành tinh\n" +
                    "<color=#59D8FF>›</color> Bấm để khóa mục tiêu\n" +
                    "<color=#59D8FF>›</color> Phím ↑ ↓ để quét, Enter để khóa, Enter lần nữa để học\n" +
                    "<color=#59D8FF>›</color> Chưa có bộ từ? Bấm <b>Nhập từ Excel</b>";
                detailMeta.text = "";
                return;
            }
            detailTitle.text = $"<noparse>{e.DisplayName ?? Short(e)}</noparse>";
            if (detailPlanet != null) detailPlanet.sprite = PlanetFor(PlanetKey(e), planetSprites);
            detailStatus.text = has ? "Sẵn sàng học" : "Bộ từ cần kiểm tra";
            if (!has)
            {
                var sb = new StringBuilder();
                foreach (var err in e.Load.Errors.GetRange(0, Mathf.Min(6, e.Load.Errors.Count))) sb.AppendLine("• <noparse>" + err + "</noparse>");
                if (e.Load.Errors.Count > 6) sb.AppendLine($"… và {e.Load.Errors.Count - 6} lỗi khác");
                detailCounts.text = sb.ToString();
                detailMeta.text = $"<noparse>{e.Load.Pack?.PackId}\n{Where(e)}</noparse>";
                return;
            }
            var r = e.Report;
            int knownEn = Game.MasteryStore.KnownCount(r.Pack.PackId, LearningModes.Id(LearningMode.EnglishToVietnamese), r.Items.FindAll(it => it.EligibleFor(LearningMode.EnglishToVietnamese)).ConvertAll(it => it.Item.ItemId));
            int knownJa = Game.MasteryStore.KnownCount(r.Pack.PackId, LearningModes.Id(LearningMode.JapaneseToVietnamese), r.Items.FindAll(it => it.EligibleFor(LearningMode.JapaneseToVietnamese)).ConvertAll(it => it.Item.ItemId));
            detailCounts.text = $"English: <b>{knownEn}/{r.EligibleEnglish} từ đã thuộc</b>\n日本語: <b>{knownJa}/{r.EligibleJapanese} từ đã thuộc</b>";
            var history = Game.LearningHistory.Read();
            var last = history.FindLast(h => h.pack_id == r.Pack.PackId);
            detailCounts.text += $"\n{r.Total} từ · EN {r.EligibleEnglish} · JA {r.EligibleJapanese}\nChơi gần nhất: {(last == null ? "Chưa chơi" : System.DateTime.Parse(last.ended_utc).ToLocalTime().ToString("dd/MM/yyyy"))}";
            detailMeta.text = $"<noparse>{r.Pack.PackId}</noparse> · contract v{r.Pack.ContractVersion} · pack_version {r.Pack.PackVersion} · test_only {r.Pack.TestOnly}\n" +
                              $"ready {r.Ready} · needs_review {r.NeedsReview} · failed {r.Failed} · ready nhưng không dùng được {r.ReadyUnplayable}\n" +
                              $"Tải + kiểm tra: {e.LoadMs:F0} ms\n<noparse>{Where(e)}</noparse>";
        }

        void SetDrawerMode(LearningMode mode) { drawerMode = mode; UpdateDrawerActions(); }

        void UpdateDrawerActions()
        {
            bool has = selected?.Report != null;
            int count = !has ? 0 : drawerMode == LearningMode.EnglishToVietnamese ? selected.Report.EligibleEnglish : selected.Report.EligibleJapanese;
            int min = new Game.GameConfig().MinEligibleItems;
            learnButton.interactable = count > 0;
            playButton.interactable = has && !IsFixture(selected) && count >= min;
            englishButton.image.color = drawerMode == LearningMode.EnglishToVietnamese ? SelectedRowColor : RowColor;
            japaneseButton.image.color = drawerMode == LearningMode.JapaneseToVietnamese ? SelectedRowColor : RowColor;
        }

        /// <summary>Selected pack stays marked independently of keyboard focus.</summary>
        void MarkSelected()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = rowEntries[i] == selected;
                if (rows[i].GetComponent<PlanetNode>() is PlanetNode node) node.Selected = on;
                var label = rows[i].GetComponentInChildren<TMP_Text>();
                string sector = $"SEC-{i + 1:00}" + (IsNew(rowEntries[i]) ? " · <color=#FFC857>MỚI</color>" : "");
                label.text = (on ? $"<size=72%><color=#59D8FF>{sector} · ĐANG CHỌN</color></size>\n" : $"<size=72%><color=#5F86A0>{sector}</color></size>\n") + RowText(rowEntries[i]);
                if (rows[i].transform.Find("MasteryRing") is Transform ring) ring.GetComponent<TMP_Text>().text = rowEntries[i].Report == null ? "" : RowMastery(rowEntries[i]);
                if (rows[i].transform.Find("MasteryArc") is Transform arc) arc.GetComponent<Image>().fillAmount = rowEntries[i].Report == null ? 0f : RowMasteryFraction(rowEntries[i]);
            }
            int sel = rowEntries.IndexOf(selected);
            var scroll = listContent.GetComponentInParent<ScrollRect>();
            if (sel >= 0 && scroll != null && rows.Count > 1)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 1f - sel / (float)(rows.Count - 1); // keep the selected pack visible
            }
        }

        static string RowMastery(Entry e)
        {
            var r = e.Report;
            var mode = r.EligibleEnglish > 0 ? LearningMode.EnglishToVietnamese : LearningMode.JapaneseToVietnamese;
            int total = mode == LearningMode.EnglishToVietnamese ? r.EligibleEnglish : r.EligibleJapanese;
            int known = Game.MasteryStore.KnownCount(r.Pack.PackId, LearningModes.Id(mode), r.Items.FindAll(it => it.EligibleFor(mode)).ConvertAll(it => it.Item.ItemId));
            return $"◌ {known}/{total}";
        }

        static float RowMasteryFraction(Entry e)
        {
            var r = e.Report;
            var mode = r.EligibleEnglish > 0 ? LearningMode.EnglishToVietnamese : LearningMode.JapaneseToVietnamese;
            int total = mode == LearningMode.EnglishToVietnamese ? r.EligibleEnglish : r.EligibleJapanese;
            return total == 0 ? 0 : (float)Game.MasteryStore.KnownCount(r.Pack.PackId, LearningModes.Id(mode), r.Items.FindAll(it => it.EligibleFor(mode)).ConvertAll(it => it.Item.ItemId)) / total;
        }

        /// <summary>Play needs the start gate's minimum of eligible items and no developer fixture (G-006.1).</summary>
        void UpdatePlay(Entry e)
        {
            int min = new Game.GameConfig().MinEligibleItems;
            bool fixture = e != null && IsFixture(e);
            int en = e?.Report?.EligibleEnglish ?? 0, ja = e?.Report?.EligibleJapanese ?? 0;
            playEnglishButton.interactable = !fixture && en >= min;
            playJapaneseButton.interactable = !fixture && ja >= min;
            SetLabel(playEnglishButton, $"▶ Chơi EN–VI ({en} từ)");
            SetLabel(playJapaneseButton, $"▶ Chơi JA–VI ({ja} từ)");
            playHint.text = e?.Report == null ? "Chọn một pack hợp lệ để chơi."
                : fixture ? "<color=#F2D4A7>Pack kiểm thử của nhà phát triển, không dùng để chơi.</color>"
                : en < min && ja < min ? $"<color=#F2D4A7>Cần ít nhất {min} từ dùng được để chơi.</color>"
                : "Nhấn Enter lần nữa để học flashcard · Meteor Defense: gõ đúng từ để bắn thiên thạch.";
        }

        void PlayGame(LearningMode mode)
        {
            if (selected?.Report == null || IsFixture(selected)) return;
            LearningSession.Select(selected.Report, mode);
            SceneNav.Load(Game.GameEntry.SetupScene); // G-007: configuration step before the game
        }

        static void SetLabel(Button b, string text) => b.GetComponentInChildren<TMP_Text>().text = text;

        void OpenPreview(LearningMode mode, bool review)
        {
            if (selected?.Report == null) return;
            LearningSession.Select(selected.Report, mode);
            if (!review)
            {
                PlayerPrefs.SetString("LastPackManifest", selected.ManifestPath);
                PlayerPrefs.SetString("LastPackName", selected.DisplayName ?? Short(selected));
                PlayerPrefs.SetInt("LastPackMode", mode == LearningMode.JapaneseToVietnamese ? 1 : 0);
                PlayerPrefs.Save();
            }
            VocabularyPreviewController.ShowReviewItems = review;
            SceneNav.Load("VocabularyPreview");
        }
    }
}
