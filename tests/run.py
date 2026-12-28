"""Geometry tests for the bin and base features.

trace.js records the operations a feature performs for each test case. This script rebuilds them
with CadQuery and measures the result: outside dimensions, wall, divider and floor thickness,
compartment count, holes, whether bins stack without colliding, and whether they fit the base.

Usage: python tests/run.py [text]    (only run cases whose name contains the text)
"""

import itertools, json, os, subprocess, sys
from multiprocessing import Pool
from OCP.BRepClass3d import BRepClass3d_SolidClassifier
from OCP.TopAbs import TopAbs_IN
from OCP.gp import gp_Pnt
from cadquery import Compound, Vector as V, Edge, Wire, Face, Solid, Plane

HERE = os.path.dirname(os.path.abspath(__file__))
FEATURES = {k: os.path.join(HERE, "..", f"gfmk2-{k}.fs") for k in ("bin", "base")}


def trace(kind):
    cmd = ["node", os.path.join(HERE, "trace.js"), FEATURES[kind], os.path.join(HERE, f"{kind}-cases.js")]
    result = subprocess.run(cmd, capture_output=True, text=True)
    if result.returncode:
        sys.exit(result.stderr)
    return json.loads(result.stdout)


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


def best_split(cells, before, after, bed):
    """Fewest pieces that fit the bed, and the shortest possible longest piece, by trying every split."""
    for count in range(1, cells + 1):
        longest = []
        for cuts in itertools.combinations(range(1, cells), count - 1):
            edges = (0, *cuts, cells)
            lengths = [42 * (b - a) for a, b in zip(edges, edges[1:])]
            lengths[0] += before
            lengths[-1] += after
            longest.append(max(lengths))
        if min(longest) <= bed:
            return count, min(longest)


def check_base(c):
    n, d = c["n"], c["d"]
    E = []
    if c.get("err"):
        return n, [] if n.startswith("ERR") and "REGEN" in c["err"] else [c["err"]], 0, []
    if n.startswith("ERR"):
        return n, ["expected an error"], 0, []
    try:
        B, info = build(c["ops"])
        foot = build(c["bin"])[0][0][1]
    except Exception as e:
        return n, [f"{type(e).__name__}: {e}"], 0, []
    dx, dy, dz = d["offsetX"] * 21, d["offsetY"] * 21, d.get("expectOffset", d["offsetZ"]) * 7
    pieces = [b[1].translate(V(-dx, -dy, -dz)) for b in B]
    if not all(p.isValid() for p in pieces):
        E.append("invalid")
    s = Compound.makeCompound(pieces)
    l, r, f, b = [d["filler" + k] if d["hasFiller"] else 0 for k in ("Left", "Right", "Front", "Back")]
    x0, y0, x1, y1 = -21 - l, -21 - f, 42 * d["cellsX"] - 21 + r, 42 * d["cellsY"] - 21 + b
    bottom = -d["magnetDepth"] - 1 if d["hasMagnets"] else 0
    bb = s.BoundingBox()
    for g, x in zip((bb.xmin, bb.ymin, bb.zmin, bb.xmax, bb.ymax, bb.zmax), (x0, y0, bottom, x1, y1, 4.6)):
        if abs(g - x) > 2e-3:
            E.append(f"bbox {g:.3f} want {x:.3f}")

    # One classifier per piece: much faster than isInside, which starts over for every point
    classifiers = [(q, q.BoundingBox(), BRepClass3d_SolidClassifier(q.wrapped)) for q in pieces]

    def inside(p):
        for _, box, classifier in classifiers:
            if box.xmin <= p[0] <= box.xmax and box.ymin <= p[1] <= box.ymax:
                classifier.Perform(gp_Pnt(*p), 1e-6)
                if classifier.State() == TopAbs_IN:
                    return True
        return False

    def filled(p):
        """Whether there is material around the point, measured by volume."""
        cube = Solid.makeBox(0.02, 0.02, 0.02, V(*(t - 0.01 for t in p)))
        return sum(q.intersect(cube).Volume() for q in pieces) > cube.Volume() / 2

    def want(p, v, m):
        # The classifier is wrong at a few unlucky points, so confirm a mismatch by volume
        if inside(p) != v and filled(p) != v:
            E.append(m + str([round(t, 2) for t in p]))

    for sx, sy, x, y in ((1, 1, x0, y0), (-1, 1, x1, y0), (1, -1, x0, y1), (-1, -1, x1, y1)):
        want((x + sx * 1.0, y + sy * 1.0, 0.1), not d["hasRoundedCorners"], "corner")
        want((x + sx * 1.3, y + sy * 1.3, 0.1), True, "corner cut too deep")
    for i in range(d["cellsX"]):
        for j in range(d["cellsY"]):
            cx, cy = 42 * i, 42 * j
            for z in (bottom + 0.05, -0.05, 0.05):
                want((cx, cy, z), False, "not open")
            # Pocket wall at each height of the profile
            for z, inset in ((0.35, 2.5), (1.6, 2.15), (3.5, 1.15)):
                for k in (-1, 1):
                    want((cx + k * (21 - inset - 0.03), cy, z), False, "pocket narrow")
                    want((cx + k * (21 - inset + 0.03), cy, z), True, "pocket wide")
                    want((cx, cy + k * (21 - inset - 0.03), z), False, "pocket narrow")
                    want((cx, cy + k * (21 - inset + 0.03), z), True, "pocket wide")
            if d["hasMagnets"]:
                rad, q = (d["magnetDiameter"] + d["magnetClearance"]) / 2, d["magnetDepth"]
                for kx in (-1, 1):
                    for ky in (-1, 1):
                        hx, hy = cx + 13 * kx, cy + 13 * ky
                        want((hx - kx * (rad - 0.03), hy, -q + 0.03), False, "magnet")
                        want((hx - kx * (rad + 0.03), hy, -q + 0.03), True, "magnet")
                        want((hx - kx * (rad + 1.77), hy, -0.03), True, "holder thin")
                        want((hx - kx * (rad + 1.83), hy, -0.03), False, "holder thick")
                        want((hx - kx * (rad / 2 - 0.03), hy, bottom + 0.03), False, "push hole")
                        want((hx - kx * (rad / 2 + 0.03), hy, bottom + 0.03), True, "push hole")
                        want((hx - kx * rad * 0.8, hy, -q - 0.03), True, "magnet floor")
    # Filler space is solid right up to the pockets of the cells, or has its own pocket if it is wide enough
    for size, x, y, ix, iy in ((l, x0, 0, 1, 0), (r, x1, 0, -1, 0), (f, 0, y0, 0, 1), (b, 0, y1, 0, -1)):
        if size:
            has_pocket = not d["hasSolidFiller"] and size >= 10
            for z in (bottom + 0.05, 0.05, 1.6, 4.55):
                if has_pocket:
                    want((x + ix * 2, y + iy * 2, 1.6), True, "filler wall")
                    want((x + ix * size / 2, y + iy * size / 2, z), False, "filler not open")
                    continue
                for k in (0.05, size / 2, size - 0.05):
                    want((x + ix * k, y + iy * k, z), True, "filler")
    # A bin fits in the first and last cell, with a little play to the sides and none below
    for i, j in {(0, 0), (d["cellsX"] - 1, d["cellsY"] - 1)}:
        at = lambda x, y, z: sum(q.intersect(foot.translate(V(42 * i + x, 42 * j + y, z))).Volume() for q in near)
        near = [q for q in pieces if q.BoundingBox().xmin < 42 * i < q.BoundingBox().xmax and q.BoundingBox().ymin < 42 * j < q.BoundingBox().ymax]
        for x, y in ((0, 0), (0.24, 0), (-0.24, 0), (0, 0.24), (0, -0.24)):
            if at(x, y, 0) > 1e-3:
                E.append(f"bin collides at {x}, {y}")
        for x, y in ((0.3, 0), (-0.3, 0), (0, 0.3), (0, -0.3)):
            if at(x, y, 0) < 1e-3:
                E.append(f"bin loose at {x}, {y}")
        if d["hasMagnets"] and at(0, 0, -0.05) < 1e-3:
            E.append("bin does not rest on the magnet holders")
    # Pieces: as few as possible, as equal as possible, cut between grid cells, each with its own name
    boxes = [p.BoundingBox() for p in pieces]
    counts = []
    for lo, hi, cells, before, after, bed in (("xmin", "xmax", d["cellsX"], l, r, d["bedX"]), ("ymin", "ymax", d["cellsY"], f, b, d["bedY"])):
        spans = sorted({(round(getattr(q, lo), 2) + 0.0, round(getattr(q, hi), 2) + 0.0) for q in boxes})
        got = len(spans), max(e - s for s, e in spans)
        want_split = best_split(cells, before, after, bed) if d["hasSplit"] else (1, 42 * cells + before + after)
        if got[0] != want_split[0] or abs(got[1] - want_split[1]) > 0.02:
            E.append(f"split {got} want {want_split}")
        for (_, end), (start, _) in zip(spans, spans[1:]):
            if abs(end - start) > 0.02 or abs((start + 21) / 42 - round((start + 21) / 42)) > 1e-3:
                E.append(f"bad seam {end} {start}")
        counts.append(len(spans))
    names = {o["v"] for o in c["ops"] if o["op"] == "name"}
    if not len(pieces) == len(names) == counts[0] * counts[1]:
        E.append(f"{len(pieces)} pieces, {len(names)} names")
    return n, E, s.Volume(), info


def one(c):
    if "bin" in c:
        return check_base(c)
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
    bins, bases = trace("bin"), trace("base")
    foot = next(c["ops"] for c in bins if c["n"] == "fillet-off")  # a 1x1 bin
    C = [c for c in bins + [{**c, "bin": foot} for c in bases] if len(sys.argv) < 2 or sys.argv[1] in c["n"]]
    if not C:
        sys.exit("no matching cases")
    with Pool(max(1, min(8, (os.cpu_count() or 4) - 2))) as p:
        R = p.map(one, C, chunksize=1)
    bad = [r for r in R if r[1]]
    for r in bad:
        print("FAIL", r[0], str(r[1])[:200])
    print(len(R) - len(bad), "passed of", len(R))
    sys.exit(1 if bad else 0)
