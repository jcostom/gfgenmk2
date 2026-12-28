// Test cases for gfmk2-bin.fs: a name and the settings of the feature.
// Settings starting with "expect" are for run.py only.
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
module.exports = cases;
