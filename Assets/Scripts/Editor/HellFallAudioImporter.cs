using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace HellFall.Editor
{
    /// <summary>
    /// Configures Unity 6 AudioImporter settings for all clips under Assets/Audio/,
    /// builds/updates Assets/Data/AudioLibrary.asset, and routes AudioManager to any
    /// existing AudioMixer asset (strictly via public Unity API — never creates/edits .mixer YAML).
    /// </summary>
    public static class HellFallAudioImporter
    {
        private const string AudioRoot = "Assets/Audio";
        private const string LibraryPath = "Assets/Data/AudioLibrary.asset";

        [MenuItem("Hell Fall/Audio/Import & Configure All Audio Assets")]
        public static void MenuConfigureAll()
        {
            var lib = ConfigureAllAudioAndBuildLibrary();
            Debug.Log($"[HellFallAudioImporter] Configured audio assets and updated {LibraryPath} ({lib.sfxEntries.Length} SFX entries).");
        }

        [MenuItem("Hell Fall/Audio/Route AudioManager To Existing Mixer")]
        public static void MenuRouteExistingMixer()
        {
            var mgr = Object.FindAnyObjectByType<AudioManager>();
            if (mgr == null)
            {
                Debug.LogWarning("[HellFallAudioImporter] No AudioManager found in the active scene.");
                return;
            }
            bool routed = TryRouteAudioManagerToExistingMixer(mgr);
            if (routed)
            {
                EditorUtility.SetDirty(mgr);
                Debug.Log("[HellFallAudioImporter] Routed AudioManager to existing AudioMixer. Remember to save the scene.");
            }
            else
            {
                Debug.Log("[HellFallAudioImporter] No AudioMixer asset found in project. Software bus routing remains active.");
            }
        }

        public static AudioLibrary ConfigureAllAudioAndBuildLibrary()
        {
            if (!AssetDatabase.IsValidFolder(AudioRoot))
                throw new DirectoryNotFoundException($"Missing audio root folder: {AudioRoot}");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    ConfigureAudioClipImporter(path);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            if (!AssetDatabase.IsValidFolder("Assets/Data"))
                AssetDatabase.CreateFolder("Assets", "Data");

            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            PopulateAudioLibrary(lib);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        private static void ConfigureAudioClipImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null) return;

            string norm = assetPath.Replace('\\', '/');
            if (norm.Contains("/Branding/"))
            {
                importer.forceToMono = false;
                importer.loadInBackground = false;
                var brand = new AudioImporterSampleSettings
                {
                    loadType = AudioClipLoadType.DecompressOnLoad,
                    compressionFormat = AudioCompressionFormat.Vorbis,
                    quality = 0.85f,
                    sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                };
                importer.defaultSampleSettings = brand;
                importer.SetOverrideSampleSettings("Android", brand);
                importer.SetOverrideSampleSettings("iPhone", brand);
                importer.SaveAndReimport();
                return;
            }
            bool isLongStream = norm.Contains("/Music/") || norm.Contains("/Ambience/");
            bool isLongSfx = norm.Contains("Announcer") || norm.Contains("Boss_Entrance") || norm.Contains("Boss_Defeat") || norm.Contains("GameOver") || norm.Contains("LaserLoop") || norm.Contains("BiomeTransition") || norm.Contains("Player_Death");

            importer.forceToMono = !isLongStream;
            importer.loadInBackground = false;

            var def = importer.defaultSampleSettings;
            if (isLongStream)
            {
                def.loadType = AudioClipLoadType.Streaming;
                def.compressionFormat = AudioCompressionFormat.Vorbis;
                def.quality = 0.72f;
                def.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                def.preloadAudioData = false;
            }
            else if (isLongSfx)
            {
                def.loadType = AudioClipLoadType.DecompressOnLoad;
                def.compressionFormat = AudioCompressionFormat.Vorbis;
                def.quality = 0.75f;
                def.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                def.preloadAudioData = true;
            }
            else
            {
                def.loadType = AudioClipLoadType.DecompressOnLoad;
                def.compressionFormat = AudioCompressionFormat.ADPCM;
                def.quality = 0.75f;
                def.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                def.preloadAudioData = true;
            }
            importer.defaultSampleSettings = def;

            // Mobile sample-rate override for short mono SFX (halves PCM RAM on Android/iOS)
            if (!isLongStream && !isLongSfx)
            {
                var mob = def;
                mob.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                mob.sampleRateOverride = 22050;
                importer.SetOverrideSampleSettings("Android", mob);
                importer.SetOverrideSampleSettings("iPhone", mob);
            }

            importer.SaveAndReimport();
        }

        private static AudioClip LoadClip(string relPath) => AssetDatabase.LoadAssetAtPath<AudioClip>(relPath);

        private static void PopulateAudioLibrary(AudioLibrary lib)
        {
            lib.menuMusic = LoadClip("Assets/Audio/Music/MUS_MainMenu.ogg");
            lib.biomeMusic = new[]
            {
                LoadClip("Assets/Audio/Music/MUS_Biome01_ForgottenCaverns.ogg"),
                LoadClip("Assets/Audio/Music/MUS_Biome02_MagmaDepths.ogg"),
                LoadClip("Assets/Audio/Music/MUS_Biome03_FrozenAbyss.ogg"),
                LoadClip("Assets/Audio/Music/MUS_Biome04_AncientRuins.ogg"),
            };
            lib.bossMusic = LoadClip("Assets/Audio/Music/MUS_Boss.ogg");

            lib.menuAmbience = LoadClip("Assets/Audio/Ambience/AMB_MenuUnderground.ogg");
            lib.biomeAmbience = new[]
            {
                LoadClip("Assets/Audio/Ambience/AMB_Biome01_ForgottenCaverns.ogg"),
                LoadClip("Assets/Audio/Ambience/AMB_Biome02_MagmaDepths.ogg"),
                LoadClip("Assets/Audio/Ambience/AMB_Biome03_FrozenAbyss.ogg"),
                LoadClip("Assets/Audio/Ambience/AMB_Biome04_AncientRuins.ogg"),
            };

            lib.playerLaserLoop = LoadClip("Assets/Audio/SFX/Player/SFX_Weapon_LaserLoop.wav");

            var list = new List<SfxEntry>
            {
                // Player & weapons
                Entry(SfxType.Shoot,             "Assets/Audio/SFX/Player/SFX_Weapon_BasicBlaster.wav",  AudioBus.Sfx, 0.58f, 0.94f, 1.07f, 0.055f, 3, 90),
                Entry(SfxType.ShootSpread,       "Assets/Audio/SFX/Player/SFX_Weapon_SpreadGun.wav",     AudioBus.Sfx, 0.62f, 0.95f, 1.05f, 0.065f, 3, 95),
                Entry(SfxType.ShootBurst,        "Assets/Audio/SFX/Player/SFX_Weapon_BurstCannon.wav",   AudioBus.Sfx, 0.62f, 0.94f, 1.06f, 0.050f, 3, 95),
                Entry(SfxType.ShootRicochet,     "Assets/Audio/SFX/Player/SFX_Weapon_RicochetGun.wav",   AudioBus.Sfx, 0.60f, 0.94f, 1.07f, 0.060f, 3, 95),
                Entry(SfxType.Jump,              "Assets/Audio/SFX/Player/SFX_Player_Jump.wav",          AudioBus.Sfx, 0.72f, 0.96f, 1.05f, 0.080f, 1, 110),
                Entry(SfxType.PlayerLand,        "Assets/Audio/SFX/Player/SFX_Player_Land.wav",          AudioBus.Sfx, 0.68f, 0.93f, 1.07f, 0.090f, 1, 100),
                Entry(SfxType.Stomp,             "Assets/Audio/SFX/Player/SFX_Player_StompDive.wav",     AudioBus.Sfx, 0.80f, 0.96f, 1.04f, 0.120f, 1, 130),
                Entry(SfxType.StompImpact,       "Assets/Audio/SFX/Player/SFX_Player_StompImpact.wav",   AudioBus.Sfx, 0.92f, 0.93f, 1.05f, 0.080f, 2, 145),
                Entry(SfxType.PlayerDamage,      "Assets/Audio/SFX/Player/SFX_Player_Damage.wav",        AudioBus.Sfx, 0.95f, 0.95f, 1.05f, 0.120f, 1, 200),
                Entry(SfxType.PlayerShieldBreak, "Assets/Audio/SFX/Player/SFX_Player_ShieldBreak.wav",   AudioBus.Sfx, 0.92f, 0.97f, 1.03f, 0.120f, 1, 195),
                Entry(SfxType.PlayerDeath,       "Assets/Audio/SFX/Player/SFX_Player_Death.wav",         AudioBus.Sfx, 1.00f, 1.00f, 1.00f, 0.200f, 1, 250),
                Entry(SfxType.Heartbeat,         "Assets/Audio/SFX/Player/SFX_Player_Heartbeat.wav",     AudioBus.Sfx, 0.50f, 1.00f, 1.00f, 0.500f, 1, 80),

                // Enemies
                Entry(SfxType.EnemyAttack,       "Assets/Audio/SFX/Enemies/SFX_Enemy_Attack.wav",        AudioBus.Sfx, 0.62f, 0.92f, 1.08f, 0.080f, 2, 85),
                Entry(SfxType.EnemyLunge,        "Assets/Audio/SFX/Enemies/SFX_Enemy_Lunge.wav",         AudioBus.Sfx, 0.72f, 0.92f, 1.08f, 0.100f, 2, 100),
                Entry(SfxType.EnemyHurt,         "Assets/Audio/SFX/Enemies/SFX_Enemy_Hurt.wav",          AudioBus.Sfx, 0.56f, 0.90f, 1.12f, 0.045f, 3, 75),
                Entry(SfxType.EnemyArmorClink,   "Assets/Audio/SFX/Enemies/SFX_Enemy_ArmorClink.wav",    AudioBus.Sfx, 0.70f, 0.95f, 1.08f, 0.060f, 2, 95),
                Entry(SfxType.EnemyDeath,        "Assets/Audio/SFX/Enemies/SFX_Enemy_Death.wav",         AudioBus.Sfx, 0.80f, 0.92f, 1.09f, 0.055f, 3, 120),

                // Combat
                Entry(SfxType.ProjectileImpact,  "Assets/Audio/SFX/Combat/SFX_Combat_ProjectileImpact.wav", AudioBus.Sfx, 0.48f, 0.88f, 1.14f, 0.045f, 3, 60),
                Entry(SfxType.RicochetBounce,    "Assets/Audio/SFX/Combat/SFX_Combat_RicochetBounce.wav",   AudioBus.Sfx, 0.55f, 0.92f, 1.12f, 0.050f, 2, 70),
                Entry(SfxType.Explosion,         "Assets/Audio/SFX/Combat/SFX_Combat_Explosion.wav",        AudioBus.Sfx, 0.86f, 0.92f, 1.06f, 0.080f, 2, 150),

                // Hazards
                Entry(SfxType.FallingRock,       "Assets/Audio/SFX/Hazards/SFX_Hazard_FallingRock.wav",     AudioBus.Sfx, 0.76f, 0.92f, 1.08f, 0.140f, 2, 115),
                Entry(SfxType.IceCrack,          "Assets/Audio/SFX/Hazards/SFX_Hazard_IceCrack.wav",        AudioBus.Sfx, 0.72f, 0.94f, 1.08f, 0.140f, 2, 115),
                Entry(SfxType.LaserActivate,     "Assets/Audio/SFX/Hazards/SFX_Hazard_LaserActivate.wav",   AudioBus.Sfx, 0.74f, 0.95f, 1.05f, 0.160f, 2, 120),
                Entry(SfxType.PlatformCrumble,   "Assets/Audio/SFX/Hazards/SFX_Hazard_PlatformCrumble.wav", AudioBus.Sfx, 0.72f, 0.92f, 1.08f, 0.120f, 2, 105),
                Entry(SfxType.EnemyWarning,      "Assets/Audio/SFX/Enemies/SFX_Enemy_Warning.wav",       AudioBus.Sfx, 0.30f, 0.98f, 1.03f, 0.180f, 2, 120),
                Entry(SfxType.BossWarning,       "Assets/Audio/SFX/Enemies/SFX_Boss_Warning.wav",        AudioBus.Sfx, 0.80f, 1.00f, 1.00f, 0.300f, 1, 160),
                Entry(SfxType.BossEntrance,      "Assets/Audio/SFX/Enemies/SFX_Boss_Entrance.wav",       AudioBus.Sfx, 0.95f, 1.00f, 1.00f, 0.500f, 1, 210),
                Entry(SfxType.BossAttack,        "Assets/Audio/SFX/Enemies/SFX_Boss_Attack.wav",         AudioBus.Sfx, 0.80f, 0.95f, 1.05f, 0.120f, 2, 165),
                Entry(SfxType.BossDefeat,        "Assets/Audio/SFX/Enemies/SFX_Boss_Defeat.wav",         AudioBus.Sfx, 1.00f, 1.00f, 1.00f, 0.500f, 1, 230),
                Entry(SfxType.HazardWarning,     "Assets/Audio/SFX/Hazards/SFX_Hazard_Warning.wav",      AudioBus.Sfx, 0.46f, 0.98f, 1.02f, 0.200f, 2, 125),
                Entry(SfxType.CrushSlam,         "Assets/Audio/SFX/Hazards/SFX_Hazard_CrushSlam.wav",       AudioBus.Sfx, 0.82f, 0.94f, 1.04f, 0.220f, 1, 130),

                // Pickups
                Entry(SfxType.CoinCollect,       "Assets/Audio/SFX/Pickups/SFX_Pickup_Coin.wav",            AudioBus.Sfx, 0.66f, 0.97f, 1.08f, 0.045f, 3, 110),
                Entry(SfxType.HealthCollect,     "Assets/Audio/SFX/Pickups/SFX_Pickup_Health.wav",          AudioBus.Sfx, 0.84f, 1.00f, 1.00f, 0.100f, 1, 150),
                Entry(SfxType.PowerupCollect,    "Assets/Audio/SFX/Pickups/SFX_Pickup_Powerup.wav",         AudioBus.Sfx, 0.84f, 1.00f, 1.02f, 0.100f, 2, 150),
                Entry(SfxType.BoonSelect,        "Assets/Audio/SFX/Pickups/SFX_Pickup_Boon.wav",            AudioBus.Sfx, 0.85f, 1.00f, 1.00f, 0.200f, 1, 170),
                Entry(SfxType.ShieldCollect,     "Assets/Audio/SFX/Pickups/SFX_Pickup_Shield.wav",          AudioBus.Sfx, 0.84f, 1.00f, 1.00f, 0.100f, 1, 150),

                // UI
                Entry(SfxType.UiClick,           "Assets/Audio/SFX/UI/SFX_UI_Click.wav",                    AudioBus.Ui,  0.72f, 0.98f, 1.02f, 0.040f, 2, 180),
                Entry(SfxType.UiBack,            "Assets/Audio/SFX/UI/SFX_UI_Back.wav",                     AudioBus.Ui,  0.72f, 1.00f, 1.00f, 0.040f, 2, 180),
                Entry(SfxType.UiDenied,          "Assets/Audio/SFX/UI/SFX_UI_Denied.wav",                   AudioBus.Ui,  0.50f, 1.00f, 1.00f, 0.120f, 1, 185),
                Entry(SfxType.UiPurchase,        "Assets/Audio/SFX/UI/SFX_UI_Purchase.wav",                 AudioBus.Ui,  0.86f, 1.00f, 1.00f, 0.080f, 1, 190),
                Entry(SfxType.BiomeTransition,   "Assets/Audio/SFX/UI/SFX_UI_BiomeTransition.wav",          AudioBus.Ui,  0.80f, 1.00f, 1.00f, 0.400f, 1, 185),
                Entry(SfxType.GameOver,          "Assets/Audio/SFX/UI/SFX_UI_GameOver.wav",                 AudioBus.Ui,  0.90f, 1.00f, 1.00f, 0.250f, 1, 240),

                // Fish Audio (s3-pro-free) Retro Arcade Vocal Announcer Cues
                Entry(SfxType.AnnouncerStart,    "Assets/Audio/SFX/Announcer/SFX_Announcer_HellFall.wav",   AudioBus.Ui,  0.82f, 1.00f, 1.00f, 0.500f, 1, 220),
                Entry(SfxType.AnnouncerGameOver, "Assets/Audio/SFX/Announcer/SFX_Announcer_GameOver.wav",   AudioBus.Ui,  0.86f, 1.00f, 1.00f, 0.500f, 1, 235),
                Entry(SfxType.AnnouncerPowerUp,  "Assets/Audio/SFX/Announcer/SFX_Announcer_PowerUp.wav",    AudioBus.Ui,  0.78f, 1.00f, 1.00f, 0.450f, 1, 210),
            };

            lib.sfxEntries = list.ToArray();
            lib.RebuildLookup();
        }

        private static SfxEntry Entry(
            SfxType type, string path, AudioBus bus, float vol,
            float pMin, float pMax, float minInt, int maxVoices, int prio)
        {
            return new SfxEntry
            {
                type = type,
                clip = LoadClip(path),
                bus = bus,
                volume = vol,
                pitchMin = pMin,
                pitchMax = pMax,
                minInterval = minInt,
                maxConcurrentVoices = maxVoices,
                priority = prio
            };
        }

        /// <summary>
        /// Routes AudioManager to an existing AudioMixer asset using strictly public Unity APIs.
        /// Does NOT create .mixer assets or groups.
        /// </summary>
        public static bool TryRouteAudioManagerToExistingMixer(AudioManager audioMgr)
        {
            if (audioMgr == null) return false;
            string[] mixerGuids = AssetDatabase.FindAssets("t:AudioMixer");
            if (mixerGuids == null || mixerGuids.Length == 0) return false;

            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetDatabase.GUIDToAssetPath(mixerGuids[0]));
            if (mixer == null) return false;

            var allGroups = mixer.FindMatchingGroups(string.Empty);
            AudioMixerGroup FindGroup(string name)
            {
                foreach (var g in allGroups)
                    if (g != null && string.Equals(g.name, name, System.StringComparison.OrdinalIgnoreCase))
                        return g;
                return null;
            }

            var master = FindGroup("Master");
            var music = FindGroup("Music") ?? master;
            var ambience = FindGroup("Ambience") ?? master;
            var sfx = FindGroup("SFX") ?? master;
            var ui = FindGroup("UI") ?? sfx;

            var so = new SerializedObject(audioMgr);
            so.FindProperty("audioMixer").objectReferenceValue = mixer;
            so.FindProperty("masterGroup").objectReferenceValue = master;
            so.FindProperty("musicGroup").objectReferenceValue = music;
            so.FindProperty("ambienceGroup").objectReferenceValue = ambience;
            so.FindProperty("sfxGroup").objectReferenceValue = sfx;
            so.FindProperty("uiGroup").objectReferenceValue = ui;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
