// [UNITY-SKILL:SPRITEATLAS]
// [TYPE:PREBUILD]
// Built-in SpriteAtlas V2 prebuild generator for HELL FALL (Option A: includeInBuild = true).
// Packs discrete pixel-art gameplay & UI sprites cleanly for mobile draw-call batching,
// while excluding repeating tiled backdrops (BG_Far, BG_Mid, FG_Overlay) and tiled platform middle strips.

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace HellFall.Editor
{
    public class HellFallSpriteAtlasPrebuild : IPreprocessBuildWithReport
    {
        public const string GameplayAtlasPath = "Assets/Atlases/HellFall_Gameplay.spriteatlasv2";
        public const string UiAtlasPath = "Assets/Atlases/HellFall_UI.spriteatlasv2";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            GenerateAllAtlases();
        }

        public static void GenerateAllAtlases()
        {
            // CRITICAL: Enable SpriteAtlas V2 packing mode
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            if (!AssetDatabase.IsValidFolder("Assets/Atlases"))
                AssetDatabase.CreateFolder("Assets", "Atlases");

            // Gameplay Atlas: Characters, Enemies, Hazards, Pickups, VFX, Weapons, and non-tiled Environment props
            var gameplayFolders = new[]
            {
                "Assets/Art/Characters",
                "Assets/Art/Enemies",
                "Assets/Art/Hazards",
                "Assets/Art/Pickups",
                "Assets/Art/VFX",
                "Assets/Art/Weapons",
                "Assets/Art/Environments",
            };
            BuildAtlasFromFolders(gameplayFolders, GameplayAtlasPath, includeInBuild: true, isGameplayAtlas: true);

            // UI Atlas: All menus, buttons, icons, frames, touch controls
            BuildAtlasFromFolders(new[] { "Assets/Art/UI" }, UiAtlasPath, includeInBuild: true, isGameplayAtlas: false);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static bool IsValidPackableSprite(string assetPath, bool isGameplayAtlas)
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/"))
                return false;

            if (!isGameplayAtlas) return true;

            string norm = assetPath.Replace('\\', '/');
            // Exclude seamless repeating parallax backdrops (SpriteDrawMode/WrapMode.Repeat breaks in atlases)
            if (norm.Contains("BG_Far") || norm.Contains("BG_Mid") || norm.Contains("FG_Overlay"))
                return false;
            // Exclude tiled platform textures & tiled laser beams
            if (norm.Contains("Platform_") || norm.Contains("Laser_Beam") || norm.Contains("Acid_Pool") || norm.Contains("Spikes_"))
                return false;

            return true;
        }

        private static void BuildAtlasFromFolders(string[] folders, string atlasPath, bool includeInBuild, bool isGameplayAtlas)
        {
            string[] guids = AssetDatabase.FindAssets("t:Sprite", folders);
            var packList = new List<Object>(guids.Length);
            var seenPaths = new HashSet<string>();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!seenPaths.Add(path)) continue;
                if (!IsValidPackableSprite(path, isGameplayAtlas)) continue;

                // Load ALL sub-sprites from multi-frame sheets as individual sprites
                Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(path);
                foreach (var obj in allAssets)
                {
                    if (obj is Sprite sp)
                        packList.Add(sp);
                }
            }

            if (packList.Count == 0)
            {
                Debug.LogWarning($"[HellFallSpriteAtlas] No packable sprites found for {atlasPath}");
                return;
            }

            SpriteAtlasAsset atlasAsset;
            if (File.Exists(atlasPath))
            {
                atlasAsset = SpriteAtlasAsset.Load(atlasPath);
                var existingRuntime = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
                if (existingRuntime != null)
                {
                    var oldPackables = existingRuntime.GetPackables();
                    if (oldPackables != null && oldPackables.Length > 0)
                        atlasAsset.Remove(oldPackables);
                }
            }
            else
            {
                atlasAsset = new SpriteAtlasAsset();
                string dir = Path.GetDirectoryName(atlasPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
            }

            atlasAsset.Add(packList.ToArray());
            SpriteAtlasAsset.Save(atlasAsset, atlasPath);
            AssetDatabase.ImportAsset(atlasPath);

            ConfigureAtlasImporter(atlasPath, includeInBuild);
            Debug.Log($"[HellFallSpriteAtlas] Built {atlasPath} with {packList.Count} sprites (includeInBuild={includeInBuild}).");
        }

        private static void ConfigureAtlasImporter(string atlasPath, bool includeInBuild)
        {
            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            if (importer == null) return;

            var tex = importer.textureSettings;
            tex.filterMode = FilterMode.Point;
            tex.generateMipMaps = false;
            tex.readable = false;
            tex.sRGB = true;
            tex.anisoLevel = 1;
            importer.textureSettings = tex;

            var pack = importer.packingSettings;
            pack.padding = 4;
            pack.enableTightPacking = false;
            pack.enableRotation = false;
            pack.enableAlphaDilation = false;
            importer.packingSettings = pack;

            // Keep pixel art crisp and uncompressed on mobile (RGBA32 avoids blocky ASTC artifacts on 16x16 sprites)
            SetPlatformSettings(importer, "Android", TextureImporterFormat.RGBA32);
            SetPlatformSettings(importer, "iPhone", TextureImporterFormat.RGBA32);
            SetPlatformSettings(importer, "Standalone", TextureImporterFormat.RGBA32);

            importer.includeInBuild = includeInBuild;
            importer.SaveAndReimport();
        }

        private static void SetPlatformSettings(SpriteAtlasImporter importer, string platformName, TextureImporterFormat format)
        {
            var settings = new TextureImporterPlatformSettings
            {
                name = platformName,
                overridden = true,
                maxTextureSize = 2048,
                format = format,
                textureCompression = TextureImporterCompression.Uncompressed
            };
            importer.SetPlatformSettings(settings);
        }
    }
}
