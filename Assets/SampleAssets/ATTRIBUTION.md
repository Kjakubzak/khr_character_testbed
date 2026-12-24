# Sample Asset Attribution

All assets in this folder are license-clean and safe to redistribute as part of this open-source,
Khronos-community glTF example. Each entry lists its source and SPDX license identifier.

## Synthetic/ — tool-generated, committed

| Asset | Source | License (SPDX) | Notes |
|---|---|---|---|
| `SC-Face.glb` | Generated in code by `Generate Sample Characters` (Tool B) | `CC0-1.0` | Synthetic head mesh with procedural blendshapes (`jawOpen`, `blink`, `lookLeft/Right/Up/Down`, `smile`), a jaw joint, named eye bones (`LeftEye`/`RightEye`), an overlapping `aa` expression (drives the `jawOpen` shape, for the additive-composition demo) and a `happy` expression that blend-suppresses `aa`, plus a `Smile` vocabulary mapping. Emits `KHR_character` + `KHR_character_expression` (`_morphtarget`, `_joint`, `_suppression`, `_mapping`). |
| `SC-FacePlus.glb` | Generated in code by `Generate Sample Characters` (Tool B) | `CC0-1.0` | SC-Face (same blendshapes, jaw joint, eye bones, `aa`/`happy` suppression + `Smile` mapping) plus a texture-transform expression (a `KHR_texture_transform` offset) on a distinct, CPU-readable lit material. Emits `KHR_character_expression` with `_joint`, `_suppression`, `_mapping`, AND `_texture_transform` (+ `KHR_animation_pointer` / `KHR_texture_transform`). |
| `SC-Body.glb` | Generated in code by `Generate Sample Characters` (Tool B) | `CC0-1.0` | Synthetic T-pose humanoid skeleton (unique neutral bone names) with a skeleton mapping identified by a versioned Unity Humanoid vocabulary URI, a `t_pose` reference pose, and portrait and `first_person` camera hints. Emits `KHR_character` + `KHR_character_skeleton_mapping` + `KHR_character_reference_pose` + `KHR_node_camera_hint`. Bones only (no skinned mesh). |
| `SC-LookAt.glb` | Generated in code by `Generate Sample Characters` (Tool B) | `CC0-1.0` | Minimal passive carrier for `KHR_node_lookat_target`: a character (`KHR_character` marker) whose `LookAtTargetSet` marks two nodes (one carries the vendor-qualified hint `ACME_eye_target`, one is hint-less). No expressions, gaze consumer, or skeleton. Emits `KHR_character` + `KHR_node_lookat_target`. |
| `SC-Partial.glb` | Generated in code by `Generate Sample Characters` (Tool B) | `CC0-1.0` | Deliberately minimal: `KHR_character` + a single morph expression only (no skeleton, camera, or look-at). Used to show most capabilities simply *absent* in the Health tri-state. Emits `KHR_character` + `KHR_character_expression` (`_morphtarget`). |
| `SC-PseudoVRM.glb` | Generated in code by `Generate Sample Characters` (Tool B) | `CC0-1.0` | The SC-Partial body whose exported GLB is post-processed to inject **synthetic** `VRMC_vrm` / `VRMC_springBone` tokens into `extensionsUsed` + a stub root extension, so it *reads* like a VRM-origin asset. **Not a real VRM** (the tokens are empty stubs). Proves that an imported expression asset fails closed instead of being silently re-exported through a lossy controller projection. |
| `SC-Degraded.glb` | Generated in code by `Generate Sample Characters` (Tool B) | `CC0-1.0` | The SC-Body humanoid, retaining its versioned Unity Humanoid vocabulary URI, whose exported GLB is post-processed to omit the `leftFoot` role association. This is valid `KHR_character_skeleton_mapping` data—the extension defines no required anatomy—but the optional Unity Humanoid adapter classifies the selected mapping as incomplete, yielding `SkeletonMapping: Degraded`. The only committed fixture that exercises the Degraded tri-state (loaded by the Health demo picker). Emits `KHR_character` + `KHR_character_skeleton_mapping` + `KHR_character_reference_pose` + `KHR_node_camera_hint`. |
| `SC-ExprEdge.glb` | Generated in code by `Generate Sample Characters` (Tool B) | `CC0-1.0` | Two morph expressions where one **block-suppresses** the other (suppression edge cases). Emits `KHR_character` + `KHR_character_expression` (`_morphtarget`, `_suppression`). |
| `VH-Node.glb` | Generated in code by `SandboxCI.ExportAllFixtures` | `CC0-1.0` | `KHR_node_visibility_hint` (`third_person`) on a single-mesh Head. Emits `KHR_node_visibility_hint`. |
| `VH-Primitive.glb` | Generated in code by `SandboxCI.ExportAllFixtures` | `CC0-1.0` | `KHR_mesh_primitive_visibility_hint` (`first_person`) on sub-mesh 1 of a 2-primitive Body. Emits `KHR_mesh_primitive_visibility_hint`. |
| `VH-ViewContext.glb` | Generated in code by `SandboxCI.ExportAllFixtures` | `CC0-1.0` | Both visibility-hint extensions on one hierarchy (a node hint and a primitive hint). Emits `KHR_node_visibility_hint` + `KHR_mesh_primitive_visibility_hint`. |

These files are produced entirely from procedural geometry created in this project — they contain no
third-party, scanned, or real vendor content. (`SC-PseudoVRM`'s `VRMC_*` tokens are synthetic empty stubs, not
real VRM data; `SC-Degraded` is `SC-Body` with its `leftFoot` role association omitted.) They are dedicated to the
public domain under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).

## Procedural normative integration fixtures — CC0

| Asset | Source | License (SPDX) | Notes |
|---|---|---|---|
| `Synthetic/SC-SharedTargets.glb` | `Tools/ci/generate-normative-fixtures.py::shared_targets` | `CC0-1.0` | Shared translation, morph, scale and quaternion targets; canonical external mapping and independent labels. |
| `Synthetic/VH-Ancestors.glb` | `Tools/ci/generate-normative-fixtures.py::ancestors` | `CC0-1.0` | Nested mesh/primitive hints, custom roles, Boolean core visibility, camera and ordinary/pointer animations. |

These small meshes and animation keys are authored here and dedicated to the public domain under CC0 1.0.
Regenerate with `python3 Tools/ci/generate-normative-fixtures.py`; review the `.gltf`/`.bin` sources in `Tools/fixtures`.

## Shared conformance fixtures (`Tools/fixtures/conformance/`) — CC0

| Asset | Source | License (SPDX) | Notes |
|---|---|---|---|
| `conformance/VH-MultiRole/VH-MultiRole.gltf` | `Tools/ci/generate-conformance-fixtures.py::vh_multi_role` | `CC0-1.0` | A multi-role visibility hint under several host role contexts. |
| `conformance/VH-UnknownCustom/VH-UnknownCustom.gltf` | `…::vh_unknown_custom` | `CC0-1.0` | Unrecognized custom roles impose no restriction. |
| `conformance/VH-AlwaysPlus/VH-AlwaysPlus.gltf` | `…::vh_always_plus` | `CC0-1.0` | `always` with other roles; `always` under a restricted ancestor. |
| `conformance/VH-Compose/VH-Compose.gltf` | `…::vh_compose` | `CC0-1.0` | Primitive hint AND node hints AND animated `KHR_node_visibility`. |
| `conformance/SUP-Overlap/SUP-Overlap.gltf` | `…::sup_overlap` | `CC0-1.0` | Overlapping blend suppressions (sum and clamp) and a strict block threshold. |
| `conformance/SUP-Custom/SUP-Custom.gltf` | `…::sup_custom` | `CC0-1.0` | Custom suppression type without a companion; `threshold` on a blend. |
| `conformance/EXPR-RotSmall/EXPR-RotSmall.gltf` | `…::expr_rot_small` | `CC0-1.0` | Small-angle rotation responses on one node. |
| `conformance/EXPR-Scale/EXPR-Scale.gltf` | `…::expr_scale` | `CC0-1.0` | Scale responses, `t = e*T`, translation neutral sample. |
| `conformance/TT-Atlas/TT-Atlas.gltf` | `…::tt_atlas` | `CC0-1.0` | 2x2 atlas texture (a generated 2x2 PNG) with offset, rotation and scale expressions. |
| `conformance/CAM-Default/CAM-Default.gltf` | `…::cam_default` | `CC0-1.0` | Several `default_view` hints, a custom role and subject points. |
| `conformance/LOOK-Animated/LOOK-Animated.gltf` | `…::look_animated` | `CC0-1.0` | Look-at markers under an animated, rotated and scaled parent. |
| `conformance/REF-Poses/REF-Poses.gltf` | `…::ref_poses` | `CC0-1.0` | `a_pose` (STEP) and custom-label reference poses beside an ordinary animation. |
| `conformance/invalid/*.gltf` (9 files) | `…::invalid_set` | `CC0-1.0` | Assets that break one rule each; a validator must reject them. |

Every fixture is generated from code (triangles, a 2x2 PNG and hand-written keys) with no third-party content,
and is dedicated to the public domain under CC0 1.0. Each folder's `expected.json` is part of the fixture. Regenerate
with `python3 Tools/ci/generate-conformance-fixtures.py`; `Tools/fixtures/conformance/README.md` documents the format.

## FromBlender/ — authored in `khr_character_blender`, committed

Eleven canonical KHR-Character `.glb` variations exported by the
[`khr_character_blender`](https://github.com/kenjimeta/khr_character_blender)
Blender addon (specifically [`tests/fixtures/regenerate.py`](https://github.com/kenjimeta/khr_character_blender/blob/master/tests/fixtures/regenerate.py)),
one per extension-combination shape. See [`FromBlender/README.md`](./FromBlender/README.md)
for the full matrix, per-fixture extensions, and how to consume them.

| Asset | Source | License (SPDX) | Notes |
|---|---|---|---|
| `FromBlender/minimal.glb` | `khr_character_blender::build_minimal` | `CC0-1.0` | Just `KHR_character` on an empty root — smallest possible signal. |
| `FromBlender/skeleton.glb` | `khr_character_blender::build_skeleton` | `CC0-1.0` | + `KHR_character_skeleton_mapping` (5 humanoid joints). No mesh, no ref pose. |
| `FromBlender/skeleton_refpose.glb` | `khr_character_blender::build_skeleton_refpose` | `CC0-1.0` | + `KHR_character_reference_pose` (`t_pose`) on the armature action. |
| `FromBlender/expressions_morph.glb` | `khr_character_blender::build_expressions_morph` | `CC0-1.0` | Root + head with `smile`/`frown` shape keys + two morph expressions. Emits `KHR_character_expression` + `_morphtarget`. |
| `FromBlender/expressions_joint.glb` | `khr_character_blender::build_expressions_joint` | `CC0-1.0` | Root + armature + one bone-driven expression (`nod`). Emits `KHR_character_expression` + `_joint`. |
| `FromBlender/expressions_mask.glb` | `khr_character_blender::build_expressions_mask` | `CC0-1.0` | Morph expressions where `smile` block-suppresses `frown`. `+ _expression_suppression`. |
| `FromBlender/expressions_mapping.glb` | `khr_character_blender::build_expressions_mapping` | `CC0-1.0` | Morph expression + ARKit routing (`mouthSmileLeft`/`mouthSmileRight` → local `smile` at 0.5 each). `+ _expression_mapping`. |
| `FromBlender/node_hints.glb` | `khr_character_blender::build_node_hints` | `CC0-1.0` | Root + camera hint ("portrait" role) + lookat target (`ACME_eye_target` hint; the addon writes "eyes"). Emits `KHR_node_camera_hint` + `KHR_node_lookat_target`. |
| `FromBlender/visibility_hints.glb` | `khr_character_blender::build_visibility_hints` | `CC0-1.0` | Root + a `first_person` node hint (on an empty view-model) + a 2-primitive cube whose accent primitive is `third_person`. Emits `KHR_node_visibility_hint` + `KHR_mesh_primitive_visibility_hint`. |
| `FromBlender/full.glb` | `khr_character_blender::build_full` | `CC0-1.0` | Everything above combined — 10/11 KHR Character extensions. Only `_texture_transform` absent (needs `KHR_animation_pointer` material channels, outside the addon's surface). |
| `FromBlender/starter.glb` | `khr_character_blender::samples/generate_starter.py` | `CC0-1.0` | The canonical "typical character" — matches `samples/generate_starter.py` output (armature + skeleton mapping + `t_pose` ref pose + head with smile/frown). |

All files procedurally generated from primitive meshes and synthetic
armatures — no third-party content. Regeneration: `blender -b --python
tests/fixtures/regenerate.py` in the `khr_character_blender` checkout,
then copy the resulting `tests/fixtures/*.glb` into this folder and run
`Tools/ci/normalize-character-fixtures.py` over them, which rewrites the
addon's earlier wire vocabulary (`rootNode`, `expression`, `_mask`,
`_texture`, `TPose`, a visibility hint's single `role`) to the current one.

## Hero character — committed (Git LFS)

| Asset | Source | License (SPDX) | Notes |
|---|---|---|---|
| `khr-character-example.glb` | By **0b5vr**, authored in **VRoid Studio 2.12.0** | `LicenseRef-VRM-1.0` | The demo "hero": the GLB Viewer's default, and the character demos' default when `Characters/pubchar` is absent. The demos consume **only its `KHR_character` data** (skeleton mapping, expressions, camera hints) and **ignore** its VRM extensions (`VRMC_vrm` / `VRMC_springBone` / `VRMC_materials_mtoon` / `VRMC_character_expression_lookat`) and MToon materials. Its `KHR_character` wire is normalized to the current draft (required expression names, stable mapping aliases and canonical external input mapping). Its VRM first-person annotations are expressed as `third_person` `KHR_mesh_primitive_visibility_hint`s on the face and hair primitives, the made-up `KHR_mesh_annotation*` and `KHR_virtual_transforms` extensions are removed, and its `happy`/`surprised` mouth suppressions are restored from the three.js testbed's copy of the same model (see `Tools/ci/make_hero_variants.py`). Shared eye rotation targets are valid and preserved. Stored via **Git LFS** (~10.5 MB). |
| `khr-character-example-always.glb` | Derived from `khr-character-example.glb` via `Tools/ci/make_hero_variants.py` (the base's primitive hints are removed first) | `LicenseRef-VRM-1.0` | Hero role-variant isolating the `always` `KHR_node_visibility_hint` role (visible in every view). Inherits the base hero's VRM 1.0 terms (**non-commercial**) and its normalized character wire. Stored via **Git LFS** (~11 MB). |
| `khr-character-example-first-person.glb` | Derived from `khr-character-example.glb` via `Tools/ci/make_hero_variants.py` (the base's primitive hints are removed first) | `LicenseRef-VRM-1.0` | Hero role-variant isolating the `first_person` `KHR_node_visibility_hint` role. Inherits the base hero's VRM 1.0 terms (**non-commercial**) and its normalized character wire. Stored via **Git LFS** (~11 MB). |
| `khr-character-example-third-person.glb` | Derived from `khr-character-example.glb` via `Tools/ci/make_hero_variants.py` (the base's primitive hints are removed first) | `LicenseRef-VRM-1.0` | Hero role-variant whose face primitives carry the `third_person` `KHR_mesh_primitive_visibility_hint` role (hidden where the application applies `first_person`), with `always` node hints on the body and hair. Inherits the base hero's VRM 1.0 terms (**non-commercial**) and its normalized character wire. Stored via **Git LFS** (~11 MB). |

> **License — read from the model's embedded `VRMC_vrm.meta`** (authoritative for its declared terms): author
> **0b5vr**, under the [**VRM 1.0 license**](https://vrm.dev/licenses/1.0/). There is no SPDX short-identifier for the
> VRM license, so it is recorded above with the SPDX `LicenseRef-` form (`LicenseRef-VRM-1.0`). Declared permissions:
> **redistribution allowed** (`allowRedistribution: true`) and **modification + redistribution allowed**
> (`modification: allowModificationRedistribution`) — so committing/redistributing it in this repo is permitted —
> **avatar use for everyone** (`avatarPermission: everyone`), and **credit unnecessary** (`creditNotation: unnecessary`;
> we credit 0b5vr regardless).
>
> ⚠️ **Non-commercial.** `commercialUsage: personalNonProfit` — unlike the CC0 `SC-*` fixtures, this asset is
> restricted to **personal / non-profit use**, and the metadata further disallows excessively violent or sexual,
> political/religious, and antisocial/hate usage. Its mesh and textures remain 0b5vr's VRoid content under these terms
> (the demos read only its `KHR_character` data). **If you need a fully unrestricted / commercial-friendly default,
> swap in a CC0 model or rely on the synthetic `SC-*` characters** (the demos fall back to `SC-*` automatically when
> the hero is absent).

## Characters/ — KHR_character sample characters, CC BY-SA 4.0

| Asset | Source | License (SPDX) | Notes |
|---|---|---|---|
| `pubchar/pubchar.glb` | Android character by **Squarebit Studios** (LOD2 rig) | `CC-BY-SA-4.0` | Changes made: converted from the Blender production rig to a clean deform skeleton (root + bind joints), weights capped at 4 influences, face and body clips baked from the rig (`face_expression`, `dance`) plus retargeted motion, morph-target normals refitted, and KHR_character data added (skeleton mapping, t_pose/a_pose, 188 expressions, vrm1 expression mapping, suppressions, camera hints, look-at target). Exported with a fork of the Khronos glTF-Blender-IO add-on. |
| `pubchar_arkit/pubchar_arkit.glb` | Android character by **Squarebit Studios** (ARKit-52 rig) | `CC-BY-SA-4.0` | Same changes, with 52 ARKit-named morph expressions plus four eye-joint looks. |
| `goblin/goblin.glb` | Goblin character by **Meta** | `CC-BY-SA-4.0` | Changes made: imported from the UsdSkel source layers, weights capped at 4 influences, the authored cameras turned into camera hints, and KHR_character data added (skeleton mapping, t_pose, 38 expressions, mapping, suppressions, look-at target, primitive visibility hints). |
| `proxy/proxy.glb` | Generated procedurally by the character pipeline | `CC0-1.0` | Parametric humanoid used as the licence-free public sample. |
| `synthetic_face/synthetic_face.glb` | Generated procedurally | `CC0-1.0` | Synthetic face for expression tests. |

These characters are licensed under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Credit the authors as above. Derivative works must use the same licence.

## Characters/clips~/ — retarget clips — third-party motion

| Asset | Source | License (SPDX) | Notes |
|---|---|---|---|
| `Neutral_ID_src.glb`, `Neutral_FW_src.glb`, `Neutral_FR_src.glb` | The 100STYLE Dataset - Ian Mason (Zenodo record 8127870) | `CC-BY-4.0` | Changes made: trimmed with the dataset's Frame_Cuts, resampled to 24 fps, written as a glTF source skeleton with a T-pose reference. |
| `CMU_02_01_src.glb`, `CMU_02_03_src.glb`, `CMU_143_06_src.glb`, `CMU_143_18_src.glb`, `CMU_143_25_src.glb`, `CMU_143_29_src.glb` | CMU Graphics Lab Motion Capture Database (mocap.cs.cmu.edu) | `LicenseRef-CMU-Mocap` | "The motion capture data may be copied, modified, or redistributed without permission." Converted from ASF/AMC and resampled to 24 fps. |
| `test_vrma_src.glb` | pixiv `three-vrm` test.vrma | `MIT` | Copyright (c) 2019-2026 pixiv Inc. Notice in THIRD_PARTY_NOTICES.md. |
| `ROM_sweep_src.glb` | Generated procedurally | `CC0-1.0` | Range-of-motion sweep. |

## External/ — downloaded on first run (not committed)

Large CC0 base assets (e.g. from the Khronos glTF Sample Assets) are downloaded into `External/` on first
run and are **git-ignored**. When that tooling is added, each downloaded asset's source URL and SPDX license
must be appended here before use. Only CC0 / public-domain / clearly-attributed open-licensed assets are
permitted — no vendor, internal, or scanned characters.

## Rules

- Geometry, textures, and animations must be CC0, public domain, or a clearly-attributed open license.
- Record provenance (source + SPDX) for every committed or downloaded asset in this file.
- Prefer small, diffable, regenerable synthetic assets for committed fixtures.
