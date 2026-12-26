#!/usr/bin/env node
// @ts-check
// Incremental Pixel-Core Boss & Weapon Trial Crate Generator:
// Exports 3 Biome Warden mini-boss spritesheets (9 PNGs @ 48x48) + PKP_WeaponTrial (1 PNG @ 16x16),
// validates all 10 PNGs, merges them idempotently into Assets/Art/asset_manifest.json,
// and writes a 3x review contact sheet.

import fs from 'node:fs';
import path from 'node:path';
import { ART_ROOT, GENERATOR_ROOT } from './lib/canvas.mjs';
import { validateManifest } from './lib/validate.mjs';
import { buildContactSheet } from './lib/contact-sheet.mjs';
import { generateBossesAndPickups } from './generators/02b-bosses.mjs';

const manifestJsonPath = path.join(ART_ROOT, 'asset_manifest.json');
if (!fs.existsSync(manifestJsonPath)) {
  throw new Error(`Missing existing manifest: ${manifestJsonPath}`);
}

const existingDoc = JSON.parse(fs.readFileSync(manifestJsonPath, 'utf8'));
/** @type {any[]} */
const newEntries = [];
generateBossesAndPickups(newEntries);

const report = validateManifest(newEntries);
console.log(`Generated & validated ${report.passed}/${report.totalAssets} boss/pickup assets | Errors: ${report.totalErrors} | Warnings: ${report.totalWarnings}`);
for (const r of report.results) {
  if (r.errors.length || r.warnings.length) {
    console.log(`  [${r.errors.length ? 'ERROR' : 'WARN'}] ${r.id}:`, [...r.errors, ...r.warnings].join(' | '));
  }
}
if (report.totalErrors > 0) process.exit(1);

const newIds = new Set(newEntries.map((e) => e.id));
const mergedAssets = [
  ...existingDoc.assets.filter((e) => !newIds.has(e.id)),
  ...newEntries,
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

const sheet = buildContactSheet(
  'HELL FALL - Biome Warden Mini-Bosses (48x48) & Weapon Trial Crate (16x16)',
  newEntries,
  '09_bosses_and_trial.png',
  { scale: 3, maxWidth: 1200 },
);
console.log('Contact sheet:', path.relative(GENERATOR_ROOT, sheet));
