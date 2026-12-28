/**
 * Report-only: orphan Play'Up CSS files and classes with no textual usage.
 * Usage corpus includes Play'Up src and @myclub/design-system sources so DS
 * classes are not flagged when components reference them.
 */
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const webRoot = path.join(path.dirname(fileURLToPath(import.meta.url)), '..');
const srcRoot = path.join(webRoot, 'src');
const dsRoot = path.join(webRoot, '../../DesignSystem/web/src');

const MODULE_EXT = ['.tsx', '.ts', '.jsx', '.js'];
const USAGE_EXT = /\.(tsx?|jsx?|html|css)$/;

function walk(dir, filter = () => true, out = []) {
  if (!fs.existsSync(dir)) return out;
  for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, ent.name);
    if (ent.isDirectory()) walk(p, filter, out);
    else if (filter(p)) out.push(p);
  }
  return out;
}

function resolveModule(fromFile, spec) {
  if (!spec.startsWith('.')) return null;
  const base = path.normalize(path.join(path.dirname(fromFile), spec));
  if (fs.existsSync(base) && fs.statSync(base).isFile()) return base;
  for (const ext of MODULE_EXT) {
    const withExt = base + ext;
    if (fs.existsSync(withExt)) return withExt;
  }
  for (const ext of MODULE_EXT) {
    const index = path.join(base, `index${ext}`);
    if (fs.existsSync(index)) return index;
  }
  return null;
}

function resolveCss(fromFile, spec) {
  const trimmed = spec.trim();
  if (trimmed.startsWith('.')) {
    const base = path.normalize(path.join(path.dirname(fromFile), trimmed));
    if (fs.existsSync(base)) return base;
    if (fs.existsSync(`${base}.css`)) return `${base}.css`;
    return null;
  }
  const dsPrefix = '@myclub/design-system/';
  if (trimmed.startsWith(dsPrefix)) {
    const rel = trimmed.slice(dsPrefix.length);
    const candidate = path.normalize(path.join(dsRoot, rel));
    return fs.existsSync(candidate) ? candidate : null;
  }
  return null;
}

function extractJsImports(content) {
  const specs = [];
  for (const m of content.matchAll(
    /(?:import|export)\s+(?:type\s+)?(?:[\w*{}\s,]+from\s+)?['"]([^'"]+)['"]/g,
  )) {
    specs.push(m[1]);
  }
  for (const m of content.matchAll(/import\s*\(\s*['"]([^'"]+)['"]\s*\)/g)) {
    specs.push(m[1]);
  }
  return specs;
}

function extractCssImports(content) {
  const specs = [];
  for (const m of content.matchAll(
    /@import\s+(?:url\()?['"]([^'"]+)['"](?:\s+[^;]*)?;/g,
  )) {
    specs.push(m[1]);
  }
  return specs;
}

function extractCssImportsFromTs(content) {
  const files = [];
  for (const m of content.matchAll(/import\s+['"]([^'"]+\.css)['"]/g)) {
    files.push(m[1]);
  }
  return files;
}

function buildReachableModules(entry) {
  const reachable = new Set();
  const queue = [path.normalize(entry)];
  while (queue.length) {
    const file = queue.pop();
    if (!fs.existsSync(file) || reachable.has(file)) continue;
    reachable.add(file);
    const content = fs.readFileSync(file, 'utf8');
    for (const spec of extractJsImports(content)) {
      const resolved = resolveModule(file, spec);
      if (resolved && resolved.startsWith(srcRoot)) queue.push(resolved);
    }
  }
  return reachable;
}

function expandCssGraph(seedFiles) {
  const reachable = new Set();
  const queue = [...seedFiles].map((f) => path.normalize(f));
  while (queue.length) {
    const file = queue.pop();
    if (!reachable.has(file) && fs.existsSync(file)) {
      reachable.add(file);
      const content = fs.readFileSync(file, 'utf8');
      for (const spec of extractCssImports(content)) {
        const resolved = resolveCss(file, spec);
        if (resolved) queue.push(resolved);
      }
    }
  }
  return reachable;
}

const playUpCssFiles = walk(srcRoot, (f) => f.endsWith('.css'));
const reachableModules = buildReachableModules(path.join(srcRoot, 'main.tsx'));

const cssSeeds = new Set([path.join(srcRoot, 'playup.css')]);
for (const mod of reachableModules) {
  const content = fs.readFileSync(mod, 'utf8');
  for (const rel of extractCssImportsFromTs(content)) {
    if (rel.startsWith('.')) {
      const resolved = path.normalize(path.join(path.dirname(mod), rel));
      if (fs.existsSync(resolved)) cssSeeds.add(resolved);
    }
  }
}

const reachableCss = expandCssGraph([...cssSeeds]);
const playUpReachableCss = new Set(
  [...reachableCss].filter((f) => f.startsWith(srcRoot) && f.endsWith('.css')),
);

const orphanCss = playUpCssFiles.filter(
  (f) => !playUpReachableCss.has(path.normalize(f)),
);

console.log('=== CSS IMPORT GRAPH (from main.tsx + playup.css) ===');
console.log('PlayUp CSS files:', playUpCssFiles.length);
console.log('Reachable:', playUpReachableCss.size);
console.log(
  'Design system CSS files in graph:',
  [...reachableCss].filter((f) => f.startsWith(dsRoot)).length,
);
console.log(
  'Orphan PlayUp CSS:',
  orphanCss.length
    ? orphanCss.map((f) => path.relative(srcRoot, f)).join(', ')
    : 'none',
);

function extractClasses(css) {
  const stripped = css.replace(/\/\*[\s\S]*?\*\//g, '');
  const classes = new Set();
  for (const m of stripped.matchAll(/\.([a-zA-Z_][\w-]*)/g)) classes.add(m[1]);
  return classes;
}

const classToFiles = new Map();
const allClasses = new Set();
for (const f of [...playUpReachableCss]) {
  for (const cls of extractClasses(fs.readFileSync(f, 'utf8'))) {
    allClasses.add(cls);
    if (!classToFiles.has(cls)) classToFiles.set(cls, []);
    classToFiles.get(cls).push(path.relative(srcRoot, f));
  }
}

const usageRoots = [srcRoot, dsRoot];
const usageFiles = [];
for (const root of usageRoots) {
  usageFiles.push(...walk(root, (p) => USAGE_EXT.test(p)));
}

/** @param {string} cls */
function isClassUsedOutsideDefiningCss(cls) {
  const esc = cls.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const re = new RegExp(`\\b${esc}\\b`);
  const definingRel = new Set(classToFiles.get(cls) ?? []);
  let corpus = '';
  for (const f of usageFiles) {
    const relPlayUp = f.startsWith(srcRoot)
      ? path.relative(srcRoot, f).replace(/\\/g, '/')
      : null;
    if (relPlayUp && definingRel.has(relPlayUp) && f.endsWith('.css')) continue;
    corpus += `${fs.readFileSync(f, 'utf8')}\n`;
  }
  return re.test(corpus);
}

const unusedClasses = [...allClasses]
  .filter((cls) => !isClassUsedOutsideDefiningCss(cls))
  .sort();

console.log('\n=== CSS CLASSES (heuristic — verify before delete) ===');
console.log('Unique classes in reachable PlayUp CSS:', allClasses.size);
console.log(
  'Usage scan: PlayUp src + src/DesignSystem/web/src (ts/tsx/html/css)',
);
console.log('No textual match:', unusedClasses.length);
if (unusedClasses.length) {
  console.log('Sample (up to 60):');
  const scored = unusedClasses.map((cls) => ({
    cls,
    n: classToFiles.get(cls)?.length ?? 0,
  }));
  scored.sort((a, b) => b.n - a.n);
  for (const { cls } of scored.slice(0, 60)) {
    console.log(`  .${cls}  (${(classToFiles.get(cls) ?? []).join(', ')})`);
  }
  if (unusedClasses.length > 60) {
    console.log(`  ... +${unusedClasses.length - 60} more`);
  }
}
