#!/usr/bin/env node
// @ts-check
// Master HELL FALL Pixel-Core Bulk Asset Generator, Automated Validator & Contact Sheet Builder.
// Generates the complete Unity-ready PNG asset library in Assets/Art/, validates every file,
// writes Assets/Art/asset_manifest.json, and generates 4x visual review contact sheets under
// Pixel-core/hellfall-generator/review/.

import fs from 'node:fs';
import path from 'node:path';
import { ART_ROOT, GENERATOR_ROOT } from './lib/canvas.mjs';
import { validateManifest } from './lib/validate.mjs';
import { buildContactSheet } from './lib/contact-sheet.mjs';
import { generateCharacters } from './generators/01-characters.mjs';
import { generateAvatars } from './generators/01b-avatars.mjs';
import { generateEnemies } from './generators/02-enemies.mjs';
import { generateEnvironments } from './generators/03-environments.mjs';
import { generateHazards } from './generators/04-hazards.mjs';
import { generateWeaponsAndPickups } from './generators/05-weapons-pickups.mjs';
import { generateVFX } from './generators/06-vfx.mjs';
import { generateUI } from './generators/07-ui.mjs';

const t0 = performance.now();
/** @type {any[]} */
const manifest = [];

console.log('=== HELL FALL Pixel-Core Bulk Asset Pipeline ===');
generateCharacters(manifest);
generateAvatars(manifest);
generateEnemies(manifest);
generateEnvironments(manifest);
generateHazards(manifest);
generateWeaponsAndPickups(manifest);
generateVFX(manifest);
generateUI(manifest);

// Validate every exported PNG on disk
const report = validateManifest(manifest);

// Group counts by category & biome
const byCategory = {};
const byBiome = {};
for (const e of manifest) {
  byCategory[e.category] = (byCategory[e.category] || 0) + 1;
  byBiome[e.biome] = (byBiome[e.biome] || 0) + 1;
}

const manifestDoc = {
  project: 'HELL FALL',
  version: '1.0',
  generatedAt: new Date().toISOString(),
  generator: 'Pixel-Core Bulk Pipeline (Pixel-core/hellfall-generator)',
  baseCanvas: { width: 180, height: 320, aspect: '9:16 portrait' },
  unityImportRecommendations: {
    filterMode: 'Point (no filter)',
    compression: 'None',
    pixelsPerUnit: 16,
    mipmapEnabled: false,
    spriteModeSingle: 'Single (for 1-frame sprites)',
    spriteModeMultiple: 'Multiple + Grid By Cell Size using frameWidth x frameHeight',
  },
  summary: {
    totalAssets: report.totalAssets,
    validated: report.passed,
    errors: report.totalErrors,
    warnings: report.totalWarnings,
    byCategory,
    byBiome,
  },
  assets: manifest,
};

fs.mkdirSync(ART_ROOT, { recursive: true });
const manifestJsonPath = path.join(ART_ROOT, 'asset_manifest.json');
fs.writeFileSync(manifestJsonPath, JSON.stringify(manifestDoc, null, 2) + '\n', 'utf8');

// Build visual review contact sheets under Pixel-core/hellfall-generator/review/
const sheets = [];
sheets.push(buildContactSheet(
  'HELL FALL — Characters & Enemies',
  manifest.filter((e) => e.category === 'Character' || e.category === 'Enemy'),
  '01_characters_enemies.png',
  { scale: 4 },
));
sheets.push(buildContactSheet(
  'HELL FALL — Hazards, Weapons & Pickups',
  manifest.filter((e) => e.category === 'Hazard' || e.category === 'Weapon' || e.category === 'Pickup'),
  '02_hazards_weapons_pickups.png',
  { scale: 4 },
));
sheets.push(buildContactSheet(
  'HELL FALL — VFX & UI',
  manifest.filter((e) => e.category === 'VFX' || e.category === 'UI'),
  '03_vfx_ui.png',
  { scale: 3 },
));
for (const biome of ['ForgottenCaverns', 'MagmaDepths', 'FrozenAbyss', 'AncientRuins']) {
  sheets.push(buildContactSheet(
    `HELL FALL — Biome: ${biome} (Platforms, Tileset, Props)`,
    manifest.filter((e) => e.category === 'Environment' && e.biome === biome && e.width < 180),
    `04_env_${biome.toLowerCase()}_tiles_props.png`,
    { scale: 4 },
  ));
}
sheets.push(buildContactSheet(
  'HELL FALL — All 4 Biomes Parallax Layers (180x320)',
  manifest.filter((e) => e.category === 'Environment' && e.width === 180),
  '05_env_all_parallax_layers.png',
  { scale: 2, largeScale: 1, maxWidth: 1200 },
));

const elapsedMs = Math.round(performance.now() - t0);
console.log(`Generated ${report.totalAssets} assets in ${elapsedMs} ms`);
console.log(`Validated: ${report.passed}/${report.totalAssets} | Errors: ${report.totalErrors} | Warnings: ${report.totalWarnings}`);
console.log('By category:', byCategory);
console.log('By biome:', byBiome);
console.log(`Manifest written: ${manifestJsonPath}`);
console.log(`Contact sheets (${sheets.length}):`, sheets.map((s) => path.relative(GENERATOR_ROOT, s)).join(', '));

for (const r of report.results) {
  if (r.errors.length || r.warnings.length) {
    console.log(`  [${r.errors.length ? 'ERROR' : 'WARN'}] ${r.id}:`, [...r.errors, ...r.warnings].join(' | '));
  }
}

if (report.totalErrors > 0) process.exit(1);
