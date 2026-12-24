// Fails the build when dist/ has something Safari 12 (iPad Air 1, iOS 12.5) cannot run.
// It checks syntax and a list of known gaps. It does not replace a look at the real iPad.
import { readdirSync, readFileSync } from 'node:fs';
import { parse } from 'acorn';

const dir = new URL('../dist/assets/', import.meta.url);
const files = readdirSync(dir);
const problems = [];

const jsGaps = /\b(?:WeakRef|structuredClone|BigInt|PointerEvent)\b|\.(?:replaceChildren|at|findLast|matchAll|allSettled|hasOwn)\(/g;
const cssGaps = /:where\(|:is\(|:has\(|\binset\s*:|aspect-ratio\s*:|\d[dsl]vh\b|clamp\(|color-mix\(|@layer|@container|:focus-visible\s*,|,\s*[^{},]*:focus-visible|(?<!grid-|-)\bgap\s*:/g;

for (const file of files) {
  const read = () => readFileSync(new URL(file, dir), 'utf8');
  if (file.endsWith('.js')) {
    const code = read();
    try {
      parse(code, { ecmaVersion: 2019, sourceType: 'module', allowImportExportEverywhere: true });
    } catch (error) {
      problems.push(`${file}: ${error.message}, near "${code.slice(error.pos - 30, error.pos + 30)}"`);
    }
    for (const match of code.matchAll(jsGaps)) problems.push(`${file}: ${match[0]}`);
  }
  if (file.endsWith('.css')) for (const match of read().matchAll(cssGaps)) problems.push(`${file}: ${match[0]}`);
}

// Svelte ships ResizeObserver code but only calls it for size bindings.
const src = new URL('../src/', import.meta.url);
for (const file of readdirSync(src, { recursive: true }).filter((f) => /\.(svelte|ts)$/.test(f))) {
  if (/ResizeObserver|bind:(?:client|offset|content)/.test(readFileSync(new URL(file, src), 'utf8'))) problems.push(`src/${file}: needs ResizeObserver`);
}

if (!files.some((f) => f.endsWith('.js')) || !files.some((f) => f.endsWith('.css'))) problems.push('no built JS or CSS found');
if (problems.length) {
  console.error('Not safe for Safari 12:\n' + problems.join('\n'));
  process.exit(1);
}
console.log('Safari 12 check passed');
