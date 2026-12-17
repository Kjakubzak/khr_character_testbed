"""Reference summariser for the `khr-character-semantics/1` (X-1) shape: the FILE and SPEC-CALC layers of a glTF/GLB.

Every tool's debug export must agree with this on the file and spec-calc sections (the goldens beside this script
were produced by it). Tool-made (`derived`) and app-choice (`policy`) entries are appended by each tool.

Usage: python3 -I x1_summary.py <file.glb|file.gltf> [--tool validator] [--out summary.json]
"""

import argparse
import hashlib
import json
import os
import struct
import sys

SCHEMA = "khr-character-semantics/1"
SPEC_REVISION = "d854c22f"
EXPR = "KHR_character_expression"
KINDS = ("morphtarget", "joint", "texture_transform")
HINT_NOT_REQUIRED = (
    "KHR_node_camera_hint",
    "KHR_node_visibility_hint",
    "KHR_mesh_primitive_visibility_hint",
)


def _ptr(token):
    """RFC 6901 escaping for one JSON-pointer reference token."""
    return str(token).replace("~", "~0").replace("/", "~1")


def load(path):
    with open(path, "rb") as f:
        data = f.read()
    if data[:4] == b"glTF":
        (n,) = struct.unpack_from("<I", data, 12)
        return json.loads(data[20 : 20 + n]), data
    return json.loads(data), data


def duration(gltf, anim):
    """T = max(last(s)) over samplers referenced by the animation's channels (EX:135-153), from accessor max."""
    samplers = anim.get("samplers", [])
    accessors = gltf.get("accessors", [])
    best = None
    for ch in anim.get("channels", []):
        s = ch.get("sampler")
        if not isinstance(s, int) or not 0 <= s < len(samplers):
            return None
        acc = samplers[s].get("input")
        if not isinstance(acc, int) or not 0 <= acc < len(accessors):
            return None
        mx = accessors[acc].get("max")
        if not mx:
            return None
        best = mx[0] if best is None else max(best, mx[0])
    return best


def summary(gltf, name=None, sha256=None, tool="reference"):
    ext = gltf.get("extensions", {}) or {}
    used = gltf.get("extensionsUsed", []) or []
    required = gltf.get("extensionsRequired", []) or []
    nodes = gltf.get("nodes", []) or []
    anims = gltf.get("animations", []) or []
    issues = []

    designation = {
        "layer": "file",
        "pointer": "/extensionsUsed",
        "listed": "KHR_character" in used,
        "required": "KHR_character" in required,
        "legacyObject": "KHR_character" in ext,
    }
    if designation["legacyObject"]:
        issues.append(
            {
                "code": "KHR_CHARACTER_LEGACY_OBJECT",
                "severity": "error",
                "pointer": "/extensions/KHR_character",
                "specRef": "KHR_character:39",
            }
        )
    for h in HINT_NOT_REQUIRED:
        if h in required:
            issues.append(
                {
                    "code": "PROHIBITED_EXTENSION_REQUIRED",
                    "severity": "error",
                    "pointer": "/extensionsRequired",
                    "message": h,
                }
            )

    expressions = []
    expr_anims = set()
    for i, e in enumerate((ext.get(EXPR, {}) or {}).get("expressions", []) or []):
        es = e.get("extensions", {}) or {}
        a = e.get("animation")
        if isinstance(a, int):
            expr_anims.add(a)
        t = (
            duration(gltf, anims[a])
            if isinstance(a, int) and 0 <= a < len(anims)
            else None
        )
        row = {
            "index": i,
            "name": e.get("name"),
            "animation": a,
            "kinds": [k for k in KINDS if f"{EXPR}_{k}" in es],
            "channels": {
                k: es[f"{EXPR}_{k}"].get("channels", [])
                for k in KINDS
                if f"{EXPR}_{k}" in es
            },
            "suppressions": [
                {k: s[k] for k in ("target", "type", "amount", "threshold") if k in s}
                for s in (es.get(f"{EXPR}_suppression", {}) or {}).get(
                    "suppressions", []
                )
                or []
            ],
            "pointer": f"/extensions/{EXPR}/expressions/{i}",
            "specCalc": {
                "T": t,
                "inputs": "max(last(s)) over the animation's channel samplers (accessor max)",
            },
        }
        expressions.append(row)

    ref_poses = []
    for i, a in enumerate(anims):
        rp = (a.get("extensions", {}) or {}).get("KHR_character_reference_pose")
        if rp is not None:
            ref_poses.append(
                {
                    "animation": i,
                    "name": a.get("name"),
                    "poseType": rp.get("poseType"),
                    "targetNodes": len(
                        {
                            c.get("target", {}).get("node")
                            for c in a.get("channels", [])
                            if isinstance(c.get("target", {}).get("node"), int)
                        }
                    ),
                    "pointer": f"/animations/{i}/extensions/KHR_character_reference_pose",
                }
            )
    rp_set = {p["animation"] for p in ref_poses}
    other = [i for i in range(len(anims)) if i not in expr_anims and i not in rp_set]

    mappings = []
    for set_name, inputs in (
        (ext.get("KHR_character_expression_mapping", {}) or {}).get(
            "expressionSetMappings", {}
        )
        or {}
    ).items():
        mappings.append(
            {
                "set": set_name,
                "pointer": f"/extensions/KHR_character_expression_mapping/expressionSetMappings/{_ptr(set_name)}",
                "inputs": [
                    {
                        "name": k,
                        "sources": [
                            {"expression": s.get("source"), "weight": s.get("weight")}
                            for s in v
                        ],
                    }
                    for k, v in inputs.items()
                ],
            }
        )

    skeletons = []
    for set_name, roles in (
        (ext.get("KHR_character_skeleton_mapping", {}) or {}).get(
            "skeletalRigMappings", {}
        )
        or {}
    ).items():
        rows = []
        for role, assoc in roles.items():
            n = assoc.get("node") if isinstance(assoc, dict) else None
            rows.append(
                {
                    "role": role,
                    "node": n,
                    "nodeName": nodes[n].get("name")
                    if isinstance(n, int) and 0 <= n < len(nodes)
                    else None,
                }
            )
        skeletons.append(
            {
                "set": set_name,
                "pointer": f"/extensions/KHR_character_skeleton_mapping/skeletalRigMappings/{_ptr(set_name)}",
                "roles": rows,
            }
        )

    cams, looks, nvh = [], [], []
    for i, n in enumerate(nodes):
        ne = n.get("extensions", {}) or {}
        if "KHR_node_camera_hint" in ne:
            h = ne["KHR_node_camera_hint"]
            cams.append(
                {
                    "node": i,
                    "nodeName": n.get("name"),
                    "role": h.get("role"),
                    "camera": h.get("camera"),
                    "targetNode": h.get("targetNode"),
                    "label": h.get("label"),
                    "displayName": h.get("label") or n.get("name") or h.get("role"),
                    "nodeCamera": n.get("camera"),
                    "projection": (gltf.get("cameras", []) or [])[h["camera"]].get(
                        "type"
                    )
                    if isinstance(h.get("camera"), int)
                    and 0 <= h["camera"] < len(gltf.get("cameras", []) or [])
                    else None,
                    "pointer": f"/nodes/{i}/extensions/KHR_node_camera_hint",
                }
            )
        if "KHR_node_lookat_target" in ne:
            looks.append(
                {
                    **(ne["KHR_node_lookat_target"] if isinstance(ne["KHR_node_lookat_target"], dict) else {}),
                    "node": i,
                    "nodeName": n.get("name"),
                    "pointer": f"/nodes/{i}/extensions/KHR_node_lookat_target",
                }
            )
        if "KHR_node_visibility_hint" in ne:
            h = ne["KHR_node_visibility_hint"]
            nvh.append(
                {
                    "node": i,
                    "nodeName": n.get("name"),
                    "roles": h.get("roles", []),
                    "label": h.get("label"),
                    "displayName": h.get("label")
                    or n.get("name")
                    or ",".join(h.get("roles", [])),
                    "pointer": f"/nodes/{i}/extensions/KHR_node_visibility_hint",
                }
            )
    pvh = []
    for m, mesh in enumerate(gltf.get("meshes", []) or []):
        for p, prim in enumerate(mesh.get("primitives", []) or []):
            h = (prim.get("extensions", {}) or {}).get(
                "KHR_mesh_primitive_visibility_hint"
            )
            if h is not None:
                pvh.append(
                    {
                        "mesh": m,
                        "primitive": p,
                        "roles": h.get("roles", []),
                        "label": h.get("label"),
                        "displayName": h.get("label") or ",".join(h.get("roles", [])),
                        "pointer": f"/meshes/{m}/primitives/{p}/extensions/KHR_mesh_primitive_visibility_hint",
                    }
                )

    notes = []
    if any(c["role"] == "default_view" for c in cams):
        notes.append(
            {
                "text": "default_view is a SHOULD for automatic choice only",
                "specRef": "KHR_node_camera_hint:103",
            }
        )
    if expressions:
        notes.append(
            {
                "text": "How expression results combine with other writers is left to the host",
                "specRef": "KHR_character_expression:264",
            }
        )

    out = {
        "schema": SCHEMA,
        "specRevision": SPEC_REVISION,
        "tool": tool,
        "file": {"name": name, "sha256": sha256},
        "designation": designation,
        "extensions": {"layer": "file", "used": used, "required": required},
        "animations": {
            "layer": "file",
            "total": len(anims),
            "expression": sorted(expr_anims),
            "referencePose": sorted(rp_set),
            "other": other,
            "otherNames": [anims[i].get("name") for i in other],
        },
        "expressions": {
            "layer": "file",
            "count": len(expressions),
            "items": expressions,
        },
        "expressionMappings": {"layer": "file", "items": mappings},
        "skeletonMappings": {"layer": "file", "items": skeletons},
        "referencePoses": {"layer": "file", "items": ref_poses},
        "cameraHints": {"layer": "file", "items": cams},
        "lookAtMarkers": {"layer": "file", "items": looks},
        "nodeVisibilityHints": {"layer": "file", "items": nvh},
        "primitiveVisibilityHints": {"layer": "file", "items": pvh},
        "derived": [],
        "policy": [],
        "notes": notes,
        "issues": issues,
    }
    return out


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("path")
    ap.add_argument("--tool", default="reference")
    ap.add_argument("--out")
    a = ap.parse_args(argv)
    gltf, raw = load(a.path)
    s = summary(gltf, os.path.basename(a.path), hashlib.sha256(raw).hexdigest(), a.tool)
    text = json.dumps(s, indent=1, ensure_ascii=False) + "\n"
    if a.out:
        with open(a.out, "w") as f:
            f.write(text)
    else:
        sys.stdout.write(text)


if __name__ == "__main__":
    main(sys.argv[1:])
