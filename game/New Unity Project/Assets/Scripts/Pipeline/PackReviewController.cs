using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MP1.Content;
using MP1.Core;
using MP1.Dev;
using MP1.Library;
using MP1.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MP1.Pipeline
{
    public sealed class PackReviewController : MonoBehaviour
    {
        public static string ManifestPath;
        [SerializeField] RawImage image;
        [SerializeField] TMP_Text itemLabel, summaryLabel, resultLabel;
        [SerializeField] TMP_InputField noteInput;
        [SerializeField] Button englishButton, japaneseButton, semanticButton, relevanceButton, visualButton, pronunciationButton;
        [SerializeField] Button approveButton, rejectButton, laterButton, prevButton, nextButton, saveButton;
        readonly Dictionary<string, string[]> edits = new Dictionary<string, string[]>();
        ContentPack pack;
        List<PackItem> items;
        int index;
        AudioSource source;
        Texture2D texture;
        AudioClip clip;
        PackItem shown;
        string existingForm;
        bool busy;

        void Start()
        {
            if (DevArgs.Get(DevCommandLine.Args, "-g009ReviewManifest") is string manifest) ManifestPath = manifest;
            source = gameObject.AddComponent<AudioSource>();
            englishButton.onClick.AddListener(() => Play(true)); japaneseButton.onClick.AddListener(() => Play(false));
            semanticButton.onClick.AddListener(() => Cycle(1)); relevanceButton.onClick.AddListener(() => Cycle(2));
            visualButton.onClick.AddListener(() => Cycle(3)); pronunciationButton.onClick.AddListener(() => Cycle(4));
            approveButton.onClick.AddListener(() => Decide("approved")); rejectButton.onClick.AddListener(() => Decide("rejected")); laterButton.onClick.AddListener(() => Decide("pending"));
            prevButton.onClick.AddListener(() => Move(-1)); nextButton.onClick.AddListener(() => Move(1)); saveButton.onClick.AddListener(SaveAndPromote);
            string root = PipelineServices.OutputRoot;
            string path = null;
            try { if (ManifestPath != null) path = Path.GetFullPath(ManifestPath); } catch (Exception) { }
            if (root == null || path == null || !path.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(path) != "content_pack.json" || !DockerBridge.ValidName(Path.GetFileName(Path.GetDirectoryName(path))) ||
                !DockerBridge.ValidRunDir(Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)))))
            { resultLabel.text = "Chỉ duyệt pack trong docker-output."; saveButton.interactable = false; return; }
            var loaded = ContentPackReader.Load(ManifestPath);
            if (!loaded.Ok) { resultLabel.text = "Pack không hợp lệ."; saveButton.interactable = false; return; }
            pack = loaded.Pack;
            items = pack.Items.Where(i => i.Status == "needs_review" && i.TechnicalIntegrity == "pass").ToList();
            existingForm = FindExistingForm();
            if (existingForm != null)
            {
                var form = ReviewForm.Load(existingForm);
                foreach (var raw in form.Items)
                {
                    var entry = (Dictionary<string, object>)raw;
                    string id = entry["item_id"] as string;
                    if (items.Any(i => i.ItemId == id)) edits[id] = new[] { Field(entry, "decision"), Field(entry, "semantic_correctness"), Field(entry, "image_relevance"), Field(entry, "image_visual_quality"), Field(entry, "audio_pronunciation"), Field(entry, "note") };
                }
            }
            Show();
            Debug.Log($"G009_REVIEW items={items.Count}");
            if (DevArgs.Has(DevCommandLine.Args, "-g009ProbeMedia")) StartCoroutine(ProbeMedia());
            if (DevArgs.Has(DevCommandLine.Args, "-g009AutoPromote") && saveButton.interactable) SaveAndPromote();
        }

        IEnumerator ProbeMedia()
        {
            foreach (var item in items)
            {
                string imageResult = "error", enResult = "error", jaResult = "error";
                yield return PackMediaLoader.LoadTexture(pack, item.Image, (tex, err, ms) =>
                { if (tex) { imageResult = $"{tex.width}x{tex.height}"; Destroy(tex); } });
                yield return PackMediaLoader.LoadClip(pack, item.AudioEnglish, (audio, err, ms) =>
                { if (audio) { enResult = audio.length.ToString("F2", CultureInfo.InvariantCulture); Destroy(audio); } });
                yield return PackMediaLoader.LoadClip(pack, item.JapaneseAudio, (audio, err, ms) =>
                { if (audio) { jaResult = audio.length.ToString("F2", CultureInfo.InvariantCulture); Destroy(audio); } });
                Debug.Log($"G009_MEDIA item={item.ItemId} image={imageResult} en={enResult} ja={jaResult}");
            }
        }

        static string Field(Dictionary<string, object> entry, string key) => entry.TryGetValue(key, out var value) ? value as string ?? "" : "";
        string FindExistingForm()
        {
            string dir = Path.GetDirectoryName(Path.GetDirectoryName(ManifestPath));
            foreach (var path in Directory.GetFiles(dir, "review_form*.json"))
            {
                try
                {
                    var entries = ReviewForm.Load(path).Items.Cast<Dictionary<string, object>>().ToList();
                    if (entries.Count == pack.Items.Count && pack.Items.All(i => entries.Any(e => Field(e, "item_id") == i.ItemId && Field(e, "image_sha256") == i.Image?.Sha256 && Field(e, "audio_english_sha256") == i.AudioEnglish?.Sha256 && Field(e, "audio_japanese_sha256") == i.JapaneseAudio?.Sha256))) return path;
                }
                catch (Exception) { }
            }
            return null;
        }

        string[] Current()
        {
            string id = items[index].ItemId;
            if (!edits.TryGetValue(id, out var state)) edits[id] = state = new[] { "pending", "pending", "pending", "pending", "pending", "" };
            return state;
        }
        void StoreNote() { if (items != null && items.Count > 0) Current()[5] = noteInput.text; }
        void Move(int delta) { StoreNote(); index = Mathf.Clamp(index + delta, 0, items.Count - 1); Show(); }
        void Cycle(int field)
        {
            StoreNote();
            var state = Current(); state[field] = state[field] == "pending" ? "pass" : state[field] == "pass" ? "fail" : "pending";
            if (state[0] == "approved" && state.Skip(1).Take(4).Any(s => s != "pass")) state[0] = "pending";
            Show();
        }
        void Decide(string decision) { StoreNote(); var state = Current(); if (decision == "approved" && state.Skip(1).Take(4).Any(s => s != "pass")) return; state[0] = decision; Show(); }
        static void Caption(Button button, string label, string value) => button.GetComponentInChildren<TMP_Text>().text = label + ": " + (value == "pass" ? "đạt" : value == "fail" ? "không đạt" : "chờ");
        void Show()
        {
            if (items == null || items.Count == 0) { itemLabel.text = "Không có mục đủ điều kiện duyệt."; summaryLabel.text = ""; saveButton.interactable = false; return; }
            var item = items[index]; var state = Current();
            itemLabel.text = DockerBridge.ExternalText(item.English) + " · " + DockerBridge.ExternalText(item.Japanese) + "\n" + DockerBridge.ExternalText(item.Vietnamese) + " · " + DockerBridge.ExternalText(item.ItemId);
            summaryLabel.text = $"{index + 1}/{items.Count} · đã duyệt {edits.Values.Count(s => s[0] == "approved")} · từ chối {edits.Values.Count(s => s[0] == "rejected")} · để sau {items.Count - edits.Values.Count(s => s[0] != "pending")}";
            noteInput.text = state[5];
            Caption(semanticButton, "Nghĩa", state[1]); Caption(relevanceButton, "Ảnh phù hợp", state[2]); Caption(visualButton, "Chất lượng ảnh", state[3]); Caption(pronunciationButton, "Phát âm", state[4]);
            approveButton.interactable = state.Skip(1).Take(4).All(s => s == "pass");
            prevButton.interactable = index > 0; nextButton.interactable = index < items.Count - 1;
            if (shown != item)
            {
                shown = item;
                if (texture) Destroy(texture); texture = null; image.texture = null;
                StartCoroutine(PackMediaLoader.LoadTexture(pack, item.Image, (tex, err, ms) =>
                {
                    if (!this || items[index] != item) { if (tex) Destroy(tex); return; }
                    texture = tex; image.texture = tex;
                    if (err != null) resultLabel.text = "Ảnh: " + DockerBridge.ExternalText(err);
                }));
            }
        }
        void Play(bool english)
        {
            if (items == null || items.Count == 0) return;
            var item = items[index];
            StartCoroutine(PackMediaLoader.LoadClip(pack, english ? item.AudioEnglish : item.JapaneseAudio, (audio, err, ms) =>
            {
                if (!this || items[index] != item) { if (audio) Destroy(audio); return; }
                if (err != null) { resultLabel.text = "Âm thanh: " + DockerBridge.ExternalText(err); return; }
                source.Stop(); if (clip) Destroy(clip); clip = audio; source.clip = audio; source.Play();
            }));
        }

        async void SaveAndPromote()
        {
            if (busy || items == null || items.Count == 0) return;
            StoreNote(); busy = true; saveButton.interactable = false;
            string formName = "none", output = "none", error = "none";
            bool ok = false;
            int ready = 0, needsReview = 0, failed = 0;
            try
            {
                string run = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(ManifestPath)));
                string folder = Path.GetFileName(Path.GetDirectoryName(ManifestPath));
                if (!DockerBridge.ValidRunDir(run) || !DockerBridge.ValidName(folder)) throw new InvalidDataException("Đường dẫn pack không hợp lệ.");
                string runPath = Path.Combine(PipelineServices.OutputRoot, run);
                formName = existingForm == null ? ReviewForm.NextFreeName(runPath, "review_form.json") : Path.GetFileName(existingForm);
                var bridge = PipelineServices.Bridge();
                if (existingForm == null)
                {
                    var made = await bridge.MakeForm(run, folder, formName);
                    if (!this) return;
                    if (!made.Ok) { error = made.StartError != null ? "start" : made.TimedOut ? "timeout" : "exit_" + made.ExitCode; resultLabel.text = DockerBridge.ShortError(made); return; }
                }
                string formPath = Path.Combine(runPath, formName);
                existingForm = formPath;
                var form = ReviewForm.Load(formPath);
                foreach (var pair in edits) form.Set(pair.Key, pair.Value[0], pair.Value[1], pair.Value[2], pair.Value[3], pair.Value[4], pair.Value[5]);
                form.Save(formPath);
                output = ReviewForm.NextFreeName(runPath, "content_pack_reviewed");
                var promoted = await bridge.Promote(run, folder, formName, output);
                if (!this) return;
                if (!promoted.Ok) { error = promoted.StartError != null ? "start" : promoted.TimedOut ? "timeout" : "exit_" + promoted.ExitCode; resultLabel.text = DockerBridge.ShortError(promoted); return; }
                string manifest = Path.Combine(runPath, output, "content_pack.json");
                var loaded = ContentPackReader.Load(manifest);
                if (!loaded.Ok) { error = "invalid_pack"; resultLabel.text = "Pack đã tạo không hợp lệ."; return; }
                var report = PackEligibility.Evaluate(loaded.Pack);
                ready = report.Ready; needsReview = report.NeedsReview; failed = report.Failed; ok = true;
                resultLabel.text = $"Đã tạo pack: ready {report.Ready} · cần duyệt {report.NeedsReview} · lỗi {report.Failed}";
                VocabularyLibraryController.SelectAfterRescan = manifest;
                VocabularyLibraryController.InvalidateCache();
            }
            catch (Exception e) { error = e.GetType().Name; if (this) resultLabel.text = "Không thể promote: " + DockerBridge.ExternalText(e.Message); }
            finally { Debug.Log($"G009_PROMOTE ok={ok} form={formName} output={output} ready={ready} needs_review={needsReview} failed={failed} error={error}"); if (this) { busy = false; saveButton.interactable = true; } }
        }
        void OnDestroy() { if (texture) Destroy(texture); if (clip) Destroy(clip); }
    }
}
