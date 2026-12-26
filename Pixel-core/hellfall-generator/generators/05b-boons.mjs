// @ts-check
// In-world boon choice art (16 icons + tintable frame) and the boss recovery platform.
// Icon order matches the C# BoonEffectType enum: ArtLibrary.GetBoonIcon indexes the sheet with it.

import { createSpriteBuf, writeStrip } from '../lib/canvas.mjs';
import { RAMPS, INK } from '../lib/palettes.mjs';

const [, B, , C, L] = RAMPS.CYAN;
const [, D, , R, K] = RAMPS.SCARF_RED;
const [, E, , O, F] = RAMPS.FIRE_ORANGE;
const [, G, , Y, W] = RAMPS.GOLD;
const [, m, S, s, w] = RAMPS.STEEL;
const [, v, , p, q] = RAMPS.SLIME_PURP;
const MAP = { B, C, L, D, R, K, E, O, F, G, Y, W, m, S, s, w, v, p, q, h: RAMPS.HAZARD_RED[3], k: INK };

/** 14x14 matrices, stamped at (1,1) so the outline always fits inside 16x16. */
const ICONS = [
  // 0 Shockwave Boots: boot throwing waves both ways
  ['..............', '....ssss......', '....swsS......', '....sssS......', '....sssS......', '....sssS......', '....ssssss....',
    '....swsssss...', '....SSSSSSS...', '.C..mmmmmmm..C', 'C............C', 'C..C......C..C', '.C..CC..CC..C.', '..C........C..'],
  // 1 Chain Capacitor: lightning bolt between two chain links
  ['CC........LLL.', 'C.C......LLC..', 'CC......LLC...', '.......LLC....', '......LLC.....', '.....LLCCCC...', '....LLLLCC....',
    '...CCCLLC.....', '.....LLC......', '....LLC.......', '...LLC......CC', '..LLC......C.C', '..LC.......CC.', '..C...........'],
  // 2 Vampiric Stomp: fanged heart
  ['..............', '..KRR...RRR...', '.KKRRR.RRRRR..', '.KRRRRRRRRRD..', '.RRRRRRRRRRD..', '.RRRRRRRRRRD..', '.RkkkkkkkkkD..',
    '..kwwkkkwwk...', '...wwRRRww....', '...wRRRDw.....', '.....RDD......', '......D.......', '..............', '..............'],
  // 3 Overheated Core: flame
  ['......O.......', '......OO......', '.....OOO......', '....OOOOO..O..', '....OFFOO.OO..', '.O.OOFFFOOOO..', '.OOOFFFFFOOO..',
    '.OOFFWWFFFOO..', '.OOFWWWWFFOE..', '.EOFWWWWFFOE..', '.EOOFWWFFOEE..', '..EOOFFOOEE...', '...EEOOEEE....', '..............'],
  // 4 Ricochet Shrapnel: orb bouncing off a wall
  ['.........mmmm.', '..L......mSSm.', '...L.....mSSm.', '....C....mSSm.', '.....C...mSSm.', '......C..mSSm.', '.......C.FFSm.',
    '......C..mSSm.', '.....C...mSSm.', '....C....mSSm.', '.CCC.....mSSm.', 'CLLCC....mSSm.', 'CLCCC....mSSm.', '.CCC.....mmmm.'],
  // 5 Glass Greed: cracked red gem
  ['..............', '...KKKKKKK....', '..KKKRRRRRD...', '.KKRRRkRRRRD..', '.RRRRkRRRRDD..', '.RRRRRkRRRDD..', '..RRRkRkRDD...',
    '..RRkRRkDD....', '...RRRkRDD....', '...RRRkDD.....', '....RRDD......', '.....RD.......', '.....D........', '..............'],
  // 6 Crumble Surge: platform splitting apart
  ['..............', '.....FF.......', '.....OF.......', '..OO.OO..OO...', '..............', 'ssssss..ssssss', 'SSSSS..SSSSSSm',
    'SSSSSm..SSSSmm', 'mmmmm..mmmmmm.', '...........m..', '..SS...S......', '..Sm..Sm..SS..', '..........Sm..', '....m.........'],
  // 7 Magnet Overdrive: horseshoe magnet
  ['..............', '...RRRRRRR....', '..RKKRRRRRD...', '.RKKRRRRRRRD..', '.RKRD...DRRD..', '.RRR.....RRD..', '.RRR.....RRD..',
    '.RRR.....RRD..', '.RRR.....RRD..', '.www.....wws..', '.wws.....wss..', '..............', '.Y.Y..Y..Y.Y..', '..............'],
  // 8 Executioner: battle axe
  ['..............', '.ww....G......', 'wwsS...GG.....', 'wssSSSSGG.....', 'wssssssGG.....', 'wsssssSGG.....', 'wssSSS.GG.....',
    'SSS....GG.....', '.S.....GG.....', '.......GG.....', '.......GG.....', '.......GG.R...', '.......GGRR...', '.......G..R...'],
  // 9 Air Dancer: wing
  ['..............', '..........LL..', '........LLLL..', '......LLLLLC..', '....LLLLLLCC..', '..LLLLLLLCC...', '.LLLLLLLLC....',
    '.CLLLLLLCC....', '..CCLLLLC.....', '...CLLLCC.....', '....CCCC......', '..B..CC..B....', '.B..B...B.....', '..............'],
  // 10 Kinetic Shield
  ['..............', '.CCCCCCCCCC...', '.CLLLLCBBBB...', '.CLLLLCBBBB...', '.CLLLLCBBBB...', '.CLLLLCBBBB...', '.CCCCCCCCCC...',
    '.CBBBBCLLLB...', '.CBBBBCLLLB...', '..CBBBCLLB....', '..CCBBCLLB....', '...CCBCLB.....', '.....CCB......', '......C.......'],
  // 11 Twin Echo: two shots falling side by side
  ['..............', '..G......G....', '..G......G....', '..GY.....GY...', '..YY.....YY...', '..YY.....YY...', '.YYYY...YYYY..',
    '.YWWY...YWWY..', '.YWWY...YWWY..', '.YWWY...YWWY..', '.YYYY...YYYY..', '..YY.....YY...', '..............', '..............'],
  // 12 Golden Touch: coin stack
  ['..........W...', '.........WWW..', '..W.......W...', '..............', '...YYYYYY.....', '..YWWWWYYG....', '..YYYYYYGG....',
    '...GGGGGG.....', '..YYYYYYYY....', '.YWWWWWYYYG...', '.YYYYYYYYGG...', '..GGGGGGGG....', '..............', '..............'],
  // 13 Heavy Slam: weight crashing down
  ['.....ss.......', '....s..s......', '....s..s......', '...SSSSSS.....', '..swwsssSS....', '..swsssssS....', '.sssssssssS...',
    '.ssssssssSS...', '.SSSSSSSSSm...', '.mmmmmmmmmm...', '..............', 'O..OOOOOO..O..', '.O.........O..', '..............'],
  // 14 Rapid Recovery: stopwatch
  ['.....sss......', '......s...s...', '....CCCCC.....', '..CCwwwwwCC...', '..CwwwkwwwC...', '.CwwwwkwwwwC..', '.CwwwwkwwwwC..',
    '.CwwwwkkkwwC..', '.CwwwwwwwwwC..', '..CwwwwwwwC...', '..CCwwwwwCC...', '....CCCCC.....', '..............', '..............'],
  // 15 Phase Pierce: arrow driven through a plate
  ['.....pp.......', '.....qp.......', '.....qp.......', '.....qp.......', '.....qp.......', 'ssss.qp.ssss..', 'SSSS.qp.SSSS..',
    'mmmm.qp.mmmm..', '.....qp.......', '.pp..qp..pp...', '.pqp.qp.pqv...', '..pqpqppqv....', '....pqpv......', '.....pv.......'],
];

/** @param {any[]} manifest */
export function generateBoonsAndRecovery(manifest) {
  const icons = ICONS.map((rows, i) => {
    if (rows.length !== 14 || rows.some((r) => r.length !== 14)) throw new Error(`Boon icon ${i} must be 14x14`);
    const b = createSpriteBuf(16, 16);
    b.matrix(rows, MAP, 1, 1);
    b.outline(INK);
    return b;
  });
  writeStrip(manifest, {
    id: 'PKP_Boon_Icons', relPath: 'Pickups/PKP_Boon_Icons.png', category: 'Pickup',
    notes: 'Descent Boon icons, one 16x16 frame per BoonEffectType in enum order (world pickups + HUD strip)',
  }, icons);

  // Greyscale diamond frame, tinted at runtime with the boon accent. Dark core keeps icons readable on any biome.
  const frames = [];
  for (let f = 0; f < 4; f++) {
    const b = createSpriteBuf(26, 26);
    for (let y = 0; y < 26; y++) {
      for (let x = 0; x < 26; x++) {
        const dx = Math.abs(x - 12.5), dy = Math.abs(y - 12.5);
        const d = Math.max(dx, dy, (dx + dy) * 0.72);
        if (d <= 9.6) b.px(x, y, 0x1A1C30);
        else if (d <= 10.6) b.px(x, y, 0x8A8AA0);
        else if (d <= 11.8) b.px(x, y, 0xFFFFFF);
      }
    }
    // A bright glint travels round the frame
    const spots = [[12, 1], [23, 12], [12, 23], [1, 12]];
    const [sx, sy] = spots[f];
    b.rect(sx - 1, sy, 4, 1, 0xFFFFFF);
    b.rect(sx, sy - 1, 1, 4, 0xFFFFFF);
    b.outline(INK);
    frames.push(b);
  }
  writeStrip(manifest, {
    id: 'PKP_Boon_Frame', relPath: 'Pickups/PKP_Boon_Frame.png', category: 'Pickup',
    notes: 'Tintable boon choice frame with travelling glint (4f, 26x26)',
  }, frames);

  // Recovery platform: gold-trimmed metal deck, climbing cyan chevrons and thruster flames
  const pads = [];
  for (let f = 0; f < 4; f++) {
    const b = createSpriteBuf(48, 20);
    b.rect(2, 2, 44, 2, RAMPS.GOLD[3]);
    b.rect(2, 2, 44, 1, RAMPS.GOLD[4]);
    b.rect(3, 4, 42, 6, RAMPS.DARK_METAL[2]);
    b.rect(3, 9, 42, 1, RAMPS.DARK_METAL[1]);
    b.rect(5, 10, 38, 2, RAMPS.DARK_METAL[1]);
    for (let c = 0; c < 5; c++) {
      const cx = 8 + c * 8;
      const lit = (c + f) % 2 === 0;
      const col = lit ? RAMPS.CYAN[4] : RAMPS.CYAN[2];
      b.px(cx, 5, col); b.px(cx - 1, 6, col); b.px(cx + 1, 6, col);
      b.px(cx - 2, 7, col); b.px(cx + 2, 7, col);
    }
    for (const tx of [10, 34]) {
      const len = [4, 6, 5, 7][(f + (tx > 20 ? 2 : 0)) % 4];
      b.rect(tx, 12, 4, len, RAMPS.CYAN[3]);
      b.rect(tx + 1, 12, 2, Math.max(1, len - 2), RAMPS.CYAN[4]);
    }
    b.outline(INK);
    pads.push(b);
  }
  writeStrip(manifest, {
    id: 'HAZ_BossRecoveryPlatform', relPath: 'Hazards/HAZ_BossRecoveryPlatform.png', category: 'Hazard',
    notes: 'Boss recovery platform: thruster deck that carries the player back above the boss (4f, 48x20)',
  }, pads);
}
