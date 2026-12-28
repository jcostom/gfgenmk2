// Test cases for gfmk2-base.fs: a name and the settings of the feature.
// Settings starting with "expect" are for run.py only.
const base = {
  cellsX: 2,
  cellsY: 2,
  offsetX: 0,
  offsetY: 0,
  offsetZ: 0,
  hasRoundedCorners: true,
  hasMagnets: false,
  magnetDiameter: 6,
  magnetClearance: 0.1,
  magnetDepth: 3,
  hasFiller: false,
  hasSolidFiller: true,
  fillerLeft: 0,
  fillerRight: 0,
  fillerFront: 0,
  fillerBack: 0,
};
const cases = [];
const add = (n, o) => cases.push([`BASE-${n}`, { ...base, ...o }]);
for (const [cellsX, cellsY] of [
  [1, 1],
  [2, 1],
  [1, 3],
  [4, 3],
])
  for (const hasRoundedCorners of [true, false])
    for (const hasMagnets of [true, false])
      add(`${cellsX}x${cellsY}${hasRoundedCorners ? "" : "-square"}${hasMagnets ? "-magnets" : ""}`, {
        cellsX,
        cellsY,
        hasRoundedCorners,
        hasMagnets,
      });
add("magnets-largest", { hasMagnets: true, magnetDiameter: 9, magnetClearance: 0.5, magnetDepth: 5 });
add("magnets-smallest", { hasMagnets: true, magnetDiameter: 1, magnetClearance: 0, magnetDepth: 1 });
for (const [hasMagnets, hasRoundedCorners, hasSolidFiller] of [
  [true, true, true],
  [false, false, true],
  [true, true, false],
  [true, false, false],
  [false, true, false],
  [false, false, false],
])
  for (const [name, l, r, f, b] of [
    ["thin", 0.5, 3, 9.9, 1],
    ["limit", 10, 10, 10, 10],
    ["wide", 42, 30, 21, 12],
    ["left", 25, 0, 0, 0],
    ["back", 0, 0, 0, 17.3],
    ["mixed", 5, 20, 0, 35],
  ])
    add(`filler-${name}${hasSolidFiller ? "-solid" : ""}${hasRoundedCorners ? "" : "-square"}${hasMagnets ? "-magnets" : ""}`, {
      hasMagnets,
      hasRoundedCorners,
      hasFiller: true,
      hasSolidFiller,
      fillerLeft: l,
      fillerRight: r,
      fillerFront: f,
      fillerBack: b,
    });
add("filler-hidden", { hasSolidFiller: false, fillerLeft: 20, fillerBack: 20 });
add("moved", { offsetX: 3, offsetY: -1, offsetZ: 3.8675309, hasMagnets: true, expectOffset: 3.87 });
module.exports = cases;
