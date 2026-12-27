using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace HellFall.Editor
{
    /// <summary>
    /// Explicit, idempotent importer that reads Assets/Art/asset_manifest.json, configures all 142 PNGs
    /// for crisp pixel-perfect URP 2D rendering, slices multi-frame sheets via ISpriteEditorDataProvider
    /// with mandatory ISpriteFrameEditCapability checks, and builds Assets/Data/ArtLibrary.asset.
    /// </summary>
    public static class HellFallAssetImporter
    {
        [Serializable]
        private class ManifestDoc
        {
            public ManifestEntry[] assets;
        }

        [Serializable]
        private class ManifestEntry
        {
            public string id;
            public string relPath;
            public int width;
            public int height;
            public int frameWidth;
            public int frameHeight;
            public int cols;
            public int rows;
            public int frameCount;
            public string tileable;
            public string pivot;
            public int ppu;
        }

        public static ArtLibrary ConfigureAllAssetsAndBuildArtLibrary()
        {
            const string manifestPath = "Assets/Art/asset_manifest.json";
            if (!File.Exists(manifestPath))
                throw new FileNotFoundException($"Missing asset manifest at {manifestPath}");

            string json = File.ReadAllText(manifestPath);
            var doc = JsonUtility.FromJson<ManifestDoc>(json);
            if (doc?.assets == null || doc.assets.Length == 0)
                throw new InvalidOperationException("Manifest contains no assets.");

            // Import any newly generated PNGs on disk so AssetImporter.GetAtPath finds them immediately
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var factory = new SpriteDataProviderFactories();
            factory.Init();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var entry in doc.assets)
                {
                    ConfigureTexture(entry, factory);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            // Build or update ArtLibrary.asset
            if (!AssetDatabase.IsValidFolder("Assets/Data"))
                AssetDatabase.CreateFolder("Assets", "Data");

            const string libPath = "Assets/Data/ArtLibrary.asset";
            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>(libPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(lib, libPath);
            }

            PopulateArtLibrary(lib);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        /// <summary>
        /// Imports only the named manifest assets and refreshes ArtLibrary. Use when adding art: a full import
        /// touches every sheet.
        /// </summary>
        public static ArtLibrary ImportAssets(params string[] ids)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var doc = JsonUtility.FromJson<ManifestDoc>(File.ReadAllText("Assets/Art/asset_manifest.json"));
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            foreach (var entry in doc.assets)
                if (Array.IndexOf(ids, entry.id) >= 0) ConfigureTexture(entry, factory);

            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            PopulateArtLibrary(lib);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssetIfDirty(lib);
            return lib;
        }

        private static void ConfigureTexture(ManifestEntry e, SpriteDataProviderFactories factory)
        {
            var importer = AssetImporter.GetAtPath(e.relPath) as TextureImporter;
            if (importer == null) return;

            bool isMulti = e.cols * e.rows > 1;
            bool isNineSlice = e.id == "UI_Panel_Dark" || e.id == "UI_Panel_Highlight";
            bool isSlicedButtonSheet = e.id == "UI_Button_Primary" || e.id == "UI_Button_Secondary";
            bool isRepeat = e.tileable == "vertical" || e.tileable == "horizontal";
            int ppu = e.ppu > 0 ? e.ppu : 16;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = isMulti ? SpriteImportMode.Multiple : SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = ppu;
            importer.wrapMode = isRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteExtrude = 0;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            if (isNineSlice) settings.spriteBorder = new Vector4(8f, 8f, 8f, 8f);
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();

            if (!isMulti && !isNineSlice) return;

            // Use ISpriteEditorDataProvider with mandatory capability checks
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null) return;
            dataProvider.InitSpriteEditorDataProvider();

            var editCap = dataProvider.GetDataProvider<ISpriteFrameEditCapability>();
            if (editCap == null) return;
            var cap = editCap.GetEditCapability();

            if (isMulti)
            {
                if (!cap.HasCapability(EEditCapability.CreateAndDeleteSprite) ||
                    !cap.HasCapability(EEditCapability.EditSpriteRect) ||
                    !cap.HasCapability(EEditCapability.EditSpriteName) ||
                    !cap.HasCapability(EEditCapability.EditPivot))
                {
                    return;
                }

                // Keep the IDs of frames that already exist, so scenes and avatar assets don't lose their sprites
                var knownIds = new Dictionary<string, GUID>();
                foreach (var old in dataProvider.GetSpriteRects()) knownIds[old.name] = old.spriteID;

                var rects = new List<SpriteRect>(e.frameCount);
                int idx = 0;
                for (int r = 0; r < e.rows; r++)
                {
                    for (int c = 0; c < e.cols; c++)
                    {
                        if (idx >= e.frameCount) break;
                        // Unity texture Y=0 is bottom; manifest row 0 is top!
                        int y = e.height - (r + 1) * e.frameHeight;
                        int x = c * e.frameWidth;
                        var sr = new SpriteRect
                        {
                            name = $"{e.id}_{idx}",
                            rect = new Rect(x, y, e.frameWidth, e.frameHeight),
                            alignment = SpriteAlignment.Center,
                            pivot = new Vector2(0.5f, 0.5f),
                            spriteID = GUID.Generate()
                        };
                        if (isSlicedButtonSheet && cap.HasCapability(EEditCapability.EditBorder))
                        {
                            sr.border = new Vector4(8f, 6f, 8f, 6f);
                        }
                        if (knownIds.TryGetValue(sr.name, out GUID known)) sr.spriteID = known;
                        rects.Add(sr);
                        idx++;
                    }
                }
                dataProvider.SetSpriteRects(rects.ToArray());
                dataProvider.Apply();
                importer.SaveAndReimport();
            }
            else if (isNineSlice)
            {
                if (!cap.HasCapability(EEditCapability.EditBorder)) return;
                var rects = dataProvider.GetSpriteRects();
                if (rects != null && rects.Length > 0)
                {
                    rects[0].border = new Vector4(8f, 8f, 8f, 8f);
                    dataProvider.SetSpriteRects(rects);
                    dataProvider.Apply();
                    importer.SaveAndReimport();
                }
            }
        }

        private static Sprite LoadSingle(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var obj in all)
                if (obj is Sprite s) return s;
            return null;
        }

        private static Sprite[] LoadSheet(string path, string idPrefix)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            var list = new List<Sprite>();
            foreach (var obj in all)
                if (obj is Sprite s) list.Add(s);

            list.Sort((a, b) =>
            {
                int ia = ParseSuffixIndex(a.name, idPrefix);
                int ib = ParseSuffixIndex(b.name, idPrefix);
                return ia.CompareTo(ib);
            });
            return list.ToArray();
        }

        private static int ParseSuffixIndex(string name, string prefix)
        {
            int idx = name.LastIndexOf('_');
            if (idx >= 0 && int.TryParse(name.Substring(idx + 1), out int n)) return n;
            return 0;
        }

        private static void PopulateArtLibrary(ArtLibrary lib)
        {
            // Player
            lib.playerIdle    = LoadSheet("Assets/Art/Characters/Player/CHR_Player_Idle.png", "CHR_Player_Idle");
            lib.playerFall    = LoadSheet("Assets/Art/Characters/Player/CHR_Player_Fall.png", "CHR_Player_Fall");
            lib.playerMove    = LoadSheet("Assets/Art/Characters/Player/CHR_Player_Move.png", "CHR_Player_Move");
            lib.playerShoot   = LoadSheet("Assets/Art/Characters/Player/CHR_Player_Shoot.png", "CHR_Player_Shoot");
            lib.playerStomp   = LoadSheet("Assets/Art/Characters/Player/CHR_Player_Stomp.png", "CHR_Player_Stomp");
            lib.playerDamage  = LoadSheet("Assets/Art/Characters/Player/CHR_Player_Damage.png", "CHR_Player_Damage");
            lib.playerDeath   = LoadSheet("Assets/Art/Characters/Player/CHR_Player_Death.png", "CHR_Player_Death");
            lib.playerLanding = LoadSheet("Assets/Art/Characters/Player/CHR_Player_Landing.png", "CHR_Player_Landing");

            // Enemies
            lib.slimeIdle = LoadSheet("Assets/Art/Enemies/ENM_Slime_Idle.png", "ENM_Slime_Idle");
            lib.slimeMove = LoadSheet("Assets/Art/Enemies/ENM_Slime_Move.png", "ENM_Slime_Move");
            lib.slimeHurt = LoadSheet("Assets/Art/Enemies/ENM_Slime_Hurt.png", "ENM_Slime_Hurt");
            lib.batFly    = LoadSheet("Assets/Art/Enemies/ENM_Bat_Fly.png", "ENM_Bat_Fly");
            lib.batHurt   = LoadSheet("Assets/Art/Enemies/ENM_Bat_Hurt.png", "ENM_Bat_Hurt");
            lib.droneIdle   = LoadSheet("Assets/Art/Enemies/ENM_Drone_Idle.png", "ENM_Drone_Idle");
            lib.droneAttack = LoadSheet("Assets/Art/Enemies/ENM_Drone_Attack.png", "ENM_Drone_Attack");
            lib.droneHurt   = LoadSheet("Assets/Art/Enemies/ENM_Drone_Hurt.png", "ENM_Drone_Hurt");
            lib.enemyDroneProjectile = LoadSheet("Assets/Art/Enemies/PROJ_Enemy_Drone.png", "PROJ_Enemy_Drone");
            lib.spinnerSpin = LoadSheet("Assets/Art/Enemies/ENM_Spinner_Spin.png", "ENM_Spinner_Spin");
            lib.spinnerHurt = LoadSheet("Assets/Art/Enemies/ENM_Spinner_Hurt.png", "ENM_Spinner_Hurt");
            lib.armoredBugMove  = LoadSheet("Assets/Art/Enemies/ENM_ArmoredBug_Move.png", "ENM_ArmoredBug_Move");
            lib.armoredBugShell = LoadSheet("Assets/Art/Enemies/ENM_ArmoredBug_Shell.png", "ENM_ArmoredBug_Shell");
            lib.armoredBugHurt  = LoadSheet("Assets/Art/Enemies/ENM_ArmoredBug_Hurt.png", "ENM_ArmoredBug_Hurt");
            lib.hunterChase = LoadSheet("Assets/Art/Enemies/ENM_Hunter_Chase.png", "ENM_Hunter_Chase");
            lib.hunterLunge = LoadSheet("Assets/Art/Enemies/ENM_Hunter_Lunge.png", "ENM_Hunter_Lunge");
            lib.hunterHurt  = LoadSheet("Assets/Art/Enemies/ENM_Hunter_Hurt.png", "ENM_Hunter_Hurt");
            lib.emberImpFly    = LoadSheet("Assets/Art/Enemies/ENM_EmberImp_Fly.png", "ENM_EmberImp_Fly");
            lib.emberImpAttack = LoadSheet("Assets/Art/Enemies/ENM_EmberImp_Attack.png", "ENM_EmberImp_Attack");
            lib.emberImpHurt   = LoadSheet("Assets/Art/Enemies/ENM_EmberImp_Hurt.png", "ENM_EmberImp_Hurt");

            // Biome Warden Mini-Bosses (48x48)
            lib.bossBroodmotherIdle   = LoadSheet("Assets/Art/Enemies/BOSS_CavernBroodmother_Idle.png", "BOSS_CavernBroodmother_Idle");
            lib.bossBroodmotherAttack = LoadSheet("Assets/Art/Enemies/BOSS_CavernBroodmother_Attack.png", "BOSS_CavernBroodmother_Attack");
            lib.bossBroodmotherHurt   = LoadSheet("Assets/Art/Enemies/BOSS_CavernBroodmother_Hurt.png", "BOSS_CavernBroodmother_Hurt");
            lib.bossMagmaTurretIdle   = LoadSheet("Assets/Art/Enemies/BOSS_MagmaCoreTurret_Idle.png", "BOSS_MagmaCoreTurret_Idle");
            lib.bossMagmaTurretAttack = LoadSheet("Assets/Art/Enemies/BOSS_MagmaCoreTurret_Attack.png", "BOSS_MagmaCoreTurret_Attack");
            lib.bossMagmaTurretHurt   = LoadSheet("Assets/Art/Enemies/BOSS_MagmaCoreTurret_Hurt.png", "BOSS_MagmaCoreTurret_Hurt");
            lib.bossFrostStalkerIdle   = LoadSheet("Assets/Art/Enemies/BOSS_FrostStalkerAlpha_Idle.png", "BOSS_FrostStalkerAlpha_Idle");
            lib.bossFrostStalkerAttack = LoadSheet("Assets/Art/Enemies/BOSS_FrostStalkerAlpha_Attack.png", "BOSS_FrostStalkerAlpha_Attack");
            lib.bossFrostStalkerHurt   = LoadSheet("Assets/Art/Enemies/BOSS_FrostStalkerAlpha_Hurt.png", "BOSS_FrostStalkerAlpha_Hurt");

            // All 4 Biomes
            lib.biomes = new[]
            {
                LoadBiome(BiomeType.ForgottenCaverns, "ForgottenCaverns", "Cavern",
                    "ENV_Cavern_Torch.png", "ENV_Cavern_GlowMushroom.png", "ENV_Cavern_HangingVine.png", "ENV_Cavern_Stalactite.png"),
                LoadBiome(BiomeType.MagmaDepths, "MagmaDepths", "Magma",
                    "ENV_Magma_Brazier.png", "ENV_Magma_EmberVent.png", "ENV_Magma_LavaFall.png", "ENV_Magma_ObsidianPillar.png"),
                LoadBiome(BiomeType.FrozenAbyss, "FrozenAbyss", "Frozen",
                    "ENV_Frozen_FrostLantern.png", "ENV_Frozen_IceCrystal.png", "ENV_Frozen_IcicleCluster.png", "ENV_Frozen_FrozenArch.png"),
                LoadBiome(BiomeType.AncientRuins, "AncientRuins", "Ruins",
                    "ENV_Ruins_WallTorch.png", "ENV_Ruins_GlyphSlab.png", "ENV_Ruins_Pillar.png", "ENV_Ruins_HangingChain.png"),
            };

            // Hazards
            lib.spikesUp    = LoadSingle("Assets/Art/Hazards/HAZ_Spikes_Up.png");
            lib.spikesDown  = LoadSingle("Assets/Art/Hazards/HAZ_Spikes_Down.png");
            lib.spikesSide  = LoadSingle("Assets/Art/Hazards/HAZ_Spikes_Side.png");
            lib.laserEmitter = LoadSheet("Assets/Art/Hazards/HAZ_Laser_Emitter.png", "HAZ_Laser_Emitter");
            lib.laserBeam    = LoadSheet("Assets/Art/Hazards/HAZ_Laser_Beam.png", "HAZ_Laser_Beam");
            lib.fallingRock  = LoadSheet("Assets/Art/Hazards/HAZ_FallingRock.png", "HAZ_FallingRock");
            lib.fallingIce   = LoadSheet("Assets/Art/Hazards/HAZ_FallingIce.png", "HAZ_FallingIce");
            lib.movingPlatform    = LoadSheet("Assets/Art/Hazards/HAZ_MovingPlatform.png", "HAZ_MovingPlatform");
            lib.crumblingPlatform = LoadSheet("Assets/Art/Hazards/HAZ_CrumblingPlatform.png", "HAZ_CrumblingPlatform");
            lib.acidPool     = LoadSheet("Assets/Art/Hazards/HAZ_AcidPool.png", "HAZ_AcidPool");
            lib.crushingWall = LoadSheet("Assets/Art/Hazards/HAZ_CrushingWall.png", "HAZ_CrushingWall");

            // Weapons
            lib.projBasicBlaster = LoadSheet("Assets/Art/Weapons/PROJ_BasicBlaster.png", "PROJ_BasicBlaster");
            lib.projSpreadGun    = LoadSheet("Assets/Art/Weapons/PROJ_SpreadGun.png", "PROJ_SpreadGun");
            lib.projBurstCannon  = LoadSheet("Assets/Art/Weapons/PROJ_BurstCannon.png", "PROJ_BurstCannon");
            lib.projLaser        = LoadSheet("Assets/Art/Weapons/PROJ_Laser.png", "PROJ_Laser");
            lib.projLaserImpact  = LoadSheet("Assets/Art/Weapons/PROJ_Laser_Impact.png", "PROJ_Laser_Impact");
            lib.projRicochetOrb  = LoadSheet("Assets/Art/Weapons/PROJ_RicochetOrb.png", "PROJ_RicochetOrb");
            lib.iconBasicBlaster = LoadSingle("Assets/Art/Weapons/WPN_Icon_BasicBlaster.png");
            lib.iconSpreadGun    = LoadSingle("Assets/Art/Weapons/WPN_Icon_SpreadGun.png");
            lib.iconBurstCannon  = LoadSingle("Assets/Art/Weapons/WPN_Icon_BurstCannon.png");
            lib.iconLaser        = LoadSingle("Assets/Art/Weapons/WPN_Icon_Laser.png");
            lib.iconRicochetGun  = LoadSingle("Assets/Art/Weapons/WPN_Icon_RicochetGun.png");

            // Pickups
            lib.pickupCoin          = LoadSheet("Assets/Art/Pickups/PKP_Coin.png", "PKP_Coin");
            lib.pickupHealth        = LoadSheet("Assets/Art/Pickups/PKP_Health.png", "PKP_Health");
            lib.pickupDamageBoost   = LoadSheet("Assets/Art/Pickups/PKP_DamageBoost.png", "PKP_DamageBoost");
            lib.pickupFireRateBoost = LoadSheet("Assets/Art/Pickups/PKP_FireRateBoost.png", "PKP_FireRateBoost");
            lib.pickupWeaponMod     = LoadSheet("Assets/Art/Pickups/PKP_WeaponMod.png", "PKP_WeaponMod");
            lib.pickupShield        = LoadSheet("Assets/Art/Pickups/PKP_Shield.png", "PKP_Shield");
            lib.pickupWeaponTrial   = LoadSheet("Assets/Art/Pickups/PKP_WeaponTrial.png", "PKP_WeaponTrial");

            lib.pickupBoonFrame     = LoadSheet("Assets/Art/Pickups/PKP_Boon_Frame.png", "PKP_Boon_Frame");
            lib.boonIcons           = LoadSheet("Assets/Art/Pickups/PKP_Boon_Icons.png", "PKP_Boon_Icons");
            lib.bossRecoveryPlatform = LoadSheet("Assets/Art/Hazards/HAZ_BossRecoveryPlatform.png", "HAZ_BossRecoveryPlatform");

            // VFX
            lib.bossAura            = LoadSingle("Assets/Art/VFX/VFX_BossAura.png");
            lib.propGlow            = LoadSingle("Assets/Art/VFX/VFX_PropGlow.png");
            lib.vfxMuzzleFlash      = LoadSheet("Assets/Art/VFX/VFX_MuzzleFlash.png", "VFX_MuzzleFlash");
            lib.vfxProjectileImpact = LoadSheet("Assets/Art/VFX/VFX_Projectile_Impact.png", "VFX_Projectile_Impact");
            lib.vfxEnemyDeath       = LoadSheet("Assets/Art/VFX/VFX_Enemy_Death.png", "VFX_Enemy_Death");
            lib.vfxStompImpact      = LoadSheet("Assets/Art/VFX/VFX_Stomp_Impact.png", "VFX_Stomp_Impact");
            lib.vfxCoinCollect      = LoadSheet("Assets/Art/VFX/VFX_Coin_Collect.png", "VFX_Coin_Collect");
            lib.vfxPlayerDamage     = LoadSheet("Assets/Art/VFX/VFX_Player_Damage.png", "VFX_Player_Damage");
            lib.vfxPlayerDeath      = LoadSheet("Assets/Art/VFX/VFX_Player_Death.png", "VFX_Player_Death");
            lib.vfxPowerupActivate  = LoadSheet("Assets/Art/VFX/VFX_Powerup_Activate.png", "VFX_Powerup_Activate");
            lib.vfxPlayerShield     = LoadSheet("Assets/Art/VFX/VFX_PlayerShield.png", "VFX_PlayerShield");
            lib.vfxEnvParticles     = LoadSheet("Assets/Art/VFX/VFX_Env_Particles.png", "VFX_Env_Particles");

            // UI
            lib.uiHealthFull      = LoadSingle("Assets/Art/UI/UI_Health_Full.png");
            lib.uiHealthEmpty     = LoadSingle("Assets/Art/UI/UI_Health_Empty.png");
            lib.uiIconCoin        = LoadSingle("Assets/Art/UI/UI_Icon_Coin.png");
            lib.uiIconDepth       = LoadSingle("Assets/Art/UI/UI_Icon_Depth.png");
            lib.uiIconSkull       = LoadSingle("Assets/Art/UI/UI_Icon_Skull.png");
            lib.uiIconTrophy      = LoadSingle("Assets/Art/UI/UI_Icon_Trophy.png");
            lib.uiIconPause       = LoadSingle("Assets/Art/UI/UI_Icon_Pause.png");
            lib.uiIconPlay        = LoadSingle("Assets/Art/UI/UI_Icon_Play.png");
            lib.uiIconRetry       = LoadSingle("Assets/Art/UI/UI_Icon_Retry.png");
            lib.uiIconSettings    = LoadSingle("Assets/Art/UI/UI_Icon_Settings.png");
            lib.uiIconUpgrade     = LoadSingle("Assets/Art/UI/UI_Icon_Upgrade.png");
            lib.upgradeIcons      = LoadSheet("Assets/Art/UI/UI_Upgrade_Icons.png", "UI_Upgrade_Icons");
            lib.perkIcons         = LoadSheet("Assets/Art/UI/UI_Perk_Icons.png", "UI_Perk_Icons");
            lib.uiIconLock        = LoadSingle("Assets/Art/UI/UI_Icon_Lock.png");
            lib.uiStompReady      = LoadSingle("Assets/Art/UI/UI_Stomp_Ready.png");
            lib.uiStompCooldown   = LoadSingle("Assets/Art/UI/UI_Stomp_Cooldown.png");
            lib.uiStompFillBar    = LoadSingle("Assets/Art/UI/UI_Stomp_FillBar.png");
            lib.uiWeaponSlot      = LoadSingle("Assets/Art/UI/UI_Weapon_Slot.png");
            lib.uiTouchLeft       = LoadSingle("Assets/Art/UI/UI_Touch_Left.png");
            lib.uiTouchRight      = LoadSingle("Assets/Art/UI/UI_Touch_Right.png");
            lib.uiTouchStomp      = LoadSheet("Assets/Art/UI/UI_Touch_Stomp.png", "UI_Touch_Stomp");
            lib.uiPanelDark       = LoadSingle("Assets/Art/UI/UI_Panel_Dark.png");
            lib.uiPanelHighlight  = LoadSingle("Assets/Art/UI/UI_Panel_Highlight.png");
            lib.uiButtonPrimary   = LoadSheet("Assets/Art/UI/UI_Button_Primary.png", "UI_Button_Primary");
            lib.uiButtonSecondary = LoadSheet("Assets/Art/UI/UI_Button_Secondary.png", "UI_Button_Secondary");
            lib.uiBarFrame        = LoadSingle("Assets/Art/UI/UI_Bar_Frame.png");
            lib.uiBarFillCyan     = LoadSingle("Assets/Art/UI/UI_Bar_Fill_Cyan.png");
            lib.uiBarFillGold     = LoadSingle("Assets/Art/UI/UI_Bar_Fill_Gold.png");
            lib.uiLogoHellFall    = LoadSingle("Assets/Art/UI/UI_Logo_HellFall.png");
            lib.uiPortraitPlayer  = LoadSingle("Assets/Art/UI/UI_Portrait_Player.png");
        }

        private static BiomeArtSet LoadBiome(BiomeType type, string folder, string prefix, string pA, string pB, string pC, string pD)
        {
            string root = $"Assets/Art/Environments/{folder}";
            return new BiomeArtSet
            {
                biome = type,
                platformStandard  = LoadSheet($"{root}/ENV_{prefix}_Platform_Standard.png", $"ENV_{prefix}_Platform_Standard"),
                platformThemed    = LoadSheet($"{root}/ENV_{prefix}_Platform_Themed.png", $"ENV_{prefix}_Platform_Themed"),
                platformFloating  = LoadSingle($"{root}/ENV_{prefix}_Platform_Floating.png"),
                platformDangerous = LoadSheet($"{root}/ENV_{prefix}_Platform_Dangerous.png", $"ENV_{prefix}_Platform_Dangerous"),
                wallTiles         = LoadSheet($"{root}/ENV_{prefix}_Wall_Tileset.png", $"ENV_{prefix}_Wall_Tileset"),
                bgFar             = LoadSingle($"{root}/ENV_{prefix}_BG_Far.png"),
                bgMid             = LoadSingle($"{root}/ENV_{prefix}_BG_Mid.png"),
                fgOverlay         = LoadSingle($"{root}/ENV_{prefix}_FG_Overlay.png"),
                propA             = LoadSheet($"{root}/{pA}", Path.GetFileNameWithoutExtension(pA)),
                propB             = LoadSheet($"{root}/{pB}", Path.GetFileNameWithoutExtension(pB)),
                propC             = LoadSingle($"{root}/{pC}"),
                propD             = LoadSingle($"{root}/{pD}"),
                propGlows         = PropGlowsFor(type),
                slimeMove         = LoadRecolour("Enemies/ENM_Slime_Move", type, prefix),
                slimeHurt         = LoadRecolour("Enemies/ENM_Slime_Hurt", type, prefix),
                batFly            = LoadRecolour("Enemies/ENM_Bat_Fly", type, prefix),
                batHurt           = LoadRecolour("Enemies/ENM_Bat_Hurt", type, prefix),
                droneIdle         = LoadRecolour("Enemies/ENM_Drone_Idle", type, prefix),
                droneAttack       = LoadRecolour("Enemies/ENM_Drone_Attack", type, prefix),
                droneHurt         = LoadRecolour("Enemies/ENM_Drone_Hurt", type, prefix),
                spinnerSpin       = LoadRecolour("Enemies/ENM_Spinner_Spin", type, prefix),
                spinnerHurt       = LoadRecolour("Enemies/ENM_Spinner_Hurt", type, prefix),
                crumblingPlatform = LoadRecolour("Hazards/HAZ_CrumblingPlatform", type, prefix),
                acidPool          = LoadRecolour("Hazards/HAZ_AcidPool", type, prefix),
            };
        }

        /// <summary>The Caverns use the shared sheets, so only the deeper biomes have recolours.</summary>
        private static Sprite[] LoadRecolour(string sheet, BiomeType type, string prefix)
        {
            if (type == BiomeType.ForgottenCaverns) return Array.Empty<Sprite>();
            string path = $"Assets/Art/{sheet}_{prefix}.png";
            return LoadSheet(path, Path.GetFileNameWithoutExtension(path));
        }

        /// <summary>Light colour, strength (alpha) and flame height of each biome's prop slots A-D.</summary>
        private static PropGlow[] PropGlowsFor(BiomeType type)
        {
            var none = new PropGlow();
            switch (type)
            {
                case BiomeType.MagmaDepths: // Brazier, ember vent, lava fall, obsidian pillar
                    return new[] { Glow(0xFF8030, 0.50f, 0.35f), Glow(0xFF7030, 0.35f, 0.10f), Glow(0xFF6020, 0.50f, 0f), none };
                case BiomeType.FrozenAbyss: // Frost lantern, ice crystal, icicles, arch
                    return new[] { Glow(0xA0E8FF, 0.40f, -0.10f), Glow(0x60C8F0, 0.30f, 0f), none, none };
                case BiomeType.AncientRuins: // Wall torch, glyph slab, pillar, chain
                    return new[] { Glow(0xFFB050, 0.50f, 0.35f), Glow(0x60E0C8, 0.30f, 0f), none, none };
                default: // Torch, glow mushroom, vine, stalactite
                    return new[] { Glow(0xFFA040, 0.50f, 0.35f), Glow(0x40D8E8, 0.30f, 0f), none, none };
            }
        }

        private static PropGlow Glow(int rgb, float strength, float offsetY)
        {
            Color c = BiomeAtmosphereController.Hex(rgb);
            c.a = strength;
            return new PropGlow { color = c, offsetY = offsetY };
        }
    }
}
