using System.Linq;
using System.Collections.Generic;
using System.IO;
using MP1.Background;
using MP1.Dev;
using MP1.Library;
using MP1.Media;
using MP1.Pipeline;
using MP1.Sandbox;
using MP1.Typography;
using MP1.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace MP1.EditorTools
{
    /// <summary>
    /// Regenerates the G-003 foundation from code: sprite import settings, TMP font assets, particle material and
    /// the four scenes. Scenes are OVERWRITTEN on each run; edit this builder, not the scenes, while G-003 lasts.
    /// Menu: Tools/MP1/Rebuild G-003 Foundation. CLI: unity command script eval "MP1.EditorTools.G003Builder.BuildAll()".
    /// </summary>
    public static class G003Builder
    {
        const string Art = "Assets/Art/Sprites/";
        const string Fonts = "Assets/Fonts/";
        public static readonly string[] Scenes = { "MainMenu", "VocabularyLibrary", "VocabularyPreview", "ImportExcel", "PipelineJob", "PackReview", "GameSetup", "MeteorDefense", "TypographyInput", "GameplaySandbox", "MediaProbe" };

        static readonly Color Panel = UiTheme.Glass;
        static readonly Color Text = new Color32(243, 247, 255, 255);
        static readonly Color Muted = new Color32(184, 201, 213, 255);
        static readonly Color Accent = UiTheme.Primary;
        static readonly Color Warn = UiTheme.Warning;
        static readonly Color ButtonText = new Color32(6, 36, 58, 255);

        static TMP_FontAsset medium, regular, sans, display;
        static Material glowMat;

        [MenuItem("Tools/MP1/Rebuild G-003 Foundation")]
        public static string BuildAll()
        {
            ConfigureImports();
            ConfigureCursor();
            BuildFonts();
            var particleMat = BuildParticleMaterial();
            glowMat = BuildGlowMaterial();
            BuildMainMenu();
            BuildTypography();
            BuildSandbox(particleMat);
            BuildMediaProbe();
            BuildLibrary();
            BuildPreview();
            BuildImportExcel();
            BuildPipelineJob();
            BuildPackReview();
            BuildGameSetup();
            BuildMeteorDefense(particleMat);
            ConfigureProject();
            AssetDatabase.SaveAssets();
            return "G-003 foundation rebuilt: " + string.Join(", ", Scenes);
        }

        // ---------- assets ----------

        static void ConfigureImports()
        {
            var borders = new Dictionary<string, Vector4>
            {
                { "UI/buttonBlue.png", new Vector4(10, 10, 10, 10) },
                { "UI/panel_rectangle.png", new Vector4(16, 16, 16, 16) },
                { "UI/pill_fill.png", new Vector4(31, 31, 31, 31) },
                { "UI/pill_stroke.png", new Vector4(31, 31, 31, 31) },
                { "UI/pill_glow.png", new Vector4(80, 80, 80, 80) },
                { "UI/hud_fill.png", new Vector4(32, 32, 32, 32) },
                { "UI/hud_stroke.png", new Vector4(32, 32, 32, 32) },
                { "UI/hud_corners.png", new Vector4(40, 40, 40, 40) },
                { "UI/hud_tab_fill.png", new Vector4(200, 40, 40, 40) },
                { "UI/chip_fill.png", new Vector4(14, 14, 14, 14) },
                { "UI/chip_stroke.png", new Vector4(14, 14, 14, 14) },
                { "UI/hud_tab_stroke.png", new Vector4(200, 40, 40, 40) },
            };
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Sprites" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 100;           // 1 px = 1/100 unit; camera ortho size 5.4 shows 1080 px tall
                ti.filterMode = FilterMode.Bilinear;     // smooth vector-style Kenney art, not pixel art
                ti.textureCompression = TextureImporterCompression.Uncompressed; // tiny sprites, keep edges crisp
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = path.Contains("/Planets/kenney_"); // large planets are drawn far below source size
                ti.wrapMode = TextureWrapMode.Clamp;
                var s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                s.spriteMeshType = SpriteMeshType.FullRect;
                s.spriteAlignment = (int)SpriteAlignment.Center;
                ti.SetTextureSettings(s);
                string key = path.Substring(Art.Length);
                ti.spriteBorder = borders.TryGetValue(key, out var b) ? b : Vector4.zero;
                ti.SaveAndReimport();
            }
        }

        static void ConfigureCursor()
        {
            foreach (var path in new[] { "Assets/Resources/UI/cursor_pointer.png", "Assets/Resources/UI/cursor_firing.png" })
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                ti.textureType = TextureImporterType.Cursor; // hardware cursor: readable, uncompressed, no mipmaps
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
        }

        static void BuildFonts()
        {
            regular = FontAsset("NotoSansJP-Regular", null);
            medium = FontAsset("NotoSansJP-Medium", null);
            sans = FontAsset("NotoSans-Regular", regular); // EN/VI face with Japanese fallback
            display = FontAsset("Exo2-SemiBold", sans);     // titles only (OFL, Vietnamese glyphs); body text stays Noto
        }

        /// <summary>Dynamic SDF font asset: glyphs are added on demand, so imported vocabulary never needs a pre-baked CJK atlas.</summary>
        static TMP_FontAsset FontAsset(string file, TMP_FontAsset fallback)
        {
            string path = Fonts + file + " SDF.asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa == null)
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(Fonts + file + ".ttf");
                fa = TMP_FontAsset.CreateFontAsset(font, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                fa.name = file + " SDF";
                AssetDatabase.CreateAsset(fa, path);
                fa.atlasTextures[0].name = file + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                fa.material.name = file + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            var so = new SerializedObject(fa);
            var clear = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (clear != null) { clear.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            fa.fallbackFontAssetTable = fallback != null ? new List<TMP_FontAsset> { fallback } : new List<TMP_FontAsset>();
            EditorUtility.SetDirty(fa);
            return fa;
        }

        static Material BuildParticleMaterial()
        {
            const string path = "Assets/Materials/Particle_Star.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(mat, path); }
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "VFX/star1.png");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Additive blend for halos and glints: light adds to the sky instead of greying it.</summary>
        static Material BuildGlowMaterial()
        {
            const string path = "Assets/Materials/Glow_Additive.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Legacy Shaders/Particles/Additive")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f)); // neutral: vertex colour decides the tint
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material BuildLineMaterial()
        {
            const string path = "Assets/Materials/Line_Plain.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(mat, path); }
            return mat;
        }

        static Sprite S(string rel) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + rel);

        static void ConfigureProject()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (var s in Scenes) list.Add(new EditorBuildSettingsScene($"Assets/Scenes/{s}.unity", true));
            EditorBuildSettings.scenes = list.ToArray();
            PlayerSettings.productName = "Word Orbit G-003 Prototype";
            PlayerSettings.companyName = "MultimediaProject1";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
        }

        // ---------- scene scaffolding ----------

        static Scene NewScene(string name, bool escapeToMenu, float pointerInfluence)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(6, 19, 34, 255);

            var bg = new GameObject("GalaxyBackground").AddComponent<GalaxyBackground>();
            Set(bg, "sparkleSprite", S("VFX/glow_star_07.png"));
            Set(bg, "sparkleSize", new Vector2(1.1f, 1.6f)); Set(bg, "sparkleRatio", 0.03f); // star_07 has wide transparent margins
            Set(bg, "glowSprite", S("VFX/glow_circle_05.png"));
            Set(bg, "trailSprite", S("VFX/glow_trace_01.png"));
            Set(bg, "glowMaterial", glowMat);
            if (name != "MeteorDefense" && name != "GameplaySandbox") // gameplay keeps one ship: the player's
            {
                var cs = new GameObject("CursorShip").AddComponent<CursorShip>();
                Set(cs, "shipSprite", S("Ship/playerShip2_red.png")); // owner R6: red contrasts with the cyan/teal sky
                Set(cs, "laserSprite", S("VFX/laserRed01.png"));
                Set(cs, "glowSprite", S("VFX/glow_circle_05.png"));
                Set(cs, "sparkSprite", S("VFX/glow_star_06.png"));
                Set(cs, "glowMaterial", glowMat);
                Set(cs, "laserSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_laser1.ogg"));
            }
            Set(bg, "pointerInfluence", pointerInfluence);

            var nav = new GameObject("SceneNav").AddComponent<SceneNav>();
            Set(nav, "escapeToMenu", escapeToMenu);
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            return scene;
        }

        static void Save(Scene scene, string name)
        {
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, $"Assets/Scenes/{name}.unity");
        }

        static RectTransform Canvas()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return (RectTransform)go.transform;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static Image PanelImage(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = Rect(name, parent, anchor, pos, size).gameObject.AddComponent<Image>();
            img.sprite = S("UI/panel_rectangle.png");
            img.type = Image.Type.Sliced;
            img.color = Panel;
            var outline = img.gameObject.AddComponent<Outline>();
            outline.effectColor = UiTheme.Primary;
            outline.effectDistance = new Vector2(1, -1);
            return img;
        }

        static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color, TMP_FontAsset font = null,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font ?? medium;
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        static Button MakeButton(string name, Transform parent, string label, bool interactable, float height = 64, bool primary = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().minHeight = height;
            var img = go.GetComponent<Image>();
            img.sprite = S("UI/buttonBlue.png");
            img.type = Image.Type.Sliced;
            if (!primary) img.color = new Color32(30, 59, 78, 255);
            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(214, 245, 255, 255);
            cb.selectedColor = new Color32(150, 228, 255, 255);   // keyboard focus is clearly visible
            cb.pressedColor = new Color32(120, 205, 236, 255);
            cb.disabledColor = new Color32(120, 136, 150, 150);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            var t = Label("Label", go.transform, label, 26, primary && interactable ? ButtonText : Text, medium, TextAlignmentOptions.Center);
            var rt = t.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(16, 0); rt.offsetMax = new Vector2(-16, 0);
            return btn;
        }

        /// <summary>Rounded pill style: bright cyan fill for the one primary action, dark glass with a thin cyan edge otherwise.</summary>
        static Button Pill(Button b, bool primary)
        {
            var img = b.GetComponent<Image>();
            img.sprite = S("UI/pill_fill.png"); img.type = Image.Type.Sliced;
            img.color = primary ? UiTheme.Primary : new Color32(16, 30, 52, 215);
            if (!primary)
            {
                var edge = Rect("Edge", b.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
                var ert = edge.rectTransform; ert.anchorMin = Vector2.zero; ert.anchorMax = Vector2.one; ert.sizeDelta = Vector2.zero;
                edge.sprite = S("UI/pill_stroke.png"); edge.type = Image.Type.Sliced; edge.color = new Color32(89, 216, 255, 110); edge.raycastTarget = false;
                edge.transform.SetAsFirstSibling();
            }
            var glow = Rect("Glow", b.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            var grt = glow.rectTransform; grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.sizeDelta = new Vector2(96, 96);
            glow.sprite = S("UI/pill_glow.png"); glow.type = Image.Type.Sliced; glow.material = glowMat; glow.raycastTarget = false;
            glow.color = primary ? new Color(0.35f, 0.85f, 1f, 0f) : new Color(0.35f, 0.85f, 1f, 0f);
            glow.transform.SetAsFirstSibling();
            var lockOn = Rect("LockOn", b.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            var lrt = lockOn.rectTransform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.sizeDelta = new Vector2(14, 14);
            lockOn.sprite = S("UI/pill_stroke.png"); lockOn.type = Image.Type.Sliced; lockOn.color = new Color(0.6f, 0.93f, 1f, 0f); lockOn.raycastTarget = false;
            var clip = Rect("SheenClip", b.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            clip.anchorMin = Vector2.zero; clip.anchorMax = Vector2.one; clip.sizeDelta = new Vector2(-10, -4);
            clip.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(18, 6);   // soft ends hide the square clip at the pill's round caps
            var sheen = Rect("Sheen", clip, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            sheen.rectTransform.anchorMin = new Vector2(0.5f, 0); sheen.rectTransform.anchorMax = new Vector2(0.5f, 1); sheen.rectTransform.sizeDelta = new Vector2(120, 0);
            sheen.sprite = S("UI/sheen.png"); sheen.color = new Color(1, 1, 1, 0); sheen.raycastTarget = false; sheen.enabled = false;
            var labelT = b.GetComponentInChildren<TextMeshProUGUI>().transform; labelT.SetAsLastSibling();   // text stays above the sheen
            var fx = b.gameObject.AddComponent<ButtonFx>(); Set(fx, "glow", glow); Set(fx, "primary", primary); Set(fx, "lockOn", lockOn); Set(fx, "sheen", sheen);
            Set(fx, "hoverSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_tick.ogg"));
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            label.fontSize = primary ? 30 : 26;
            label.color = primary ? new Color32(6, 18, 34, 255) : Text;
            var cb = b.colors; cb.highlightedColor = new Color32(225, 248, 255, 255); cb.selectedColor = new Color32(200, 240, 255, 255); b.colors = cb;
            return b;
        }

        /// <summary>Distance-field title with a soft cyan underlay glow (TMP SDF shader, no post-processing).</summary>
        static Material TitleGlowMaterial()
        {
            const string path = "Assets/Materials/Title_Glow.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(display.material); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = display.material.shader;
            mat.SetTexture("_MainTex", display.material.GetTexture("_MainTex"));
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", new Color(0.2f, 0.75f, 1f, 0.55f));
            mat.SetFloat("_UnderlaySoftness", 0.85f);
            mat.SetFloat("_UnderlayDilate", 0.35f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int k = 0; k < values.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = values[k];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetFloats(Object target, string field, float[] values)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int k = 0; k < values.Length; k++) p.GetArrayElementAtIndex(k).floatValue = values[k];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Quiet text-only button for low-priority actions (Settings, Exit).</summary>
        static Button Ghost(Button b)
        {
            var img = b.GetComponent<Image>();
            img.sprite = S("UI/pill_fill.png"); img.type = Image.Type.Sliced; img.color = new Color32(255, 255, 255, 14);
            var label = b.GetComponentInChildren<TextMeshProUGUI>(); label.fontSize = 22; label.color = Muted;
            return b;
        }

        static VerticalLayoutGroup Column(Transform parent, float spacing)
        {
            var v = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.padding = new RectOffset(28, 28, 28, 28);
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            return v;
        }

        static TMP_InputField InputField(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string placeholder)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            go.name = "AnswerInput";
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var bgImg = go.GetComponent<Image>(); bgImg.sprite = S("UI/panel_rectangle.png"); bgImg.type = Image.Type.Sliced; bgImg.color = new Color32(22, 57, 80, 255);
            var field = go.GetComponent<TMP_InputField>();
            field.fontAsset = medium;
            field.pointSize = 30;
            field.textComponent.color = Text;
            field.caretColor = Accent;
            field.customCaretColor = true;
            field.selectionColor = new Color32(89, 216, 255, 90);
            var ph = (TMP_Text)field.placeholder;
            ph.text = placeholder; ph.font = medium; ph.fontSize = 30; ph.color = new Color32(180, 205, 214, 255); // >= 4.5:1 on the field
            field.textComponent.font = medium;
            return field;
        }

        static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            switch (value)
            {
                case Object o: p.objectReferenceValue = o; break;
                case bool b: p.boolValue = b; break;
                case float f: p.floatValue = f; break;
                case int i: p.intValue = i; break;
                case string str: p.stringValue = str; break;
                case Vector2 v2: p.vector2Value = v2; break;
                case Object[] arr:
                    p.arraySize = arr.Length;
                    for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = arr[k];
                    break;
                case Color[] cols:
                    p.arraySize = cols.Length;
                    for (int k = 0; k < cols.Length; k++) p.GetArrayElementAtIndex(k).colorValue = cols[k];
                    break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// G-003-R1 owner requirement: every secondary screen shows a visible Back button (arrow + text) at the same
        /// top-left spot. It calls SceneNav.GoBack, the same target as Esc.
        /// </summary>
        static Button BackButton(Transform canvas)
        {
            var nav = Object.FindFirstObjectByType<SceneNav>();
            var btn = Pill(MakeButton("BackButton", canvas, "←  Quay lại", true, 56), false);
            btn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(28, -16);
            rt.sizeDelta = new Vector2(210, 56);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(btn.onClick, nav.GoBack);
            return btn;
        }

        static void Tag(Transform canvas, string text)
        {
            var t = Label("PrototypeTag", canvas, text, 20, Warn, medium, TextAlignmentOptions.Center);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0, -14); rt.sizeDelta = new Vector2(1100, 34);
            var overlay = canvas.gameObject.AddComponent<DevOverlay>(); Set(overlay, "panel", t.gameObject);
        }

        // ---------- scenes ----------

        static void BuildMainMenu()
        {
            var scene = NewScene("MainMenu", false, 1f);
            new GameObject("DevCommandLine").AddComponent<DevCommandLine>();
            var canvas = Canvas();
            // Technical entries remain available behind F12.

            // Left half: logo and a borderless column of pill buttons. Right half: the planet system, centred.
            var word = Label("TitleWord", canvas, "W O R D", 40, UiTheme.Primary, display);
            var wrt = word.rectTransform; wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0, 1); wrt.anchoredPosition = new Vector2(168, -200); wrt.sizeDelta = new Vector2(700, 56);
            word.characterSpacing = 30;
            var title = Label("Title", canvas, "ORBIT", 168, Color.white, display);
            var trt = title.rectTransform; trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0, 1); trt.anchoredPosition = new Vector2(152, -236); trt.sizeDelta = new Vector2(900, 200);
            title.characterSpacing = 4;
            title.enableVertexGradient = true; // white at the top fading to cyan at the bottom
            title.colorGradient = new VertexGradient(Color.white, Color.white, new Color32(120, 225, 255, 255), new Color32(60, 200, 245, 255));
            title.fontSharedMaterial = TitleGlowMaterial();
            var swoosh = Rect("TitleOrbit", canvas, new Vector2(0, 1), new Vector2(405, -352), new Vector2(580, 110), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<RawImage>();
            swoosh.color = new Color32(89, 216, 255, 120); swoosh.raycastTarget = false; swoosh.rectTransform.localRotation = Quaternion.Euler(0, 0, 6);
            swoosh.transform.SetSiblingIndex(title.transform.GetSiblingIndex()); // the arc passes behind the letters

            var menu = Rect("ProductMenu", canvas, new Vector2(0, 0.5f), new Vector2(160, -170), new Vector2(500, 420), new Vector2(0, 0.5f));
            var col = Column(menu, 18); col.padding = new RectOffset(0, 0, 0, 0);
            var play = Pill(MakeButton("PlayGame", menu, "Bắt đầu học", true, 80, true), true);
            var library = Pill(MakeButton("Library", menu, "Nhập từ Excel", true, 66), false);
            var resume = Pill(MakeButton("ContinuePack", menu, "Tiếp tục", true, 66), false);
            var small = Rect("SmallRow", menu, new Vector2(0, 0), Vector2.zero, new Vector2(500, 56));
            var smallLe = small.gameObject.AddComponent<LayoutElement>(); smallLe.minHeight = smallLe.preferredHeight = 56; smallLe.flexibleHeight = 0;
            var row = small.gameObject.AddComponent<HorizontalLayoutGroup>(); row.spacing = 16; row.childForceExpandWidth = true; row.childControlWidth = true; row.childControlHeight = true; row.childForceExpandHeight = false;
            var settingsButton = Ghost(MakeButton("Settings", small, "Cài đặt", true, 56));
            var exit = Ghost(MakeButton("Exit", small, "Thoát", true, 56));

            var sys = Rect("PlanetSystem", canvas, new Vector2(0.75f, 0.5f), Vector2.zero, new Vector2(1000, 1000));
            var halo = Rect("Halo", sys, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1150, 1150)).gameObject.AddComponent<Image>();
            halo.sprite = S("VFX/glow_circle_05.png"); halo.material = glowMat; halo.color = new Color32(60, 190, 255, 255); halo.raycastTarget = false;
            // Slow concentric rings (Kenney Particle Pack light_03, magic_02, circle_03), alternating directions.
            var spin = new List<RectTransform>();
            foreach (var (file, size, a) in new[] { ("glow_light_03.png", 980f, (byte)70), ("glow_magic_02.png", 1060f, (byte)22), ("glow_circle_03.png", 700f, (byte)45) })
            {
                var r = Rect("Ring_" + file.Substring(5, file.Length - 9), sys, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<Image>();
                r.sprite = S("VFX/" + file); r.material = glowMat; r.color = new Color32(89, 216, 255, a); r.raycastTarget = false;
                spin.Add(r.rectTransform);
            }
            var ringBack = Rect("OrbitRingBack", sys, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 90), new Vector2(0.5f, 0f)).gameObject.AddComponent<RawImage>();
            ringBack.color = new Color32(140, 225, 255, 170); ringBack.raycastTarget = false;
            var planet = Rect("Planet", sys, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 440)).gameObject.AddComponent<Image>();
            planet.sprite = S("Planets/kenney_planet00.png"); planet.preserveAspect = true; planet.raycastTarget = false;
            var shade = Rect("Shade", sys, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 440)).gameObject.AddComponent<Image>();
            shade.sprite = S("VFX/planet_shade.png"); shade.raycastTarget = false; // terminator shadow: the flat Kenney planet reads as a sphere
            var ringFront = Rect("OrbitRingFront", sys, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 90), new Vector2(0.5f, 1f)).gameObject.AddComponent<RawImage>();
            ringFront.color = new Color32(140, 225, 255, 220); ringFront.raycastTarget = false;
            var moon = Rect("Moon", sys, new Vector2(0.5f, 0.5f), new Vector2(380, 0), new Vector2(84, 84)).gameObject.AddComponent<Image>();
            moon.sprite = S("Planets/kenney_planet04.png"); moon.preserveAspect = true; moon.raycastTarget = false;
            var moonGlow = Rect("MoonGlow", moon.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190, 190)).gameObject.AddComponent<Image>();
            moonGlow.sprite = halo.sprite; moonGlow.material = glowMat; moonGlow.color = new Color32(150, 210, 255, 60); moonGlow.raycastTarget = false; moonGlow.transform.SetAsFirstSibling();
            var glint = Rect("Glint", sys, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120)).gameObject.AddComponent<Image>();
            glint.sprite = S("VFX/glow_star_07.png"); glint.material = glowMat; glint.color = new Color32(230, 250, 255, 255); glint.raycastTarget = false; glint.enabled = false;
            var motion = canvas.gameObject.AddComponent<PlanetMotion>();
            Set(motion, "system", sys); Set(motion, "planet", planet.rectTransform); Set(motion, "moon", moon.rectTransform);
            Set(motion, "ringBack", ringBack); Set(motion, "ringFront", ringFront); Set(motion, "halo", halo); Set(motion, "glint", glint);
            Set(motion, "orbit", new Vector2(380, 90)); Set(motion, "orbitTilt", -24f);
            SetArray(motion, "spinRings", spin.ToArray());
            SetFloats(motion, "spinSpeeds", new[] { 2.2f, -3.5f, 5f });
            var titleMotion = canvas.gameObject.AddComponent<TitleMotion>(); Set(titleMotion, "title", title); Set(titleMotion, "arc", swoosh); Set(titleMotion, "cometSprite", S("VFX/glow_circle_05.png")); Set(titleMotion, "cometMaterial", glowMat);

            var dev = PanelImage("TechTests", canvas, new Vector2(1, 0.5f), new Vector2(-150, -40), new Vector2(620, 460));
            dev.rectTransform.pivot = new Vector2(1, 0.5f);
            Column(dev.transform, 14);
            var head = Label("Heading", dev.transform, "Kiểm thử kỹ thuật G-003", 34, Text, medium);
            head.gameObject.AddComponent<LayoutElement>().minHeight = 46;
            var typo = MakeButton("TypographyInput", dev.transform, "Chữ đa ngôn ngữ & nhập liệu", true);
            var sandbox = MakeButton("GameplaySandbox", dev.transform, "Sandbox gameplay (không phải game thật)", true);
            var media = MakeButton("MediaProbe", dev.transform, "Ảnh & âm thanh từ Content Pack thử", true);
            var help = Label("Help", dev.transform, "↑ ↓ / Tab chọn · Enter bấm · Esc quay về menu · F2 giảm chuyển động", 20, Muted, regular);
            help.gameObject.AddComponent<LayoutElement>().minHeight = 56;
            var overlay = canvas.gameObject.AddComponent<DevOverlay>(); Set(overlay, "panel", dev.gameObject);

            // R10 settings console (overlay on the menu): master and music volume, reduced motion, fullscreen.
            var settingsPanel = Overlay("SettingsPanel", canvas, new Vector2(900, 800), out var sp);
            HudTag("SettingsTag", sp, "HỆ THỐNG // TUỲ CHỈNH PHI THUYỀN", 40, -28, 800);
            var sTitle = Label("SettingsTitle", sp, "CÀI ĐẶT", 40, Text, display); sTitle.characterSpacing = 6; sTitle.fontSharedMaterial = TitleGlowMaterial();
            Place(sTitle.rectTransform, 40, -56, 800, 56);
            Image[] VolumeRow(string name, string label, float y, out Button down, out Button up)
            {
                var l = Label(name + "Label", sp, label, 24, Text, medium); Place(l.rectTransform, 40, y - 8, 300, 40);
                down = Pill(MakeButton(name + "Down", sp, "−", true, 56), false); Place((RectTransform)down.transform, 340, y, 72, 56);
                var bars = new Image[10];
                for (int i = 0; i < 10; i++)
                {
                    bars[i] = Rect(name + "Bar" + i, sp, new Vector2(0, 1), new Vector2(432 + i * 32, y - 12), new Vector2(24, 32), new Vector2(0, 1)).gameObject.AddComponent<Image>();
                    bars[i].sprite = S("UI/chip_fill.png"); bars[i].type = Image.Type.Sliced; bars[i].raycastTarget = false;
                }
                up = Pill(MakeButton(name + "Up", sp, "+", true, 56), false); Place((RectTransform)up.transform, 762, y, 72, 56);
                return bars;
            }
            var masterBars = VolumeRow("Master", "Âm lượng tổng", -150, out var masterDown, out var masterUp);
            var musicBars = VolumeRow("Music", "Nhạc nền", -240, out var musicDown, out var musicUp);
            var motionToggle = Pill(MakeButton("ReducedMotion", sp, "Giảm chuyển động: TẮT", true, 58), false); Place((RectTransform)motionToggle.transform, 40, -340, 794, 58);
            var fullscreen = Pill(MakeButton("Fullscreen", sp, "Toàn màn hình: BẬT", true, 58), false); Place((RectTransform)fullscreen.transform, 40, -420, 794, 58);
            var flash = Pill(MakeButton("FlashLevel", sp, "Chớp sáng: BÌNH THƯỜNG", true, 58), false); Place((RectTransform)flash.transform, 40, -500, 794, 58);
            var slow = Pill(MakeButton("SlowVocabulary", sp, "Chậm từ vựng: TẮT", true, 58), false); Place((RectTransform)slow.transform, 40, -580, 794, 58);
            var sHint = Label("SettingsHint", sp, "F2 bật/tắt nhanh giảm chuyển động · Esc đóng bảng", 18, Muted, regular, TextAlignmentOptions.Center); Place(sHint.rectTransform, 40, -660, 794, 30);
            var close = Pill(MakeButton("CloseSettings", sp, "Đóng", true, 64, true), true); Place((RectTransform)close.transform, 300, -708, 300, 64);
            var settings = settingsPanel.AddComponent<SettingsView>();
            settingsPanel.SetActive(true);   // SettingsView.Start hides it; an inactive object would never run Start
            Set(settings, "panel", settingsPanel); Set(settings, "openButton", settingsButton); Set(settings, "closeButton", close);
            Set(settings, "masterDown", masterDown); Set(settings, "masterUp", masterUp); Set(settings, "musicDown", musicDown); Set(settings, "musicUp", musicUp);
            Set(settings, "motionButton", motionToggle); Set(settings, "fullscreenButton", fullscreen);
            Set(settings, "flashButton", flash); Set(settings, "slowButton", slow);
            Set(settings, "masterBars", masterBars); Set(settings, "musicBars", musicBars);
            Set(settings, "tick", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_tick.ogg"));

            var ctrl = new GameObject("MainMenuController").AddComponent<MainMenuController>();
            Set(ctrl, "playButton", play); Set(ctrl, "libraryButton", library); Set(ctrl, "continueButton", resume); Set(ctrl, "typographyButton", typo); Set(ctrl, "sandboxButton", sandbox); Set(ctrl, "mediaButton", media); Set(ctrl, "exitButton", exit);
            Save(scene, "MainMenu");
        }

        const string Samples =
            "Pineapple · Traffic light · Frequently\n" +
            "Quả dứa · Đèn giao thông · Tiếng Việt · Thường xuyên\n" +
            "ă â đ ê ô ơ ư  Ă Â Đ Ê Ô Ơ Ư\n" +
            "ắ ằ ẳ ẵ ặ ế ễ ệ ớ ờ ở ỡ ợ\n" +
            "りんご · パイナップル · 信号機 · 日本語 · 食べる\n" +
            "Score · Điểm · スコア\n" +
            "<size=80%>Dài: traffic light at a very busy intersection — đèn giao thông ở ngã tư đông đúc — 交差点の信号機と横断歩道</size>\n" +
            "<size=80%>Thiếu glyph (cố ý): 𠮷 😀</size>";

        static void BuildTypography()
        {
            var scene = NewScene("TypographyInput", true, 0.4f);
            var canvas = Canvas();
            Tag(canvas, "G-003.5 · Chữ đa ngôn ngữ & nhập liệu");
            BackButton(canvas);
            var fonts = new[] { (regular, "Noto Sans JP Regular"), (medium, "Noto Sans JP Medium"), (sans, "Noto Sans + fallback Noto Sans JP") };
            for (int i = 0; i < 3; i++)
            {
                var p = PanelImage($"Font_{i}", canvas, new Vector2(0.5f, 1), new Vector2(-610 + i * 610, -90), new Vector2(580, 536));
                p.rectTransform.pivot = new Vector2(0.5f, 1);
                var h = Label("FontName", p.transform, fonts[i].Item2, 24, Accent, medium);
                Stretch(h.rectTransform, 24, 18, 24, 486);
                var body = Label("Samples", p.transform, Samples, 23, Text, fonts[i].Item1);
                body.lineSpacing = 4;
                body.overflowMode = TextOverflowModes.Ellipsis; // never spill into the input panel
                Stretch(body.rectTransform, 24, 62, 24, 18);
            }

            var ip = PanelImage("InputPanel", canvas, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1820, 400));
            ip.rectTransform.pivot = new Vector2(0.5f, 0);
            var field = InputField(ip.transform, new Vector2(0, 1), new Vector2(30, -30), new Vector2(880, 64), "Gõ English hoặc bật IME tiếng Nhật…");
            ((RectTransform)field.transform).pivot = new Vector2(0, 1);
            var committed = Label("Committed", ip.transform, "", 26, Text, medium); Place(committed.rectTransform, 30, -110, 880, 40);
            var comp = Label("Composition", ip.transform, "", 26, Warn, medium); Place(comp.rectTransform, 30, -152, 880, 40);
            var log = Label("KeyLog", ip.transform, "", 20, Muted, regular); Place(log.rectTransform, 30, -200, 880, 190);
            var steps = Label("ManualSteps", ip.transform,
                "<b>Kiểm tra IME thủ công (Windows):</b>\n1. Thêm bàn phím Microsoft IME tiếng Nhật, bấm vào ô nhập.\n2. Alt+` hoặc phím 半角/全角 để bật chế độ あ.\n3. Gõ <i>ringo</i> → thấy りんご ở dòng “IME đang soạn”, ô “Đã xác nhận” chưa đổi.\n4. Space để đổi sang リンゴ / 林檎; trong lúc soạn bấm Tab và Esc → log ghi “IME đang soạn”, không đổi mục tiêu, không thoát.\n5. Enter để chốt → chữ chuyển sang “Đã xác nhận”. Enter lần nữa → log “xác nhận”.\n6. Thử thêm: shingouki → 信号機, taberu → 食べる, painappuru → パイナップル.",
                20, Text, regular);
            Place(steps.rectTransform, 950, -22, 840, 280);
            var atlas = Label("AtlasInfo", ip.transform, "", 18, Muted, regular); Place(atlas.rectTransform, 950, -300, 840, 90);

            var probe = new GameObject("InputProbe").AddComponent<InputProbe>();
            Set(probe, "field", field); Set(probe, "committedText", committed); Set(probe, "compositionText", comp);
            Set(probe, "keyLog", log); Set(probe, "atlasInfo", atlas);
            Set(probe, "fonts", new Object[] { regular, medium, sans });
            Save(scene, "TypographyInput");
        }

        static void BuildSandbox(Material particleMat)
        {
            var scene = NewScene("GameplaySandbox", true, 0.25f);
            var canvas = Canvas();
            Tag(canvas, "SANDBOX KỸ THUẬT G-003 · không phải Meteor Defense chính thức");
            BackButton(canvas);

            var hud = Rect("HUD", canvas, new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(1920, 120), new Vector2(0.5f, 1));
            var hpLabel = Label("HPLabel", hud, "HP / PHÒNG TUYẾN", 18, Muted, medium); Place(hpLabel.rectTransform, 290, -24, 260, 26);
            for (int i = 0; i < 4; i++)
            {
                var icon = Rect($"HP_{i}", hud, new Vector2(0, 1), new Vector2(292 + i * 46, -56), new Vector2(38, 30), new Vector2(0, 1)).gameObject.AddComponent<Image>();
                icon.sprite = S("UI/playerLife2_blue.png"); icon.preserveAspect = true; icon.raycastTarget = false;
            }
            var score = Label("Score", hud, "", 20, Text, medium, TextAlignmentOptions.TopRight); PlaceRight(score.rectTransform, -330, -36, 260, 80);
            var combo = Label("Combo", hud, "", 20, Text, medium, TextAlignmentOptions.TopRight); PlaceRight(combo.rectTransform, -150, -36, 160, 80);
            var stats = Label("Stats", hud, "", 18, Muted, regular, TextAlignmentOptions.TopRight); PlaceRight(stats.rectTransform, -50, -110, 520, 30);

            var console = PanelImage("AnswerConsole", canvas, new Vector2(0, 0), new Vector2(40, 30), new Vector2(760, 150));
            console.rectTransform.pivot = Vector2.zero;
            var lang = Label("Lang", console.transform, "", 20, Accent, medium); Place(lang.rectTransform, 26, -16, 700, 30);
            var field = InputField(console.transform, new Vector2(0, 0), new Vector2(24, 24), new Vector2(712, 64), "Gõ từ tiếng Anh…");
            ((RectTransform)field.transform).pivot = Vector2.zero;
            var help = Label("Help", canvas, "Tab đổi mục tiêu · Enter bắn · F1 đổi EN/JA · F2 giảm chuyển động · F3/F4 ± 5 thiên thạch · Esc về menu", 20, Muted, regular, TextAlignmentOptions.BottomRight);
            var hrt = help.rectTransform; hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(1, 0); hrt.anchoredPosition = new Vector2(-40, 34); hrt.sizeDelta = new Vector2(700, 60);
            var toast = Label("Toast", canvas, "", 28, Text, medium, TextAlignmentOptions.Center);
            var tr = toast.rectTransform; tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0.5f, 0); tr.anchoredPosition = new Vector2(0, 260); tr.sizeDelta = new Vector2(1100, 44);
            toast.gameObject.SetActive(false);

            var ctrl = new GameObject("SandboxController").AddComponent<SandboxController>();
            Set(ctrl, "meteorSprites", new Object[] { S("Meteors/meteorGrey_big1.png"), S("Meteors/meteorBrown_big1.png"), S("Meteors/meteorGrey_big2.png") });
            Set(ctrl, "shipSprite", S("Ship/playerShip2_blue.png")); Set(ctrl, "flameSprite", S("VFX/fire00.png"));
            Set(ctrl, "shieldSprite", S("VFX/shield1.png")); Set(ctrl, "laserSprite", S("VFX/laserBlue01.png"));
            Set(ctrl, "reticleSprite", S("UI/crosshair_color_a_double.png")); Set(ctrl, "labelSprite", S("UI/panel_rectangle.png"));
            Set(ctrl, "particleMaterial", particleMat); Set(ctrl, "lineMaterial", BuildLineMaterial()); Set(ctrl, "font", medium);
            Set(ctrl, "laserClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_laser1.ogg"));
            Set(ctrl, "hitClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_zap.ogg"));
            Set(ctrl, "background", Object.FindFirstObjectByType<GalaxyBackground>());
            Set(ctrl, "input", field); Set(ctrl, "scoreText", score); Set(ctrl, "comboText", combo);
            Set(ctrl, "statsText", stats); Set(ctrl, "toastText", toast); Set(ctrl, "langText", lang);
            Save(scene, "GameplaySandbox");
        }

        static void BuildMediaProbe()
        {
            var scene = NewScene("MediaProbe", true, 0.4f);
            var canvas = Canvas();
            Tag(canvas, "G-003.8 · Media từ Content Pack thử nghiệm (needs_review, test_only)");
            BackButton(canvas);
            var frame = PanelImage("ImageFrame", canvas, new Vector2(0, 0.5f), new Vector2(120, 0), new Vector2(760, 760));
            frame.rectTransform.pivot = new Vector2(0, 0.5f);
            frame.color = new Color32(233, 239, 237, 255);
            var raw = Rect("Image", frame.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720, 720)).gameObject.AddComponent<RawImage>();
            var fit = raw.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var right = PanelImage("Controls", canvas, new Vector2(1, 0.5f), new Vector2(-120, 0), new Vector2(860, 760));
            right.rectTransform.pivot = new Vector2(1, 0.5f);
            Column(right.transform, 16);
            var info = Label("ItemInfo", right.transform, "", 30, Text, medium); info.gameObject.AddComponent<LayoutElement>().minHeight = 200;
            var en = MakeButton("PlayEnglish", right.transform, "Phát âm English", true);
            var ja = MakeButton("PlayJapanese", right.transform, "Phát âm 日本語", true);
            var missing = MakeButton("MissingFile", right.transform, "Thử: tệp ảnh không tồn tại", true);
            var invalid = MakeButton("InvalidPath", right.transform, "Thử: đường dẫn ra ngoài pack", true);
            var status = Label("Status", right.transform, "", 24, Muted, regular); status.gameObject.AddComponent<LayoutElement>().minHeight = 90;
            var note = Label("Note", right.transform, "Đọc trực tiếp từ reports/EXCEL_15_SMOKE/…/content_pack_v46. Không sao chép vào Assets, không đổi trạng thái needs_review. Không phải Content Pack runtime (G-004).", 18, Muted, regular);
            note.gameObject.AddComponent<LayoutElement>().minHeight = 70;
            var probe = new GameObject("MediaProbe").AddComponent<MediaProbe>();
            Set(probe, "image", raw); Set(probe, "itemInfo", info); Set(probe, "status", status);
            Set(probe, "playEnglish", en); Set(probe, "playJapanese", ja); Set(probe, "missingFile", missing); Set(probe, "invalidPath", invalid);
            Save(scene, "MediaProbe");
        }

        /// <summary>Owner R7: futuristic ship console. Chamfered glass plate with a thin cyan edge, corner brackets and a faint grid.</summary>
        static Image Console(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var plate = Rect(name, parent, anchor, pos, size, pivot).gameObject.AddComponent<Image>();
            plate.sprite = S("UI/hud_fill.png"); plate.type = Image.Type.Sliced; plate.color = new Color32(8, 22, 42, 200);
            var grid = Rect("Grid", plate.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(grid.rectTransform, 14, 14, 14, 14);
            grid.sprite = S("UI/hud_grid.png"); grid.type = Image.Type.Tiled; grid.color = new Color32(89, 216, 255, 12); grid.raycastTarget = false;
            var edge = Rect("Edge", plate.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(edge.rectTransform, 0, 0, 0, 0);
            edge.sprite = S("UI/hud_stroke.png"); edge.type = Image.Type.Sliced; edge.color = new Color32(89, 216, 255, 120); edge.raycastTarget = false;
            var corners = Rect("Corners", plate.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(corners.rectTransform, -8, -8, -8, -8);
            corners.sprite = S("UI/hud_corners.png"); corners.type = Image.Type.Sliced; corners.color = new Color32(140, 235, 255, 200); corners.raycastTarget = false;
            foreach (var deco in new Component[] { grid, edge, corners }) deco.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;   // decoration, never a layout item when the plate holds a Column
            return plate;
        }

        static TextMeshProUGUI HudTag(string name, Transform parent, string text, float x, float y, float w)
        {
            var t = Label(name, parent, text, 18, UiTheme.Primary, display);
            t.characterSpacing = 12; Place(t.rectTransform, x, y, w, 26);
            return t;
        }

        static void BuildLibrary()
        {
            var scene = NewScene("VocabularyLibrary", true, 0.4f);
            var canvas = Canvas();
            BackButton(canvas);
            HudTag("TitleTag", canvas, "NAV-CHART // HỆ SAO BỘ TỪ", 284, -14, 700);
            var title = Label("Title", canvas, "THƯ VIỆN TỪ VỰNG", 40, Text, display);
            title.characterSpacing = 6; title.fontSharedMaterial = TitleGlowMaterial();
            Place(title.rectTransform, 280, -38, 900, 56);
            var import = Pill(MakeButton("ImportExcel", canvas, "+  Nhập từ Excel", false, 56, true), true);
            Place((RectTransform)import.transform, 1270, -22, 300, 58);
            var activeJob = Pill(MakeButton("ActiveJob", canvas, "Đang tạo bộ từ…", false, 56), false);
            Place((RectTransform)activeJob.transform, 1590, -22, 300, 58);
            var jobLabel = activeJob.GetComponentInChildren<TextMeshProUGUI>(); jobLabel.fontSize = 22;
            // R10: the button fills left to right with the import progress (clipped copy of the pill).
            var jobClip = Rect("LoadFill", activeJob.transform, new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 58), new Vector2(0, 0.5f));
            jobClip.anchorMin = new Vector2(0, 0); jobClip.anchorMax = new Vector2(0, 1); jobClip.sizeDelta = new Vector2(0, 0);
            jobClip.gameObject.AddComponent<RectMask2D>();
            var jobFill = Rect("Fill", jobClip, new Vector2(0, 0.5f), Vector2.zero, new Vector2(300, 58), new Vector2(0, 0.5f)).gameObject.AddComponent<Image>();
            jobFill.sprite = activeJob.image.sprite; jobFill.type = activeJob.image.type; jobFill.color = new Color32(89, 216, 255, 110); jobFill.raycastTarget = false;
            jobClip.SetSiblingIndex(jobLabel.transform.GetSiblingIndex());

            // Left console: the scrollable star chart.
            var left = Rect("PackList", canvas, new Vector2(0, 1), new Vector2(40, -112), new Vector2(1060, 930), new Vector2(0, 1)).gameObject.AddComponent<Image>();
            left.sprite = S("UI/hud_tab_fill.png"); left.type = Image.Type.Sliced; left.color = new Color32(8, 22, 42, 200);
            var leftGrid = Rect("Grid", left.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(leftGrid.rectTransform, 14, 30, 14, 14);
            leftGrid.sprite = S("UI/hud_grid.png"); leftGrid.type = Image.Type.Tiled; leftGrid.color = new Color32(89, 216, 255, 12); leftGrid.raycastTarget = false;
            var leftEdge = Rect("Edge", left.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(leftEdge.rectTransform, 0, 0, 0, 0);
            leftEdge.sprite = S("UI/hud_tab_stroke.png"); leftEdge.type = Image.Type.Sliced; leftEdge.color = new Color32(89, 216, 255, 130); leftEdge.raycastTarget = false;
            var ruler = Rect("Ruler", left.transform, new Vector2(0, 1), new Vector2(10, -110), new Vector2(24, 740), new Vector2(0, 1)).gameObject.AddComponent<Image>();
            ruler.sprite = S("UI/hud_ruler.png"); ruler.type = Image.Type.Tiled; ruler.color = new Color32(89, 216, 255, 110); ruler.raycastTarget = false;
            HudTag("ChartTag", left.transform, "BẢN ĐỒ SAO", 30, -10, 170);
            var state = Label("ListState", left.transform, "", 20, Muted, regular); Place(state.rectTransform, 44, -50, 700, 32);
            var rescan = Pill(MakeButton("Rescan", left.transform, "Quét lại", true, 44), false);
            Place((RectTransform)rescan.transform, 836, -30, 196, 50);
            rescan.GetComponentInChildren<TextMeshProUGUI>().fontSize = 22;
            var spinner = Rect("RescanSpinner", rescan.transform, new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(26, 26), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            spinner.sprite = S("UI/spinner_arc.png"); spinner.color = Accent; spinner.raycastTarget = false;
            var divider = Rect("Divider", left.transform, new Vector2(0, 1), new Vector2(30, -96), new Vector2(1000, 1), new Vector2(0, 1)).gameObject.AddComponent<Image>();
            divider.sprite = S("UI/white.png"); divider.color = new Color32(89, 216, 255, 60); divider.raycastTarget = false;
            var viewport = Rect("Viewport", left.transform, new Vector2(0, 1), new Vector2(20, -100), new Vector2(1000, 770), new Vector2(0, 1));
            var vpImg = viewport.gameObject.AddComponent<Image>(); vpImg.sprite = S("UI/white.png"); vpImg.color = new Color(0, 0, 0, 0);   // wheel scrolling works over empty space too
            var mask = viewport.gameObject.AddComponent<RectMask2D>(); mask.softness = new Vector2Int(0, 36);   // planets fade at the chart edges
            var content = Rect("Content", viewport, new Vector2(0, 1), Vector2.zero, new Vector2(1000, 0), new Vector2(0, 1));
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.horizontal = false; scroll.viewport = viewport; scroll.scrollSensitivity = 40; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.inertia = true;
            var bar = Rect("Scrollbar", left.transform, new Vector2(0, 1), new Vector2(1030, -110), new Vector2(8, 750), new Vector2(0, 1)).gameObject.AddComponent<Image>();
            bar.sprite = S("UI/pill_fill.png"); bar.type = Image.Type.Sliced; bar.color = new Color32(89, 216, 255, 30);
            var slide = Rect("Sliding", bar.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(slide, 0, 0, 0, 0);
            var handle = Rect("Handle", slide, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(handle.rectTransform, 0, 0, 0, 0);
            handle.sprite = S("UI/pill_fill.png"); handle.type = Image.Type.Sliced; handle.color = new Color32(89, 216, 255, 170);
            var sb = bar.gameObject.AddComponent<Scrollbar>(); sb.direction = Scrollbar.Direction.BottomToTop; sb.handleRect = handle.rectTransform; sb.targetGraphic = handle;
            scroll.verticalScrollbar = sb; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            // One planet node: halo, tick ring, spinning planet under a fixed shade, mastery arc, lock-on brackets, label.
            var row = MakeButton("RowTemplate", content, "", true, 96);
            Place((RectTransform)row.transform, 0, 0, 580, 200);
            row.image.sprite = S("UI/white.png"); row.image.color = new Color(1, 1, 1, 0); row.transition = Selectable.Transition.None;
            Image NodePart(string n, string sprite, float size, Color c, Material m = null)
            {
                var img = Rect(n, row.transform, new Vector2(0, 1), new Vector2(100, -100), new Vector2(size, size), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
                img.sprite = S(sprite); img.color = c; img.raycastTarget = false; img.preserveAspect = true; if (m != null) img.material = m;
                return img;
            }
            var halo = NodePart("Halo", "VFX/glow_circle_05.png", 300, new Color(0.35f, 0.85f, 1f, 0.06f), glowMat);
            var ring = NodePart("OrbitRing", "UI/hud_tick_ring.png", 190, new Color(0.55f, 0.9f, 1f, 0.22f));
            var ringBack = NodePart("RingBack", "Planets/ring_back.png", 280, Color.white);
            var planet = NodePart("Planet", "Planets/kenney_planet00.png", 140, Color.white);
            var shade = NodePart("Shade", "VFX/planet_shade.png", 140, new Color(1, 1, 1, 0.85f));
            var ringFront = NodePart("RingFront", "Planets/ring_front.png", 280, Color.white);
            var arc = NodePart("MasteryArc", "UI/ring_solid.png", 160, Accent);
            arc.type = Image.Type.Filled; arc.fillMethod = Image.FillMethod.Radial360; arc.fillOrigin = (int)Image.Origin360.Top; arc.fillClockwise = true;
            var reticle = NodePart("Reticle", "UI/hud_corners.png", 220, new Color(0.55f, 0.92f, 1f, 0f));
            reticle.type = Image.Type.Sliced; reticle.preserveAspect = false;
            var mastery = Label("MasteryRing", row.transform, "", 16, Accent, medium, TextAlignmentOptions.Center);
            Place(mastery.rectTransform, 40, -178, 120, 24);
            var rowLabel = row.GetComponentInChildren<TextMeshProUGUI>();
            rowLabel.color = Text; rowLabel.alignment = TextAlignmentOptions.Left; rowLabel.fontSize = 24; rowLabel.lineSpacing = 6;
            rowLabel.textWrappingMode = TextWrappingModes.NoWrap; rowLabel.overflowMode = TextOverflowModes.Ellipsis;
            rowLabel.rectTransform.offsetMin = new Vector2(236, 30); rowLabel.rectTransform.offsetMax = new Vector2(-8, -30);
            var badge = Rect("NewBadge", row.transform, new Vector2(0, 1), new Vector2(100, -18), new Vector2(86, 30), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            badge.sprite = S("UI/chip_fill.png"); badge.type = Image.Type.Sliced; badge.color = new Color32(255, 200, 87, 255); badge.raycastTarget = false;
            var badgeText = Label("Text", badge.transform, "NEW", 17, new Color32(24, 16, 4, 255), display, TextAlignmentOptions.Center); Stretch(badgeText.rectTransform, 0, 0, 0, 0);
            badgeText.characterSpacing = 4; badge.gameObject.SetActive(false);   // R9: freshly imported planet
            var node = row.gameObject.AddComponent<PlanetNode>();
            Set(node, "planet", planet.rectTransform); Set(node, "shade", shade.rectTransform); Set(node, "ring", ring.rectTransform); Set(node, "arc", arc.rectTransform);
            Set(node, "halo", halo); Set(node, "reticle", reticle); Set(node, "ringImage", ring); Set(node, "ringBack", ringBack); Set(node, "ringFront", ringFront);
            Set(node, "hoverSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_tick.ogg"));

            var importStatus = Label("ImportStatus", left.transform, "", 17, Muted, regular); Place(importStatus.rectTransform, 34, -884, 990, 30);
            var forming = new GameObject("FormingPlanet", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            forming.transform.SetParent(left.transform, false); Place(forming.rectTransform, 780, -20, 64, 64);
            forming.sprite = S("Planets/kenney_planet05.png"); forming.preserveAspect = true; forming.raycastTarget = false;
            var formingRing = new GameObject("FormingRing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            formingRing.transform.SetParent(forming.transform, false); Stretch(formingRing.rectTransform, -8, -8, -8, -8);
            formingRing.sprite = S("UI/ring_solid.png"); formingRing.type = Image.Type.Filled; formingRing.fillMethod = Image.FillMethod.Radial360; formingRing.color = Accent; formingRing.raycastTarget = false;

            // Developer-only controls (F12).
            var devPanel = PanelImage("TechnicalDetails", canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1550, 800));
            var dMeta = Label("DetailMeta", devPanel.transform, "", 18, Muted, regular); Place(dMeta.rectTransform, 28, -40, 1400, 170);
            var path = InputField(devPanel.transform, new Vector2(0, 1), new Vector2(28, -360), new Vector2(620, 60), "Đường dẫn thư mục hoặc tệp content_pack*.json…");
            ((RectTransform)path.transform).pivot = new Vector2(0, 1);
            path.pointSize = 22; ((TMP_Text)path.placeholder).fontSize = 22;
            var open = MakeButton("OpenPath", devPanel.transform, "Mở pack", true, 60); Place((RectTransform)open.transform, 665, -360, 140, 60);
            var drop = Label("DropHint", devPanel.transform, "", 18, Muted, regular); Place(drop.rectTransform, 28, -430, 1000, 40);
            var showAll = MakeButton("ShowAllPacks", devPanel.transform, "Hiện cả pack lỗi", true, 52); Place((RectTransform)showAll.transform, 28, -490, 300, 52);
            showAll.GetComponentInChildren<TextMeshProUGUI>().fontSize = 22;
            var promote = MakeButton("PromotePack", devPanel.transform, "Duyệt & promote", false, 44); Place((RectTransform)promote.transform, 340, -490, 310, 52);
            var playEn = MakeButton("PlayEnglish", devPanel.transform, "▶ Chơi EN–VI", false, 60); Place((RectTransform)playEn.transform, 28, -570, 374, 60);
            var playJa = MakeButton("PlayJapanese", devPanel.transform, "▶ Chơi JA–VI", false, 60); Place((RectTransform)playJa.transform, 418, -570, 374, 60);
            var review = MakeButton("ReviewPreview", devPanel.transform, "Xem mục cần kiểm tra", false, 52); Place((RectTransform)review.transform, 28, -240, 764, 52);
            var reviewNote = Label("ReviewNote", devPanel.transform, "Mục needs_review / failed chỉ hiển thị để kiểm tra nội dung.", 18, Muted, regular); Place(reviewNote.rectTransform, 28, -310, 764, 50);
            var overlay = canvas.gameObject.AddComponent<DevOverlay>(); Set(overlay, "panel", devPanel.gameObject);

            // Right console: the locked target (selected pack).
            var right = Console("PackDetail", canvas, new Vector2(1, 1), new Vector2(-40, -112), new Vector2(760, 930), new Vector2(1, 1));
            HudTag("TargetTag", right.transform, "BẢNG MỤC TIÊU", 34, -24, 460);
            var planetGroup = Rect("DrawerPlanet", right.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); Stretch(planetGroup, 0, 0, 0, 0);
            var detailRing = Rect("DetailRing", right.transform, new Vector2(0, 1), new Vector2(620, -120), new Vector2(200, 200), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            detailRing.sprite = S("UI/hud_tick_ring.png"); detailRing.color = new Color(0.55f, 0.9f, 1f, 0.45f); detailRing.raycastTarget = false;
            Set(detailRing.gameObject.AddComponent<Spinner>(), "speed", 8f);
            var dPlanet = Rect("DetailPlanet", planetGroup, new Vector2(0, 1), new Vector2(620, -120), new Vector2(150, 150), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            dPlanet.preserveAspect = true; dPlanet.raycastTarget = false;
            Set(dPlanet.gameObject.AddComponent<Spinner>(), "speed", -7f);
            var dShade = Rect("DetailShade", planetGroup, new Vector2(0, 1), new Vector2(620, -120), new Vector2(150, 150), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
            dShade.sprite = S("VFX/planet_shade.png"); dShade.color = new Color(1, 1, 1, 0.85f); dShade.raycastTarget = false;
            var dTitle = Label("DetailTitle", right.transform, "", 34, Text, display); Place(dTitle.rectTransform, 34, -58, 480, 50);
            dTitle.textWrappingMode = TextWrappingModes.NoWrap; dTitle.overflowMode = TextOverflowModes.Ellipsis;
            var dStatus = Label("DetailStatus", right.transform, "", 22, new Color32(131, 226, 177, 255), medium); Place(dStatus.rectTransform, 34, -112, 330, 34);
            // R10: click the name (or "Đổi tên") to rename the pack in place.
            var titleButton = dTitle.gameObject.AddComponent<Button>(); titleButton.transition = Selectable.Transition.None; titleButton.navigation = new Navigation { mode = Navigation.Mode.None };
            dTitle.raycastTarget = true;
            var rename = InputField(right.transform, new Vector2(0, 1), new Vector2(34, -54), new Vector2(480, 56), "Tên bộ từ…");
            rename.name = "RenameInput"; ((RectTransform)rename.transform).pivot = new Vector2(0, 1);
            rename.pointSize = 28; rename.characterLimit = 48; rename.lineType = TMP_InputField.LineType.SingleLine;
            var renameBg = rename.GetComponent<Image>(); renameBg.sprite = S("UI/chip_fill.png"); renameBg.color = new Color32(4, 14, 28, 235);
            rename.gameObject.SetActive(false);
            var dCounts = Label("DetailCounts", right.transform, "", 22, Text, regular); dCounts.lineSpacing = 14; Place(dCounts.rectTransform, 34, -244, 690, 230);
            var sep = Rect("Divider", right.transform, new Vector2(0, 1), new Vector2(30, -228), new Vector2(700, 1), new Vector2(0, 1)).gameObject.AddComponent<Image>();
            sep.sprite = S("UI/white.png"); sep.color = new Color32(89, 216, 255, 60); sep.raycastTarget = false;
            var actions = Rect("DrawerActions", right.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); Stretch(actions, 0, 0, 0, 0);
            HudTag("ModesHeading", actions, "NGÔN NGỮ HỌC", 34, -500, 500);
            var en = Pill(MakeButton("ModeEnglish", actions, "EN – VI", false, 56), false); Place((RectTransform)en.transform, 34, -536, 336, 58);
            var ja = Pill(MakeButton("ModeJapanese", actions, "JA – VI", false, 56), false); Place((RectTransform)ja.transform, 390, -536, 336, 58);
            var learn = Pill(MakeButton("LearnFlashcards", actions, "Học flashcard", false, 72, true), true); Place((RectTransform)learn.transform, 34, -626, 692, 74);
            var play = Pill(MakeButton("PlaySelected", actions, "▶  Chơi ngay", false, 60), false); Place((RectTransform)play.transform, 34, -716, 692, 62);
            var playHint = Label("PlayHint", actions, "", 18, Muted, regular); Place(playHint.rectTransform, 34, -796, 692, 60);
            var renameButton = Ghost(Pill(MakeButton("RenamePack", actions, "Đổi tên", true, 44), false)); Place((RectTransform)renameButton.transform, 372, -106, 150, 44);
            renameButton.GetComponentInChildren<TextMeshProUGUI>().fontSize = 19;

            var ctrl = new GameObject("VocabularyLibrary").AddComponent<VocabularyLibraryController>();
            Set(ctrl, "renameInput", rename); Set(ctrl, "renameButton", renameButton); Set(ctrl, "titleButton", titleButton);
            Set(ctrl, "planetSprites", PlanetSprites()); Set(ctrl, "detailDrawer", right.gameObject);
            Set(ctrl, "detailPlanet", dPlanet); Set(ctrl, "drawerActions", actions.gameObject); Set(ctrl, "drawerPlanet", planetGroup.gameObject); Set(ctrl, "rescanSpinner", spinner); Set(ctrl, "routeDot", S("UI/route_dot.png"));
            Set(ctrl, "formingPlanet", forming); Set(ctrl, "formingRing", formingRing);
            Set(ctrl, "learnButton", learn); Set(ctrl, "playButton", play);
            Set(ctrl, "listContent", content); Set(ctrl, "rowTemplate", row); Set(ctrl, "listState", state);
            Set(ctrl, "detailTitle", dTitle); Set(ctrl, "detailStatus", dStatus); Set(ctrl, "detailCounts", dCounts); Set(ctrl, "detailMeta", dMeta); Set(ctrl, "dropHint", drop);
            Set(ctrl, "englishButton", en); Set(ctrl, "japaneseButton", ja); Set(ctrl, "reviewButton", review); Set(ctrl, "openButton", open); Set(ctrl, "rescanButton", rescan); Set(ctrl, "showAllButton", showAll); Set(ctrl, "playEnglishButton", playEn); Set(ctrl, "playJapaneseButton", playJa); Set(ctrl, "playHint", playHint);
            Set(ctrl, "pathInput", path);
            Set(ctrl, "moveSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_tick.ogg"));
            Set(ctrl, "lockSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_lock.ogg"));
            Set(ctrl, "importButton", import); Set(ctrl, "importStatus", importStatus); Set(ctrl, "activeJobButton", activeJob); Set(ctrl, "jobFill", jobClip); Set(ctrl, "jobFillImage", jobFill); Set(ctrl, "promoteButton", promote);
            Save(scene, "VocabularyLibrary");
        }

        static void BuildPreview()
        {
            var scene = NewScene("VocabularyPreview", true, 0.4f);
            Set(Object.FindFirstObjectByType<SceneNav>(), "backScene", "VocabularyLibrary");
            var canvas = Canvas();
            // Owner R7c: the flashcard is a console card in the middle; mark buttons flank it, controls sit under it.
            BackButton(canvas);
            HudTag("TitleTag", canvas, "FLASHCARD // HUẤN LUYỆN TỪ", 284, -14, 700);
            var title = Label("Title", canvas, "ÔN TẬP TỪ VỰNG", 40, Text, display);
            title.characterSpacing = 6; title.fontSharedMaterial = TitleGlowMaterial();
            Place(title.rectTransform, 280, -38, 900, 56);
            void Center(Component c, float x, float y, float w, float h)
            {
                var rt = (RectTransform)c.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
            }
            var en = Pill(MakeButton("ModeEnglish", canvas, "EN – VI", true, 56), false); Place((RectTransform)en.transform, 1270, -22, 300, 58);
            var ja = Pill(MakeButton("ModeJapanese", canvas, "JA – VI", true, 56), false); Place((RectTransform)ja.transform, 1590, -22, 300, 58);

            var card = Console("Card", canvas, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(1040, 600), new Vector2(0.5f, 0.5f));
            var edge = card.transform.Find("Edge").GetComponent<Image>();
            var faceTag = HudTag("FaceTag", card.transform, "MẶT TRƯỚC", 40, -30, 600);
            var counter = Label("Counter", card.transform, "", 20, Muted, medium, TextAlignmentOptions.TopRight); Place(counter.rectTransform, 440, -28, 560, 30);
            var src = Label("SourceText", card.transform, "", 120, Text, medium, TextAlignmentOptions.Center);
            Stretch(src.rectTransform, 40, 80, 40, 110);
            src.enableAutoSizing = true; src.fontSizeMin = 44; src.fontSizeMax = 120; src.overflowMode = TextOverflowModes.Ellipsis;
            var frontHint = Label("FrontHint", src.transform, "Nhấn Space hoặc bấm Lật thẻ để xem nghĩa", 20, Muted, regular, TextAlignmentOptions.Center);
            var fh = frontHint.rectTransform; fh.anchorMin = new Vector2(0, 0); fh.anchorMax = new Vector2(1, 0); fh.pivot = new Vector2(0.5f, 1f); fh.anchoredPosition = new Vector2(0, -24); fh.sizeDelta = new Vector2(0, 30);
            var frame = Rect("ImageFrame", card.transform, new Vector2(0, 1), new Vector2(40, -80), new Vector2(440, 440), new Vector2(0, 1)).gameObject.AddComponent<Image>();
            frame.sprite = S("UI/hud_fill.png"); frame.type = Image.Type.Sliced; frame.color = new Color32(233, 239, 237, 255);
            var raw = Rect("Image", frame.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(410, 410)).gameObject.AddComponent<RawImage>();
            raw.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var meaning = Label("Meaning", card.transform, "", 64, new Color32(169, 227, 220, 255), medium, TextAlignmentOptions.Left);
            Place(meaning.rectTransform, 520, -110, 480, 400);
            meaning.enableAutoSizing = true; meaning.fontSizeMin = 30; meaning.fontSizeMax = 64; meaning.alignment = TextAlignmentOptions.MidlineLeft;
            var stamp = Label("Stamp", card.transform, "", 76, Text, display, TextAlignmentOptions.Center);
            Center(stamp, 0, 0, 800, 120); stamp.characterSpacing = 10; stamp.rectTransform.localRotation = Quaternion.Euler(0, 0, -8); stamp.gameObject.SetActive(false);
            var empty = Label("Empty", card.transform, "", 30, Warn, medium, TextAlignmentOptions.Center); Center(empty, 0, 0, 900, 120);

            var dots = Rect("ProgressDots", canvas, new Vector2(0.5f, 0.5f), new Vector2(0, -268), new Vector2(1040, 28));
            var dl = dots.gameObject.AddComponent<HorizontalLayoutGroup>(); dl.spacing = 6; dl.childAlignment = TextAnchor.MiddleCenter;
            dl.childControlWidth = dl.childControlHeight = false; dl.childForceExpandWidth = dl.childForceExpandHeight = false;

            var prev = Pill(MakeButton("Prev", canvas, "←", true, 64), false); Center(prev, -350, -332, 120, 64);
            var play = Pill(MakeButton("PlayAudio", canvas, "Phát âm", true, 64), false); Center(play, -160, -332, 220, 64);
            var flip = Pill(MakeButton("FlipCard", canvas, "Lật thẻ · Space", true, 64), false); Center(flip, 120, -332, 300, 64);
            var next = Pill(MakeButton("Next", canvas, "→", true, 64), false); Center(next, 350, -332, 120, 64);
            Button Mark(string name, string label, Color32 tint, float x)
            {
                var b = Pill(MakeButton(name, canvas, label, true, 120), false); Center(b, x, 60, 270, 120);
                b.transform.Find("Edge").GetComponent<Image>().color = new Color32(tint.r, tint.g, tint.b, 170);
                var l = b.GetComponentInChildren<TextMeshProUGUI>(); l.color = tint; l.fontSize = 26;
                return b;
            }
            var known = Mark("MarkKnown", "1 · Đã thuộc", new Color32(131, 226, 177, 255), -680);
            var unknown = Mark("MarkUnknown", "2 · Chưa thuộc", new Color32(242, 179, 107, 255), 680);
            var game = Pill(MakeButton("PlayAfterReview", canvas, "▶  Ôn xong, chơi game", false, 72, true), true); Center(game, 0, -428, 560, 74);
            var gameHint = Label("GameHint", canvas, "", 19, Warn, regular, TextAlignmentOptions.Center); Center(gameHint, 0, -486, 900, 28);
            var keyHint = Label("KeyHint", canvas, "← → chuyển thẻ  ·  ↑ ↓ / Space lật thẻ  ·  1 / 2 đánh dấu  ·  Enter phát âm  ·  Esc quay lại", 18, Muted, regular, TextAlignmentOptions.Center);
            Center(keyHint, 0, -516, 1200, 26);

            var devPanel = PanelImage("TechnicalDetails", canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 500));
            var tag = Label("ItemTag", devPanel.transform, "", 22, Text, medium); Place(tag.rectTransform, 30, -26, 1100, 40);
            var info = Label("Info", devPanel.transform, "", 18, Muted, regular); Place(info.rectTransform, 30, -90, 1100, 80);
            var media = Label("MediaStatus", devPanel.transform, "", 20, Muted, regular); Place(media.rectTransform, 30, -180, 1100, 90);
            var overlay = canvas.gameObject.AddComponent<DevOverlay>(); Set(overlay, "panel", devPanel.gameObject);

            var ctrl = new GameObject("VocabularyPreview").AddComponent<VocabularyPreviewController>();
            Set(ctrl, "image", raw); Set(ctrl, "sourceText", src); Set(ctrl, "meaningText", meaning); Set(ctrl, "info", info); Set(ctrl, "counter", counter);
            Set(ctrl, "itemTag", tag); Set(ctrl, "mediaStatus", media); Set(ctrl, "emptyText", empty);
            Set(ctrl, "prevButton", prev); Set(ctrl, "nextButton", next); Set(ctrl, "playButton", play); Set(ctrl, "englishButton", en); Set(ctrl, "japaneseButton", ja);
            Set(ctrl, "gameButton", game); Set(ctrl, "gameHint", gameHint);
            Set(ctrl, "flipButton", flip); Set(ctrl, "knownButton", known); Set(ctrl, "unknownButton", unknown); Set(ctrl, "card", card.rectTransform); Set(ctrl, "backImageFrame", frame.gameObject);
            Set(ctrl, "progressDots", dots); Set(ctrl, "dotSprite", S("UI/route_dot.png")); Set(ctrl, "cardEdge", edge); Set(ctrl, "stamp", stamp); Set(ctrl, "faceTag", faceTag);
            Set(ctrl, "flipSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_flip.ogg"));
            Set(ctrl, "moveSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_tick.ogg"));
            Set(ctrl, "knownSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_known.ogg"));
            Set(ctrl, "unknownSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ui_unknown.ogg"));
            Save(scene, "VocabularyPreview");
        }

        /// <summary>R9 planet loader: halo, progress ring, boot scan arc, dim planet, lit copy filling from the bottom, shade, percent.</summary>
        static PlanetLoader PlanetLoaderUI(string name, Transform parent, Vector2 pos, float size, string planetSprite)
        {
            var root = Rect(name, parent, new Vector2(0, 1), pos, new Vector2(size * 1.5f, size * 1.5f), new Vector2(0.5f, 0.5f));
            Image Part(string n, Transform p, string sprite, float s, Color c, Material m = null)
            {
                var img = Rect(n, p, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s, s), new Vector2(0.5f, 0.5f)).gameObject.AddComponent<Image>();
                img.sprite = S(sprite); img.color = c; img.raycastTarget = false; img.preserveAspect = true; if (m != null) img.material = m;
                return img;
            }
            Part("Halo", root, "VFX/glow_circle_05.png", size * 1.9f, new Color(0.35f, 0.85f, 1f, 0.10f), glowMat);
            Part("RingTrack", root, "UI/ring_solid.png", size * 1.26f, new Color(0.35f, 0.85f, 1f, 0.12f));
            var ring = Part("Ring", root, "UI/ring_solid.png", size * 1.26f, Accent);
            ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = (int)Image.Origin360.Top; ring.fillClockwise = true; ring.fillAmount = 0f;
            Part("TickRing", root, "UI/hud_tick_ring.png", size * 1.42f, new Color(0.55f, 0.9f, 1f, 0.25f));
            var scan = Part("ScanArc", root, "UI/spinner_arc.png", size * 1.26f, new Color(0.55f, 0.92f, 1f, 0.9f));
            var body = Rect("Body", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), new Vector2(0.5f, 0.5f));
            var dim = Part("DimPlanet", body, planetSprite, size, new Color(0.32f, 0.42f, 0.55f, 0.75f));
            var mask = Rect("FillMask", body, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size, 0), new Vector2(0.5f, 0f));
            mask.gameObject.AddComponent<RectMask2D>();
            var lit = Part("LitPlanet", mask, planetSprite, size, Color.white);
            lit.rectTransform.anchorMin = lit.rectTransform.anchorMax = new Vector2(0.5f, 0f); lit.rectTransform.anchoredPosition = new Vector2(0, size / 2f);
            Part("Shade", body, "VFX/planet_shade.png", size, new Color(1, 1, 1, 0.8f));
            var surface = Rect("Surface", body, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size, 14), new Vector2(0.5f, 0.5f));
            var glow = surface.gameObject.AddComponent<Image>(); glow.sprite = S("UI/pill_glow.png"); glow.type = Image.Type.Sliced; glow.material = glowMat;
            glow.color = new Color(0.55f, 0.95f, 1f, 0.8f); glow.raycastTarget = false;
            var pct = Label("Percent", root, "", 56, Text, display, TextAlignmentOptions.Center);
            var pr = pct.rectTransform; pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0.5f); pr.anchoredPosition = new Vector2(0, -size * 0.75f - 10); pr.sizeDelta = new Vector2(size * 1.6f, 70);
            pct.fontSharedMaterial = TitleGlowMaterial();
            var cap = Label("Caption", root, "", 20, Accent, display, TextAlignmentOptions.Center); cap.characterSpacing = 5;
            var cr = cap.rectTransform; cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0.5f, 0.5f); cr.anchoredPosition = new Vector2(0, -size * 0.75f - 62); cr.sizeDelta = new Vector2(size * 1.9f, 32);
            var loader = root.gameObject.AddComponent<PlanetLoader>();
            Set(loader, "dimPlanet", dim.rectTransform); Set(loader, "fillMask", mask); Set(loader, "litPlanet", lit.rectTransform); Set(loader, "surface", surface); Set(loader, "scanArc", scan.rectTransform);
            Set(loader, "dimImage", dim); Set(loader, "litImage", lit); Set(loader, "ring", ring); Set(loader, "surfaceGlow", glow);
            Set(loader, "percent", pct); Set(loader, "caption", cap); Set(loader, "size", size);
            return loader;
        }

        /// <summary>Library and job screen share one planet list, so a pack keeps the same planet everywhere.</summary>
        static Object[] PlanetSprites()
        {
            var planets = new List<Object>();
            for (int i = 0; i <= 9; i++) planets.Add(S($"Planets/kenney_planet{i:00}.png"));
            for (int i = 0; i < 18; i++) planets.Add(S($"Planets/gen_planet_{i:00}.png"));   // composed from Kenney Planets parts (CC0)
            return planets.ToArray();
        }

        static TextMeshProUGUI Title(Transform canvas, string tag, string title)
        {
            HudTag("TitleTag", canvas, tag, 284, -14, 900);
            var t = Label("Title", canvas, title, 40, Text, display);
            t.characterSpacing = 6; t.fontSharedMaterial = TitleGlowMaterial();
            Place(t.rectTransform, 280, -38, 1200, 56);
            return t;
        }

        /// <summary>R9 "planet scanner": booting Docker and warming the AI is starting the system; the workbook is the signal.</summary>
        static void BuildImportExcel()
        {
            var scene = NewScene("ImportExcel", true, 0.4f);
            Set(Object.FindFirstObjectByType<SceneNav>(), "backScene", "VocabularyLibrary");
            var canvas = Canvas(); BackButton(canvas);
            Title(canvas, "TRẠM QUÉT // TÌM HÀNH TINH MỚI", "NHẬP TỪ EXCEL");
            var sys = Console("SystemConsole", canvas, new Vector2(0, 1), new Vector2(40, -120), new Vector2(620, 920), new Vector2(0, 1));
            HudTag("SystemTag", sys.transform, "HỆ THỐNG DÒ TÌM", 30, -22, 560);
            var loader = PlanetLoaderUI("Scanner", sys.transform, new Vector2(310, -330), 280, "Planets/kenney_planet05.png");
            var status = Label("ValidationStatus", sys.transform, "Đang khởi động hệ thống…", 22, Warn, medium, TextAlignmentOptions.Center);
            Place(status.rectTransform, 30, -640, 560, 84); status.enableAutoSizing = true; status.fontSizeMin = 15; status.fontSizeMax = 22;
            var pick = Pill(MakeButton("ChooseWorkbook", sys.transform, "Chọn tệp Excel để quét", true), false); Place((RectTransform)pick.transform, 30, -740, 560, 64);
            var path = Label("WorkbookPath", sys.transform, "Chưa chọn tệp", 18, Muted, regular, TextAlignmentOptions.Center); Place(path.rectTransform, 30, -820, 560, 70);
            path.enableAutoSizing = true; path.fontSizeMin = 12; path.fontSizeMax = 18;

            var sig = Console("SignalConsole", canvas, new Vector2(0, 1), new Vector2(690, -120), new Vector2(1190, 920), new Vector2(0, 1));
            HudTag("SignalTag", sig.transform, "TÍN HIỆU TỪ VỰNG // XEM TRƯỚC 12 DÒNG ĐẦU", 30, -22, 1100);
            var rows = Label("PreviewRows", sig.transform, "Chưa có tín hiệu. Chọn tệp Excel để bắt đầu quét.", 21, Text, regular); Place(rows.rectTransform, 30, -66, 1130, 430); rows.lineSpacing = 8;
            HudTag("NoiseTag", sig.transform, "NHIỄU TÍN HIỆU // LỖI VÀ CẢNH BÁO", 30, -520, 1100);
            var diagnostics = Label("Diagnostics", sig.transform, "", 19, Warn, regular); Place(diagnostics.rectTransform, 30, -562, 1130, 230);
            diagnostics.enableAutoSizing = true; diagnostics.fontSizeMin = 13; diagnostics.fontSizeMax = 19;
            var ack = Ghost(Pill(MakeButton("AcknowledgeWarnings", sig.transform, "Xác nhận cảnh báo: chưa", true), false)); Place((RectTransform)ack.transform, 30, -826, 520, 64);
            var start = Pill(MakeButton("StartProcessing", sig.transform, "Bắt đầu nạp hành tinh", false, 64, true), true); Place((RectTransform)start.transform, 610, -822, 550, 68);
            var ctrl = new GameObject("ImportExcelController").AddComponent<ImportExcelController>();
            Set(ctrl, "chooseButton", pick); Set(ctrl, "ackButton", ack); Set(ctrl, "startButton", start);
            Set(ctrl, "pathLabel", path); Set(ctrl, "statusLabel", status); Set(ctrl, "diagnosticsLabel", diagnostics); Set(ctrl, "rowsLabel", rows);
            Set(ctrl, "loader", loader);
            Save(scene, "ImportExcel");
        }

        /// <summary>R9: the Docker job is shown as a new planet being loaded; done means it lands in the Library marked NEW.</summary>
        static void BuildPipelineJob()
        {
            var scene = NewScene("PipelineJob", true, 0.4f);
            Set(Object.FindFirstObjectByType<SceneNav>(), "backScene", "VocabularyLibrary");
            var canvas = Canvas(); BackButton(canvas);
            Title(canvas, "TRẠM QUÉT // NẠP HÀNH TINH", "ĐANG NẠP HÀNH TINH MỚI");
            var loader = PlanetLoaderUI("PlanetLoader", canvas, new Vector2(450, -500), 400, "Planets/kenney_planet05.png");
            var panel = Console("JobPanel", canvas, new Vector2(0, 1), new Vector2(900, -120), new Vector2(980, 790), new Vector2(0, 1));
            var state = Label("JobState", panel.transform, "", 22, Accent, medium); Place(state.rectTransform, 30, -22, 920, 36);
            var progress = Label("JobProgress", panel.transform, "", 24, Text, regular); Place(progress.rectTransform, 30, -76, 920, 520); progress.lineSpacing = 12;
            var bar = Rect("ProgressTrack", panel.transform, new Vector2(0, 1), new Vector2(30, -628), new Vector2(920, 12), new Vector2(0, 1)).gameObject.AddComponent<Image>();
            bar.sprite = S("UI/white.png"); bar.color = new Color(1, 1, 1, 0.08f); bar.raycastTarget = false;
            var fill = Rect("ProgressFill", bar.transform, new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f)).gameObject.AddComponent<Image>();
            fill.sprite = S("UI/white.png"); fill.color = Accent; fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
            fill.rectTransform.anchorMin = new Vector2(0, 0); fill.rectTransform.anchorMax = new Vector2(1, 1); fill.rectTransform.sizeDelta = Vector2.zero;
            var viewport = Rect("LogViewport", panel.transform, new Vector2(0, 1), new Vector2(30, -76), new Vector2(920, 570), new Vector2(0, 1));
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("LogContent", viewport, new Vector2(0, 1), Vector2.zero, new Vector2(920, 0), new Vector2(0, 1));
            var log = Label("JobLog", content, "", 19, Muted, regular); log.textWrappingMode = TextWrappingModes.Normal;
            log.rectTransform.anchorMin = new Vector2(0, 1); log.rectTransform.anchorMax = new Vector2(1, 1);
            log.rectTransform.pivot = new Vector2(0, 1); log.rectTransform.anchoredPosition = Vector2.zero; log.rectTransform.sizeDelta = new Vector2(0, 0);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped;
            var toggle = Ghost(Pill(MakeButton("ToggleLog", panel.transform, "Xem log chi tiết", true), false)); Place((RectTransform)toggle.transform, 30, -690, 320, 60);
            viewport.gameObject.SetActive(false);
            var stop = Pill(MakeButton("StopJob", canvas, "Dừng tác vụ", false), false); Place((RectTransform)stop.transform, 60, -960, 240, 64);
            var resume = Pill(MakeButton("ResumeJob", canvas, "Tiếp tục / thử lại", false), false); Place((RectTransform)resume.transform, 316, -960, 290, 64);
            var playEn = Pill(MakeButton("PlayNowEN", canvas, "Học EN–VI", false, 64, true), true); Place((RectTransform)playEn.transform, 622, -960, 250, 64);
            var playJa = Pill(MakeButton("PlayNowJA", canvas, "Học JA–VI", false), false); Place((RectTransform)playJa.transform, 888, -960, 250, 64);
            var back = Pill(MakeButton("ReturnLibrary", canvas, "Về Thư viện", true), false); Place((RectTransform)back.transform, 1154, -960, 280, 64);
            var freeRam = Pill(MakeButton("FreeRam", canvas, "Tắt AI (giải phóng RAM)", false), false); Place((RectTransform)freeRam.transform, 1450, -960, 410, 64);
            var ctrl = new GameObject("PipelineJobController").AddComponent<PipelineJobController>();
            Set(ctrl, "stateLabel", state); Set(ctrl, "progressLabel", progress); Set(ctrl, "logLabel", log);
            Set(ctrl, "progressBar", fill); Set(ctrl, "logScroll", scroll); Set(ctrl, "logToggle", toggle);
            Set(ctrl, "stopButton", stop); Set(ctrl, "resumeButton", resume); Set(ctrl, "playEnButton", playEn); Set(ctrl, "playJaButton", playJa); Set(ctrl, "backButton", back); Set(ctrl, "freeRamButton", freeRam);
            Set(ctrl, "loader", loader); Set(ctrl, "planetSprites", PlanetSprites());
            Save(scene, "PipelineJob");
        }

        static void BuildPackReview()
        {
            var scene = NewScene("PackReview", true, 0.4f);
            Set(Object.FindFirstObjectByType<SceneNav>(), "backScene", "VocabularyLibrary");
            var canvas = Canvas(); Tag(canvas, "G-009 · Duyệt nội dung pack"); BackButton(canvas);
            var frame = PanelImage("ImageFrame", canvas, new Vector2(0, 0.5f), new Vector2(55, -20), new Vector2(750, 760)); frame.rectTransform.pivot = new Vector2(0, 0.5f);
            var image = Rect("ReviewImage", frame.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(710, 710)).gameObject.AddComponent<RawImage>();
            image.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var panel = PanelImage("ReviewPanel", canvas, new Vector2(1, 0.5f), new Vector2(-55, -20), new Vector2(1010, 910)); panel.rectTransform.pivot = new Vector2(1, 0.5f);
            var item = Label("ReviewItem", panel.transform, "", 30, Text); Place(item.rectTransform, 28, -22, 950, 150);
            var summary = Label("ReviewSummary", panel.transform, "", 20, Muted); Place(summary.rectTransform, 28, -174, 950, 72);
            var en = MakeButton("PlayEnglish", panel.transform, "Phát EN", true); Place((RectTransform)en.transform, 28, -255, 450, 62);
            var ja = MakeButton("PlayJapanese", panel.transform, "Phát JA", true); Place((RectTransform)ja.transform, 500, -255, 478, 62);
            var semantic = MakeButton("Semantic", panel.transform, "Nghĩa", true); Place((RectTransform)semantic.transform, 28, -335, 450, 60);
            var relevance = MakeButton("Relevance", panel.transform, "Ảnh phù hợp", true); Place((RectTransform)relevance.transform, 500, -335, 478, 60);
            var visual = MakeButton("Visual", panel.transform, "Chất lượng ảnh", true); Place((RectTransform)visual.transform, 28, -405, 450, 60);
            var pronunciation = MakeButton("Pronunciation", panel.transform, "Phát âm", true); Place((RectTransform)pronunciation.transform, 500, -405, 478, 60);
            var approve = MakeButton("Approve", panel.transform, "Duyệt", false); Place((RectTransform)approve.transform, 28, -490, 300, 60);
            var reject = MakeButton("Reject", panel.transform, "Từ chối", true); Place((RectTransform)reject.transform, 350, -490, 300, 60);
            var later = MakeButton("Later", panel.transform, "Để sau", true); Place((RectTransform)later.transform, 672, -490, 306, 60);
            var note = InputField(panel.transform, new Vector2(0, 1), new Vector2(28, -565), new Vector2(950, 60), "Ghi chú duyệt…");
            var prev = MakeButton("PrevReview", panel.transform, "← Trước", true); Place((RectTransform)prev.transform, 28, -650, 300, 60);
            var next = MakeButton("NextReview", panel.transform, "Tiếp →", true); Place((RectTransform)next.transform, 350, -650, 300, 60);
            var save = MakeButton("PromoteReviewed", panel.transform, "Lưu & tạo pack đã duyệt", true, 72, true); Place((RectTransform)save.transform, 28, -760, 950, 72);
            var result = Label("ReviewResult", panel.transform, "", 20, Warn); Place(result.rectTransform, 28, -835, 950, 60);
            var ctrl = new GameObject("PackReviewController").AddComponent<PackReviewController>();
            Set(ctrl, "image", image); Set(ctrl, "itemLabel", item); Set(ctrl, "summaryLabel", summary); Set(ctrl, "resultLabel", result); Set(ctrl, "noteInput", note);
            Set(ctrl, "englishButton", en); Set(ctrl, "japaneseButton", ja); Set(ctrl, "semanticButton", semantic); Set(ctrl, "relevanceButton", relevance); Set(ctrl, "visualButton", visual); Set(ctrl, "pronunciationButton", pronunciation);
            Set(ctrl, "approveButton", approve); Set(ctrl, "rejectButton", reject); Set(ctrl, "laterButton", later); Set(ctrl, "prevButton", prev); Set(ctrl, "nextButton", next); Set(ctrl, "saveButton", save);
            Save(scene, "PackReview");
        }

        static GameObject Overlay(string name, Transform canvas, Vector2 size, out RectTransform panel)
        {
            var dim = Rect(name, canvas, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one; dim.rectTransform.sizeDelta = Vector2.zero;
            dim.sprite = S("UI/panel_rectangle.png"); dim.type = Image.Type.Sliced; dim.color = new Color(0.01f, 0.04f, 0.07f, 0.72f);
            var box = Console("Panel", dim.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            box.color = new Color32(10, 26, 46, 245);
            panel = box.rectTransform;
            return dim.gameObject;
        }

        /// <summary>G-007.1 configuration step: Library → GameSetup → MeteorDefense. Options are segmented button rows.</summary>
        static void BuildGameSetup()
        {
            var scene = NewScene("GameSetup", true, 0.6f);
            Set(Object.FindFirstObjectByType<SceneNav>(), "backScene", "VocabularyLibrary");
            var canvas = Canvas();
            BackButton(canvas);
            HudTag("TitleTag", canvas, "METEOR DEFENSE // CHUẨN BỊ XUẤT KÍCH", 284, -14, 800);
            var title = Label("Title", canvas, "CẤU HÌNH VÁN CHƠI", 40, Text, display);
            title.characterSpacing = 6; title.fontSharedMaterial = TitleGlowMaterial();
            Place(title.rectTransform, 280, -38, 900, 56);

            var left = Console("Options", canvas, new Vector2(0, 1), new Vector2(40, -112), new Vector2(1080, 930), new Vector2(0, 1));
            var pack = Label("Pack", left.transform, "", 24, Text, medium); Place(pack.rectTransform, 30, -22, 1020, 34);
            var count = Label("Count", left.transform, "", 19, Muted, regular); Place(count.rectTransform, 30, -60, 1020, 56);
            float y = -128;
            Transform groupParent = left.transform;
            Button[] Group(string heading, string[] names)
            {
                var h = HudTag(heading, groupParent, heading.ToUpperInvariant(), 30, y, 1020);
                var row = Rect(heading + "Row", groupParent, new Vector2(0, 1), new Vector2(30, y - 32), new Vector2(1020, 58), new Vector2(0, 1));
                var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 12; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
                var list = new List<Button>();
                foreach (var n in names)
                {
                    var b = Pill(MakeButton(heading + "_" + n, row, n, true, 58), false);
                    var t = b.GetComponentInChildren<TMP_Text>();
                    t.enableAutoSizing = true; t.fontSizeMin = 16; t.fontSizeMax = 22; t.textWrappingMode = TextWrappingModes.NoWrap; // long labels shrink, never wrap
                    list.Add(b);
                }
                y -= 112;
                return list.ToArray();
            }
            var diff = Group("Độ khó", new[] { "Dễ · Thời gian rộng", "Vừa · Nhịp cân bằng", "Khó · Nhanh hơn" });
            var customButton = Ghost(MakeButton("CustomToggle", left.transform, "+  Tuỳ chỉnh", true, 58));
            Place((RectTransform)customButton.transform, 30, y, 1020, 58);
            var custom = Rect("CustomOptions", left.transform, new Vector2(0, 1), new Vector2(0, y - 66), new Vector2(1080, 500), new Vector2(0, 1));
            var expert = Pill(MakeButton("ExpertDifficulty", custom, "Chuyên gia", true, 58), false);
            Place((RectTransform)expert.transform, 30, -4, 250, 58);
            groupParent = custom; y = -68;
            var hint = Group("Gợi ý", new[] { "Chỉ nghĩa", "Nghĩa + chữ đầu" }); // no image hints in gameplay (D-043)
            var ans = Group("Kiểu trả lời", new[] { "Gõ cả từ", "Điền chỗ trống" });
            var tgt = Group("Nhắm mục tiêu", new[] { "Tự động + Tab", "Tự động", "Thủ công (Tab)" });
            var cross = Group("Gợi ý chuyên gia", new[] { "Nghĩa tiếng Việt", "Hiện Nhật · gõ Anh", "Hiện Anh · gõ Nhật" });   // R10, shown only at Expert
            custom.gameObject.SetActive(false);
            diff = new[] { diff[0], diff[1], diff[2], expert };
            var explain = Label("Explain", left.transform, "", 20, Text, regular); explain.lineSpacing = 8;
            var status = Label("Status", left.transform, "", 22, Text, medium); Place(status.rectTransform, 30, -872, 1020, 64);

            var right = Console("Preview", canvas, new Vector2(1, 1), new Vector2(-40, -112), new Vector2(720, 930), new Vector2(1, 1));
            HudTag("PreviewHeading", right.transform, "XEM TRƯỚC CÂU HỎI", 30, -24, 660);
            var clueBg = PanelImage("ClueBg", right.transform, new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(620, 64)); clueBg.rectTransform.pivot = new Vector2(0.5f, 1); clueBg.sprite = S("UI/chip_fill.png"); clueBg.color = new Color(0.03f, 0.09f, 0.17f, 0.95f);
            var clue = Label("Clue", clueBg.transform, "", 30, new Color32(243, 238, 224, 255), medium, TextAlignmentOptions.Center); Stretch(clue.rectTransform, 10, 6, 10, 6);
            var meteor = Rect("Meteor", right.transform, new Vector2(0.5f, 1), new Vector2(0, -188), new Vector2(120, 110), new Vector2(0.5f, 1)).gameObject.AddComponent<Image>();
            meteor.sprite = S("Meteors/meteorGrey_big1.png"); meteor.preserveAspect = true; meteor.raycastTarget = false;
            var ansBg = PanelImage("AnswerBg", right.transform, new Vector2(0.5f, 1), new Vector2(0, -314), new Vector2(620, 70)); ansBg.rectTransform.pivot = new Vector2(0.5f, 1); ansBg.sprite = S("UI/chip_fill.png"); ansBg.color = new Color(0.04f, 0.2f, 0.3f, 0.97f);
            var answer = Label("Answer", ansBg.transform, "", 34, new Color32(223, 249, 255, 255), medium, TextAlignmentOptions.Center); Stretch(answer.rectTransform, 10, 6, 10, 6);
            var caption = Label("Caption", right.transform, "", 19, Muted, regular, TextAlignmentOptions.Top); Place(caption.rectTransform, 30, -400, 660, 80);
            var nextSample = Pill(MakeButton("NextSample", right.transform, "Ví dụ khác", true, 56), false); Place((RectTransform)nextSample.transform, 30, -490, 240, 56);
            explain.transform.SetParent(right.transform, false); Place(explain.rectTransform, 30, -570, 660, 220);
            var start = Pill(MakeButton("StartGame", right.transform, "▶  Bắt đầu", true, 84, true), true); Place((RectTransform)start.transform, 30, -820, 660, 84);
            start.GetComponentInChildren<TMP_Text>().fontSize = 34;

            var ctrl = new GameObject("GameSetup").AddComponent<Game.GameSetupController>();
            Set(ctrl, "packText", pack); Set(ctrl, "countText", count); Set(ctrl, "explainText", explain); Set(ctrl, "statusText", status);
            Set(ctrl, "previewClue", clue); Set(ctrl, "previewAnswer", answer); Set(ctrl, "previewCaption", caption);
            Set(ctrl, "difficultyButtons", diff); Set(ctrl, "hintButtons", hint); Set(ctrl, "answerButtons", ans); Set(ctrl, "targetButtons", tgt);
            Set(ctrl, "customButton", customButton); Set(ctrl, "customPanel", custom.gameObject);
            Set(ctrl, "crossButtons", cross); Set(ctrl, "crossRow", custom.Find("Gợi ý chuyên giaRow").gameObject); Set(ctrl, "crossTag", custom.Find("Gợi ý chuyên gia").gameObject);
            Set(ctrl, "startButton", start); Set(ctrl, "nextSampleButton", nextSample);
            Save(scene, "GameSetup");
        }

        /// <summary>G-006 production Meteor Defense scene. Vocabulary only from LearningSession; tuning in the controller's GameConfig.</summary>
        static void BuildMeteorDefense(Material particleMat)
        {
            var scene = NewScene("MeteorDefense", false, 0.25f);
            Set(Object.FindFirstObjectByType<SceneNav>(), "backScene", "GameSetup");
            var canvas = Canvas();

            var hud = Console("TopHud", canvas, new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(1380, 104), new Vector2(0.5f, 1f));
            hud.color = new Color32(8, 22, 42, 170);
            var back = Pill(MakeButton("BackButton", canvas, "←  Quay lại", true, 56), false);
            back.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;
            Place((RectTransform)back.transform, 28, -16, 200, 56);
            var header = Label("Header", canvas, "METEOR DEFENSE", 20, Accent, medium, TextAlignmentOptions.Center);
            var hr = header.rectTransform; hr.anchorMin = hr.anchorMax = hr.pivot = new Vector2(0.5f, 1f); hr.anchoredPosition = new Vector2(0, -12); hr.sizeDelta = new Vector2(900, 62);
            var hpLabel = HudTag("HPLabel", canvas, "KHIÊN PHÒNG TUYẾN", 300, -22, 300);
            var hpRow = Rect("HPRow", canvas, new Vector2(0, 1), new Vector2(300, -54), new Vector2(300, 34), new Vector2(0, 1));
            var hl = hpRow.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 8; hl.childControlWidth = hl.childControlHeight = false; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var score = Label("Score", canvas, "", 20, Text, medium, TextAlignmentOptions.TopRight); PlaceRight(score.rectTransform, -490, -14, 200, 80);
            var progress = Label("Progress", canvas, "", 20, Text, medium, TextAlignmentOptions.TopRight); PlaceRight(progress.rectTransform, -294, -14, 180, 80);   // inside the 1380 px HUD frame (right edge at -270)
            var pause = Pill(MakeButton("PauseButton", canvas, "Tạm dừng", true, 56), false); PlaceRight((RectTransform)pause.transform, -28, -16, 200, 56);
            pause.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;
            // G-008 HUD row under the header, inside the 112 px HUD band: wave progress and current combo.
            var wave = Label("Wave", canvas, "", 20, Accent, medium, TextAlignmentOptions.Right);
            var wr = wave.rectTransform; wr.anchorMin = wr.anchorMax = new Vector2(0.5f, 1f); wr.pivot = new Vector2(1f, 1f); wr.anchoredPosition = new Vector2(-16, -76); wr.sizeDelta = new Vector2(260, 30);
            wave.enableAutoSizing = true; wave.fontSizeMin = 12; wave.fontSizeMax = 20; wave.textWrappingMode = TextWrappingModes.NoWrap;   // S8: "ĐỢT CUỐI · event · BOSS" stays on one line
            var combo = Label("Combo", canvas, "", 20, Warn, medium, TextAlignmentOptions.Left);
            var cr = combo.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 1f); cr.pivot = new Vector2(0f, 1f); cr.anchoredPosition = new Vector2(16, -76); cr.sizeDelta = new Vector2(260, 30);
            combo.enableAutoSizing = true; combo.fontSizeMin = 12; combo.fontSizeMax = 20; combo.textWrappingMode = TextWrappingModes.NoWrap;   // combo, best and power-ups on one line
            var banner = Label("WaveBanner", canvas, "", 64, Text, medium, TextAlignmentOptions.Center);
            var br = banner.rectTransform; br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 0.5f); br.anchoredPosition = new Vector2(0, 90); br.sizeDelta = new Vector2(1000, 160);
            banner.raycastTarget = false;

            var console = Console("AnswerConsole", canvas, new Vector2(0, 0), new Vector2(40, 30), new Vector2(760, 118), Vector2.zero);
            var mode = Label("Mode", console.transform, "", 20, Accent, medium); Place(mode.rectTransform, 26, -12, 700, 28); mode.enableAutoSizing = true; mode.fontSizeMin = 13; mode.fontSizeMax = 20; mode.textWrappingMode = TextWrappingModes.NoWrap; // one line; long JA/Fill text shrinks
            var field = InputField(console.transform, new Vector2(0, 0), new Vector2(24, 14), new Vector2(712, 64), "Gõ đáp án…");   // S8: 118 px console, target line above, field below
            var fieldBg = field.GetComponent<Image>(); fieldBg.sprite = S("UI/chip_fill.png"); fieldBg.color = new Color32(4, 14, 28, 235);
            ((RectTransform)field.transform).pivot = Vector2.zero;
            var help = Label("Help", canvas, "Tab đổi mục tiêu · Enter trả lời · Esc tạm dừng · F2 giảm chuyển động", 20, Muted, regular, TextAlignmentOptions.BottomRight);
            var hrt = help.rectTransform; hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(1, 0); hrt.anchoredPosition = new Vector2(-40, 34); hrt.sizeDelta = new Vector2(760, 60);
            var toast = Label("Toast", canvas, "", 28, Text, medium, TextAlignmentOptions.Center);
            var tr = toast.rectTransform; tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0.5f, 0); tr.anchoredPosition = new Vector2(0, 262); tr.sizeDelta = new Vector2(1300, 44);

            var pausePanel = Overlay("PausePanel", canvas, new Vector2(560, 430), out var pp);
            Column(pp, 16);
            var pTitle = Label("PauseTitle", pp, "TẠM DỪNG", 44, Text, display, TextAlignmentOptions.Center); pTitle.characterSpacing = 8; pTitle.gameObject.AddComponent<LayoutElement>().minHeight = 70;
            var resume = Pill(MakeButton("Resume", pp, "Tiếp tục", true, 64, true), true);
            var restart = Pill(MakeButton("Restart", pp, "Chơi lại từ đầu", true), false);
            var menu = Pill(MakeButton("MenuFromPause", pp, "Về Thư viện", true), false);

            // R8b: absolute layout; ResultsView draws rings, tiles, outcome bar and per-word chart at runtime.
            var endPanel = Overlay("EndPanel", canvas, new Vector2(1500, 900), out var ep);
            var endTitle = Label("EndTitle", ep, "", 50, Text, display, TextAlignmentOptions.Center); endTitle.characterSpacing = 6;
            endTitle.fontSharedMaterial = TitleGlowMaterial(); Place(endTitle.rectTransform, 200, -24, 1100, 64);
            var endStats = Label("EndStats", ep, "", 20, Text, regular, TextAlignmentOptions.Center); Place(endStats.rectTransform, 40, -110, 1420, 600);
            var results = ep.gameObject.AddComponent<Game.ResultsView>();
            Set(results, "root", ep); Set(results, "ringSprite", S("UI/ring_solid.png")); Set(results, "plateSprite", S("UI/chip_fill.png"));
            Set(results, "barSprite", S("UI/white.png")); Set(results, "badgeSprite", S("UI/hud_tick_ring.png"));
            Set(results, "display", display); Set(results, "body", medium);
            var review = Pill(MakeButton("EndReview", ep, "Ôn từ cần ôn", true, 64, true), true); Place((RectTransform)review.transform, 166, -812, 460, 64);
            var replay = Pill(MakeButton("Replay", ep, "Chơi lại", true), false); Place((RectTransform)replay.transform, 650, -812, 300, 64);
            var toLibrary = Pill(MakeButton("EndLibrary", ep, "Thư viện từ vựng", true), false); Place((RectTransform)toLibrary.transform, 974, -812, 360, 64);
            var toMenu = Pill(MakeButton("EndMenu", ep, "Về Thư viện", true), false);
            toMenu.gameObject.SetActive(false);

            var errorPanel = Overlay("ErrorPanel", canvas, new Vector2(960, 380), out var xp);
            Column(xp, 18);
            var errTitle = Label("ErrorTitle", xp, "Chưa thể bắt đầu Meteor Defense", 36, Warn, medium, TextAlignmentOptions.Center); errTitle.gameObject.AddComponent<LayoutElement>().minHeight = 60;
            var errText = Label("ErrorText", xp, "", 26, Text, regular, TextAlignmentOptions.Center); errText.gameObject.AddComponent<LayoutElement>().minHeight = 120;
            var errLib = Pill(MakeButton("ErrorLibrary", xp, "Về Thư viện từ vựng", true, 64, true), true);

            var ctrl = new GameObject("MeteorDefense").AddComponent<Game.MeteorDefenseController>();
            // R8b: original cel-shaded meteors from Tools/gen_meteors.py; glow colour per kind (plain rock and dust have none).
            var kinds = new[] { ("rock", Color.clear), ("dust", Color.clear), ("ice", new Color(0.35f, 0.85f, 1f, 0.4f)),
                ("molten", new Color(1f, 0.45f, 0.12f, 0.5f)), ("gold", new Color(1f, 0.8f, 0.3f, 0.3f)), ("amethyst", new Color(0.75f, 0.4f, 1f, 0.4f)) };
            var meteorList = kinds.SelectMany(k => Enumerable.Range(1, 3).Select(n => (k.Item1, n, k.Item2))).ToArray();
            Set(ctrl, "meteorSprites", meteorList.Select(m => (Object)S($"Meteors/gen_meteor_{m.Item1}_{m.Item2}.png")).ToArray());
            Set(ctrl, "meteorAuras", meteorList.Select(m => m.Item3).ToArray());
            Set(ctrl, "wardenSprite", S("Enemies/ufoBlue.png"));
            Set(ctrl, "mothershipSprite", S("Enemies/enemyBlack5.png"));
            Set(ctrl, "escortSprites", new Object[] { S("Enemies/enemyRed1.png"), S("Enemies/enemyRed2.png"), S("Enemies/enemyRed3.png") });
            Set(ctrl, "shipSprite", S("Ship/playerShip2_red.png")); Set(ctrl, "flameSprite", S("VFX/fire00.png"));   // same red ship as the menu
            Set(ctrl, "shieldSprite", S("VFX/shield1.png")); Set(ctrl, "laserSprite", S("VFX/laserRed01.png"));
            Set(ctrl, "reticleSprite", S("UI/hud_tick_ring.png")); Set(ctrl, "labelSprite", S("UI/chip_fill.png"));
            Set(ctrl, "hpSprite", S("UI/playerLife2_red.png"));
            Set(ctrl, "jamOrbSprite", S("VFX/jam_orb.png")); Set(ctrl, "jamSparkSprite", S("VFX/jam_spark.png")); Set(ctrl, "jamBoltSprite", S("VFX/jam_bolt.png"));
            Set(ctrl, "powerShieldSprite", S("Power/power_shield.png")); Set(ctrl, "powerBubbleSprite", S("Power/power_bubble.png"));
            Set(ctrl, "powerRecallSprite", S("Power/power_recall.png")); Set(ctrl, "powerGuardSprite", S("Power/power_guard.png")); Set(ctrl, "powerSparkSprite", S("Power/power_spark.png"));
            Set(ctrl, "vignetteSprite", S("VFX/vignette_edge.png"));
            Set(ctrl, "glowSprite", S("VFX/glow_circle_05.png")); Set(ctrl, "edgeSprite", S("UI/chip_stroke.png")); Set(ctrl, "cornersSprite", S("UI/hud_corners.png")); Set(ctrl, "barSprite", S("UI/white.png"));
            Set(ctrl, "glowMaterial", glowMat);
            Set(ctrl, "particleMaterial", particleMat); Set(ctrl, "lineMaterial", BuildLineMaterial()); Set(ctrl, "font", medium);
            Set(ctrl, "jamClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_jam.ogg"));
            Set(ctrl, "powerClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_power.ogg"));
            Set(ctrl, "jamFireClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_jam_fire.ogg"));
            Set(ctrl, "alarmClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_alarm.ogg"));
            Set(ctrl, "laserClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_laser1.ogg"));
            Set(ctrl, "hitClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_zap.ogg"));
            Set(ctrl, "destroyClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_twoTone.ogg"));
            Set(ctrl, "breachClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_shieldDown.ogg"));
            Set(ctrl, "loseClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_lose.ogg"));
            Set(ctrl, "background", Object.FindFirstObjectByType<GalaxyBackground>());
            Set(ctrl, "input", field); Set(ctrl, "scoreText", score); Set(ctrl, "progressText", progress); Set(ctrl, "headerText", header);
            Set(ctrl, "waveText", wave); Set(ctrl, "comboText", combo); Set(ctrl, "waveBanner", banner); Set(ctrl, "endReview", review);
            Set(ctrl, "resultsView", results);
            Set(ctrl, "helpText", help);
            Set(ctrl, "modeText", mode); Set(ctrl, "toastText", toast); Set(ctrl, "endTitle", endTitle); Set(ctrl, "endStats", endStats);
            Set(ctrl, "errorText", errText); Set(ctrl, "menuLabel", menu.GetComponentInChildren<TextMeshProUGUI>()); Set(ctrl, "hpRow", hpRow);
            Set(ctrl, "pausePanel", pausePanel); Set(ctrl, "endPanel", endPanel); Set(ctrl, "errorPanel", errorPanel);
            Set(ctrl, "pauseButton", pause); Set(ctrl, "backButton", back); Set(ctrl, "resumeButton", resume); Set(ctrl, "restartButton", restart);
            Set(ctrl, "menuButton", menu); Set(ctrl, "endReplay", replay); Set(ctrl, "endLibrary", toLibrary); Set(ctrl, "endMenu", toMenu); Set(ctrl, "errorLibrary", errLib);
            Save(scene, "MeteorDefense");
        }

        static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0, 1);
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        }

        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        }

        static void PlaceRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        }
    }
}
