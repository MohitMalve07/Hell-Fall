using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HellFall.Editor
{
    /// <summary>
    /// Configures the 48Bit Studios branding sprites & audio sting, disables all default
    /// "Made with Unity" splash logos, sets companyName to "48Bit Studios", builds the
    /// standalone startup scene Assets/Scenes/StudioIntro.unity at Build Index 0 (followed
    /// by Assets/Scenes/HellFall.unity at Index 1), and updates Hell-Fall's in-game Credits panel.
    /// </summary>
    public static class StudioIntroBuilder
    {
        public const string BrandingArtRoot = "Assets/Art/Branding/48BitStudios";
        public const string BrandingAudioPath = "Assets/Audio/Branding/48Bit_Studios_Sting_Master.wav";
        public const string IntroScenePath = "Assets/Scenes/StudioIntro.unity";
        public const string MainScenePath = "Assets/Scenes/HellFall.unity";

        // Exact v3 48Bit Studios bright red (#E61E26)
        private static readonly Color BrandRed = new Color(230f / 255f, 30f / 255f, 38f / 255f, 1f);

        [MenuItem("Hell Fall/Branding/Setup 48Bit Studios Startup Intro")]
        public static string SetupStudioBrandingAndIntro()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureBrandingSprites();
            ConfigureBrandingAudio();
            ConfigureBrandingPlayerSettings();
            BuildStudioIntroScene();
            UpdateCreditsPanelInMainScene();
            ConfigureBuildScenes();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[StudioIntroBuilder] 48Bit Studios startup intro, splash settings, and credits configured.");
            return "OK: 48Bit Studios startup intro configured at Build Index 0 -> HellFall.unity at Index 1.";
        }

        private static void ConfigureBrandingSprites()
        {
            var factory = new SpriteDataProviderFactories();
            factory.Init();

            string[] singles =
            {
                "LOGO_48Bit_Emblem.png",
                "LOGO_48Bit_Wrench_Arm.png",
                "LOGO_48Bit_Emulator_Arm.png",
                "LOGO_48Bit_Wordmark.png",
                "LOGO_48Bit_Divider.png",
                "LOGO_48Bit_Presents.png",
                "LOGO_48Bit_Lockup_Full.png",
                "LOGO_48Bit_Lockup_1080x1920.png",
                "BG_Atmospheric_Sky_Portrait.png",
                "BG_Pixel_Grid_Horizon_Portrait.png",
            };

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string file in singles)
                {
                    ConfigureSingleSprite($"{BrandingArtRoot}/{file}");
                }
                ConfigureSlicedStrip($"{BrandingArtRoot}/VFX_Flare_Burst.png", 64, 64, 6, factory);
                ConfigureSlicedStrip($"{BrandingArtRoot}/VFX_Bit_Fragments.png", 8, 8, 4, factory);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static void ConfigureSingleSprite(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException($"Missing 48Bit Studios sprite at {assetPath}");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 1f;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void ConfigureSlicedStrip(string assetPath, int frameW, int frameH, int count, SpriteDataProviderFactories factory)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException($"Missing 48Bit Studios spritesheet at {assetPath}");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 1f;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            var existing = dataProvider.GetSpriteRects();
            var rects = new SpriteRect[count];
            for (int i = 0; i < count; i++)
            {
                string name = $"{baseName}_{i}";
                var id = i < existing.Length ? existing[i].spriteID : GUID.Generate();
                rects[i] = new SpriteRect
                {
                    name = name,
                    spriteID = id,
                    rect = new Rect(i * frameW, 0, frameW, frameH),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                };
            }
            dataProvider.SetSpriteRects(rects);
            dataProvider.Apply();
            importer.SaveAndReimport();
        }

        private static void ConfigureBrandingAudio()
        {
            var importer = AssetImporter.GetAtPath(BrandingAudioPath) as AudioImporter;
            if (importer == null)
                throw new FileNotFoundException($"Missing 48Bit Studios audio sting at {BrandingAudioPath}");

            importer.forceToMono = false;
            importer.loadInBackground = false;
            importer.ambisonic = false;

            var sample = new AudioImporterSampleSettings
            {
                loadType = AudioClipLoadType.DecompressOnLoad,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = 0.85f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
            };
            importer.defaultSampleSettings = sample;
            importer.SetOverrideSampleSettings("Android", sample);
            importer.SetOverrideSampleSettings("iPhone", sample);
            importer.SaveAndReimport();
        }

        private static void ConfigureBrandingPlayerSettings()
        {
            // Replace studio company name cleanly while preserving com.hellfall.game package ID
            PlayerSettings.companyName = "48Bit Studios";

            // Disable Unity's built-in "Made with Unity" splash screen & logo completely
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = BrandRed;
            PlayerSettings.SplashScreen.logos = new PlayerSettings.SplashScreenLogo[0];

            // Configure Android native static splash image with the 48Bit Studios portrait lockup
            // so even cold OS launch frames show 48Bit Studios red instead of dark grey
            var portraitSplash = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BrandingArtRoot}/LOGO_48Bit_Lockup_1080x1920.png");
            PlayerSettings.Android.splashScreenScale = AndroidSplashScreenScale.ScaleToFill;
            var psAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (psAsset != null && psAsset.Length > 0 && portraitSplash != null)
            {
                var so = new SerializedObject(psAsset[0]);
                var prop = so.FindProperty("androidSplashScreen");
                if (prop != null)
                {
                    prop.objectReferenceValue = portraitSplash;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static void BuildStudioIntroScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera (exact #E61E26 bright red background)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BrandRed;
            cam.cullingMask = 0; // Overlay UI renders directly; zero wasted world culling
            cam.depth = -1;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = false;

            // 2. Responsive Portrait/Multi-Aspect Canvas (270x480 reference, Expand keeps every pixel crisp & unclipped)
            var canvasGo = new GameObject("StudioIntroCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvas.pixelPerfect = false;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(270f, 480f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            // 3. Full-bleed exact #E61E26 base backdrop (zero seams on 9:19.5, 9:20, 9:21, 3:4, 16:9)
            var solidBg = CreateStretchImage("SolidBrandRedBG", canvasGo.transform, null, BrandRed);
            solidBg.raycastTarget = false;

            // 4. Portrait radial warmth sky & subtle corner ticks (centered, aspect-preserving)
            var skySprite = LoadSprite("BG_Atmospheric_Sky_Portrait.png");
            var ticksSprite = LoadSprite("BG_Pixel_Grid_Horizon_Portrait.png");
            var skyImg = CreateAnchoredImage("PortraitRadialSky", canvasGo.transform, skySprite, Vector2.zero, new Vector2(270f, 480f));
            skyImg.preserveAspect = true;
            var ticksImg = CreateAnchoredImage("PortraitCornerTicks", canvasGo.transform, ticksSprite, Vector2.zero, new Vector2(270f, 480f));
            ticksImg.preserveAspect = true;

            // 5. Lockup container centered optically (matches 270x480 layout: +8 units above geometric center)
            var lockupGo = new GameObject("LockupRoot");
            var lockupRect = lockupGo.AddComponent<RectTransform>();
            lockupRect.SetParent(canvasGo.transform, false);
            lockupRect.anchorMin = new Vector2(0.5f, 0.5f);
            lockupRect.anchorMax = new Vector2(0.5f, 0.5f);
            lockupRect.pivot = new Vector2(0.5f, 0.5f);
            lockupRect.anchoredPosition = new Vector2(0f, 8f);
            lockupRect.sizeDelta = new Vector2(220f, 160f);

            // Exact vertical coordinates (converted from 270x480 top-down lockup to Unity UI bottom-up):
            // Emblem center y = +34, Wordmark y = -28, Divider y = -50, Presents y = -68
            var emblemPos = new Vector2(0f, 34f);
            var wordmarkPos = new Vector2(0f, -28f);
            var dividerPos = new Vector2(0f, -50f);
            var presentsPos = new Vector2(0f, -68f);

            // Load all sliced & single sprites
            var bitFrags = LoadAllSprites("VFX_Bit_Fragments.png");
            var flareFrames = LoadAllSprites("VFX_Flare_Burst.png");
            var whiteBitSprite = bitFrags.Length > 0 ? bitFrags[0] : null;

            var centerDot = CreateAnchoredImage("CenterPulseDot", lockupRect, whiteBitSprite, emblemPos, new Vector2(6f, 6f));
            var tickRects = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                var tickImg = CreateAnchoredImage($"GuideTick_{i}", lockupRect, whiteBitSprite, emblemPos, new Vector2(8f, 8f));
                tickRects[i] = tickImg.rectTransform;
            }

            var wrenchImg = CreateAnchoredImage("WrenchArm", lockupRect, LoadSprite("LOGO_48Bit_Wrench_Arm.png"), emblemPos, new Vector2(96f, 72f));
            var emuImg    = CreateAnchoredImage("EmulatorArm", lockupRect, LoadSprite("LOGO_48Bit_Emulator_Arm.png"), emblemPos, new Vector2(96f, 72f));
            var emblemImg = CreateAnchoredImage("CrossedEmblem", lockupRect, LoadSprite("LOGO_48Bit_Emblem.png"), emblemPos, new Vector2(96f, 72f));
            var flareImg  = CreateAnchoredImage("ImpactFlare", lockupRect, flareFrames.Length > 0 ? flareFrames[0] : null, emblemPos, new Vector2(64f, 64f));
            var divImg    = CreateAnchoredImage("HairlineDivider", lockupRect, LoadSprite("LOGO_48Bit_Divider.png"), dividerPos, new Vector2(136f, 5f));
            var wordImg   = CreateAnchoredImage("Wordmark_48BitStudios", lockupRect, LoadSprite("LOGO_48Bit_Wordmark.png"), wordmarkPos, new Vector2(158f, 28f));
            var presImg   = CreateAnchoredImage("Subtitle_Presents", lockupRect, LoadSprite("LOGO_48Bit_Presents.png"), presentsPos, new Vector2(97f, 19f));

            // 6. Full-screen fade overlay (starts opaque black at t = 0)
            var fadeImg = CreateStretchImage("FadeOverlay", canvasGo.transform, null, Color.black);
            fadeImg.raycastTarget = false;

            // 7. AudioSource + StudioIntroController
            var ctrlGo = new GameObject("StudioIntroController");
            var audioSrc = ctrlGo.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.loop = false;
            audioSrc.spatialBlend = 0f;

            var controller = ctrlGo.AddComponent<StudioIntroController>();
            var stingClip = AssetDatabase.LoadAssetAtPath<AudioClip>(BrandingAudioPath);

            var so = new SerializedObject(controller);
            so.FindProperty("nextSceneName").stringValue = StudioIntroController.NextSceneName;
            so.FindProperty("allowSkip").boolValue = true;
            so.FindProperty("audioSource").objectReferenceValue = audioSrc;
            so.FindProperty("stingClip").objectReferenceValue = stingClip;
            so.FindProperty("lockupRoot").objectReferenceValue = lockupRect;
            so.FindProperty("centerDotImage").objectReferenceValue = centerDot;

            var ticksProp = so.FindProperty("guideTicks");
            ticksProp.arraySize = tickRects.Length;
            for (int i = 0; i < tickRects.Length; i++)
                ticksProp.GetArrayElementAtIndex(i).objectReferenceValue = tickRects[i];

            so.FindProperty("wrenchArmImage").objectReferenceValue = wrenchImg;
            so.FindProperty("emulatorArmImage").objectReferenceValue = emuImg;
            so.FindProperty("emblemImage").objectReferenceValue = emblemImg;
            so.FindProperty("flareImage").objectReferenceValue = flareImg;

            var flareProp = so.FindProperty("flareFrames");
            flareProp.arraySize = flareFrames.Length;
            for (int i = 0; i < flareFrames.Length; i++)
                flareProp.GetArrayElementAtIndex(i).objectReferenceValue = flareFrames[i];

            so.FindProperty("dividerImage").objectReferenceValue = divImg;
            so.FindProperty("wordmarkImage").objectReferenceValue = wordImg;
            so.FindProperty("presentsImage").objectReferenceValue = presImg;
            so.FindProperty("fadeOverlay").objectReferenceValue = fadeImg;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            EditorSceneManager.SaveScene(scene, IntroScenePath);
        }

        private static void UpdateCreditsPanelInMainScene()
        {
            if (!File.Exists(MainScenePath)) return;
            var mainScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            // Locate CreditsPanel inside HellFall.unity and add/update the 48Bit Studios studio credit cleanly
            GameObject creditsPanel = null;
            foreach (var root in mainScene.GetRootGameObjects())
            {
                var found = FindChildRecursive(root.transform, "CreditsPanel");
                if (found != null) { creditsPanel = found.gameObject; break; }
            }

            if (creditsPanel != null && creditsPanel.transform.childCount > 0)
            {
                var card = creditsPanel.transform.GetChild(0);
                var existing = card.Find("CreditsStudioHeader");
                TMPro.TMP_Text studioTmp;
                if (existing == null)
                {
                    // Clone styling cleanly from CreditsSoundHeader so font & sizing match Hell-Fall's exact UI identity
                    var template = card.Find("CreditsSoundHeader");
                    if (template != null)
                    {
                        var clone = Object.Instantiate(template.gameObject, card);
                        clone.name = "CreditsStudioHeader";
                        studioTmp = clone.GetComponent<TMPro.TMP_Text>();
                    }
                    else
                    {
                        var go = new GameObject("CreditsStudioHeader");
                        go.transform.SetParent(card, false);
                        studioTmp = go.AddComponent<TMPro.TextMeshProUGUI>();
                    }
                }
                else
                {
                    studioTmp = existing.GetComponent<TMPro.TMP_Text>();
                }

                if (studioTmp != null)
                {
                    studioTmp.text = "A 48BIT STUDIOS GAME";
                    studioTmp.color = new Color(1f, 0.784f, 0.341f, 1f);
                    var rt = studioTmp.rectTransform;
                    rt.anchorMin = new Vector2(0.5f, 0.878f);
                    rt.anchorMax = new Vector2(0.5f, 0.878f);
                    rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = new Vector2(296f, 20f);
                }

                // Shift CreditsSoundHeader & CreditsSoundBody slightly down by 1.8% for clean breathing room
                ShiftAnchorY(card.Find("CreditsTitle"), 0.936f);
                ShiftAnchorY(card.Find("CreditsSoundHeader"), 0.822f);
                ShiftAnchorY(card.Find("CreditsSoundBody"), 0.728f);

                EditorSceneManager.MarkSceneDirty(mainScene);
                EditorSceneManager.SaveScene(mainScene);
            }
        }

        private static void ConfigureBuildScenes()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(IntroScenePath, true),
                new EditorBuildSettingsScene(MainScenePath, true),
            };
        }

        private static void ShiftAnchorY(Transform t, float y)
        {
            if (t == null) return;
            var rt = t as RectTransform;
            if (rt == null) return;
            rt.anchorMin = new Vector2(rt.anchorMin.x, y);
            rt.anchorMax = new Vector2(rt.anchorMax.x, y);
            rt.anchoredPosition = Vector2.zero;
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var hit = FindChildRecursive(parent.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        private static Sprite LoadSprite(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{BrandingArtRoot}/{fileName}");
        }

        private static Sprite[] LoadAllSprites(string fileName)
        {
            var objs = AssetDatabase.LoadAllAssetsAtPath($"{BrandingArtRoot}/{fileName}");
            var list = new List<Sprite>();
            foreach (var o in objs)
                if (o is Sprite s) list.Add(s);
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list.ToArray();
        }

        private static Image CreateStretchImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Image CreateAnchoredImage(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }
    }
}
