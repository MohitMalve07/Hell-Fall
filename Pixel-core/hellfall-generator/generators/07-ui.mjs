// @ts-check
// Batch 07: Complete Retro Arcade UI / HUD / Menu / Mobile Touch Asset Library.
// Built on Pixel-Core's createUiBuffer + font.js + PixelBuf!
// Art Bible §10 & §11 semantic colors:
//   Standard text: pale lavender (#F0E9FF), Rewards: gold (#FFC857), Damage: red (#FF465F),
//   Active abilities: cyan (#62D8E8), Disabled: muted slate.

import { createUiBuffer } from '../../.agents/skills/pixelcore/assets/engine/ui/uimock.js';
import { draw as drawBitmapText, measure as measureBitmapText, scaleFont, FONT_BOLD, FONT_TINY } from '../../.agents/skills/pixelcore/assets/engine/ui/font.js';
import { createSpriteBuf, writeAsset, writeStrip, INK, RAMPS } from '../lib/canvas.mjs';
import { ART_BIBLE_HEX, PURE_WHITE } from '../lib/palettes.mjs';

function makePanel(w, h, borderOuter, borderInner, fill, cornerAccent) {
  const ui = createUiBuffer(w, h);
  ui.clear(0, 0);
  // Outer bevel frame (clean 8px corners for Unity 9-slice!)
  ui.rect(1, 0, w - 2, h, INK, 1);
  ui.rect(0, 1, w, h - 2, INK, 1);
  ui.rect(1, 1, w - 2, h - 2, borderOuter, 1);
  ui.rect(2, 2, w - 4, h - 4, borderInner, 1);
  ui.rect(3, 3, w - 6, h - 6, fill, 1);
  // Subtle inner top highlight + bottom shadow
  ui.rect(3, 3, w - 6, 1, borderInner, 0.45);
  ui.rect(3, h - 4, w - 6, 1, INK, 0.5);
  // Retro arcade corner rivets
  for (const [cx, cy] of [[2, 2], [w - 3, 2], [2, h - 3], [w - 3, h - 3]]) {
    ui.px(cx, cy, cornerAccent, 1);
  }
  return { width: w, height: h, data: new Uint8Array(ui.data) };
}

function makeButtonStates(w, h, ramp, disabledRamp, accent) {
  const states = [0, 1, 2].map((st) => {
    const ui = createUiBuffer(w, h);
    ui.clear(0, 0);
    const r = st === 2 ? disabledRamp : ramp;
    const pressY = st === 1 ? 2 : 0;
    const bodyH = h - 2 - pressY;
    // Drop shadow lip (absent when pressed)
    if (st !== 1) {
      ui.rect(1, h - 3, w - 2, 3, INK, 1);
      ui.rect(2, h - 3, w - 4, 2, r[0], 1);
    }
    // Main button shell
    ui.rect(1, pressY, w - 2, bodyH, INK, 1);
    ui.rect(0, pressY + 1, w, bodyH - 2, INK, 1);
    ui.rect(1, pressY + 1, w - 2, bodyH - 2, r[2], 1);
    // Crisp top bevel highlight
    ui.rect(2, pressY + 1, w - 4, 2, st === 2 ? r[3] : r[4], 1);
    // Lower bevel shade
    ui.rect(2, pressY + bodyH - 3, w - 4, 2, r[1], 1);
    // Decorative side pips
    if (st !== 2) {
      ui.px(3, pressY + Math.floor(bodyH / 2), accent, 1);
      ui.px(w - 4, pressY + Math.floor(bodyH / 2), accent, 1);
    }
    return { width: w, height: h, data: new Uint8Array(ui.data) };
  });
  return states;
}

function drawIcon(w, h, mat, map, ox = 0, oy = 0, outline = true) {
  const s = createSpriteBuf(w, h);
  s.matrix(mat, map, ox, oy);
  if (outline) s.outline(INK);
  return s.toImage();
}

/** Draw prominent retro arcade pixel-art HELL FALL title logo (144x48) */
function buildHellFallLogo() {
  const W = 144, H = 48;
  const s = createSpriteBuf(W, H);
  const FO = RAMPS.FIRE_ORANGE;
  const HR = RAMPS.HAZARD_RED;
  const GD = RAMPS.GOLD;
  const CY = RAMPS.CYAN;
  const ST = RAMPS.STEEL;
  const DM = RAMPS.DARK_METAL;

  // Dark carved cavern stone emblem backing plate behind title
  s.rect(10, 6, 124, 36, DM[0]);
  s.rect(12, 8, 120, 32, ART_BIBLE_HEX.DARK_BLUE);
  s.hline(12, 131, 8, ST[2]);
  s.hline(12, 131, 39, DM[1]);
  // Corner glowing crimson & cyan rune studs
  for (const [cx, cy] of [[13, 9], [129, 9], [13, 37], [129, 37]]) {
    s.rect(cx, cy, 2, 2, CY[3]);
    s.px(cx, cy, CY[4]);
  }
  // Decorative side descent arrows
  for (const ax of [6, 134]) {
    s.rect(ax + 1, 14, 2, 14, HR[2]);
    s.pb.poly([[ax, 27], [ax + 4, 27], [ax + 2, 34]], HR[3]);
    s.px(ax + 1, 15, HR[4]);
  }

  // Render crisp chunky 2x-scaled pixel-art letters using Pixel-Core scaleFont(FONT_BOLD, 2), measured & centered!
  const uiTop = createUiBuffer(W, H);
  uiTop.clear(0, 0);
  const titleFont = scaleFont(FONT_BOLD, 2);
  const titleStr = 'HELL FALL';
  const titleW = measureBitmapText(titleStr, titleFont);
  const titleX = Math.round((W - titleW) / 2);
  const titleY = 12;
  drawBitmapText(uiTop, titleStr, titleX, titleY, { font: titleFont, color: 0xFFFFFF });

  // Apply fiery magma-gold vertical gradient + 3D extruded bevel shadow + dark ink outline onto PixelBuf!
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const a = uiTop.data[(y * W + x) * 4 + 3];
      if (a === 0) continue;
      // 3D deep drop bevel (offset down-right by 2..3px)
      s.px(x + 2, y + 3, INK);
      s.px(x + 1, y + 2, HR[0]);
      s.px(x, y + 2, HR[1]);
    }
  }
  // Crisp ink border around letters
  for (let y = 1; y < H - 1; y++) {
    for (let x = 1; x < W - 1; x++) {
      if (uiTop.data[(y * W + x) * 4 + 3] > 0) continue;
      const near =
        uiTop.data[((y - 1) * W + x) * 4 + 3] > 0 ||
        uiTop.data[((y + 1) * W + x) * 4 + 3] > 0 ||
        uiTop.data[(y * W + (x - 1)) * 4 + 3] > 0 ||
        uiTop.data[(y * W + (x + 1)) * 4 + 3] > 0;
      if (near) s.px(x, y, INK);
    }
  }
  // Lit letter faces: warm pale gold top -> bright gold -> blazing orange -> hazard red base!
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      if (uiTop.data[(y * W + x) * 4 + 3] === 0) continue;
      const ly = y - titleY;
      let col;
      if (ly <= 1) col = PURE_WHITE;
      else if (ly <= 3) col = GD[4];
      else if (ly <= 6) col = GD[3];
      else if (ly <= 9) col = FO[3];
      else if (ly <= 11) col = FO[2];
      else col = HR[3];
      s.px(x, y, col);
    }
  }

  // Subtle glowing horizontal divider + crisp centered subtitle using Pixel-Core FONT_TINY
  s.hline(24, 119, 30, HR[3]);
  s.hline(36, 107, 30, GD[3]);
  s.hline(56, 87, 30, PURE_WHITE);

  const uiSub = createUiBuffer(W, H);
  uiSub.clear(0, 0);
  const subStr = 'ENDLESS DESCENT';
  const subW = measureBitmapText(subStr, FONT_TINY);
  const subX = Math.round((W - subW) / 2);
  drawBitmapText(uiSub, subStr, subX, 33, { font: FONT_TINY, color: ART_BIBLE_HEX.UI_LIGHT });
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      if (uiSub.data[(y * W + x) * 4 + 3] > 0) {
        s.px(x, y + 1, INK);
        s.px(x, y, CY[4]);
      }
    }
  }

  // Rising ember sparkles around logo border
  for (const [ex, ey, c] of [[20, 4, FO[3]], [44, 3, GD[4]], [102, 4, HR[3]], [124, 5, CY[4]], [72, 2, PURE_WHITE]]) {
    s.px(ex, ey, c);
  }
  s.outline(INK);
  return s.toImage();
}

export function generateUI(manifest) {
  const dir = 'UI';
  const LV = RAMPS.UI_LAVENDER;
  const GD = RAMPS.GOLD;
  const HR = RAMPS.HAZARD_RED;
  const CY = RAMPS.CYAN;
  const ST = RAMPS.STEEL;
  const DM = RAMPS.DARK_METAL;

  // ---- 1. Health Hearts (12x12) ----
  const heartMat = [
    '..11..11..',
    '.13211221.',
    '134322221.',
    '133222211.',
    '122222211.',
    '.1222211..',
    '..12211...',
    '...111....',
    '....1.....',
  ];
  writeAsset(manifest, {
    id: 'UI_Health_Full', relPath: `${dir}/UI_Health_Full.png`, category: 'UI',
    notes: 'Full health heart HUD icon (Art Bible §15; 12x12)',
  }, drawIcon(12, 12, heartMat, { '1': HR[1], '2': HR[2], '3': HR[3], '4': PURE_WHITE }, 1, 2));

  writeAsset(manifest, {
    id: 'UI_Health_Empty', relPath: `${dir}/UI_Health_Empty.png`, category: 'UI',
    notes: 'Depleted health heart HUD icon (12x12)',
  }, drawIcon(12, 12, heartMat, { '1': DM[1], '2': DM[0], '3': DM[2], '4': DM[2] }, 1, 2));

  // ---- 2. Core HUD & Menu Icons (10x10 / 12x12) ----
  writeAsset(manifest, {
    id: 'UI_Icon_Coin', relPath: `${dir}/UI_Icon_Coin.png`, category: 'UI',
    notes: 'HUD coin counter icon (10x10)',
  }, drawIcon(10, 10, [
    '..2332..',
    '.243321.',
    '2431121.',
    '2331121.',
    '2331121.',
    '2321121.',
    '.122211.',
    '..1111..',
  ], { '1': GD[1], '2': GD[2], '3': GD[3], '4': PURE_WHITE }, 1, 1));

  writeAsset(manifest, {
    id: 'UI_Icon_Depth', relPath: `${dir}/UI_Icon_Depth.png`, category: 'UI',
    notes: 'HUD downward depth meter arrow icon (10x10)',
  }, drawIcon(10, 10, [
    '...23...',
    '...23...',
    '...23...',
    '.223422.',
    '..2332..',
    '...23...',
    '....2...',
    '.111111.',
  ], { '1': LV[3], '2': CY[2], '3': CY[3], '4': PURE_WHITE }, 1, 1));

  writeAsset(manifest, {
    id: 'UI_Icon_Skull', relPath: `${dir}/UI_Icon_Skull.png`, category: 'UI',
    notes: 'Game Over enemies defeated skull icon (10x10)',
  }, drawIcon(10, 10, [
    '..2332..',
    '.233332.',
    '2333332.',
    '2313312.',
    '2313312.',
    '.232232.',
    '..2121..',
    '..2222..',
  ], { '1': HR[3], '2': LV[3], '3': LV[4] }, 1, 1));

  writeAsset(manifest, {
    id: 'UI_Icon_Trophy', relPath: `${dir}/UI_Icon_Trophy.png`, category: 'UI',
    notes: 'Best depth / achievement trophy icon (10x10)',
  }, drawIcon(10, 10, [
    '.234432.',
    '21333312',
    '21233212',
    '.223322.',
    '...22...',
    '...22...',
    '..2332..',
    '.122221.',
  ], { '1': GD[1], '2': GD[2], '3': GD[3], '4': PURE_WHITE }, 1, 1));

  writeAsset(manifest, {
    id: 'UI_Icon_Pause', relPath: `${dir}/UI_Icon_Pause.png`, category: 'UI',
    notes: 'HUD pause icon (12x12)',
  }, drawIcon(12, 12, [
    '.33...33.',
    '.32...32.',
    '.32...32.',
    '.32...32.',
    '.32...32.',
    '.32...32.',
    '.32...32.',
    '.21...21.',
  ], { '1': LV[2], '2': LV[3], '3': LV[4] }, 1, 2));

  writeAsset(manifest, {
    id: 'UI_Icon_Play', relPath: `${dir}/UI_Icon_Play.png`, category: 'UI',
    notes: 'Play / resume triangle icon (12x12)',
  }, drawIcon(12, 12, [
    '.32......',
    '.332.....',
    '.3332....',
    '.34332...',
    '.34332...',
    '.3332....',
    '.332.....',
    '.22......',
  ], { '2': CY[2], '3': CY[3], '4': PURE_WHITE }, 2, 2));

  writeAsset(manifest, {
    id: 'UI_Icon_Retry', relPath: `${dir}/UI_Icon_Retry.png`, category: 'UI',
    notes: 'Game Over retry loop arrow icon (12x12)',
  }, drawIcon(12, 12, [
    '...3332..',
    '..332232.',
    '.33...333',
    '.32...232',
    '.32......',
    '.33...22.',
    '..33223..',
    '...233...',
  ], { '2': GD[2], '3': GD[3] }, 1, 2));

  writeAsset(manifest, {
    id: 'UI_Icon_Settings', relPath: `${dir}/UI_Icon_Settings.png`, category: 'UI',
    notes: 'Main Menu settings gear icon (12x12)',
  }, drawIcon(12, 12, [
    '...33...',
    '.2.33.2.',
    '.233332.',
    '333..333',
    '333..333',
    '.233332.',
    '.2.22.2.',
    '...22...',
  ], { '2': LV[2], '3': LV[4] }, 2, 2));

  writeAsset(manifest, {
    id: 'UI_Icon_Upgrade', relPath: `${dir}/UI_Icon_Upgrade.png`, category: 'UI',
    notes: 'Upgrades menu upward anvil/arrow icon (12x12)',
  }, drawIcon(12, 12, [
    '...44...',
    '..3443..',
    '.334433.',
    '22333322',
    '..2332..',
    '..2332..',
    '..2222..',
    '.111111.',
  ], { '1': GD[1], '2': GD[2], '3': GD[3], '4': PURE_WHITE }, 2, 2));

  writeAsset(manifest, {
    id: 'UI_Icon_Lock', relPath: `${dir}/UI_Icon_Lock.png`, category: 'UI',
    notes: 'Locked weapon/character badge icon (10x10)',
  }, drawIcon(10, 10, [
    '..2332..',
    '.22..22.',
    '.2....2.',
    '22333322',
    '23311332',
    '23311332',
    '22211222',
    '11111111',
  ], { '1': DM[1], '2': ST[2], '3': ST[3] }, 1, 1));

  // ---- 3. Stomp Cooldown HUD & Weapon Slot ----
  const stompReady = createSpriteBuf(20, 20);
  stompReady.rect(1, 1, 18, 18, ART_BIBLE_HEX.DARK_BLUE);
  stompReady.hline(2, 17, 1, CY[3]); stompReady.hline(2, 17, 18, CY[2]);
  stompReady.vline(1, 2, 17, CY[3]); stompReady.vline(18, 2, 17, CY[2]);
  // Crisp diving boot + downward shock arrow inside cyan frame
  stompReady.rect(7, 4, 6, 6, CY[3]);
  stompReady.rect(6, 9, 8, 3, CY[4]);
  stompReady.px(8, 5, PURE_WHITE);
  stompReady.pb.poly([[5, 13], [15, 13], [10, 17]], PURE_WHITE);
  stompReady.outline(INK);
  writeAsset(manifest, {
    id: 'UI_Stomp_Ready', relPath: `${dir}/UI_Stomp_Ready.png`, category: 'UI',
    notes: 'HUD Stomp ability ready indicator in active cyan (20x20)',
  }, stompReady.toImage());

  const stompCd = createSpriteBuf(20, 20);
  stompCd.rect(1, 1, 18, 18, DM[0]);
  stompCd.hline(2, 17, 1, DM[2]); stompCd.hline(2, 17, 18, DM[1]);
  stompCd.vline(1, 2, 17, DM[2]); stompCd.vline(18, 2, 17, DM[1]);
  stompCd.rect(7, 4, 6, 6, DM[2]);
  stompCd.rect(6, 9, 8, 3, DM[3]);
  stompCd.pb.poly([[5, 13], [15, 13], [10, 17]], DM[3]);
  stompCd.outline(INK);
  writeAsset(manifest, {
    id: 'UI_Stomp_Cooldown', relPath: `${dir}/UI_Stomp_Cooldown.png`, category: 'UI',
    notes: 'HUD Stomp ability muted cooldown state (20x20)',
  }, stompCd.toImage());

  const stompFill = createSpriteBuf(20, 4);
  stompFill.rect(0, 0, 20, 4, CY[3]);
  stompFill.hline(0, 19, 0, CY[4]);
  stompFill.hline(0, 19, 3, CY[1]);
  writeAsset(manifest, {
    id: 'UI_Stomp_FillBar', relPath: `${dir}/UI_Stomp_FillBar.png`, category: 'UI',
    opaque: true, notes: 'Stomp cooldown fill strip (20x4)',
  }, stompFill.toImage());

  writeAsset(manifest, {
    id: 'UI_Weapon_Slot', relPath: `${dir}/UI_Weapon_Slot.png`, category: 'UI',
    notes: 'HUD current weapon framed slot (24x24, fits 16x16 weapon icons)',
  }, makePanel(24, 24, ST[2], LV[2], ART_BIBLE_HEX.DEEP_BG, CY[3]));

  // ---- 4. Mobile Touch Controls (GDD §4: Mobile-first!) ----
  const drawTouchArrow = (right) => {
    const s = createSpriteBuf(24, 24);
    s.disc(12, 12, 10.5, ART_BIBLE_HEX.DARK_BLUE, 190);
    // Outer ring
    for (let y = 0; y < 24; y++) for (let x = 0; x < 24; x++) {
      const d = Math.hypot(x + 0.5 - 12, y + 0.5 - 12);
      if (d <= 11 && d >= 9.5) s.px(x, y, LV[3], 220);
    }
    const pts = right ? [[9, 6], [17, 12], [9, 18]] : [[15, 6], [7, 12], [15, 18]];
    s.pb.poly(pts, LV[4]);
    return s.toImage();
  };
  writeAsset(manifest, {
    id: 'UI_Touch_Left', relPath: `${dir}/UI_Touch_Left.png`, category: 'UI',
    allowSoftAlpha: true, notes: 'Mobile touch left-move button (24x24)',
  }, drawTouchArrow(false));
  writeAsset(manifest, {
    id: 'UI_Touch_Right', relPath: `${dir}/UI_Touch_Right.png`, category: 'UI',
    allowSoftAlpha: true, notes: 'Mobile touch right-move button (24x24)',
  }, drawTouchArrow(true));

  // Mobile Dedicated Stomp Action Button (32x32 x 2f: normal & pressed)
  const touchStomp = [0, 1].map((pressed) => {
    const s = createSpriteBuf(32, 32);
    const dy = pressed ? 1 : 0;
    s.disc(16, 16, 14.5, pressed ? CY[1] : ART_BIBLE_HEX.DARK_BLUE, 220);
    for (let y = 0; y < 32; y++) for (let x = 0; x < 32; x++) {
      const d = Math.hypot(x + 0.5 - 16, y + 0.5 - 16);
      if (d <= 15 && d >= 13) s.px(x, y, pressed ? PURE_WHITE : CY[3], 245);
    }
    // Bold downward impact emblem
    s.rect(12, 7 + dy, 8, 7, CY[3]);
    s.rect(11, 13 + dy, 10, 3, CY[4]);
    s.pb.poly([[8, 17 + dy], [24, 17 + dy], [16, 25 + dy]], PURE_WHITE);
    return s;
  });
  writeStrip(manifest, {
    id: 'UI_Touch_Stomp', relPath: `${dir}/UI_Touch_Stomp.png`, category: 'UI',
    allowSoftAlpha: true, notes: 'Mobile dedicated Stomp action button (2f: normal, pressed; 32x32)',
  }, touchStomp);

  // ---- 5. 9-Slice Retro Panels, Buttons & Progress Bars ----
  writeAsset(manifest, {
    id: 'UI_Panel_Dark', relPath: `${dir}/UI_Panel_Dark.png`, category: 'UI',
    notes: '9-slice dark retro arcade window frame for menus & Game Over (24x24, 8px border)',
  }, makePanel(24, 24, ST[2], LV[2], ART_BIBLE_HEX.DEEP_BG, GD[3]));

  writeAsset(manifest, {
    id: 'UI_Panel_Highlight', relPath: `${dir}/UI_Panel_Highlight.png`, category: 'UI',
    notes: '9-slice cyan-highlighted panel for selected upgrades/weapons (24x24, 8px border)',
  }, makePanel(24, 24, CY[2], CY[3], ART_BIBLE_HEX.DARK_BLUE, PURE_WHITE));

  writeStrip(manifest, {
    id: 'UI_Button_Primary', relPath: `${dir}/UI_Button_Primary.png`, category: 'UI',
    notes: 'Primary action arcade button (Play/Retry) in 3 states: normal, pressed, disabled (3f, 64x20)',
  }, makeButtonStates(64, 20, RAMPS.SCARF_RED, DM, GD[3]));

  writeStrip(manifest, {
    id: 'UI_Button_Secondary', relPath: `${dir}/UI_Button_Secondary.png`, category: 'UI',
    notes: 'Secondary menu arcade button in 3 states: normal, pressed, disabled (3f, 64x20)',
  }, makeButtonStates(64, 20, LV, DM, CY[3]));

  // Progress bar frame & fills
  const barF = createSpriteBuf(48, 8);
  barF.rect(1, 0, 46, 8, INK);
  barF.rect(0, 1, 48, 6, INK);
  barF.rect(1, 1, 46, 6, ST[2]);
  barF.rect(2, 2, 44, 4, ART_BIBLE_HEX.DEEP_BG);
  writeAsset(manifest, {
    id: 'UI_Bar_Frame', relPath: `${dir}/UI_Bar_Frame.png`, category: 'UI',
    notes: 'Retro pixel progress/cooldown bar outer frame (48x8)',
  }, barF.toImage());

  const barCy = createSpriteBuf(44, 4);
  barCy.rect(0, 0, 44, 4, CY[3]); barCy.hline(0, 43, 0, CY[4]); barCy.hline(0, 43, 3, CY[1]);
  writeAsset(manifest, {
    id: 'UI_Bar_Fill_Cyan', relPath: `${dir}/UI_Bar_Fill_Cyan.png`, category: 'UI',
    opaque: true, notes: 'Active ability cyan bar fill (44x4)',
  }, barCy.toImage());

  const barGd = createSpriteBuf(44, 4);
  barGd.rect(0, 0, 44, 4, GD[3]); barGd.hline(0, 43, 0, GD[4]); barGd.hline(0, 43, 3, GD[1]);
  writeAsset(manifest, {
    id: 'UI_Bar_Fill_Gold', relPath: `${dir}/UI_Bar_Fill_Gold.png`, category: 'UI',
    opaque: true, notes: 'Reward/upgrade gold bar fill (44x4)',
  }, barGd.toImage());

  // ---- 6. Prominent Main Menu Pixel-Art Logo (144x48) ----
  writeAsset(manifest, {
    id: 'UI_Logo_HellFall', relPath: `${dir}/UI_Logo_HellFall.png`, category: 'UI',
    notes: 'Main Menu prominent retro arcade pixel-art HELL FALL logo (144x48)',
  }, buildHellFallLogo());
}
