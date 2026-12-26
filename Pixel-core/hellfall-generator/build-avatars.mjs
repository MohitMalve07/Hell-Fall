#!/usr/bin/env node
// @ts-check
// Incremental Pixel-Core Avatar Generator:
// Exports ONLY the 6 new unlockable avatars (54 PNGs), validates every PNG,
// merges them idempotently into Assets/Art/asset_manifest.json without touching
// the existing 142 PNGs, and renders a 4x side-by-side contact sheet of all 7 avatars.

import fs from 'node:fs';
import path from 'node:path';
import { ART_ROOT, GENERATOR_ROOT } from './lib/canvas.mjs';
import { validateManifest } from './lib/validate.mjs';
import { buildContactSheet } from './lib/contact-sheet.mjs';
import { generateAvatars } from './generators/01b-avatars.mjs';

const manifestJsonPath = path.join(ART_ROOT, 'asset_manifest.json');
if (!fs.existsSync(manifestJsonPath)) {
  throw new Error(`Missing existing manifest: ${manifestJsonPath}`);
}

const existingDoc = JSON.parse(fs.readFileSync(manifestJsonPath, 'utf8'));
/** @type {any[]} */
const avatarEntries = [];
generateAvatars(avatarEntries);

const report = validateManifest(avatarEntries);
console.log(`Generated & validated ${report.passed}/${report.totalAssets} avatar assets | Errors: ${report.totalErrors} | Warnings: ${report.totalWarnings}`);
for (const r of report.results) {
  if (r.errors.length || r.warnings.length) {
    console.log(`  [${r.errors.length ? 'ERROR' : 'WARN'}] ${r.id}:`, [...r.errors, ...r.warnings].join(' | '));
  }
}
if (report.totalErrors > 0) process.exit(1);

// Merge idempotently into Assets/Art/asset_manifest.json
const newIds = new Set(avatarEntries.map((e) => e.id));
const mergedAssets = [
  ...existingDoc.assets.filter((e) => !newIds.has(e.id)),
  ...avatarEntries,
];

const byCategory = {};
const byBiome = {};
let validatedCount = 0;
let errCount = 0;
let warnCount = 0;
for (const e of mergedAssets) {
  byCategory[e.category] = (byCategory[e.category] || 0) + 1;
  byBiome[e.biome] = (byBiome[e.biome] || 0) + 1;
  if (e.status === 'validated') validatedCount++;
  errCount += e.validation?.errors?.length ?? 0;
  warnCount += e.validation?.warnings?.length ?? 0;
}

existingDoc.generatedAt = new Date().toISOString();
existingDoc.summary = {
  totalAssets: mergedAssets.length,
  validated: validatedCount,
  errors: errCount,
  warnings: warnCount,
  byCategory,
  byBiome,
};
existingDoc.assets = mergedAssets;

fs.writeFileSync(manifestJsonPath, JSON.stringify(existingDoc, null, 2) + '\n', 'utf8');
console.log(`Updated manifest (${mergedAssets.length} total assets): ${manifestJsonPath}`);

// Build a clean 4x review contact sheet comparing Default Explorer + all 6 new avatars
const allPortraits = mergedAssets.filter((e) => e.id.startsWith('UI_Portrait_'));
const allCharSheets = mergedAssets.filter((e) => e.category === 'Character');
const portraitSheet = buildContactSheet(
  'HELL FALL — All 7 Playable Avatar Portraits (32x32)',
  allPortraits,
  '07_avatars_portraits.png',
  { scale: 4, maxWidth: 1120 },
);
const animSheet = buildContactSheet(
  'HELL FALL — All 7 Playable Avatar Animation Strips (24x32)',
  allCharSheets,
  '08_avatars_animations.png',
  { scale: 3, maxWidth: 1400 },
);
console.log('Contact sheets:', path.relative(GENERATOR_ROOT, portraitSheet), path.relative(GENERATOR_ROOT, animSheet));
