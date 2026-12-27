// Runs the feature body of gridfinity-bin-mk2.fs outside Onshape.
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
  .replace(/^FeatureScript.*$/m, "")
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
  .replace(/export const/g, "const")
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
  max: Math.max,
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
const f = new Function(...Object.keys(env), '"use strict";' + s + ";return gridfinityBinMk2;")(
  ...Object.values(env),
);
const base = {
  style: "CLASSIC",
  cellsX: 1,
  cellsY: 1,
  heightUnits: 3,
  wallThickness: 1.8,
  dividerThickness: 0.8,
  insideFillet: 0.6,
  offsetX: 0,
  offsetY: 0,
  offsetZ: 0,
  hasLip: true,
  hasScoop: false,
  hasLabel: false,
  labelDepth: 6,
  labelDrop: 0,
  hasMagnets: false,
  magnetDiameter: 6,
  magnetClearance: 0.1,
  magnetDepth: 3,
  hasScrews: false,
  screwSize: "M3",
  screwDiameter: 3,
  screwDepth: 4.75,
  divideX: false,
  countX: 2,
  sizesX: [],
  divideY: false,
  countY: 2,
  sizesY: [],
  labelEveryRow: false,
  scoopEveryRow: false,
};
const cases = [];
const add = (n, o) => cases.push([n, { ...base, ...o }]);
for (const style of ["CLASSIC", "LIGHT", "SOLID"])
  for (const hasLip of [true, false])
    for (const h of [1, 1.1, 1.5, 2, 3.5, 6.25])
      for (const w of style == "SOLID" ? [1.8] : [0.8, 0.95, 1.2, 1.8, 1.9, 2.6, 4])
        add(`${style}-${hasLip ? "lip" : "nolip"}-${h}U-w${w}`, {
          style,
          hasLip,
          heightUnits: h,
          wallThickness: w,
          cellsX: w == 1.8 || w == 0.8 ? 2 : 1,
        });
const full = {
  hasLabel: true,
  hasScoop: true,
  divideX: true,
  divideY: true,
  labelEveryRow: true,
  scoopEveryRow: true,
  cellsX: 2,
  cellsY: 2,
};
for (const style of ["CLASSIC", "LIGHT"])
  for (const hasLip of [true, false])
    for (const h of [1, 1.5, 2, 3.5, 5])
      for (const [w, t] of [
        [0.8, 0.4],
        [1.2, 0.8],
        [1.2, 0.6],
        [3, 0.4],
        [0.8, 4],
        [1.8, 1.8],
      ])
        add(`FULL-${style}-${hasLip ? "lip" : "nolip"}-${h}U-w${w}-d${t}`, {
          ...full,
          style,
          hasLip,
          heightUnits: h,
          wallThickness: w,
          dividerThickness: t,
        });
add("3x2-3.5-magnets-screws", { cellsX: 3, cellsY: 2, heightUnits: 3.5, hasMagnets: true, hasScrews: true });
add("SOLID-magnets", {
  style: "SOLID",
  heightUnits: 2.5,
  hasMagnets: true,
  magnetDiameter: 9,
  magnetClearance: 0.5,
  magnetDepth: 5,
});
for (const [screwSize, expectScrew] of [
  ["M3", 2.8],
  ["M4", 3.7],
  ["M5", 4.6],
  ["CUSTOM", 6],
])
  add(`screws-${screwSize}`, { style: "SOLID", hasScrews: true, screwSize, screwDiameter: 6, screwDepth: 6, expectScrew });
add("round-jenny", { heightUnits: 3.8675309, expectHeight: 3.87 });
add("round-silly", { heightUnits: 3.000000000002, expectHeight: 3 });
add("round-offset", { heightUnits: 3.5, offsetZ: 3.8675309, expectOffset: 3.87 });
for (const wallThickness of [1.2, 1.8])
  for (const hasLip of [true, false])
    for (const divideX of [true, false])
      add(`shallow-w${wallThickness}-${hasLip}-${divideX}`, {
        heightUnits: 1.01,
        wallThickness,
        hasLip,
        divideX,
        expectNote: "too shallow",
      });
add("fillet-default", { divideX: true, divideY: true });
add("fillet-off", { insideFillet: 0, divideX: true, divideY: true });
add("fillet-2", { insideFillet: 2, divideX: true, divideY: true });
add("fillet-2-wall4", { insideFillet: 2, wallThickness: 4, cellsX: 2 });
add("fillet-2-shallow", { insideFillet: 2, heightUnits: 1.3 });
add("fillet-2-narrow", { insideFillet: 2, divideX: true, countX: 10 });
add("fillet-2-narrow-both", { insideFillet: 2, wallThickness: 0.8, divideX: true, countX: 15, divideY: true, countY: 15 });
add("fillet-uneven", { cellsX: 2, wallThickness: 0.8, divideX: true, countX: 3, divideY: true, sizesX: [{ sizingX: "FIXED", lengthX: 1.2 }] });
add("fillet-scoops", { insideFillet: 2, cellsY: 2, hasScoop: true, scoopEveryRow: true, divideX: true, divideY: true });
add("label25-short", { heightUnits: 1.5, hasLabel: true, labelDepth: 25 });
add("custom-sizes", {
  cellsX: 3,
  cellsY: 2,
  heightUnits: 3.5,
  divideX: true,
  countX: 4,
  sizesX: [
    { sizingX: "FIXED", lengthX: 20 },
    { sizingX: "PERCENT_OF_REST", percentX: 50 },
  ],
  divideY: true,
  countY: 2,
  sizesY: [{ sizingY: "PERCENT_OF_BIN", percentY: 50 }],
});
add("stale-hidden", {
  labelEveryRow: true,
  scoopEveryRow: true,
  hasLabel: true,
  hasScoop: true,
  sizesX: [
    { sizingX: "FIXED", lengthX: 20 },
    { sizingX: "FIXED", lengthX: 20 },
  ],
});
add("moved", { heightUnits: 3.5, offsetX: 3, offsetY: -1, offsetZ: 3.5 });
add("ERR-toobig", { divideX: true, sizesX: [{ sizingX: "FIXED", lengthX: 60 }] });
add("ERR-toomany", {
  divideX: true,
  sizesX: [
    { sizingX: "FIXED", lengthX: 6 },
    { sizingX: "FIXED", lengthX: 6 },
  ],
});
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
