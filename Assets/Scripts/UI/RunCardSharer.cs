using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HellFall
{
    /// <summary>
    /// Generates crisp 540x540 pixel-art Run Summary PNG cards saved locally and optionally
    /// shared through the native Android share sheet (with safe Editor/offline fallback).
    /// </summary>
    public class RunCardSharer : MonoBehaviour
    {
        public static RunCardSharer Instance { get; private set; }

        public const int CardSize = 540;
        public string LastSavedCardPath { get; private set; } = string.Empty;

        private static readonly Color32 ColBg      = new Color32(16, 19, 38, 255);    // #101326
        private static readonly Color32 ColPanel   = new Color32(25, 35, 66, 255);    // #192342
        private static readonly Color32 ColStone   = new Color32(69, 68, 95, 255);    // #45445F
        private static readonly Color32 ColCyan    = new Color32(98, 216, 232, 255);  // #62D8E8
        private static readonly Color32 ColGold    = new Color32(255, 200, 87, 255);  // #FFC857
        private static readonly Color32 ColRed     = new Color32(239, 89, 103, 255);  // #EF5967
        private static readonly Color32 ColEmber   = new Color32(255, 162, 41, 255);  // #FFA229
        private static readonly Color32 ColLight   = new Color32(240, 233, 255, 255); // #F0E9FF
        private static readonly Color32 ColMuted   = new Color32(169, 164, 204, 255); // #A9A4CC

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public string GenerateAndShareCard(RunSummary summary, ArtLibrary art, ProgressionCatalog catalog)
        {
            string path = GenerateRunCardPng(summary, art, catalog);
            if (!string.IsNullOrEmpty(path))
            {
                TryOpenNativeShareSheet(path, $"I descended {summary.FinalDepth} m in HELL FALL!");
            }
            return path;
        }

        public string GenerateRunCardPng(RunSummary summary, ArtLibrary art, ProgressionCatalog catalog, string customOutputPath = null)
        {
            var tex = new Texture2D(CardSize, CardSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };
            var pixels = new Color32[CardSize * CardSize];
            FillRect(pixels, 0, 0, CardSize, CardSize, ColBg);

            // Outer stone border + gold corner rivets
            FillRect(pixels, 10, 10, CardSize - 20, CardSize - 20, ColStone);
            FillRect(pixels, 16, 16, CardSize - 32, CardSize - 32, ColBg);
            FillRect(pixels, 24, 24, CardSize - 48, CardSize - 48, ColPanel);
            FillRect(pixels, 28, 28, CardSize - 56, CardSize - 56, ColBg);

            // Gold corner squares
            FillRect(pixels, 10, 10, 14, 14, ColGold);
            FillRect(pixels, CardSize - 24, 10, 14, 14, ColGold);
            FillRect(pixels, 10, CardSize - 24, 14, 14, ColGold);
            FillRect(pixels, CardSize - 24, CardSize - 24, 14, 14, ColGold);

            // Header bar (Note: Texture2D Y=0 is bottom, so draw top-down helper uses yFromTop)
            DrawTextCentered(pixels, "HELL FALL", 46, 5, ColRed, true);
            string subHeader = summary.Mode == RunMode.Daily
                ? $"DAILY RUN - {(string.IsNullOrEmpty(summary.MutatorTitle) ? "SEEDED" : summary.MutatorTitle)}"
                : "RUN SUMMARY";
            DrawTextCentered(pixels, subHeader, 96, 2, summary.Mode == RunMode.Daily ? ColGold : ColCyan, false);

            // Horizontal divider
            FillRectTop(pixels, 48, 122, CardSize - 96, 4, ColStone);

            // Avatar portrait box on left
            FillRectTop(pixels, 48, 142, 136, 136, ColCyan);
            FillRectTop(pixels, 54, 148, 124, 124, ColPanel);
            var avatar = catalog != null ? catalog.GetAvatar(summary.EquippedAvatarId) : null;
            Sprite portraitSprite = avatar != null ? avatar.GetPortrait(art) : art?.uiPortraitPlayer;
            if (portraitSprite != null)
            {
                BlitSpriteNearest(pixels, portraitSprite, 64, 158, 104, 104);
            }

            // Big Depth stat on right of portrait
            DrawTextLeft(pixels, "DEPTH REACHED", 206, 148, 2, ColMuted);
            DrawTextLeft(pixels, $"{summary.FinalDepth} M", 206, 174, 5, ColLight);
            if (summary.IsNewBest)
            {
                FillRectTop(pixels, 206, 222, 174, 26, ColGold);
                DrawTextLeft(pixels, "NEW RECORD!", 218, 228, 2, ColBg);
            }
            else
            {
                DrawTextLeft(pixels, $"BEST: {summary.BestDepth} M", 206, 228, 2, ColCyan);
            }

            string avatarName = avatar != null ? avatar.displayName.ToUpperInvariant() : "EXPLORER";
            DrawTextLeft(pixels, avatarName, 206, 258, 2, ColGold);

            // Stat grid box
            FillRectTop(pixels, 48, 300, CardSize - 96, 158, ColPanel);
            FillRectTop(pixels, 52, 304, CardSize - 104, 150, new Color32(20, 26, 52, 255));

            string biomeName = summary.DeepestBiome switch
            {
                BiomeType.MagmaDepths => "MAGMA DEPTHS",
                BiomeType.FrozenAbyss => "FROZEN ABYSS",
                BiomeType.AncientRuins => "ANCIENT RUINS",
                _ => "FORGOTTEN CAVERNS"
            };
            string weaponName = summary.EquippedWeapon switch
            {
                WeaponType.SpreadGun => "SPREAD GUN",
                WeaponType.BurstCannon => "BURST CANNON",
                WeaponType.Laser => "LASER",
                WeaponType.RicochetGun => "RICOCHET GUN",
                _ => "BASIC BLASTER"
            };

            DrawTextLeft(pixels, $"BIOME:   {biomeName}", 68, 322, 2, ColCyan);
            DrawTextLeft(pixels, $"WEAPON:  {weaponName}", 68, 354, 2, ColLight);
            DrawTextLeft(pixels, $"ENEMIES: {summary.EnemiesDefeated}  STOMPS: {summary.StompsPerformed}", 68, 386, 2, ColRed);
            DrawTextLeft(pixels, $"GOLD:    {summary.CoinsCollected} (+{summary.BonusRewardCoins})", 68, 418, 2, ColGold);

            // Footer
            string footer = DateTime.UtcNow.ToString("yyyy-MM-dd") + "  -  HELLFALL";
            DrawTextCentered(pixels, footer, 484, 2, ColMuted, false);

            tex.SetPixels32(pixels);
            tex.Apply();

            byte[] pngBytes = tex.EncodeToPNG();
            DestroyImmediate(tex);

            string outPath = string.IsNullOrEmpty(customOutputPath)
                ? Path.Combine(Application.persistentDataPath, "hellfall_run_card.png")
                : customOutputPath;
            try
            {
                string dir = Path.GetDirectoryName(outPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(outPath, pngBytes);
                LastSavedCardPath = outPath;
                return outPath;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RunCardSharer] Failed saving run card PNG: {ex.Message}");
                return string.Empty;
            }
        }

        private static void TryOpenNativeShareSheet(string filePath, string shareText)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                using (var intentObject = new AndroidJavaObject("android.content.Intent"))
                {
                    intentObject.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intentObject.Call<AndroidJavaObject>("setType", "text/plain");
                    intentObject.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_SUBJECT"), "HELL FALL Run Card");
                    intentObject.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), shareText);

                    using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var currentActivity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intentObject, "Share HELL FALL Run"))
                    {
                        currentActivity.Call("startActivity", chooser);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RunCardSharer] Native Android share unavailable: {ex.Message}");
            }
#endif
        }

        private static void BlitSpriteNearest(Color32[] dst, Sprite sprite, int dstX, int dstTopY, int dstW, int dstH)
        {
            if (sprite == null || sprite.texture == null) return;
            Texture2D readable = ExtractReadableTexture(sprite.texture);
            if (readable == null) return;

            try
            {
                Rect r = sprite.textureRect;
                int sx0 = Mathf.Clamp(Mathf.FloorToInt(r.x), 0, readable.width - 1);
                int sy0 = Mathf.Clamp(Mathf.FloorToInt(r.y), 0, readable.height - 1);
                int sw = Mathf.Clamp(Mathf.FloorToInt(r.width), 1, readable.width - sx0);
                int sh = Mathf.Clamp(Mathf.FloorToInt(r.height), 1, readable.height - sy0);

                Color32[] src = readable.GetPixels32();
                int rw = readable.width;

                for (int py = 0; py < dstH; py++)
                {
                    // Flip top-down dstTopY into Unity bottom-up source row
                    int srcY = sy0 + Mathf.Clamp((dstH - 1 - py) * sh / dstH, 0, sh - 1);
                    int outY = CardSize - 1 - (dstTopY + py);
                    if (outY < 0 || outY >= CardSize) continue;

                    for (int px = 0; px < dstW; px++)
                    {
                        int outX = dstX + px;
                        if (outX < 0 || outX >= CardSize) continue;
                        int srcX = sx0 + Mathf.Clamp(px * sw / dstW, 0, sw - 1);
                        Color32 c = src[srcY * rw + srcX];
                        if (c.a > 128) dst[outY * CardSize + outX] = c;
                    }
                }
            }
            finally
            {
                DestroyImmediate(readable);
            }
        }

        private static Texture2D ExtractReadableTexture(Texture2D source)
        {
            if (source == null) return null;
            var prev = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                copy.Apply();
                return copy;
            }
            catch
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void FillRect(Color32[] pixels, int x, int y, int w, int h, Color32 col)
        {
            int x1 = Mathf.Clamp(x + w, 0, CardSize);
            int y1 = Mathf.Clamp(y + h, 0, CardSize);
            int x0 = Mathf.Clamp(x, 0, CardSize);
            int y0 = Mathf.Clamp(y, 0, CardSize);
            for (int py = y0; py < y1; py++)
            {
                int row = py * CardSize;
                for (int px = x0; px < x1; px++) pixels[row + px] = col;
            }
        }

        private static void FillRectTop(Color32[] pixels, int x, int topY, int w, int h, Color32 col)
        {
            FillRect(pixels, x, CardSize - topY - h, w, h, col);
        }

        private static void DrawTextCentered(Color32[] pixels, string text, int topY, int scale, Color32 col, bool shadow)
        {
            if (string.IsNullOrEmpty(text)) return;
            int totalW = text.Length * 6 * scale - scale;
            int startX = (CardSize - totalW) / 2;
            if (shadow) DrawTextLeft(pixels, text, startX + scale, topY + scale, scale, new Color32(10, 12, 24, 255));
            DrawTextLeft(pixels, text, startX, topY, scale, col);
        }

        private static void DrawTextLeft(Color32[] pixels, string text, int startX, int topY, int scale, Color32 col)
        {
            if (string.IsNullOrEmpty(text)) return;
            string upper = text.ToUpperInvariant();
            int cursorX = startX;
            for (int i = 0; i < upper.Length; i++)
            {
                char ch = upper[i];
                if (Glyphs.TryGetValue(ch, out var rows))
                {
                    for (int r = 0; r < 7; r++)
                    {
                        byte bits = rows[r];
                        for (int c = 0; c < 5; c++)
                        {
                            if ((bits & (1 << (4 - c))) != 0)
                                FillRectTop(pixels, cursorX + c * scale, topY + r * scale, scale, scale, col);
                        }
                    }
                }
                cursorX += 6 * scale;
            }
        }

        // Crisp 5x7 arcade bitmap font covering A-Z, 0-9, and punctuation
        private static readonly Dictionary<char, byte[]> Glyphs = new Dictionary<char, byte[]>
        {
            ['A'] = new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            ['B'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
            ['C'] = new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            ['D'] = new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C },
            ['E'] = new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
            ['F'] = new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 },
            ['G'] = new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F },
            ['H'] = new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            ['I'] = new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
            ['J'] = new byte[] { 0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0C },
            ['K'] = new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 },
            ['L'] = new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
            ['M'] = new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 },
            ['N'] = new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
            ['O'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            ['P'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
            ['Q'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D },
            ['R'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
            ['S'] = new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
            ['T'] = new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            ['U'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            ['V'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 },
            ['W'] = new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 },
            ['X'] = new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 },
            ['Y'] = new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 },
            ['Z'] = new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F },
            ['0'] = new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            ['1'] = new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
            ['2'] = new byte[] { 0x0E, 0x11, 0x01, 0x06, 0x08, 0x10, 0x1F },
            ['3'] = new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E },
            ['4'] = new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
            ['5'] = new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
            ['6'] = new byte[] { 0x0E, 0x10, 0x1E, 0x11, 0x11, 0x11, 0x0E },
            ['7'] = new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
            ['8'] = new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
            ['9'] = new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x1C },
            [':'] = new byte[] { 0x00, 0x04, 0x04, 0x00, 0x04, 0x04, 0x00 },
            ['-'] = new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 },
            ['+'] = new byte[] { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 },
            ['!'] = new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 },
            ['('] = new byte[] { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 },
            [')'] = new byte[] { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 },
            ['/'] = new byte[] { 0x01, 0x02, 0x02, 0x04, 0x08, 0x08, 0x10 },
            [','] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x04, 0x04, 0x08 },
            ['.'] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x06, 0x06 },
            [' '] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 },
        };
    }
}
