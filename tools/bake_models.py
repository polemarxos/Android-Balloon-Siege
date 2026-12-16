"""Bakes Kenney glTF models (CC0) into a tiny binary format the game reads from Resources.

Why: the game draws everything into a few batched meshes with its own lit shader, so each model is
turned into plain triangles with a colour per vertex (sampled from the model's colour-map texture or
material colour). Rigged characters keep one part per bone plus their animations, sampled at 30 fps
as one 3x4 matrix per bone and frame (Kenney's mini characters are rigidly skinned, one bone per vertex).

Coordinates are converted from glTF (right-handed) to Unity (left-handed) by mirroring x.

Usage: python3 tools/bake_models.py <folder with the unzipped Kenney kits>
Writes Assets/BalloonSiege/Resources/Models/<name>.bytes
"""
import json
import os
import struct
import sys

import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "BalloonSiege", "Resources", "Models")
FPS = 30.0

COMP = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NCOMP = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Gltf:
    def __init__(self, path):
        self.dir = os.path.dirname(path)
        data = open(path, "rb").read()
        if data[:4] == b"glTF":
            jl = struct.unpack("<I", data[12:16])[0]
            self.j = json.loads(data[20:20 + jl])
            off = 20 + jl
            self.bins = [data[off + 8: off + 8 + struct.unpack("<I", data[off:off + 4])[0]]] if off < len(data) else []
        else:
            self.j = json.loads(data)
            self.bins = []
        for i, b in enumerate(self.j.get("buffers", [])):
            if "uri" in b:
                uri = b["uri"]
                if i < len(self.bins):
                    continue
                self.bins.append(open(os.path.join(self.dir, uri), "rb").read())
        self.images = {}

    def acc(self, i):
        a = self.j["accessors"][i]
        bv = self.j["bufferViews"][a["bufferView"]]
        buf = self.bins[bv.get("buffer", 0)]
        dt = np.dtype(COMP[a["componentType"]])
        n = NCOMP[a["type"]]
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        stride = bv.get("byteStride", 0)
        cnt = a["count"]
        if not stride or stride == dt.itemsize * n:
            arr = np.frombuffer(buf, dtype=dt, count=cnt * n, offset=off).reshape(cnt, n)
        else:
            rows = [np.frombuffer(buf, dtype=dt, count=n, offset=off + k * stride) for k in range(cnt)]
            arr = np.array(rows)
        arr = arr.astype(np.float64) if dt != np.uint32 else arr.astype(np.int64)
        if a.get("normalized"):
            arr = arr / float(np.iinfo(dt).max)
        return arr

    def image(self, tex_index):
        if tex_index in self.images:
            return self.images[tex_index]
        tex = self.j["textures"][tex_index]
        img = self.j["images"][tex["source"]]
        if "uri" in img:
            im = Image.open(os.path.join(self.dir, img["uri"]))
        else:
            bv = self.j["bufferViews"][img["bufferView"]]
            buf = self.bins[bv.get("buffer", 0)]
            import io
            im = Image.open(io.BytesIO(buf[bv.get("byteOffset", 0): bv.get("byteOffset", 0) + bv["byteLength"]]))
        arr = np.asarray(im.convert("RGBA")).astype(np.float64) / 255.0
        self.images[tex_index] = arr
        return arr


def trs(node):
    if "matrix" in node:
        return np.array(node["matrix"], dtype=np.float64).reshape(4, 4).T
    t = node.get("translation", [0, 0, 0])
    r = node.get("rotation", [0, 0, 0, 1])
    s = node.get("scale", [1, 1, 1])
    return compose(t, r, s)


def quat_mat(q):
    x, y, z, w = q
    return np.array([
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
    ])


def compose(t, r, s):
    m = np.eye(4)
    m[:3, :3] = quat_mat(r) @ np.diag(s)
    m[:3, 3] = t
    return m


def slerp(a, b, k):
    a = np.array(a, dtype=np.float64); b = np.array(b, dtype=np.float64)
    d = np.dot(a, b)
    if d < 0:
        b = -b; d = -d
    if d > 0.9995:
        q = a + (b - a) * k
        return q / np.linalg.norm(q)
    th = np.arccos(d)
    return (np.sin((1 - k) * th) * a + np.sin(k * th) * b) / np.sin(th)


def parents_of(j):
    p = {}
    for i, n in enumerate(j["nodes"]):
        for c in n.get("children", []):
            p[c] = i
    return p


def material_colour(g, prim, uv):
    """Colour per vertex: base colour factor times the texture sampled at the vertex's UV."""
    cnt = len(uv) if uv is not None else 0
    mat = g.j["materials"][prim["material"]] if "material" in prim else {}
    pbr = mat.get("pbrMetallicRoughness", {})
    f = np.array(pbr.get("baseColorFactor", [1, 1, 1, 1]), dtype=np.float64)
    if "baseColorTexture" in pbr and uv is not None:
        im = g.image(pbr["baseColorTexture"]["index"])
        h, w = im.shape[:2]
        u = np.mod(uv[:, 0], 1.0); v = np.mod(uv[:, 1], 1.0)
        px = np.clip((u * w).astype(int), 0, w - 1)
        py = np.clip((v * h).astype(int), 0, h - 1)
        col = im[py, px] * f
    else:
        col = np.tile(f, (max(cnt, 1), 1))
    return col


S = np.diag([-1.0, 1.0, 1.0, 1.0])   # glTF -> Unity


def write_model(name, parts, bones, clips, bone_names=None, pivots=None):
    """parts: list of (bone, pos[n,3], nrm[n,3], col[n,4], tris[m]) already in Unity space."""
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, name + ".bytes"), "wb") as f:
        f.write(b"BSM1")
        f.write(struct.pack("<i", len(parts)))
        for bone, p, n, c, t in parts:
            f.write(struct.pack("<ii", bone, len(p)))
            f.write(np.asarray(p, dtype="<f4").tobytes())
            f.write(np.asarray(n, dtype="<f4").tobytes())
            f.write((np.clip(c, 0, 1) * 255 + 0.5).astype(np.uint8).tobytes())
            f.write(struct.pack("<i", len(t)))
            f.write(np.asarray(t, dtype="<i4").tobytes())
        f.write(struct.pack("<i", bones))
        for k in range(bones):
            nb = (bone_names[k] if bone_names else "").encode("utf-8")
            f.write(struct.pack("<i", len(nb))); f.write(nb)
            f.write(np.asarray(pivots[k] if pivots is not None else [0, 0, 0], dtype="<f4").tobytes())
        f.write(struct.pack("<i", len(clips)))
        for cname, frames in clips:
            nb = cname.encode("utf-8")
            f.write(struct.pack("<i", len(nb))); f.write(nb)
            f.write(struct.pack("<fi", FPS, len(frames)))
            for fr in frames:
                for m in fr:
                    f.write(np.asarray(m[:3, :4], dtype="<f4").tobytes())


def flip(p, n, t):
    p = p.copy(); n = n.copy()
    p[:, 0] *= -1; n[:, 0] *= -1
    t = t.reshape(-1, 3)[:, ::-1].reshape(-1)
    return p, n, t


def global_mats(j, local, parents):
    g = {}

    def get(i):
        if i in g:
            return g[i]
        m = local[i]
        if i in parents:
            m = get(parents[i]) @ m
        g[i] = m
        return m
    for i in range(len(j["nodes"])):
        get(i)
    return g


def bake_static(path, name):
    g = Gltf(path)
    j = g.j
    parents = parents_of(j)
    local = {i: trs(n) for i, n in enumerate(j["nodes"])}
    gm = global_mats(j, local, parents)
    P, N, C, T = [], [], [], []
    base = 0
    for i, node in enumerate(j["nodes"]):
        if "mesh" not in node:
            continue
        m = gm[i]
        nm = np.linalg.inv(m[:3, :3]).T
        for prim in j["meshes"][node["mesh"]]["primitives"]:
            pos = g.acc(prim["attributes"]["POSITION"])
            nrm = g.acc(prim["attributes"]["NORMAL"]) if "NORMAL" in prim["attributes"] else np.tile([0, 1, 0], (len(pos), 1))
            uv = g.acc(prim["attributes"]["TEXCOORD_0"]) if "TEXCOORD_0" in prim["attributes"] else None
            col = material_colour(g, prim, uv)
            if "COLOR_0" in prim["attributes"]:
                vc = g.acc(prim["attributes"]["COLOR_0"])
                if vc.shape[1] == 3:
                    vc = np.hstack([vc, np.ones((len(vc), 1))])
                col = col * vc
            if len(col) == 1:
                col = np.tile(col, (len(pos), 1))
            idx = g.acc(prim["indices"]).reshape(-1).astype(np.int64) if "indices" in prim else np.arange(len(pos))
            p4 = np.hstack([pos, np.ones((len(pos), 1))]) @ m.T
            n3 = nrm @ nm.T
            n3 /= np.maximum(np.linalg.norm(n3, axis=1, keepdims=True), 1e-9)
            P.append(p4[:, :3]); N.append(n3); C.append(col); T.append(idx + base)
            base += len(pos)
    p, n, t = flip(np.vstack(P), np.vstack(N), np.concatenate(T))
    write_model(name, [(-1, p, n, np.vstack(C), t)], 0, [])
    return p


def sample_clip(g, anim, joints, parents):
    j = g.j
    chans = {}
    tmax = 0.0
    for c in anim["channels"]:
        s = anim["samplers"][c["sampler"]]
        times = g.acc(s["input"]).reshape(-1)
        vals = g.acc(s["output"])
        tmax = max(tmax, float(times[-1]))
        chans[(c["target"]["node"], c["target"]["path"])] = (times, vals, s.get("interpolation", "LINEAR"))
    frames = []
    nf = max(1, int(round(tmax * FPS)) + 1)
    for f in range(nf):
        t = min(tmax, f / FPS)
        local = {}
        for i, node in enumerate(j["nodes"]):
            tr = list(node.get("translation", [0, 0, 0]))
            rot = list(node.get("rotation", [0, 0, 0, 1]))
            sc = list(node.get("scale", [1, 1, 1]))
            for path in ("translation", "rotation", "scale"):
                key = (i, path)
                if key not in chans:
                    continue
                times, vals, interp = chans[key]
                k = np.searchsorted(times, t, side="right") - 1
                k = int(np.clip(k, 0, len(times) - 1))
                if interp == "CUBICSPLINE":
                    vals = vals[1::3]
                if k >= len(times) - 1 or interp == "STEP":
                    v = vals[k]
                else:
                    a = (t - times[k]) / max(1e-9, times[k + 1] - times[k])
                    v = slerp(vals[k], vals[k + 1], a) if path == "rotation" else vals[k] + (vals[k + 1] - vals[k]) * a
                if path == "translation": tr = list(v)
                elif path == "rotation": rot = list(v)
                else: sc = list(v)
            local[i] = trs(node) if "matrix" in node else compose(tr, rot, sc)
        gm = global_mats(j, local, parents)
        frames.append([gm[jn] for jn in joints])
    return frames


def bake_character(path, name, clip_names):
    g = Gltf(path)
    j = g.j
    parents = parents_of(j)
    skin = j["skins"][0]
    joints = skin["joints"]
    ibm = g.acc(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
    parts = {k: ([], [], [], [], 0) for k in range(len(joints))}
    acc_parts = {k: {"p": [], "n": [], "c": [], "t": [], "base": 0} for k in range(len(joints))}
    for i, node in enumerate(j["nodes"]):
        if "mesh" not in node:
            continue
        for prim in j["meshes"][node["mesh"]]["primitives"]:
            pos = g.acc(prim["attributes"]["POSITION"])
            nrm = g.acc(prim["attributes"]["NORMAL"])
            uv = g.acc(prim["attributes"]["TEXCOORD_0"]) if "TEXCOORD_0" in prim["attributes"] else None
            col = material_colour(g, prim, uv)
            jn = g.acc(prim["attributes"]["JOINTS_0"]).astype(int)
            w = g.acc(prim["attributes"]["WEIGHTS_0"])
            bone = jn[np.arange(len(jn)), np.argmax(w, axis=1)]
            idx = g.acc(prim["indices"]).reshape(-1, 3).astype(np.int64)
            for b in np.unique(bone):
                sel = np.where(bone == b)[0]
                remap = -np.ones(len(pos), dtype=np.int64); remap[sel] = np.arange(len(sel))
                tri = idx[np.all(bone[idx] == b, axis=1)]
                ap = acc_parts[int(b)]
                ap["p"].append(pos[sel]); ap["n"].append(nrm[sel]); ap["c"].append(col[sel])
                ap["t"].append(remap[tri].reshape(-1) + ap["base"]); ap["base"] += len(sel)
    out_parts = []
    for b, ap in acc_parts.items():
        if not ap["p"]:
            continue
        p, n, t = flip(np.vstack(ap["p"]), np.vstack(ap["n"]), np.concatenate(ap["t"]))
        out_parts.append((b, p, n, np.vstack(ap["c"]), t))
    names = {a["name"]: a for a in j.get("animations", [])}
    clips = []
    for cn in clip_names:
        if cn not in names:
            print("  missing clip", cn); continue
        frames = sample_clip(g, names[cn], joints, parents)
        # joint matrix = global(joint) * inverseBind, then into Unity space
        frames = [[S @ (fr[k] @ ibm[k]) @ S for k in range(len(joints))] for fr in frames]
        clips.append((cn, frames))
    names_ = [j["nodes"][jn].get("name", "") for jn in joints]
    piv = []
    for k in range(len(joints)):
        bind = np.linalg.inv(ibm[k])
        piv.append([-bind[0, 3], bind[1, 3], bind[2, 3]])
    write_model(name, out_parts, len(joints), clips, names_, piv)


CHAR_CLIPS = ["idle", "walk", "sprint", "jump", "fall", "die", "holding-right", "holding-right-shoot", "holding-both",
              "emote-yes", "emote-no", "pick-up", "interact-right", "interact-left", "crouch", "attack-kick-right"]

STATIC = {
    # nature kit
    "nature": ["tree_default", "tree_oak", "tree_detailed", "tree_fat", "tree_tall", "tree_cone", "tree_default_fall", "tree_oak_fall",
               "tree_pineDefaultA", "tree_pineRoundA", "tree_pineTallA", "tree_pineSmallA", "tree_palm", "tree_palmTall", "tree_palmBend",
               "tree_plateau", "tree_blocks", "rock_largeA", "rock_largeC", "rock_smallA", "rock_smallC", "rock_tallA", "stone_largeA",
               "plant_bush", "plant_bushLarge", "plant_bushDetailed", "flower_redA", "flower_yellowA", "flower_purpleA", "grass", "grass_large",
               "mushroom_red", "mushroom_redGroup", "log", "stump_round", "fence_simple", "fence_planks", "cactus_tall", "cactus_short",
               "crops_bambooStageB", "statue_column", "statue_obelisk", "lily_large", "tent_smallOpen", "campfire_stones", "pot_large"],
    "holiday": ["snowman", "snowman-hat", "present-a-cube", "present-b-round", "present-a-rectangle", "candy-cane-red", "candy-cane-green",
                "lantern", "lantern-hanging", "reindeer", "sled", "nutcracker", "gingerbread-man", "snow-pile", "snowflake-a", "lights-colored", "rocks-medium"],
    "graveyard": ["gravestone-round", "gravestone-cross", "gravestone-bevel", "gravestone-broken", "pumpkin-carved", "pumpkin-tall-carved", "pumpkin",
                  "pine-crooked", "pine", "lightpost-single", "iron-fence", "iron-fence-border-column", "candle-multiple", "lantern-candle",
                  "character-ghost", "crypt-small", "rocks", "trunk", "column-large", "fire-basket", "urn-round"],
    "food": ["apple", "banana", "cherries", "grapes", "orange", "pear", "pineapple", "strawberry", "watermelon", "lemon", "coconut",
             "egg", "carrot", "cupcake", "donut-sprinkles", "lollypop", "ice-cream", "popsicle", "dim-sum", "rice-ball", "cookie", "cake"],
    # landmarks and places
    "castle": ["wall", "wall-narrow", "wall-half", "tower-square", "tower-square-base", "tower-square-mid", "tower-square-top", "tower-square-top-roof",
               "tower-hexagon-base", "tower-hexagon-mid", "tower-hexagon-top", "tower-hexagon-roof", "tower-base", "tower-top", "gate",
               "flag", "flag-pennant", "flag-wide", "tree-large", "tree-small", "rocks-large", "rocks-small", "siege-catapult", "stairs-stone"],
    "pirate": ["ship-large", "ship-medium", "ship-small", "ship-pirate-small", "boat-row-small", "boat-row-large", "palm-detailed-straight",
               "palm-detailed-bend", "palm-straight", "rocks-sand-a", "rocks-sand-b", "rocks-a", "patch-sand", "patch-grass-foliage",
               "structure-platform-dock", "barrel", "crate", "chest", "flag-pennant", "tower-complete-small", "grass-plant"],
    "city": ["building-a", "building-b", "building-c", "building-d", "building-e", "building-f", "building-g", "building-h", "building-i",
             "building-j", "building-k", "building-l", "building-m", "building-n", "building-skyscraper-a", "building-skyscraper-b",
             "building-skyscraper-c", "building-skyscraper-d", "building-skyscraper-e", "low-detail-building-a", "low-detail-building-c",
             "low-detail-building-e", "low-detail-building-g", "low-detail-building-wide-a", "detail-awning", "detail-parasol-a"],
    "suburb": ["building-type-a", "building-type-b", "building-type-c", "building-type-d", "building-type-e", "building-type-f",
               "building-type-g", "building-type-h", "building-type-k", "building-type-m", "tree-large", "tree-small", "fence", "planter"],
    "town": ["windmill", "fountain-round-detail", "stall", "stall-red", "cart", "lantern", "tree", "tree-crooked", "hedge-large", "hedge",
             "pillar-stone", "banner-green", "banner-red", "rock-large", "watermill-wide", "fence"],
}

CHARACTERS = ["character-male-" + c for c in "abcdefg"] + ["character-female-" + c for c in "abcdef"] + \
             ["character-" + n for n in ("alien", "knight", "raider", "robot", "soldier", "worker", "zombie")]


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "/tmp/dl"
    kits = {"nature": "nature/Models/GLTF format", "holiday": "holiday/Models/GLB format", "graveyard": "graveyard/Models/GLB format",
            "food": "food/Models/GLB format", "mini": "mini/Models/GLB format",
            "castle": "castle/Models/GLB format", "pirate": "pirate/Models/GLB format", "city": "city/Models/GLB format",
            "suburb": "suburb/Models/GLB format", "town": "town/Models/GLB format"}
    for c in CHARACTERS:
        print("character", c)
        bake_character(os.path.join(root, kits["mini"], c + ".glb"), c, CHAR_CLIPS)
    for kit, names in STATIC.items():
        for n in names:
            p = os.path.join(root, kits[kit], n + ".glb")
            if not os.path.exists(p):
                print("  missing", kit, n); continue
            bake_static(p, kit + "-" + n)
    total = sum(os.path.getsize(os.path.join(OUT, f)) for f in os.listdir(OUT))
    print("written", len(os.listdir(OUT)), "files,", total // 1024, "KB to", os.path.abspath(OUT))


if __name__ == "__main__":
    main()
