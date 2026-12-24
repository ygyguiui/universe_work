"""Convert the downloaded Robotic Prosthetic Arm glTF into rig-friendly rigid OBJ parts.

Every mesh part of this model is skinned to a single bone (rigid robotic segments), so each part is baked into
joint-local space and can be re-assembled in Unity under the exported bone hierarchy without a SkinnedMeshRenderer.
Run from the project root:  python tools/convert_prosthetic_arm.py
"""
import json
import math
import os
import struct

BASE = "Assets/Models/robotic_prosthetic_arm/"
OUT_DIR = BASE + "obj"
FIST_TIME = 3.5


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    g = json.load(open(BASE + "scene.gltf", encoding="utf-8"))
    buf = open(BASE + "scene.bin", "rb").read()
    nodes = g["nodes"]
    comp = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
    ncomp = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

    def read_acc(i):
        a = g["accessors"][i]
        bv = g["bufferViews"][a["bufferView"]]
        fmt, sz = comp[a["componentType"]]
        n = ncomp[a["type"]]
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        stride = bv.get("byteStride") or sz * n
        res = []
        for k in range(a["count"]):
            vals = struct.unpack_from("<" + fmt * n, buf, off + k * stride)
            res.append(vals if n > 1 else vals[0])
        return res

    def mat_from_trs(t, q, s):
        x, y, z, w = q
        r = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
             [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
             [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
        return [[r[row][c] * s[c] for c in range(3)] + [t[row]] for row in range(3)] + [[0, 0, 0, 1]]

    def mul(a, b):
        return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]

    def inv(m):
        a = [row[:] + [1.0 if i == j else 0.0 for j in range(4)] for i, row in enumerate(m)]
        for c in range(4):
            p = max(range(c, 4), key=lambda r: abs(a[r][c]))
            a[c], a[p] = a[p], a[c]
            d = a[c][c]
            a[c] = [v / d for v in a[c]]
            for r in range(4):
                if r != c:
                    f = a[r][c]
                    a[r] = [a[r][k] - f * a[c][k] for k in range(8)]
        return [row[4:] for row in a]

    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            parent[c] = i

    def node_trs(i):
        n = nodes[i]
        return mat_from_trs(n.get("translation", [0, 0, 0]), n.get("rotation", [0, 0, 0, 1]), n.get("scale", [1, 1, 1]))

    def globalm(i):
        m = node_trs(i)
        while i in parent:
            i = parent[i]
            m = mul(node_trs(i), m)
        return m

    def xform(m, p):
        return (m[0][0] * p[0] + m[0][1] * p[1] + m[0][2] * p[2] + m[0][3],
                m[1][0] * p[0] + m[1][1] * p[1] + m[1][2] * p[2] + m[1][3],
                m[2][0] * p[0] + m[2][1] * p[1] + m[2][2] * p[2] + m[2][3])

    def xform_dir(m, p):
        return (m[0][0] * p[0] + m[0][1] * p[1] + m[0][2] * p[2],
                m[1][0] * p[0] + m[1][1] * p[1] + m[1][2] * p[2],
                m[2][0] * p[0] + m[2][1] * p[1] + m[2][2] * p[2])

    def norm(v):
        l = math.sqrt(sum(x * x for x in v)) or 1.0
        return (v[0] / l, v[1] / l, v[2] / l)

    skin = g["skins"][0]
    joints = skin["joints"]
    jnames = [nodes[j]["name"] for j in joints]
    ibm_raw = read_acc(skin["inverseBindMatrices"])
    ibms = [[[ibm_raw[j][c * 4 + r] for c in range(4)] for r in range(4)] for j in range(len(joints))]
    arm_i = [i for i, n in enumerate(nodes) if n.get("name") == "Armature"][0]
    arm_inv = inv(globalm(arm_i))

    parts = []
    gmin, gmax = [1e9] * 3, [-1e9] * 3
    hmin, hmax = [1e9] * 3, [-1e9] * 3
    for m in g["meshes"]:
        name = m["name"]
        pr = m["primitives"][0]
        at = pr["attributes"]
        jdata = read_acc(at["JOINTS_0"])
        wdata = read_acc(at["WEIGHTS_0"])
        tot = {}
        for jj, ww in zip(jdata, wdata):
            for j, w in zip(jj, ww):
                if w > 0.01:
                    tot[j] = tot.get(j, 0) + w
        dom = max(tot.items(), key=lambda kv: kv[1])[0]
        ibm = ibms[dom]
        pos = read_acc(at["POSITION"])
        nrm = read_acc(at["NORMAL"])
        uv = read_acc(at["TEXCOORD_0"])
        idx = read_acc(pr["indices"])
        matname = g["materials"][pr["material"]]["name"]
        lines = ["# converted from robotic_prosthetic_arm / " + name, "o " + name]
        for p in pos:
            q = xform(ibm, p)
            lines.append("v %.5f %.5f %.5f" % q)
            w = xform(arm_inv, p)
            for k in range(3):
                gmin[k] = min(gmin[k], w[k])
                gmax[k] = max(gmax[k], w[k])
            if matname in ("Hand", "Fingers"):
                for k in range(3):
                    hmin[k] = min(hmin[k], w[k])
                    hmax[k] = max(hmax[k], w[k])
        for u, v in uv:
            lines.append("vt %.5f %.5f" % (u, 1.0 - v))
        for n in nrm:
            q = norm(xform_dir(ibm, n))
            lines.append("vn %.5f %.5f %.5f" % q)
        for t in range(0, len(idx), 3):
            a, b, c = idx[t] + 1, idx[t + 1] + 1, idx[t + 2] + 1
            lines.append("f %d/%d/%d %d/%d/%d %d/%d/%d" % (a, a, a, b, b, b, c, c, c))
        with open(os.path.join(OUT_DIR, name + ".obj"), "w", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
        parts.append({"file": name, "bone": jnames[dom], "material": matname, "tris": len(idx) // 3})

    jidx = {j: i for i, j in enumerate(joints)}
    bones = []
    for j in joints:
        n = nodes[j]
        pk = parent.get(j)
        bones.append({
            "name": n["name"],
            "parent": nodes[pk]["name"] if pk in jidx else "",
            "pos": n.get("translation", [0, 0, 0]),
            "rot": n.get("rotation", [0, 0, 0, 1]),
            "scale": n.get("scale", [1, 1, 1]),
        })

    an = g["animations"][0]
    fist = {}
    bone_names = set(b["name"] for b in bones)
    for ch in an["channels"]:
        if ch["target"]["path"] != "rotation":
            continue
        s = an["samplers"][ch["sampler"]]
        name = nodes[ch["target"]["node"]]["name"]
        if name not in bone_names:
            continue
        t = read_acc(s["input"])
        v = read_acc(s["output"])
        best = min(range(len(t)), key=lambda k: abs(t[k] - FIST_TIME))
        fist[name] = list(v[best])

    def tex_uri(ti):
        return g["images"][g["textures"][ti]["source"]]["uri"]

    mats = []
    for mat in g["materials"]:
        pbr = mat.get("pbrMetallicRoughness", {})
        mats.append({
            "name": mat["name"],
            "baseColor": BASE + tex_uri(pbr["baseColorTexture"]["index"]) if "baseColorTexture" in pbr else "",
            "metalRough": BASE + tex_uri(pbr["metallicRoughnessTexture"]["index"]) if "metallicRoughnessTexture" in pbr else "",
            "normal": BASE + tex_uri(mat["normalTexture"]["index"]) if "normalTexture" in mat else "",
            "emissive": BASE + tex_uri(mat["emissiveTexture"]["index"]) if "emissiveTexture" in mat else "",
            "emissiveFactor": mat.get("emissiveFactor", [0, 0, 0]),
            "doubleSided": bool(mat.get("doubleSided", False)),
        })

    # Unity JsonUtility cannot read dictionaries or jagged arrays: flatten the fist pose into parallel arrays.
    fist_bones = [b["name"] for b in bones if b["name"] in fist]
    fist_flat = []
    for b in fist_bones:
        fist_flat.extend(fist[b])

    meta = {
        "name": "robotic_prosthetic_arm",
        "bones": bones,
        "parts": parts,
        "materials": mats,
        "fistBones": fist_bones,
        "fistRotFlat": fist_flat,
        "restBounds": {"min": [round(v, 4) for v in gmin], "max": [round(v, 4) for v in gmax]},
        "handBounds": {"min": [round(v, 4) for v in hmin], "max": [round(v, 4) for v in hmax]},
    }
    with open(os.path.join(OUT_DIR, "hand_meta.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=1)
    print("parts", len(parts), "tris", sum(p["tris"] for p in parts), "bones", len(bones))
    print("restBounds", meta["restBounds"])
    print("handBounds", meta["handBounds"])
    for p in parts:
        print("  %-20s %-12s %-12s %d" % (p["file"], p["bone"], p["material"], p["tris"]))


if __name__ == "__main__":
    main()
