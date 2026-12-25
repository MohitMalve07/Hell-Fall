// @ts-check
// Live Pixel-Core WebGL2 deferred-lighting verification scene for HELL FALL (180x320 portrait).
// Loads the ACTUAL exported PNGs from /Assets/Art/ and composites all 4 biomes with
// Pixel-Core's WebGL2 deferred lighting (selective illumination: torches, mushrooms, lava, lasers, shots)
// to verify readability at real 180x320 gameplay scale.

import {
  createApp, setFrame, bakeScene, Z, hexToLinear,
} from '../../.agents/skills/pixelcore/assets/engine/pixelcore.js';

const W = 180, H = 320;
setFrame(W, H);

const params = new URLSearchParams(location.search);
const BIOME = params.get('biome') || 'ForgottenCaverns';

const BIOME_CFG = {
  ForgottenCaverns: {
    prefix: 'Cavern', folder: 'ForgottenCaverns',
    ambient: [0.68, 0.72, 0.84], sky: [0.04, 0.05, 0.11],
    sunColor: [0.85, 0.90, 1.0],
    propA: 'ENV_Cavern_Torch.png', propAF: 4, propAColor: 0xFF9B2E,
    propB: 'ENV_Cavern_GlowMushroom.png', propBF: 2, propBColor: 0x62D8E8,
    enemyA: 'ENM_Slime_Idle.png', enemyAF: 2,
    enemyB: 'ENM_Bat_Fly.png', enemyBF: 2,
    enemyC: 'ENM_Drone_Attack.png', enemyCF: 3,
    hazard: 'HAZ_Spikes_Up.png', hazardF: 1,
    depthLabel: '240M',
  },
  MagmaDepths: {
    prefix: 'Magma', folder: 'MagmaDepths',
    ambient: [0.76, 0.62, 0.58], sky: [0.08, 0.03, 0.04],
    sunColor: [1.0, 0.82, 0.65],
    propA: 'ENV_Magma_Brazier.png', propAF: 4, propAColor: 0xFFA229,
    propB: 'ENV_Magma_EmberVent.png', propBF: 3, propBColor: 0xFF4242,
    enemyA: 'ENM_EmberImp_Fly.png', enemyAF: 3,
    enemyB: 'ENM_Spinner_Spin.png', enemyBF: 4,
    enemyC: 'ENM_Hunter_Chase.png', enemyCF: 4,
    hazard: 'HAZ_Laser_Beam.png', hazardF: 3,
    depthLabel: '1420M',
  },
  FrozenAbyss: {
    prefix: 'Frozen', folder: 'FrozenAbyss',
    ambient: [0.66, 0.78, 0.94], sky: [0.03, 0.07, 0.14],
    sunColor: [0.82, 0.95, 1.0],
    propA: 'ENV_Frozen_FrostLantern.png', propAF: 3, propAColor: 0x8FE3FA,
    propB: 'ENV_Frozen_IceCrystal.png', propBF: 2, propBColor: 0xC9F6FF,
    enemyA: 'ENM_Bat_Fly.png', enemyAF: 2,
    enemyB: 'ENM_Spinner_Spin.png', enemyBF: 4,
    enemyC: 'ENM_Drone_Idle.png', enemyCF: 2,
    hazard: 'HAZ_FallingIce.png', hazardF: 3,
    depthLabel: '2680M',
  },
  AncientRuins: {
    prefix: 'Ruins', folder: 'AncientRuins',
    ambient: [0.72, 0.66, 0.80], sky: [0.06, 0.04, 0.10],
    sunColor: [1.0, 0.90, 0.72],
    propA: 'ENV_Ruins_WallTorch.png', propAF: 4, propAColor: 0xFFCC66,
    propB: 'ENV_Ruins_GlyphSlab.png', propBF: 2, propBColor: 0x75BDB8,
    enemyA: 'ENM_ArmoredBug_Move.png', enemyAF: 4,
    enemyB: 'ENM_Drone_Attack.png', enemyBF: 3,
    enemyC: 'ENM_Hunter_Lunge.png', enemyCF: 4,
    hazard: 'HAZ_CrushingWall.png', hazardF: 2,
    depthLabel: '4150M',
  },
};

const cfg = BIOME_CFG[BIOME] || BIOME_CFG.ForgottenCaverns;

/** Load a PNG from /Assets/Art/ into ImageData */
async function loadPng(relPath) {
  const img = new Image();
  img.src = `/Assets/Art/${relPath}`;
  await img.decode();
  const c = document.createElement('canvas');
  c.width = img.width; c.height = img.height;
  const g = c.getContext('2d');
  g.drawImage(img, 0, 0);
  return g.getImageData(0, 0, img.width, img.height);
}

/** Stamp a slice of an ImageData into a PixelBuf with exact alpha masking */
function stampImage(pb, imgData, dx, dy, opts = {}) {
  const { sx = 0, sy = 0, sw = imgData.width, sh = imgData.height, z = Z.SURFACE, emis = 0, occ = 0 } = opts;
  pb.brush({ z, occ, emis, nx: 0, ny: 0, ztest: false });
  for (let y = 0; y < sh; y++) {
    const ty = dy + y;
    if (ty < 0 || ty >= pb.h) continue;
    for (let x = 0; x < sw; x++) {
      const tx = dx + x;
      if (tx < 0 || tx >= pb.w) continue;
      const k = ((sy + y) * imgData.width + (sx + x)) * 4;
      if (imgData.data[k + 3] < 96) continue;
      const col = (imgData.data[k] << 16) | (imgData.data[k + 1] << 8) | imgData.data[k + 2];
      pb.put(tx, ty, col);
    }
  }
}

// Preload all PNGs needed for this biome showcase
const [
  bgFar, bgMid, fgOver,
  platStd, platTheme, platFloat,
  propA, propB,
  playerFall, projBlaster, vfxMuzzle,
  enmA, enmB, enmC, hazImg,
  coinImg, hpFull, hpEmpty, slotImg, wpnIcon, stompRdy, iconCoin, iconDepth, iconPause,
] = await Promise.all([
  loadPng(`Environments/${cfg.folder}/ENV_${cfg.prefix}_BG_Far.png`),
  loadPng(`Environments/${cfg.folder}/ENV_${cfg.prefix}_BG_Mid.png`),
  loadPng(`Environments/${cfg.folder}/ENV_${cfg.prefix}_FG_Overlay.png`),
  loadPng(`Environments/${cfg.folder}/ENV_${cfg.prefix}_Platform_Standard.png`),
  loadPng(`Environments/${cfg.folder}/ENV_${cfg.prefix}_Platform_Themed.png`),
  loadPng(`Environments/${cfg.folder}/ENV_${cfg.prefix}_Platform_Floating.png`),
  loadPng(`Environments/${cfg.folder}/${cfg.propA}`),
  loadPng(`Environments/${cfg.folder}/${cfg.propB}`),
  loadPng('Characters/Player/CHR_Player_Fall.png'),
  loadPng('Weapons/PROJ_BasicBlaster.png'),
  loadPng('VFX/VFX_MuzzleFlash.png'),
  loadPng(`Enemies/${cfg.enemyA}`),
  loadPng(`Enemies/${cfg.enemyB}`),
  loadPng(`Enemies/${cfg.enemyC}`),
  loadPng(`Hazards/${cfg.hazard}`),
  loadPng('Pickups/PKP_Coin.png'),
  loadPng('UI/UI_Health_Full.png'),
  loadPng('UI/UI_Health_Empty.png'),
  loadPng('UI/UI_Weapon_Slot.png'),
  loadPng('Weapons/WPN_Icon_BasicBlaster.png'),
  loadPng('UI/UI_Stomp_Ready.png'),
  loadPng('UI/UI_Icon_Coin.png'),
  loadPng('UI/UI_Icon_Depth.png'),
  loadPng('UI/UI_Icon_Pause.png'),
]);

const scene = (app) => ({
  camera: { x: 0, y: 0 },
  enter() {
    const baked = bakeScene({
      seed: 1,
      view: [W, H],
      size: [W, H],
      layers: [
        { name: 'far', z: 0.88, parallax: 0.25 },
        { name: 'mid', z: 0.72, parallax: 0.55 },
        { name: 'play', z: Z.SURFACE, parallax: 1 },
        { name: 'fore', z: 0.24, parallax: 1 },
      ],
      stages: [
        {
          name: 'compose',
          paint(ctx) {
            // 1. Parallax Far & Mid BGs
            stampImage(ctx.layers.far, bgFar, 0, 0, { z: 0.88 });
            stampImage(ctx.layers.mid, bgMid, 0, 0, { z: 0.72 });

            const P = ctx.layers.play;
            // 2. Modular platforms placed cleanly in descent shaft
            stampImage(P, platTheme, 18, 128, { z: Z.SURFACE, occ: 0 });
            stampImage(P, platStd, 114, 174, { z: Z.SURFACE, occ: 0 });
            stampImage(P, platFloat, 74, 232, { z: Z.SURFACE, occ: 0 });
            stampImage(P, platTheme, 18, 278, { z: Z.SURFACE, occ: 0 });
            stampImage(P, platStd, 114, 278, { z: Z.SURFACE, occ: 0 });

            // 3. Selective-illumination props
            const pAw = Math.round(propA.width / cfg.propAF);
            const pBw = Math.round(propB.width / cfg.propBF);
            stampImage(P, propA, 22, 104, { sw: pAw, sh: propA.height, z: Z.PROP, emis: 120 });
            stampImage(P, propB, 134, 174 - propB.height, { sw: pBw, sh: propB.height, z: Z.PROP, emis: 110 });

            // 4. Hazards
            const hzW = Math.round(hazImg.width / cfg.hazardF);
            const hzFrame = cfg.hazardF > 1 ? 1 : 0;
            if (cfg.hazard === 'HAZ_Laser_Beam.png') {
              for (let lx = 24; lx < 156; lx += 16) {
                stampImage(P, hazImg, lx, 152, { sx: hzW, sw: hzW, sh: hazImg.height, z: Z.ACTOR, emis: 200 });
              }
            } else if (cfg.hazard === 'HAZ_CrushingWall.png') {
              stampImage(P, hazImg, 18, 186, { sx: hzW, sw: hzW, sh: hazImg.height, z: Z.ACTOR, emis: 40 });
            } else if (cfg.hazard === 'HAZ_FallingIce.png') {
              stampImage(P, hazImg, 126, 98, { sx: hzW, sw: hzW, sh: hazImg.height, z: Z.ACTOR, emis: 60 });
            } else {
              stampImage(P, hazImg, 122, 262, { sx: hzFrame * hzW, sw: hzW, sh: hazImg.height, z: Z.ACTOR });
              stampImage(P, hazImg, 138, 262, { sx: hzFrame * hzW, sw: hzW, sh: hazImg.height, z: Z.ACTOR });
            }

            // 5. Player Explorer (Focal Point!) + Downward Blaster Shots + Muzzle Flash
            stampImage(P, playerFall, 78, 72, { sx: 24, sw: 24, sh: 32, z: Z.HERO, emis: 45 });
            stampImage(P, vfxMuzzle, 88, 99, { sw: 12, sh: 12, z: Z.HERO, emis: 220 });
            stampImage(P, projBlaster, 92, 118, { sw: 4, sh: 6, z: Z.HERO, emis: 240 });
            stampImage(P, projBlaster, 92, 144, { sw: 4, sh: 6, z: Z.HERO, emis: 240 });

            // 6. Enemies (Immediate Secondary Focus!)
            const eAw = Math.round(enmA.width / cfg.enemyAF);
            const eBw = Math.round(enmB.width / cfg.enemyBF);
            const eCw = Math.round(enmC.width / cfg.enemyCF);
            stampImage(P, enmA, 32, 128 - enmA.height, { sw: eAw, sh: enmA.height, z: Z.ACTOR, emis: 30 });
            stampImage(P, enmB, 118, 122, { sw: eBw, sh: enmB.height, z: Z.ACTOR, emis: 45 });
            stampImage(P, enmC, 78, 232 - enmC.height - 8, { sx: eCw, sw: eCw, sh: enmC.height, z: Z.ACTOR, emis: 55 });

            // 7. Coins trail
            for (let i = 0; i < 3; i++) {
              stampImage(P, coinImg, 86, 174 + i * 14, { sx: (i % 4) * 8, sw: 8, sh: 8, z: Z.ACTOR, emis: 120 });
            }

            // 8. Foreground edge overlay
            stampImage(ctx.layers.fore, fgOver, 0, 0, { z: 0.24 });

            // 9. Gameplay HUD stamped cleanly at top & bottom corners
            const U = ctx.layers.fore;
            stampImage(U, hpFull, 8, 8, { z: 0.20, emis: 80 });
            stampImage(U, hpFull, 21, 8, { z: 0.20, emis: 80 });
            stampImage(U, hpEmpty, 34, 8, { z: 0.20, emis: 40 });
            stampImage(U, iconCoin, 8, 23, { z: 0.20, emis: 80 });
            stampImage(U, iconDepth, 132, 9, { z: 0.20, emis: 80 });
            stampImage(U, iconPause, 160, 8, { z: 0.20, emis: 60 });
            stampImage(U, slotImg, 8, 288, { z: 0.20, emis: 40 });
            stampImage(U, wpnIcon, 12, 292, { z: 0.19, emis: 80 });
            stampImage(U, stompRdy, 152, 292, { z: 0.20, emis: 90 });
          },
        },
      ],
    });

    app.renderer.setEnvironment({
      palette: null,
      sky: { top: cfg.sky, bottom: cfg.sky },
      ambient: { near: cfg.ambient, far: cfg.ambient.map((v) => v * 0.85) },
      sun: {
        dir: [0.55, 0.83],
        color: cfg.sunColor,
        intensity: 0.32,
        cast: { floor: 0, floorFar: 0 },
        shadowStrength: 0,
        cookie: { contrast: 0, speed: 0 },
      },
      gi: { sky: [0.06, 0.06, 0.08], skyBelow: 0.1, emissiveGain: 1.15 },
      bloom: { threshold: 0.82, intensity: 0.45, radius: 4 },
      frame: null,
      litClamp: 1.15,
    });
    app.setLayers(baked);
  },
  render(r) {
    // Selective illumination via Pixel-Core WebGL2 point lights!
    r.addLight({ x: 30, y: 112, radius: 56, color: hexToLinear(cfg.propAColor), intensity: 1.4 });
    r.addLight({ x: 142, y: 164, radius: 48, color: hexToLinear(cfg.propBColor), intensity: 1.2 });
    r.addLight({ x: 90, y: 92, radius: 46, color: hexToLinear(0x62D8E8), intensity: 0.9 });
    r.addLight({ x: 94, y: 124, radius: 34, color: hexToLinear(0xFFC838), intensity: 1.0 });
    r.addLight({ x: 90, y: 196, radius: 36, color: hexToLinear(0xFFC857), intensity: 0.8 });
  },
  time() {},
  inspect: () => ({ warnings: [], biome: BIOME }),
});

const app = await createApp({
  canvas: /** @type {HTMLCanvasElement} */ (document.getElementById('view')),
  width: W,
  height: H,
  seed: 1,
  scenes: { main: scene },
  initial: 'main',
});
app.start();
