// Reference oracle: runs the official Mecari WASM build (from the public web
// demo) under Node.js and emits JSON-lines analysis results, used to verify
// the C# port produces identical output.
//
// Usage: node oracle.js <model_id> <input.txt> [--lattice] > out.jsonl
//   model_id: mecari_readings | mecari_readings_pitch | mecari_prons |
//             mecari_prons_pitch | mecari_tenji
'use strict';
const fs = require('node:fs');
const path = require('node:path');

const WEB = path.join(__dirname, 'web');
const MODELS = path.join(__dirname, '..', '.models');

function check(status, what) {
  try {
    if (!status.ok) throw new Error(`${what}: ${status.message}`);
  } finally {
    status.delete();
  }
}

function withBuffer(M, bytes, fn) {
  const ptr = M.AllocBuffer(bytes.byteLength);
  if (!ptr) throw new Error('OOM');
  try {
    M.HEAPU8.set(bytes, ptr);
    return fn(ptr, bytes.byteLength);
  } finally {
    M.FreeBuffer(ptr);
  }
}

function vec(v, map) {
  const out = [];
  try {
    for (let i = 0; i < v.size(); i++) out.push(map(v.get(i)));
  } finally {
    v.delete();
  }
  return out;
}

async function main() {
  const [modelId, inputPath, ...flags] = process.argv.slice(2);
  const wantLattice = flags.includes('--lattice');
  const loadMecariWasm = require(path.join(WEB, 'mecari_wasm_wrapper.js'));
  const M = await loadMecariWasm();
  const engine = new M.MecariWebDemoEngine();

  const xz = fs.readFileSync(path.join(MODELS, `${modelId}.bin.xz`));
  const dec = new M.StreamingXzDecompressor();
  const CHUNK = 1 << 20;
  for (let off = 0; off < xz.length; off += CHUNK) {
    const chunk = xz.subarray(off, Math.min(off + CHUNK, xz.length));
    withBuffer(M, chunk, (p, n) => check(dec.feedChunkPtr(p, n), 'xz'));
  }
  check(engine.loadModelFromDecompressor(modelId, dec), 'load');
  dec.delete();

  const lines = fs.readFileSync(inputPath, 'utf8').split(/\r?\n/);
  for (const line of lines) {
    if (line.length === 0) continue;
    const r = engine.analyze(modelId, line);
    try {
      if (!r.ok) {
        const s = r.status;
        process.stdout.write(JSON.stringify({input: line, error: s.message}) + '\n');
        s.delete();
        continue;
      }
      const res = r.value;
      try {
        const tokens = vec(res.tokens, (t) => {
          try {
            return {
              ws: t.leadingWhitespace,
              surface: t.surface,
              norm: t.normalizedSurface,
              semiotic: !!t.isSemiotic,
              prons: vec(t.pronParts, (p) => ({
                pron: p.pronunciation,
                hasAccent: !!p.hasAccent,
                phraseStart: !!p.phraseStart,
                accentType: p.accentType,
                foreign: !!p.isForeignScript,
              })),
            };
          } finally {
            t.delete();
          }
        });
        const out = {input: line, normalized: res.normalizedText, tokens};
        if (wantLattice) {
          out.lattice = res.latticeJson;
          out.accentLattice = res.accentLatticeJson;
        }
        process.stdout.write(JSON.stringify(out) + '\n');
      } finally {
        res.delete();
      }
    } finally {
      r.delete();
    }
  }
}

main().catch((e) => {
  console.error(e);
  process.exit(1);
});
