"""Convert the downloaded Sketchfab screwdriver and screw glTF files into simple merged OBJ files.

Run from the project root:  python tools/convert_tool_models.py
Outputs:
  Assets/Models/low_poly_screw_driver/tool.obj   (TheoClarke, CC-BY-4.0)
  Assets/Models/just_a_screw/tool.obj            (XialiMu.Bell, CC-BY-4.0)
"""
import json
import os
import struct

JOBS = [
    ("Assets/Models/low_poly_screw_driver", "tool.obj"),
    ("Assets/Models/just_a_screw", "tool.obj"),
]

COMP = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2), 5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
NCOMP = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def mat_mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def mat_from_trs(t, q, s):
    x, y, z, w = q
    r = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
         [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    return [[r[row][c] * s[c] for c in range(3)] + [t[row]] for row in range(3)] + [[0, 0, 0, 1]]


def mat_from_gltf(m):
    # glTF stores matrices column-major.
    return [[m[c * 4 + r] for c in range(4)] for r in range(4)]


def xform(m, p):
    return (m[0][0] * p[0] + m[0][1] * p[1] + m[0][2] * p[2] + m[0][3],
            m[1][0] * p[0] + m[1][1] * p[1] + m[1][2] * p[2] + m[1][3],
            m[2][0] * p[0] + m[2][1] * p[1] + m[2][2] * p[2] + m[2][3])


def convert(folder, out_name):
    g = json.load(open(os.path.join(folder, "scene.gltf"), encoding="utf-8"))
    buf_path = None
    for b in g.get("buffers", []):
        if "uri" in b:
            buf_path = os.path.join(folder, b["uri"])
            break
    buf = open(buf_path, "rb").read() if buf_path else b""
    nodes = g.get("nodes", [])

    def read_acc(i):
        a = g["accessors"][i]
        bv = g["bufferViews"][a["bufferView"]]
        fmt, sz = COMP[a["componentType"]]
        n = NCOMP[a["type"]]
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        stride = bv.get("byteStride") or sz * n
        res = []
        for k in range(a["count"]):
            vals = struct.unpack_from("<" + fmt * n, buf, off + k * stride)
            res.append(vals if n > 1 else vals[0])
        return res

    def local(i):
        n = nodes[i]
        if "matrix" in n:
            return mat_from_gltf(n["matrix"])
        return mat_from_trs(n.get("translation", [0, 0, 0]), n.get("rotation", [0, 0, 0, 1]), n.get("scale", [1, 1, 1]))

    positions = []
    uvs = []
    faces = []
    roots = g.get("scenes", [{}])[g.get("scene", 0)].get("nodes", list(range(len(nodes))))

    def visit(i, parent):
        m = mat_mul(parent, local(i))
        n = nodes[i]
        if "mesh" in n:
            mesh = g["meshes"][n["mesh"]]
            for pr in mesh.get("primitives", []):
                if pr.get("mode", 4) != 4:
                    continue
                at = pr["attributes"]
                pos = read_acc(at["POSITION"])
                uv = read_acc(at["TEXCOORD_0"]) if "TEXCOORD_0" in at else [(0.0, 0.0)] * len(pos)
                idx = read_acc(pr["indices"]) if "indices" in pr else list(range(len(pos)))
                base = len(positions)
                for p in pos:
                    positions.append(xform(m, p))
                for u in uv:
                    uvs.append((u[0], 1.0 - u[1]))
                for t in range(0, len(idx) - 2, 3):
                    faces.append((base + idx[t] + 1, base + idx[t + 1] + 1, base + idx[t + 2] + 1))
        for c in n.get("children", []):
            visit(c, m)

    ident = [[1 if r == c else 0 for c in range(4)] for r in range(4)]
    for r in roots:
        visit(r, ident)

    lines = [
        "# Converted from Sketchfab glTF: " + folder,
        "# author/license in license.txt next to the source scene.gltf",
        "o " + os.path.splitext(out_name)[0],
    ]
    for p in positions:
        lines.append("v %.6f %.6f %.6f" % p)
    for u in uvs:
        lines.append("vt %.6f %.6f" % u)
    for a, b, c in faces:
        lines.append("f %d/%d %d/%d %d/%d" % (a, a, b, b, c, c))
    out = os.path.join(folder, out_name)
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    minp = [min(p[k] for p in positions) for k in range(3)]
    maxp = [max(p[k] for p in positions) for k in range(3)]
    size = [maxp[k] - minp[k] for k in range(3)]
    print("%s -> %s | verts=%d tris=%d size=%.3f x %.3f x %.3f" % (folder, out, len(positions), len(faces), size[0], size[1], size[2]))


if __name__ == "__main__":
    for folder, name in JOBS:
        convert(folder, name)
