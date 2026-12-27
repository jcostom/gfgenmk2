"""Geometry tests for gridfinity-bin-mk2.fs.

trace.js records the operations the feature performs for each test case. This script rebuilds them
with CadQuery and measures the result: outside dimensions, wall, divider and floor thickness,
compartment count, holes, and whether bins stack without colliding.

Usage: python tests/run.py [text]    (only run cases whose name contains the text)
"""

import json, os, subprocess, sys
from multiprocessing import Pool
from cadquery import Vector as V, Edge, Wire, Face, Solid, Plane

HERE = os.path.dirname(os.path.abspath(__file__))
FEATURE = os.path.join(HERE, "..", "gridfinity-bin-mk2.fs")


def build(ops):
    B = []
    SK = {}
    PL = {}
    CAP = {}
    ids = set()
    info = []  # B: [id,shape]

    def ev(q):
        if q["q"] == "union":
            r = []
            for a in q["a"]:
                for b in ev(a):
                    if not any(b is x for x in r):
                        r.append(b)
            return r
        return [b for b in B if b[0] == q["id"] or b[0].startswith(q["id"] + "/")]

    for o in ops:
        k = o["op"]
        if k == "name":
            continue
        if k == "info":
            info.append(o["m"])
            continue
        i = o["id"]
        assert i not in ids, "dup id " + i
        ids.add(i)
        if k == "sketch":
            p = o["plane"]
            pl = Plane(origin=tuple(p["o"]), xDir=tuple(p["x"]), normal=tuple(p["n"]))
            w = lambda a: pl.toWorldCoords((a[0], a[1], 0))
            es = []
            ws = []
            for e in o["e"]:
                if e["t"] == "line":
                    es.append(Edge.makeLine(w(e["start"]), w(e["end"])))
                elif e["t"] == "arc":
                    es.append(Edge.makeThreePointArc(w(e["start"]), w(e["mid"]), w(e["end"])))
                else:
                    ws.append(Wire.assembleEdges([Edge.makeCircle(e["radius"], w(e["center"]), V(*p["n"]))]))
            if es:
                for a in Wire.combine(es, 1e-6):
                    assert a.IsClosed(), "open " + i
                    ws.append(a)
            SK[i] = ws
            continue
        d = o["d"]
        if k == "opExtrude":
            assert d["endDepth"] > 0, i
            v = V(*d["direction"]) * d["endDepth"]
            for w0 in SK[d["entities"]["id"]]:
                B.append([i, Solid.extrudeLinear(w0, [], v)])
        elif k in ("opChamfer", "opFillet"):
            c = d["entities"]
            found = [b for b in B if b[0] == c["id"]]
            assert found, "nothing to round " + i
            for b in found:
                bb = b[1].BoundingBox()
                z = bb.zmin if c["c"] == "START" else bb.zmax
                es = [
                    e
                    for e in b[1].Edges()
                    if abs(e.BoundingBox().zmin - z) < 1e-5 and abs(e.BoundingBox().zmax - z) < 1e-5
                ]
                assert len(es) == 8, f"{len(es)} edges {i}"
                b[1] = b[1].chamfer(d["width"], None, es) if k == "opChamfer" else b[1].fillet(d["radius"], es)
                assert b[1].isValid(), "chamfer " + i
        elif k == "opBoolean":
            T = ev(d["tools"])
            assert T, "no tools " + i
            if d["operationType"] == "UNION":
                assert len(T) > 1, "single union " + i
                r = T[0][1].fuse(*[t[1] for t in T[1:]]).clean()
                first = T[0][0]
                B = [b for b in B if not any(b is t for t in T)] + [[first, x] for x in r.Solids()]
            else:
                G = ev(d["targets"])
                assert G, "no targets " + i
                new = []
                for g in G:
                    new += [[g[0], x] for x in g[1].cut(*[t[1] for t in T]).clean().Solids()]
                B = [b for b in B if not any(b is t for t in T + G)] + new
        elif k == "opPattern":
            for t in d["transforms"]:
                for b in ev(d["entities"]):
                    B.append([i, b[1].translate(V(*t))])
        elif k == "opTransform":
            for b in ev(d["bodies"]):
                b[1] = b[1].translate(V(*d["transform"]))
    return B, info


def one(c):
    n, d = c["n"], c["d"]
    E = []
    if c.get("err"):
        return n, [] if n.startswith("ERR") and "REGEN" in c["err"] else [c["err"]], 0, []
    if n.startswith("ERR"):
        return n, ["expected an error"], 0, []
    try:
        B, info = build(c["ops"])
    except Exception as e:
        return n, [f"{type(e).__name__}: {e}"], 0, []
    if len(B) != 1:
        return n, [f"{len(B)} bodies"], 0, info
    s = B[0][1]
    b = s.BoundingBox()
    H = 7 * d.get("expectHeight", d["heightUnits"])
    top = H + (4.4 if d["hasLip"] else 0)
    w = d["wallThickness"]
    if not s.isValid():
        E.append("invalid")
    dx, dy, dz = d["offsetX"] * 21, d["offsetY"] * 21, d.get("expectOffset", d["offsetZ"]) * 7
    for g, x in zip(
        (b.xmin, b.ymin, b.zmin, b.xmax, b.ymax, b.zmax),
        (dx - 20.75, dy - 20.75, dz, dx + 42 * d["cellsX"] - 21.25, dy + 42 * d["cellsY"] - 21.25, dz + top),
    ):
        if abs(g - x) > 2e-3:
            E.append(f"bbox {g:.3f} want {x:.3f}")
    inside = lambda x, y, z: s.isInside(V(x + dx, y + dy, z + dz), 1e-6)

    def want(p, v, m):
        if inside(*p) != v:
            E.append(m + str([round(t, 2) for t in p]))

    plain = not n.startswith("FULL")
    if d["style"] != "SOLID" and H > 7.1:
        y = -10 if n.startswith("label25") else 2.7 if n.endswith("both") else 5.3 if not plain else 3.1
        sup = max(1.9 - w, 0) if d["hasLip"] else 0
        z = 7 + (H - 7 - sup) * 0.9  # above the floor fillet, below the lip support
        if H - 7 - sup > 0.25:
            want((-20.75 + w - 0.03, y, z), True, "wall thin")
            want((-20.75 + w + 0.03, y, z), False, "wall thick")
    if d["style"] == "CLASSIC" and H >= 10.5 and not n.startswith("label25"):
        f = d["insideFillet"]
        edges = [-20.75 + w] + ([21 + d["dividerThickness"] / 2] if n.startswith("FULL") else [])
        for x in edges:
            if f:
                want((x + 0.1 * f, 8.3, 7 + 0.1 * f), True, "fillet missing")
                want((x + 0.5 * f, 8.3, 7 + 0.5 * f), False, "fillet too big")
            else:
                want((x + 0.05, 8.3, 7.05), False, "fillet not off")
    if n in ("fillet-default", "fillet-off", "fillet-2"):
        # Vertical corners: where dividers cross, and where a divider meets the outer wall
        f, t = 1.2 * d["insideFillet"], d["dividerThickness"] / 2
        for sx in (-1, 1):
            for x, y, sy in ((sx * t, t, 1), (sx * t, -t, -1), (sx * t, 20.75 - w, -1), (sx * t, w - 20.75, 1)):
                if f:
                    want((x + sx * 0.2 * f, y + sy * 0.2 * f, 14), True, "corner missing")
                    want((x + sx * 0.4 * f, y + sy * 0.4 * f, 14), False, "corner too big")
                else:
                    want((x + sx * 0.05, y + sy * 0.05, 14), False, "corner not off")
    if d["style"] == "LIGHT":
        want((5.3, 3.3, w - 0.03), True, "floor thin")
        want((5.3, 3.3, w + 0.03), False, "floor thick")
    elif not d["hasMagnets"] and not d["hasScoop"]:
        want((3.3, 2.2, 6.97), True, "floor")
    if d["style"] == "CLASSIC" and H > 7.1:
        want(
            (2.71, 5.42, 7.03) if n.endswith("both") else (1.93 if n.endswith("narrow") else 3.3 if not d["hasScoop"] else 5.3, -10 if n.startswith("label25") else 6.1, 7.03),
            False,
            "floor high",
        )
        nc = (d["countX"] if d["divideX"] else 1) * (d["countY"] if d["divideY"] else 1)
        zz = H - 0.02 if d["hasLabel"] is False else 7.02 + min(0.3, (H - 7) / 4)
        sec = s.intersect(Face.makePlane(400, 400, V(dx + 20, dy + 20, zz + dz), V(0, 0, 1)))
        got = sum(len(f.innerWires()) for f in sec.Faces())
        if got != nc:
            E.append(f"compartments {got} want {nc}")
    if n.startswith("FULL") and H > 7:
        t = d["dividerThickness"]
        z = 7 + min(1, (H - 7) * 0.3)
        for k in (-1, 1):
            want((21 + k * (t / 2 - 0.03), 8.3, z), True, "divider thin")
            want((21 + k * (t / 2 + 0.03), 8.3, z), False, "divider thick")
        want((8.3, 21 + t / 2 - 0.03, z), True, "dividerY thin")
        want((8.3, 21 - t / 2 + 0.03, z), True, "dividerY thin")
        if H - d["labelDepth"] >= z:
            want((8.3, 21 - t / 2 - 0.03, z), False, "dividerY thick")
    if "expectNote" in d:
        want((3.3, 2.2, H - 0.01), True, "no pocket")
        if not any(d["expectNote"] in i for i in info):
            E.append("missing note")
    if d["hasScrews"] and not d["hasMagnets"]:
        r, q = d["expectScrew"] / 2, d["screwDepth"]
        want((13 + r - 0.03, 13, q - 0.03), False, "screw")
        want((13 + r + 0.03, 13, q - 0.03), True, "screw")
        want((13, 13, q + 0.03), True, "screw depth")
    if d["hasMagnets"]:
        r, q = (d["magnetDiameter"] + d["magnetClearance"]) / 2, d["magnetDepth"]
        want((13 + r - 0.03, 13, q / 2), False, "magnet")
        want((13 + r + 0.03, 13, q / 2), True, "magnet")
        want((13 + (1.6 if d["hasScrews"] else 0), 13, q + 0.03), True, "magnet depth")
    if d["hasLip"] and dz == 0:
        up = s.translate(V(0, 0, H))
        v = s.intersect(up).Volume()
        if v > 1e-3:
            E.append(f"stack interference {v:.4f}")
        lo = s.translate(V(0, 0, H - 0.45))
        if s.intersect(lo).Volume() < 1e-3:
            E.append("stack loose")
    if d["hasLabel"] and not any("label" in i for i in info):
        bk = 20.75 + 42 * (d["cellsY"] - 1) - w
        t = min(d["labelDepth"], 99)
        x = 5.3
        zt = H - d["labelDrop"]
        want((x, bk - t * 0.5, zt - 0.05), True, "label")
        want((x, bk - t * 0.5, zt + 0.05), False, "above label")
    return n, E, s.Volume(), info


if __name__ == "__main__":
    trace = subprocess.run(["node", os.path.join(HERE, "trace.js"), FEATURE], capture_output=True, text=True)
    if trace.returncode:
        sys.exit(trace.stderr)
    C = [c for c in json.loads(trace.stdout) if len(sys.argv) < 2 or sys.argv[1] in c["n"]]
    if not C:
        sys.exit("no matching cases")
    with Pool(max(1, min(8, (os.cpu_count() or 4) - 2))) as p:
        R = p.map(one, C, chunksize=1)
    bad = [r for r in R if r[1]]
    for r in bad:
        print("FAIL", r[0], str(r[1])[:200])
    print(len(R) - len(bad), "passed of", len(R))
    sys.exit(1 if bad else 0)
