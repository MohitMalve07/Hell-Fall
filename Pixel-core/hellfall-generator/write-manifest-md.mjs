#!/usr/bin/env node
// @ts-check
// Generates a clean, always-in-sync Markdown asset manifest from Assets/Art/asset_manifest.json.

import fs from 'node:fs';
import path from 'node:path';
import { ART_ROOT, GENERATOR_ROOT } from './lib/canvas.mjs';

const jsonPath = path.join(ART_ROOT, 'asset_manifest.json');
const doc = JSON.parse(fs.readFileSync(jsonPath, 'utf8'));

const lines = [
  '# HELL FALL — Complete 2D Pixel-Art Asset Manifest',
  '',
  `- **Project:** ${doc.project} (v${doc.version})`,
  `- **Base Reference Canvas:** ${doc.baseCanvas.width}×${doc.baseCanvas.height} px (${doc.baseCanvas.aspect})`,
  `- **Generator:** \`${doc.generator}\``,
  `- **Total Assets:** ${doc.summary.totalAssets} (${doc.summary.validated}/${doc.summary.totalAssets} validated, ${doc.summary.errors} errors, ${doc.summary.warnings} warnings)`,
  `- **Machine-Readable Manifest:** \`Assets/Art/asset_manifest.json\``,
  '',
  '## Summary by Category',
  '',
  '| Category | Asset Count |',
  '|---|---:|',
  ...Object.entries(doc.summary.byCategory).map(([k, v]) => `| ${k} | ${v} |`),
  '',
  '## Summary by Biome',
  '',
  '| Biome | Asset Count |',
  '|---|---:|',
  ...Object.entries(doc.summary.byBiome).map(([k, v]) => `| ${k} | ${v} |`),
  '',
  '## Complete Asset Table',
  '',
  '| Asset ID | Unity Path | Biome | Sheet Size | Frame Size | Frames | Layout | Tileable | Colors | Status |',
  '|---|---|---|---:|---:|---:|---|---|---:|---|',
];

for (const a of doc.assets) {
  const colors = a.validation?.uniqueColors ?? '-';
  lines.push(
    `| \`${a.id}\` | \`${a.relPath}\` | ${a.biome} | ${a.width}×${a.height} | ${a.frameWidth}×${a.frameHeight} | ${a.frameCount} | ${a.layout} | ${a.tileable} | ${colors} | ${a.status} |`
  );
}

lines.push('');
const mdPath = path.join(GENERATOR_ROOT, 'ASSET_MANIFEST.md');
fs.writeFileSync(mdPath, lines.join('\n'), 'utf8');
console.log(`Wrote ${mdPath} (${doc.assets.length} rows)`);
