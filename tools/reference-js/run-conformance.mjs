// Runs every case in /conformance/cases against the reference interpreter.
// Usage: node tools/reference-js/run-conformance.mjs [casesDir]
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { runCase } from './strand-ref.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const root = process.argv[2] ?? join(here, '..', '..', 'conformance', 'cases');

function walk(dir) {
  return readdirSync(dir).flatMap((name) => {
    const p = join(dir, name);
    return statSync(p).isDirectory() ? walk(p) : p.endsWith('.json') ? [p] : [];
  });
}

let passed = 0; let failed = 0;
for (const file of walk(root).sort()) {
  const c = JSON.parse(readFileSync(file, 'utf8'));
  let result;
  try { result = runCase(c); } catch (err) { result = { pass: false, failures: [{ error: String(err) }], observed: [] }; }
  if (result.pass) { passed++; console.log(`PASS ${c.id}`); }
  else {
    failed++;
    console.log(`FAIL ${c.id} (${relative(root, file)})`);
    for (const f of result.failures.slice(0, 5)) console.log('  ', JSON.stringify(f));
    if (process.env.VERBOSE) for (const e of result.observed) console.log('    ', JSON.stringify(e));
  }
}
console.log(`\n${passed} passed, ${failed} failed`);
process.exit(failed ? 1 : 0);
