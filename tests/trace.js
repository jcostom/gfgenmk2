// Runs the feature body of a FeatureScript file outside Onshape.
// Usage: node trace.js feature.fs cases.js
// gfmk2-common.fs is put in front of the feature, in place of the import.
//
// The FeatureScript is rewritten to JavaScript with a few regular expressions, then executed with
// stand-ins for the standard library that record every operation. For each test case the recorded
// operations are printed as JSON for run.py, which rebuilds them in a real geometry kernel.
// The rewrite only covers the syntax this feature uses. It does not check FeatureScript syntax.

const fs = require("fs");
let s = fs.readFileSync(process.argv[2], "utf8");
// Onshape attaches an annotation to whatever follows it, so the feature's must sit right above it
if (!/^annotation \{[^{}]*"Feature Type Name"[^{}]*\}\s*export const \w+ = defineFeature/m.test(s))
  throw Error("the feature annotation is not directly above the feature");
const featureName = s.match(/export const (\w+) = defineFeature/)[1];
const common = fs.readFileSync(require("path").join(__dirname, "..", "gfmk2-common.fs"), "utf8");
const declared = (s) => [...s.matchAll(/^(export )?(?:const|function|enum|predicate) (\w+)/gm)].map((m) => ({ name: m[2], exported: !!m[1] }));
for (const { name, exported } of declared(common)) {
  if (!exported) throw Error(name + " in the common file is not exported");
  if (declared(s).some((d) => d.name == name)) throw Error(name + " is in both the common file and the feature");
}
s = common + s;
function strip(s, re) {
  let m;
  while ((m = re.exec(s))) {
    let i = s.indexOf("{", m.index),
      d = 0,
      j = i,
      q = false;
    for (; ; j++) {
      const c = s[j];
      if (c == '"') q = !q;
      if (q) continue;
      if (c == "{") d++;
      if (c == "}" && --d == 0) break;
    }
    s = s.slice(0, m.index) + s.slice(j + 1);
  }
  return s;
}
s = s
  .replace(/^\s*\/\/.*$/gm, "")
  .replace(/;\s*\/\/.*$/gm, ";")
  .replace(/^FeatureScript.*$/gm, "")
  .replace(/^(\w+::)?import.*$/gm, "");
s = strip(s, /annotation\s*\{/);
s = strip(s, /precondition\s*\{/);
s = s.replace(
  /export enum (\w+)\s*\{([^}]*)\}/g,
  (m, n, b) =>
    `const ${n}={${b
      .split(",")
      .map((x) => x.trim())
      .filter(Boolean)
      .map((x) => `${x}:"${x}"`)}};`,
);
s = s
  .replace(/export (const|function)/g, "$1")
  .replace(/ as \w+BoundSpec/g, "")
  .replace(/\{ \((unitless|millimeter)\) :/g, "{ $1 :");
s = s
  .replace(/\) returns \w+/g, ")")
  .replace(/(\w+) is (Context|Id|map|array|number|string|boolean|Query|Vector|ValueWithUnits|Sketch)\b/g, "$1");
s = s
  .replace(/for \(var (\w+) in /g, "for (var $1 of ")
  .replace(/~/g, "+")
  .replace(/\b(id|sketchId|extrudeId|pocketId) \+ (\(?)"/g, '$1 + $2"/');
s = s.replace(/throw regenError/g, "throw regenError").replace(/ == undefined/g, " === undefined");
let ops = [];
const q = (k, o) => ({ q: k, ...o });
const env = {
  millimeter: 1,
  size: (a) => a.length,
  append: (a, v) => [...a, v],
  concatenateArrays: (a) => a.flat(),
  min: Math.min,
  max: (...a) => Math.max(...a.flat()),
  makeArray: (n, v) => Array(n).fill(v),
  mapArray: (a, f) => a.map(f),
  sqrt: Math.sqrt,
  roundToPrecision: (v, p) => +v.toFixed(p),
  vector: (...a) => a,
  plane: (o, n, x) => ({ o, n, x }),
  transform: (v) => v,
  qUnion: (a) => q("union", { a }),
  qNothing: () => q("union", { a: [] }),
  qCreatedBy: (id, t) => q("by", { id, t }),
  qSketchRegion: (id) => q("region", { id }),
  qCapEntity: (id, c, t) => q("cap", { id, c }),
  EntityType: { BODY: "BODY", EDGE: "EDGE" },
  CapType: { START: "START", END: "END" },
  BoundingType: { BLIND: "BLIND" },
  ChamferType: { EQUAL_OFFSETS: "E" },
  BooleanOperationType: { UNION: "UNION", SUBTRACTION: "SUBTRACTION" },
  PropertyType: { NAME: "NAME" },
  regenError: (m, p) => new Error("REGEN:" + m + JSON.stringify(p)),
  defineFeature: (f) => f,
  newSketchOnPlane: (c, id, d) => {
    const k = { op: "sketch", id, plane: d.sketchPlane, e: [] };
    return k;
  },
  skLineSegment: (k, n, d) => k.e.push({ t: "line", n, ...d }),
  skArc: (k, n, d) => k.e.push({ t: "arc", n, ...d }),
  skCircle: (k, n, d) => k.e.push({ t: "circle", n, ...d }),
  skRectangle: (k, n, d) => {
    const [a, b] = d.firstCorner,
      [e, f] = d.secondCorner;
    const P = [
      [a, b],
      [e, b],
      [e, f],
      [a, f],
    ];
    P.forEach((p, i) => k.e.push({ t: "line", n: n + i, start: p, end: P[(i + 1) % 4] }));
  },
  skSolve: (k) => {
    if (new Set(k.e.map((x) => x.n)).size != k.e.length) throw Error("dup sketch id " + k.id);
    ops.push(k);
  },
  setProperty: (c, d) => ops.push({ op: "name", v: d.value }),
  setFeatureComputedParameter: () => {},
  reportFeatureInfo: (c, i, m) => ops.push({ op: "info", m }),
};
for (const o of ["opExtrude", "opChamfer", "opFillet", "opBoolean", "opPattern", "opTransform", "opDeleteBodies"])
  env[o] = (c, id, d) => ops.push({ op: o, id, d });
const f = new Function(...Object.keys(env), '"use strict";' + s + ";return " + featureName + ";")(
  ...Object.values(env),
);
const cases = require(require("path").resolve(process.argv[3]));
process.stdout.write(
  JSON.stringify(
    cases.map(([n, d]) => {
      ops = [];
      let err;
      try {
        f({}, "root", d);
      } catch (e) {
        err = e.message;
      }
      return { n, d, ops, err };
    }),
  ),
);
