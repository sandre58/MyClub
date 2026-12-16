/**
 * Spacing scale audit — pages and shell.
 *
 * Flags gap / padding / margin declarations that use raw rem or px lengths
 * instead of the --space-* scale (@myclub/design-system tokens/spacing.css).
 * Zero, `auto`, percentages and calc() built on tokens are accepted.
 *
 * Default: report only (exit 0). `--strict`: exit 1 when anything is found,
 * to switch on in CI once the backlog is cleared.
 */
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';

const webRoot = path.join(path.dirname(fileURLToPath(import.meta.url)), '..');
const roots = ['src/pages', 'src/shell'].map((dir) => path.join(webRoot, dir));
const strict = process.argv.includes('--strict');

const declaration =
  /^\s*((?:row-|column-)?gap|padding(?:-[a-z-]+)?|margin(?:-[a-z-]+)?)\s*:\s*([^;]+);/;
const rawLength = /(?<![\w-])(?!0(?:rem|px)\b)\d*\.?\d+(?:rem|px)\b/;

function walk(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const full = path.join(dir, entry.name);
    return entry.isDirectory() ? walk(full) : [full];
  });
}

const findings = [];
for (const file of roots.flatMap(walk).filter((f) => f.endsWith('.css'))) {
  const lines = fs.readFileSync(file, 'utf8').split('\n');
  lines.forEach((line, index) => {
    const match = line.match(declaration);
    if (!match) return;
    const value = match[2].replace(/var\([^)]*\)/g, '');
    if (rawLength.test(value)) {
      findings.push(
        `${path.relative(webRoot, file)}:${index + 1}  ${line.trim()}`,
      );
    }
  });
}

console.log(
  `=== Spacing scale (pages + shell): ${findings.length} raw length(s) ===`,
);
for (const finding of findings) console.log(`  ${finding}`);
if (findings.length === 0) console.log('OK');
if (strict && findings.length > 0) process.exit(1);
