using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HellFall.Editor
{
    /// <summary>
    /// Idempotent ScriptableObject factory creating all HELL FALL long-term progression assets:
    /// - 8 balanced permanent UpgradeConfig SOs (+ legacy hidden StartingShield)
    /// - 5 WeaponUpgradeTrack SOs (4 permanent mastery steps + hybrid depth/coin unlocks)
    /// - 7 Playable Character PlayerAvatarConfig SOs (Default Explorer + 6 achievement-unlocked avatars)
    /// - 16 strict cosmetic UnlockableConfig SOs (Trails, Weapon Palettes, legacy skin records)
    /// - 6 selectable 1-slot StartingPerkConfig SOs (None + 5 gameplay perks)
    /// - 21 data-driven AchievementConfig SOs
    /// - Master ProgressionCatalog.asset
    /// </summary>
    public static class HellFallProgressionCatalogBuilder
    {
        public const string CatalogPath = "Assets/Data/ProgressionCatalog.asset";

        private static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            string name = path.Substring(slash + 1);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            EditorUtility.SetDirty(asset);
            return asset;
        }

        public static ProgressionCatalog BuildCatalog(WeaponConfig[] weapons, out UpgradeConfig[] shopUpgrades, ArtLibrary art = null)
        {
            EnsureFolder("Assets/Data/Upgrades");
            EnsureFolder("Assets/Data/Weapons");
            EnsureFolder("Assets/Data/Unlockables");
            EnsureFolder("Assets/Data/Avatars");
            EnsureFolder("Assets/Data/Perks");
            EnsureFolder("Assets/Data/Achievements");

            if (art == null)
                art = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");

            var allUpgrades = CreateUpgrades(out shopUpgrades);
            var tracks = CreateWeaponTracks(weapons);
            var unlockables = CreateUnlockables();
            var avatars = CreateAvatars(art);
            var perks = CreateStartingPerks();
            var achievements = CreateAchievements();

            var catalog = LoadOrCreate<ProgressionCatalog>(CatalogPath);
            catalog.upgrades = allUpgrades;
            catalog.weapons = weapons;
            catalog.weaponTracks = tracks;
            catalog.unlockables = unlockables;
            catalog.avatars = avatars;
            catalog.startingPerks = perks;
            catalog.achievements = achievements;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static UpgradeConfig[] CreateUpgrades(out UpgradeConfig[] visibleShopUpgrades)
        {
            // Core foundational upgrades (available from run 1, higher prices for deliberate pacing)
            var uHealth = MakeUpgrade("UPG_MaxHealth", UpgradeType.MaxHealth, UpgradeCategory.Survival,
                "Max Health", "Increase starting HP", "+{0} HP", 3, 110, 2.35f, 1f, 0f, false);

            var uDmg = MakeUpgrade("UPG_WeaponDamage", UpgradeType.WeaponDamage, UpgradeCategory.Offense,
                "Weapon Damage", "Boost all weapon damage", "+{0}% DMG", 5, 65, 2.00f, 0.08f, 0f, false);

            var uMagnet = MakeUpgrade("UPG_CoinMagnet", UpgradeType.CoinMagnet, UpgradeCategory.Utility,
                "Coin Magnet", "Wider & faster coin pull", "+{0}m PULL", 4, 45, 1.85f, 0.45f, 1.5f, false);

            var uAgility = MakeUpgrade("UPG_MovementAgility", UpgradeType.MovementAgility, UpgradeCategory.Mobility,
                "Agility", "Sharper speed & air control", "+{0}% SPD", 4, 55, 1.90f, 0.05f, 0.08f, false);

            // Achievement-gated specialized upgrades
            var uRof = MakeUpgrade("UPG_FireRate", UpgradeType.FireRate, UpgradeCategory.Offense,
                "Fire Rate", "Faster shots & Laser DPS", "+{0}% ROF", 5, 75, 2.00f, 0.06f, 0f, false,
                "SLAYER_10", "GOAL: CAVERN HUNTER");

            var uStomp = MakeUpgrade("UPG_StompPower", UpgradeType.StompPower, UpgradeCategory.Combat,
                "Stomp Power", "Heavier slam & splash area", "+{0} STOMP", 4, 65, 1.95f, 1f, 0.15f, false,
                "STOMPER_5", "GOAL: HEAVY BOOTS");

            var uStompCd = MakeUpgrade("UPG_StompRecharge", UpgradeType.StompRecharge, UpgradeCategory.Combat,
                "Stomp Recharge", "Shorter stomp cooldown", "-{0}s CD", 4, 80, 2.00f, 0.10f, 0f, false,
                "STOMP_CHAIN_3", "GOAL: CHAIN CRUSHER");

            var uFortune = MakeUpgrade("UPG_CoinFortune", UpgradeType.CoinFortune, UpgradeCategory.Utility,
                "Coin Fortune", "Bonus end-of-run gold", "+{0}% GOLD", 5, 95, 2.05f, 0.08f, 0f, false,
                "DEPTH_500", "GOAL: MAGMA BREAKER");

            // Legacy StartingShield retained (hidden from shop) solely for v1-v3 save migration compatibility
            var uLegacyShield = MakeUpgrade("UPG_StartingShield", UpgradeType.StartingShield, UpgradeCategory.Survival,
                "Start Shield", "Migrated to Aegis Bubble Perk", "1 SHIELD", 1, 120, 1f, 1f, 0f, true);

            visibleShopUpgrades = new[] { uHealth, uDmg, uMagnet, uAgility, uRof, uStomp, uStompCd, uFortune };
            return new[] { uHealth, uDmg, uMagnet, uAgility, uRof, uStomp, uStompCd, uFortune, uLegacyShield };
        }

        private static UpgradeConfig MakeUpgrade(
            string fileName, UpgradeType type, UpgradeCategory cat, string displayName,
            string desc, string format, int maxLv, int baseCost, float mult,
            float valPerLv, float secPerLv, bool hidden,
            string requiredAchievementId = "", string unlockHint = "")
        {
            var cfg = LoadOrCreate<UpgradeConfig>($"Assets/Data/Upgrades/{fileName}.asset");
            cfg.upgradeType = type;
            cfg.category = cat;
            cfg.displayName = displayName;
            cfg.description = desc;
            cfg.effectFormat = format;
            cfg.maxLevel = maxLv;
            cfg.baseCost = baseCost;
            cfg.costMultiplier = mult;
            cfg.valuePerLevel = valPerLv;
            cfg.secondaryValuePerLevel = secPerLv;
            cfg.roundCostsToFive = true;
            cfg.hiddenFromShop = hidden;
            cfg.requiredAchievementId = requiredAchievementId;
            cfg.unlockRequirementHint = unlockHint;
            return cfg;
        }

        private static WeaponUpgradeTrack[] CreateWeaponTracks(WeaponConfig[] weapons)
        {
            // Keep WeaponConfig.unlockCost synced with milestone unlock costs
            void SyncBaseCost(WeaponType wt, int cost)
            {
                if (weapons == null) return;
                for (int i = 0; i < weapons.Length; i++)
                {
                    if (weapons[i] != null && weapons[i].weaponType == wt)
                    {
                        weapons[i].unlockCost = cost;
                        EditorUtility.SetDirty(weapons[i]);
                    }
                }
            }

            SyncBaseCost(WeaponType.BasicBlaster, 0);
            SyncBaseCost(WeaponType.SpreadGun, 150);
            SyncBaseCost(WeaponType.BurstCannon, 280);
            SyncBaseCost(WeaponType.RicochetGun, 420);
            SyncBaseCost(WeaponType.Laser, 620);

            var t0 = MakeTrack("WPN_Track_BasicBlaster", WeaponType.BasicBlaster, 0, 0, 0,
                "Reliable all-rounder",
                new[]
                {
                    new WeaponUpgradeStep { title = "HIGH VELOCITY", summary = "+10% DMG, +10% BOLT SPEED", coinCost = 100, damageBonusPct = 0.10f, speedBonusPct = 0.10f },
                    new WeaponUpgradeStep { title = "TWIN PULSE", summary = "EVERY 4TH SHOT FIRES TWIN BOLTS", coinCost = 200, twinPulseEveryN = 4 },
                    new WeaponUpgradeStep { title = "RAPID CYCLING", summary = "+10% FIRE RATE", coinCost = 380, fireRateBonusPct = 0.10f },
                    new WeaponUpgradeStep { title = "ARMOR PIERCER", summary = "+1 PIERCE THROUGH ENEMIES", coinCost = 680, extraPierce = 1 }
                });

            var t1 = MakeTrack("WPN_Track_SpreadGun", WeaponType.SpreadGun, 150, 150, 225,
                "Wide anti-swarm cone",
                new[]
                {
                    new WeaponUpgradeStep { title = "HOT SHELLS", summary = "+10% PELLET DMG", coinCost = 120, damageBonusPct = 0.10f },
                    new WeaponUpgradeStep { title = "WIDE SALVO", summary = "+1 PROJECTILE (4 PELLETS)", coinCost = 240, extraProjectiles = 1, extraSpreadDegrees = 6f },
                    new WeaponUpgradeStep { title = "QUICK LOAD", summary = "+10% SPEED, +8% FIRE RATE", coinCost = 440, speedBonusPct = 0.10f, fireRateBonusPct = 0.08f },
                    new WeaponUpgradeStep { title = "CLOSE SHRED", summary = "+1 PROJECTILE (5 PELLETS)", coinCost = 760, extraProjectiles = 1, extraSpreadDegrees = 4f }
                });

            var t2 = MakeTrack("WPN_Track_BurstCannon", WeaponType.BurstCannon, 400, 280, 420,
                "High single-target burst",
                new[]
                {
                    new WeaponUpgradeStep { title = "HEAVY SLUGS", summary = "+10% BURST DMG", coinCost = 145, damageBonusPct = 0.10f },
                    new WeaponUpgradeStep { title = "TIGHT BURST", summary = "-25% DELAY BETWEEN SHOTS", coinCost = 290, burstDelayMultiplier = 0.75f },
                    new WeaponUpgradeStep { title = "AUTO-CHAMBER", summary = "+10% FIRE RATE", coinCost = 510, fireRateBonusPct = 0.10f },
                    new WeaponUpgradeStep { title = "HEAVY SALVO", summary = "+1 ROUND PER BURST (4)", coinCost = 860, extraBurstCount = 1 }
                });

            var t3 = MakeTrack("WPN_Track_RicochetGun", WeaponType.RicochetGun, 750, 420, 630,
                "Bank shots off walls",
                new[]
                {
                    new WeaponUpgradeStep { title = "CHARGED ORBS", summary = "+10% ORB DMG", coinCost = 170, damageBonusPct = 0.10f },
                    new WeaponUpgradeStep { title = "KINETIC WALL", summary = "+1 EXTRA BOUNCE (3)", coinCost = 335, extraBounces = 1 },
                    new WeaponUpgradeStep { title = "LONG ECHO", summary = "+15% ORB SPEED & LIFETIME", coinCost = 580, speedBonusPct = 0.15f, lifetimeBonusPct = 0.15f },
                    new WeaponUpgradeStep { title = "ECHO SURGE", summary = "+25% DMG AFTER 1ST BOUNCE", coinCost = 960, postBounceDamageBonus = 0.25f }
                });

            var t4 = MakeTrack("WPN_Track_Laser", WeaponType.Laser, 1200, 620, 930,
                "Piercing armor melter",
                new[]
                {
                    new WeaponUpgradeStep { title = "FOCUSED CORE", summary = "+10% BEAM DPS", coinCost = 200, damageBonusPct = 0.10f },
                    new WeaponUpgradeStep { title = "WIDE APERTURE", summary = "+30% BEAM WIDTH", coinCost = 380, beamWidthBonusPct = 0.30f },
                    new WeaponUpgradeStep { title = "DEEP FOCUS", summary = "+12% BEAM DPS, +2m RANGE", coinCost = 650, damageBonusPct = 0.12f, beamRangeBonus = 2f },
                    new WeaponUpgradeStep { title = "PHASE BURN", summary = "BYPASS 50% ENEMY ARMOR", coinCost = 1100, armorBypassFraction = 0.50f }
                });

            return new[] { t0, t1, t2, t3, t4 };
        }

        private static WeaponUpgradeTrack MakeTrack(
            string fileName, WeaponType type, int unlockDepth, int milestoneCost, int earlyCost,
            string role, WeaponUpgradeStep[] steps)
        {
            var tr = LoadOrCreate<WeaponUpgradeTrack>($"Assets/Data/Weapons/{fileName}.asset");
            tr.weaponType = type;
            tr.unlockDepthMeters = unlockDepth;
            tr.milestoneCoinCost = milestoneCost;
            tr.earlyBuyCoinCost = earlyCost;
            tr.tacticalRole = role;
            tr.steps = steps;
            return tr;
        }

        private static UnlockableConfig[] CreateUnlockables()
        {
            return new[]
            {
                // 6 Explorer Skins (0..3 match legacy indices)
                MakeCosmetic("SKIN_CLASSIC", UnlockableKind.Skin, "Classic Explorer", "Default suit", WeaponType.BasicBlaster, Color.white, Hex(0xEF5967), 0, true),
                MakeCosmetic("SKIN_DIVER", UnlockableKind.Skin, "Cavern Diver", "Free at 100 m or 75 G", WeaponType.BasicBlaster, new Color(0.68f, 0.94f, 0.98f, 1f), Hex(0x62D8E8), 75, false, reqDepth: 100),
                MakeCosmetic("SKIN_VANGUARD", UnlockableKind.Skin, "Magma Vanguard", "Free at 500 m or 180 G", WeaponType.BasicBlaster, new Color(1.00f, 0.83f, 0.61f, 1f), Hex(0xFFA229), 180, false, reqDepth: 500),
                MakeCosmetic("SKIN_RELIC", UnlockableKind.Skin, "Abyssal Relic", "Free at 3,000 m or 500 G", WeaponType.BasicBlaster, new Color(0.87f, 0.78f, 1.00f, 1f), Hex(0xCFB572), 500, false, reqDepth: 3000),
                MakeCosmetic("SKIN_FROST", UnlockableKind.Skin, "Frost Stalker", "Free at 1,500 m or 320 G", WeaponType.BasicBlaster, new Color(0.75f, 0.91f, 1.00f, 1f), Hex(0x9BE4F5), 320, false, reqDepth: 1500),
                MakeCosmetic("SKIN_GILDED", UnlockableKind.Skin, "Gilded Descent", "Free at 5,000 m or 1,200 G", WeaponType.BasicBlaster, new Color(1.00f, 0.90f, 0.48f, 1f), Hex(0xFFC857), 1200, false, reqDepth: 5000),

                // 5 Stomp & Dive Trails
                MakeCosmetic("TRAIL_CYAN", UnlockableKind.Trail, "Cyan Pulse", "Default stomp trail", WeaponType.BasicBlaster, Hex(0x62D8E8), Color.white, 0, true),
                MakeCosmetic("TRAIL_MAGMA", UnlockableKind.Trail, "Magma Wake", "Free at 50 stomps or 150 G", WeaponType.BasicBlaster, Hex(0xFFA229), Hex(0xFF465F), 150, false, reqStomps: 50),
                MakeCosmetic("TRAIL_CRIMSON", UnlockableKind.Trail, "Crimson Comet", "Free at Stomp x4 or 250 G", WeaponType.BasicBlaster, Hex(0xFF465F), Hex(0xFFC857), 250, false, reqCombo: 4),
                MakeCosmetic("TRAIL_FROST", UnlockableKind.Trail, "Frost Nova", "Free at 1,500 m or 300 G", WeaponType.BasicBlaster, Hex(0x9BE4F5), Color.white, 300, false, reqDepth: 1500),
                MakeCosmetic("TRAIL_GOLD", UnlockableKind.Trail, "Golden Relic", "Free at 10k gold or 600 G", WeaponType.BasicBlaster, Hex(0xFFC857), Color.white, 600, false, reqCoins: 10000),

                // 5 Cosmetic Weapon Palette Variants (unlocked automatically at Weapon Lv 5 MAX or 400 G)
                MakeCosmetic("WVAR_BLASTER_PLASMA", UnlockableKind.WeaponVariant, "Plasma Blue", "Free at Lv 5 MAX or 400 G", WeaponType.BasicBlaster, Hex(0x62D8E8), Color.white, 400, false, reqWpnLv: 4),
                MakeCosmetic("WVAR_SPREAD_SOLAR", UnlockableKind.WeaponVariant, "Solar Gold", "Free at Lv 5 MAX or 400 G", WeaponType.SpreadGun, Hex(0xFFC857), Hex(0xFFA229), 400, false, reqWpnLv: 4),
                MakeCosmetic("WVAR_BURST_VIOLET", UnlockableKind.WeaponVariant, "Abyss Violet", "Free at Lv 5 MAX or 400 G", WeaponType.BurstCannon, Hex(0xC28CFF), Color.white, 400, false, reqWpnLv: 4),
                MakeCosmetic("WVAR_RICOCHET_EMERALD", UnlockableKind.WeaponVariant, "Emerald Arc", "Free at Lv 5 MAX or 400 G", WeaponType.RicochetGun, Hex(0x62F0A8), Color.white, 400, false, reqWpnLv: 4),
                MakeCosmetic("WVAR_LASER_GOLD", UnlockableKind.WeaponVariant, "Prismatic Gold", "Free at Lv 5 MAX or 400 G", WeaponType.Laser, Hex(0xFFC857), Color.white, 400, false, reqWpnLv: 4),
            };
        }

        private static UnlockableConfig MakeCosmetic(
            string id, UnlockableKind kind, string name, string hint, WeaponType targetWeapon,
            Color primary, Color secondary, int cost, bool defaultUnlocked,
            int reqDepth = 0, int reqStomps = 0, int reqCombo = 0, int reqCoins = 0, int reqWpnLv = 0)
        {
            var u = LoadOrCreate<UnlockableConfig>($"Assets/Data/Unlockables/{id}.asset");
            u.id = id;
            u.kind = kind;
            u.displayName = name;
            u.milestoneHint = hint;
            u.targetWeapon = targetWeapon;
            u.primaryTint = primary;
            u.secondaryTint = secondary;
            u.coinCost = cost;
            u.unlockedByDefault = defaultUnlocked;
            u.requiredDepth = reqDepth;
            u.requiredLifetimeStomps = reqStomps;
            u.requiredPeakStompCombo = reqCombo;
            u.requiredLifetimeCoins = reqCoins;
            u.requiredWeaponUpgradeLevel = reqWpnLv;
            return u;
        }

        private static StartingPerkConfig[] CreateStartingPerks()
        {
            return new[]
            {
                MakePerk("PERK_NONE", "No Perk", "Classic pure descent", "Always available", StartingPerkEffectType.None, 0, true),
                MakePerk("PERK_AEGIS_BUBBLE", "Aegis Bubble", "Start run with 1 Shield", "Reach 250 m", StartingPerkEffectType.AegisBubble, 120, false, reqDepth: 250),
                MakePerk("PERK_OVERCLOCK", "Overclock Core", "Start with WeaponMod +1", "Unlock 2 weapons", StartingPerkEffectType.OverclockedCore, 220, false, reqWpns: 2),
                MakePerk("PERK_BOUNTY", "Bounty Hunter", "+1 extra coin on Stomp kills", "25 lifetime stomps", StartingPerkEffectType.BountyHunter, 260, false, reqStomps: 25),
                MakePerk("PERK_ADRENALINE", "Adrenaline Drop", "Start with 10s Fire-Rate Boost", "Defeat 200 enemies", StartingPerkEffectType.AdrenalineDrop, 320, false, reqEnemies: 200),
                MakePerk("PERK_SECOND_WIND", "Second Wind", "Survive 1 lethal hit at 1 HP", "Reach 1,500 m", StartingPerkEffectType.SecondWind, 450, false, reqDepth: 1500),
            };
        }

        private static StartingPerkConfig MakePerk(
            string id, string name, string desc, string hint, StartingPerkEffectType effect, int cost,
            bool defaultUnlocked, int reqDepth = 0, int reqWpns = 0, int reqEnemies = 0, int reqStomps = 0)
        {
            var p = LoadOrCreate<StartingPerkConfig>($"Assets/Data/Perks/{id}.asset");
            p.id = id;
            p.displayName = name;
            p.description = desc;
            p.milestoneHint = hint;
            p.effectType = effect;
            p.coinCost = cost;
            p.unlockedByDefault = defaultUnlocked;
            p.requiredDepth = reqDepth;
            p.requiredUnlockedWeapons = reqWpns;
            p.requiredLifetimeEnemies = reqEnemies;
            p.requiredLifetimeStomps = reqStomps;
            return p;
        }

        private static Sprite LoadSingleSprite(string path)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sp != null) return sp;
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var obj in all)
                if (obj is Sprite s) return s;
            return null;
        }

        private static Sprite[] LoadSpriteSheet(string path)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            var list = new List<Sprite>();
            foreach (var obj in all)
                if (obj is Sprite s) list.Add(s);
            list.Sort((a, b) =>
            {
                int ia = ParseSuffixIndex(a.name);
                int ib = ParseSuffixIndex(b.name);
                return ia.CompareTo(ib);
            });
            return list.ToArray();
        }

        private static int ParseSuffixIndex(string name)
        {
            int idx = name.LastIndexOf('_');
            if (idx >= 0 && int.TryParse(name.Substring(idx + 1), out int n)) return n;
            return 0;
        }

        private static PlayerAvatarConfig[] CreateAvatars(ArtLibrary art)
        {
            // 0. Default Explorer — reuses authoritative player sprites directly, unlocked from start
            var explorer = LoadOrCreate<PlayerAvatarConfig>("Assets/Data/Avatars/AVATAR_EXPLORER.asset");
            explorer.id = HellFallSaveData.DefaultAvatarId;
            explorer.displayName = "Default Explorer";
            explorer.tagline = "Veteran cavern scout";
            explorer.unlockedByDefault = true;
            explorer.requiredAchievementId = string.Empty;
            explorer.unlockRequirementText = "Unlocked from start";
            explorer.accentColor = Hex(0xEF5967);
            explorer.fallbackTint = Color.white;
            if (art != null)
            {
                explorer.portrait = art.uiPortraitPlayer;
                explorer.idle = art.playerIdle;
                explorer.fall = art.playerFall;
                explorer.move = art.playerMove;
                explorer.shoot = art.playerShoot;
                explorer.stomp = art.playerStomp;
                explorer.damage = art.playerDamage;
                explorer.death = art.playerDeath;
                explorer.landing = art.playerLanding;
            }

            var shadow = MakeAvatar("AVATAR_SHADOW_DIVER", "ShadowDiver", "Shadow Diver", "Silent cavern phantom",
                "DEPTH_500", "Reach 500 m depth", Hex(0x62D8E8), new Color(0.66f, 0.72f, 0.96f, 1f));

            var magma = MakeAvatar("AVATAR_MAGMA_SURVIVOR", "MagmaSurvivor", "Magma Survivor", "Volcanic blast diver",
                "DEPTH_1500", "Reach 1,500 m depth", Hex(0xFFA229), new Color(1.00f, 0.78f, 0.52f, 1f));

            var bone = MakeAvatar("AVATAR_BONE_HUNTER", "BoneHunter", "Bone Hunter", "Horned skull stalker",
                "SLAYER_TOTAL_100", "Defeat 100 enemies", Hex(0xEF5967), new Color(0.95f, 0.88f, 0.82f, 1f));

            var treasure = MakeAvatar("AVATAR_TREASURE_SEEKER", "TreasureSeeker", "Treasure Seeker", "Relic fortune hunter",
                "HOARDER_1000", "Collect 1,000 coins", Hex(0xFFC857), new Color(1.00f, 0.92f, 0.62f, 1f));

            var abyss = MakeAvatar("AVATAR_ABYSS_WALKER", "AbyssWalker", "Abyss Walker", "Void rune mystic",
                "RUNS_25", "Complete 25 runs", Hex(0x82EDE8), new Color(0.84f, 0.76f, 1.00f, 1f));

            var conqueror = MakeAvatar("AVATAR_HELL_CONQUEROR", "HellConqueror", "Hell Conqueror", "Sovereign of the deep",
                "DEPTH_5000", "Reach 5,000 m depth", Hex(0xFFC857), new Color(1.00f, 0.82f, 0.45f, 1f));

            return new[] { explorer, shadow, magma, bone, treasure, abyss, conqueror };
        }

        private static PlayerAvatarConfig MakeAvatar(
            string id, string artKey, string displayName, string tagline,
            string requiredAchievementId, string requirementText, Color accent, Color fallbackTint)
        {
            var av = LoadOrCreate<PlayerAvatarConfig>($"Assets/Data/Avatars/{id}.asset");
            av.id = id;
            av.displayName = displayName;
            av.tagline = tagline;
            av.unlockedByDefault = false;
            av.requiredAchievementId = requiredAchievementId;
            av.unlockRequirementText = requirementText;
            av.accentColor = accent;
            av.fallbackTint = fallbackTint;

            string root = $"Assets/Art/Characters/Avatars/{artKey}/CHR_{artKey}";
            av.portrait = LoadSingleSprite($"Assets/Art/UI/UI_Portrait_{artKey}.png");
            av.idle     = LoadSpriteSheet($"{root}_Idle.png");
            av.fall     = LoadSpriteSheet($"{root}_Fall.png");
            av.move     = LoadSpriteSheet($"{root}_Move.png");
            av.shoot    = LoadSpriteSheet($"{root}_Shoot.png");
            av.stomp    = LoadSpriteSheet($"{root}_Stomp.png");
            av.damage   = LoadSpriteSheet($"{root}_Damage.png");
            av.death    = LoadSpriteSheet($"{root}_Death.png");
            av.landing  = LoadSpriteSheet($"{root}_Landing.png");
            return av;
        }

        private static AchievementConfig[] CreateAchievements()
        {
            return new[]
            {
                MakeAch("DEPTH_100", "FIRST DROP", "Reach 100 m in one run", AchievementStatType.RunDepth, 100, 20, "SKIN_DIVER"),
                MakeAch("DEPTH_500", "MAGMA BREAKER", "Reach 500 m depth", AchievementStatType.RunDepth, 500, 45, "SKIN_VANGUARD", "AVATAR_SHADOW_DIVER"),
                MakeAch("DEPTH_1500", "FROST WALKER", "Reach 1,500 m depth", AchievementStatType.RunDepth, 1500, 85, "SKIN_FROST", "AVATAR_MAGMA_SURVIVOR"),
                MakeAch("DEPTH_3000", "RUIN SEEKER", "Enter Ancient Ruins (3,000 m)", AchievementStatType.RunDepth, 3000, 150, "SKIN_RELIC"),
                MakeAch("DEPTH_5000", "ABYSS LEGEND", "Reach 5,000 m depth", AchievementStatType.RunDepth, 5000, 300, "SKIN_GILDED", "AVATAR_HELL_CONQUEROR"),

                MakeAch("SLAYER_10", "CAVERN HUNTER", "Defeat 10 enemies in one run", AchievementStatType.RunEnemiesDefeated, 10, 25),
                MakeAch("SLAYER_35", "UNSTOPPABLE", "Defeat 35 enemies in one run", AchievementStatType.RunEnemiesDefeated, 35, 75),
                MakeAch("SLAYER_TOTAL_100", "BONE COLLECTOR", "Defeat 100 lifetime enemies", AchievementStatType.LifetimeEnemiesDefeated, 100, 60, "", "AVATAR_BONE_HUNTER"),
                MakeAch("SLAYER_TOTAL_250", "EXTERMINATOR", "Defeat 250 lifetime enemies", AchievementStatType.LifetimeEnemiesDefeated, 250, 100),
                MakeAch("SLAYER_TOTAL_1000", "REAPER OF THE DEEP", "Defeat 1,000 lifetime enemies", AchievementStatType.LifetimeEnemiesDefeated, 1000, 250),

                MakeAch("STOMPER_5", "HEAVY BOOTS", "5 stomp kills in one run", AchievementStatType.RunStompKills, 5, 30),
                MakeAch("STOMP_CHAIN_3", "CHAIN CRUSHER", "Land a STOMP x3 combo", AchievementStatType.PeakStompCombo, 3, 50),
                MakeAch("STOMP_CHAIN_5", "METEOR DIVE", "Land a STOMP x5 combo", AchievementStatType.PeakStompCombo, 5, 120),
                MakeAch("STOMP_TOTAL_100", "BOOT MASTER", "100 lifetime stomp kills", AchievementStatType.LifetimeStompKills, 100, 125),

                MakeAch("HOARDER_500", "GOLD DIGGER", "Collect 500 lifetime coins", AchievementStatType.LifetimeCoinsEarned, 500, 40),
                MakeAch("HOARDER_1000", "GILDED FORTUNE", "Collect 1,000 lifetime coins", AchievementStatType.LifetimeCoinsEarned, 1000, 75, "", "AVATAR_TREASURE_SEEKER"),
                MakeAch("HOARDER_2500", "TREASURE VAULT", "Collect 2,500 lifetime coins", AchievementStatType.LifetimeCoinsEarned, 2500, 120),
                MakeAch("RUNS_25", "VETERAN DIVER", "Complete 25 runs", AchievementStatType.TotalRuns, 25, 100, "", "AVATAR_ABYSS_WALKER"),
                MakeAch("ARSENAL_ALL", "FULL ARSENAL", "Unlock all 5 weapons", AchievementStatType.WeaponsUnlockedCount, 5, 150),
                MakeAch("WEAPON_MAX", "MASTER SMITH", "Upgrade any weapon to Lv 5 MAX", AchievementStatType.MaxedWeaponsCount, 1, 125),
                MakeAch("NO_HIT_300", "UNTOUCHABLE", "Reach 300 m with zero damage", AchievementStatType.RunNoHitDepth, 300, 90),
            };
        }

        private static AchievementConfig MakeAch(
            string id, string title, string desc, AchievementStatType stat, int target, int reward,
            string unlockId = "", string avatarId = "")
        {
            var a = LoadOrCreate<AchievementConfig>($"Assets/Data/Achievements/ACH_{id}.asset");
            a.id = id;
            a.title = title;
            a.description = desc;
            a.statType = stat;
            a.targetValue = target;
            a.coinReward = reward;
            a.rewardUnlockableId = unlockId;
            a.rewardAvatarId = avatarId;
            return a;
        }
    }
}
