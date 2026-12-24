"""Miibot glTF -> Unity OBJ, merging all 3 surface layers and decimating with quadric edge collapse.

- The glTF splits the robot's surface into 3 complementary mesh layers (262k tris total); all are merged.
- Vertices are welded by position (the layers share exact border vertices), giving one closed surface.
- Simplification is a Garland-Heckbert quadric edge-collapse with endpoint placement and per-corner UVs, so
  texture seams survive the collapse and the baked texture stays crisp.
- Axes: glTF (X right, Y depth, Z up) -> Unity OBJ (X right, Y up, Z forward = -glTF Y).
Usage: python tools/convert_miibot.py [targetTris]   (default 48000)
"""
import heapq, json, os, sys, time
import numpy as np
from PIL import Image

BASE = r"Assets/Models/miibot_3d_model"
OUT = os.path.join(BASE, "obj")
os.makedirs(OUT, exist_ok=True)
TARGET_TRIS = int(sys.argv[1]) if len(sys.argv) > 1 else 48000

g = json.load(open(os.path.join(BASE, "scene.gltf"), encoding="utf-8"))
buf = open(os.path.join(BASE, "scene.bin"), "rb").read()
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def acc(i):
    a = g["accessors"][i]
    bv = g["bufferViews"][a["bufferView"]]
    dt = np.dtype(CT[a["componentType"]])
    n = NC[a["type"]]
    off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = bv.get("byteStride") or dt.itemsize * n
    if stride == dt.itemsize * n:
        return np.frombuffer(buf, dtype=dt, count=a["count"] * n, offset=off).reshape(a["count"], n)
    return np.array([np.frombuffer(buf, dtype=dt, count=n, offset=off + k * stride) for k in range(a["count"])])


def to_unity(v):
    out = np.empty_like(v)
    out[:, 0] = v[:, 0]
    out[:, 1] = v[:, 2]
    out[:, 2] = -v[:, 1]
    return out


# ---- 1. merge all layers ---------------------------------------------------
P_list, UV_list, F_list, layer_tris, offset = [], [], [], [], 0
for mi, mesh in enumerate(g["meshes"]):
    for pr in mesh["primitives"]:
        p = to_unity(acc(pr["attributes"]["POSITION"]).astype(np.float64))
        uv = acc(pr["attributes"]["TEXCOORD_0"]).astype(np.float64).copy()
        uv[:, 1] = 1.0 - uv[:, 1]
        f = acc(pr["indices"]).reshape(-1, 3).astype(np.int64) + offset
        P_list.append(p); UV_list.append(uv); F_list.append(f)
        layer_tris.append(len(f)); offset += len(p)
P0 = np.concatenate(P_list); UV0 = np.concatenate(UV_list); F0 = np.concatenate(F_list)
raw_tris = len(F0)
print("merged layers:", layer_tris, "verts", len(P0), "tris", raw_tris)

# weld by position only (joins layer borders and UV-seam duplicates into one watertight surface)
key = np.round(P0, 4)
uniq, first_idx, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
P = P0[first_idx]
F = inv[F0]
FUV = UV0[F0]  # per-corner UVs (M, 3, 2)
alive_face = (F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])
F = F[alive_face]; FUV = FUV[alive_face]
_, kf = np.unique(np.sort(F, axis=1), axis=0, return_index=True)
keep = np.sort(kf)
F = F[keep]; FUV = FUV[keep]
print("welded: verts", len(P), "tris", len(F))


# ---- 2. quadric edge collapse with per-corner UVs --------------------------
def decimate(P, F, FUV, target):
    t0 = time.time()
    N = len(P)
    faces = [list(f) for f in F]
    fuv = [u.copy() for u in FUV]
    faces_of = [set() for _ in range(N)]
    qa = np.zeros((N, 3, 3)); qb = np.zeros((N, 3)); qc = np.zeros(N)
    fnorm = np.zeros((len(faces), 3))
    for fi, (a, b, c) in enumerate(faces):
        faces_of[a].add(fi); faces_of[b].add(fi); faces_of[c].add(fi)
        n = np.cross(P[b] - P[a], P[c] - P[a])
        ln = np.linalg.norm(n)
        if ln < 1e-12:
            continue
        n = n / ln
        area = 0.5 * ln
        d = -float(n @ P[a])
        w = area * np.outer(n, n)
        for v in (a, b, c):
            qa[v] += w; qb[v] += area * d * n; qc[v] += area * d * d
        fnorm[fi] = n

    alive = np.ones(N, bool)
    dead_face = np.zeros(len(faces), bool)

    def qerr_edge(a, b):
        pa = P[a]; pb = P[b]
        ea = pa @ qa[a] @ pa + 2 * qb[a] @ pa + qc[a] + pa @ qa[b] @ pa + 2 * qb[b] @ pa + qc[b]
        eb = pb @ qa[b] @ pb + 2 * qb[b] @ pb + qc[b] + pb @ qa[a] @ pb + 2 * qb[a] @ pb + qc[a]
        if ea <= eb:
            return max(ea, 0.0), a, b
        return max(eb, 0.0), b, a

    heap = []
    edges = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    edges = np.unique(np.sort(edges, axis=1), axis=0)
    for a, b in edges:
        cost, s, r = qerr_edge(int(a), int(b))
        heapq.heappush(heap, (cost, int(a), int(b), s, r))

    def push_all_live_edges():
        seen = set()
        for fi, f in enumerate(faces):
            if dead_face[fi]:
                continue
            for k in range(3):
                a2, b2 = f[k], f[(k + 1) % 3]
                key2 = (a2, b2) if a2 < b2 else (b2, a2)
                if key2 in seen:
                    continue
                seen.add(key2)
                c2, s2, r2 = qerr_edge(a2, b2)
                heapq.heappush(heap, (c2, int(key2[0]), int(key2[1]), s2, r2))

    tri_count = len(faces)
    rejected = 0
    while tri_count > target:
        if not heap:
            # Every live edge is queued initially or re-queued when a neighbouring collapse moves an endpoint.
            # If the heap runs dry, the remaining edges were all rejected for flipped normals; rebuilding it in a
            # loop made low-poly targets crawl, so settle for the current triangle count.
            break
        cost, a, b, s, r = heapq.heappop(heap)
        if not alive[s] or not alive[r]:
            continue
        ps = P[s]
        ok = True
        for fi in faces_of[r]:
            if dead_face[fi]:
                continue
            f = faces[fi]
            if s in f:
                continue
            o1, o2 = [x for x in f if x != r]
            n_new = np.cross(P[o1] - ps, P[o2] - ps)
            ln = np.linalg.norm(n_new)
            if ln < 1e-14 or np.dot(n_new / ln, fnorm[fi]) < 0.02:
                ok = False
                break
        if not ok:
            rejected += 1
            continue
        # collapse r -> s; corner UVs stay attached to their face corner
        for fi in list(faces_of[r]):
            if dead_face[fi]:
                continue
            f = faces[fi]
            faces_of[r].discard(fi)
            if s in f:
                dead_face[fi] = True
                tri_count -= 1
                for v in f:
                    faces_of[v].discard(fi)
                continue
            for k in range(3):
                if f[k] == r:
                    f[k] = s
            faces_of[s].add(fi)
            p0, p1, p2 = P[f[0]], P[f[1]], P[f[2]]
            n = np.cross(p1 - p0, p2 - p0)
            ln = np.linalg.norm(n)
            if ln > 1e-14:
                fnorm[fi] = n / ln
        qa[s] += qa[r]; qb[s] += qb[r]; qc[s] += qc[r]
        alive[r] = False
        neigh = set()
        for fi in faces_of[s]:
            if dead_face[fi]:
                continue
            for v in faces[fi]:
                if v != s:
                    neigh.add(v)
        faces_of[r] = set()
        for v in neigh:
            if alive[v]:
                c2, s2, r2 = qerr_edge(s, v)
                heapq.heappush(heap, (c2, int(min(s, v)), int(max(s, v)), s2, r2))
    used = np.zeros(N, bool)
    kept_faces, kept_uv = [], []
    for fi, f in enumerate(faces):
        if dead_face[fi]:
            continue
        kept_faces.append(f); kept_uv.append(fuv[fi])
        for v in f:
            used[v] = True
    remap = -np.ones(N, np.int64)
    remap[used] = np.arange(int(used.sum()))
    F2 = remap[np.array(kept_faces, dtype=np.int64)]
    FUV2 = np.array(kept_uv, dtype=np.float64)
    P2 = P[used]
    print("decimated: tris %d -> %d, verts %d, rejected %d, %.1fs" % (len(F), len(F2), len(P2), rejected, time.time() - t0))
    return P2, FUV2, F2


P2, FUV2, F2 = decimate(P, F, FUV, TARGET_TRIS)

# vertex normals for OBJ (area weighted)
N2 = np.zeros_like(P2)
fn = np.cross(P2[F2[:, 1]] - P2[F2[:, 0]], P2[F2[:, 2]] - P2[F2[:, 0]])
for k in range(3):
    np.add.at(N2, F2[:, k], fn)
ln = np.linalg.norm(N2, axis=1); ln[ln < 1e-12] = 1.0; N2 /= ln[:, None]

# ---- 3. write OBJ (per-corner vt so UV seams stay sharp) -------------------
obj_path = os.path.join(OUT, "Miibot.obj")
with open(obj_path, "w", encoding="ascii", newline="\n") as f:
    f.write("# Miibot 3D Model by itsmejhade (CC-BY-4.0), merged layers + quadric edge collapse\n")
    f.write("o Miibot\n")
    np.savetxt(f, P2, fmt="v %.5f %.5f %.5f")
    np.savetxt(f, N2, fmt="vn %.4f %.4f %.4f")
    np.savetxt(f, FUV2.reshape(-1, 2), fmt="vt %.5f %.5f")
    lines = []
    for fi in range(len(F2)):
        a, b, c = F2[fi]
        t0, t1, t2 = fi * 3 + 1, fi * 3 + 2, fi * 3 + 3
        lines.append("f %d/%d/%d %d/%d/%d %d/%d/%d" % (a + 1, t0, a + 1, b + 1, t1, b + 1, c + 1, t2, c + 1))
    f.write("\n".join(lines) + "\n")

mn2 = P2.min(0); mx2 = P2.max(0)
meta = {
    "name": "Miibot",
    "source": "https://sketchfab.com/3d-models/miibot-3d-model-7606b66321934033a5dcfecf0f7925e5",
    "author": "itsmejhade",
    "license": "CC-BY-4.0",
    "sourceTris": int(raw_tris),
    "tris": int(len(F2)),
    "verts": int(len(P2)),
    "simplify": {"method": "quadric edge collapse (endpoint placement, per-corner UV)", "targetTris": TARGET_TRIS},
    "boundsMin": [round(float(v), 4) for v in mn2],
    "boundsMax": [round(float(v), 4) for v in mx2],
    "heightUnits": round(float(mx2[1] - mn2[1]), 4),
    "widthUnits": round(float(mx2[0] - mn2[0]), 4),
    "depthUnits": round(float(mx2[2] - mn2[2]), 4),
    "baseColor": "Assets/Models/miibot_3d_model/textures/Material.001_baseColor.jpeg",
    "prefabHeightMeters": 0.30,
}
json.dump(meta, open(os.path.join(OUT, "miibot_meta.json"), "w", encoding="utf-8"), indent=2, ensure_ascii=False)
print("wrote", obj_path, os.path.getsize(obj_path) // 1024, "KB; bounds", meta["boundsMin"], meta["boundsMax"])


# ---- 4. preview render -----------------------------------------------------
def preview(Pv, FUVv, Fv, path, size=300):
    tex = np.asarray(Image.open(os.path.join(BASE, "textures/Material.001_baseColor.jpeg")).convert("RGB"))
    TH, TW = tex.shape[:2]
    img = np.zeros((size, size, 3), np.uint8); zb = np.full((size, size), -1e9, np.float32)
    sx = (Pv[:, 0] + 0.86) / 1.72 * (size - 1)
    sy = (1.02 - Pv[:, 1]) / 2.04 * (size - 1)
    order = np.argsort(Pv[Fv, 2].mean(1))
    for fi in order:
        a, b, c = Fv[fi]
        x0, y0, z0 = sx[a], sy[a], Pv[a, 2]; x1, y1, z1 = sx[b], sy[b], Pv[b, 2]; x2, y2, z2 = sx[c], sy[c], Pv[c, 2]
        xmin = int(max(0, min(x0, x1, x2))); xmax = int(min(size - 1, max(x0, x1, x2)))
        ymin = int(max(0, min(y0, y1, y2))); ymax = int(min(size - 1, max(y0, y1, y2)))
        if xmax < xmin or ymax < ymin: continue
        xs, ys = np.meshgrid(np.arange(xmin, xmax + 1), np.arange(ymin, ymax + 1))
        d = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(d) < 1e-9: continue
        w0 = ((y1 - y2) * (xs - x2) + (x2 - x1) * (ys - y2)) / d
        w1 = ((y2 - y0) * (xs - x2) + (x0 - x2) * (ys - y2)) / d
        w2 = 1 - w0 - w1
        m = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
        if not m.any(): continue
        depth = w0 * z0 + w1 * z1 + w2 * z2
        sub = zb[ymin:ymax + 1, xmin:xmax + 1]
        upd = m & (depth > sub)
        if not upd.any(): continue
        uv = FUVv[fi]
        u = w0 * uv[0, 0] + w1 * uv[1, 0] + w2 * uv[2, 0]
        v = w0 * uv[0, 1] + w1 * uv[1, 1] + w2 * uv[2, 1]
        tu = np.clip(((u[upd] % 1.0)) * TW, 0, TW - 1).astype(int)
        tv = np.clip(((1.0 - (v[upd] % 1.0))) * TH, 0, TH - 1).astype(int)
        sub[upd] = depth[upd]
        img[ymin:ymax + 1, xmin:xmax + 1][upd] = tex[tv, tu]
    Image.fromarray(img).save(path)


if os.path.isdir("Library/StarforgeQa"):
    preview(P, FUV[:], F, "Library/StarforgeQa/miibot_preview_before.png")
    preview(P2, FUV2, F2, "Library/StarforgeQa/miibot_preview_after.png")
    print("previews written")
