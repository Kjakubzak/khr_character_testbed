# KHR_character semantic debug (Unity)

A runtime panel and 3D overlays that show, for any glTF imported through UnityGLTF with the KHR_character
extensions, four things kept apart:

| Badge | Colour | Meaning |
|---|---|---|
| `FILE` | blue | What the glTF JSON says, verbatim |
| `SPEC-CALC` | blue, outlined | A value the spec defines as a formula of the file, with its inputs named |
| `UNITY` | reddish purple | What UnityGLTF built from the file (components, bindings, the Humanoid adapter) |
| `POLICY` | orange | What the app chose (auto-play, gaze wiring, camera framing, host policy) |

Vermillion `[X] SPEC` shows only when file data does not obey a spec MUST, with its spec line. Tool warnings are
purple `[!] UNITY`. Grey is absent or ignored data. The word gives the meaning. Colour and shape give the same
information again.

The folder is self-contained: copy `KhrCharacterDebug/` into any Unity project that has UnityGLTF with the
KHR_character runtime, Newtonsoft JSON and uGUI.

## Use it in a project

1. Copy this folder into `Assets/`.
2. Import a character with UnityGLTF as usual (KHR_character import plugin enabled).
3. Give the imported scene root its source JSON so the FILE layer can be shown:

   ```csharp
   root.AddComponent<KhrSourceJson>().SetSourceBytes(glbBytes, "character.glb");  // kept by reference, parsed on first use
   // or .SetSourcePath(path)  (a GLB is read up to its JSON chunk on first use; only the file name is shown)
   // or .SetSourceJson(jsonText, "character.gltf")
   ```

   Without it the UNITY and POLICY layers still work and the FILE column says the JSON was not supplied.
4. Add `KhrCharacterSemanticDebug` to any GameObject in the scene. Press `Tab` in Play mode.

Subjects are found by component: anything with a UnityGLTF `KhrCharacter` hub, `CameraHintSet`, `LookAtTargetSet`,
`NodeVisibilityHintSet` or `PrimitiveVisibilityHintSet`.

## Views

| Button | View | Shows |
|---|---|---|
| D1 Card | Provenance card | FILE: designation (the `extensionsUsed` listing), extension counts, spec violations with their line; UNITY: capability status with the reason for "Degraded", validation completeness; POLICY: host policy, import flags, Avatar |
| D2 Expressions | Expression table | Each entry → its Unity binding → live u, v (bar: outline u, fill v) and t = v·T; a filter, and a scrolling list that keeps at most 40 row objects however long the file's list is (at its ends the wheel scrolls the panel) |
| D3 Suppression | Suppression graph | Sources → targets with live term thickness and one `v = u·(1 - clamp(Σ))` line per target |
| D4 Cameras | Camera hints | File lens and projection audit per hint; frusta at the hint node's initial pose, subject point, the app's camera |
| D5 Gaze | Look-at and gaze | Passive file markers beside the GazeSolver adapter: yaw, pitch, name wiring |
| D6 Skeleton | Skeleton roles | File role → node beside the Humanoid adapter's selection; role labels in 3D |
| D7 Writers | Writers and auto-play | Legacy Animation, ExpressionController, GazeSolver, Animator, Animation Rigging constraints; motion credits; a Stop action |

The app chooses which views a scene offers and which open first (`SetAvailability`); by default the card opens and
the rest are one click away.

## Keys

`Tab` panel · `C` camera-hint frusta · `G` look-at marker and gaze · `L` skeleton role labels · `Z` freeze live
readouts. Keys are ignored while a text field has focus. `C`, `G` and `L` work once the panel exists and only where
their view is offered; the status line under the panel lists exactly the keys that work in the scene. Hosts that read
their own input forward presses to `HandleKey(KeyCode)`.

Keys and clicks need an input backend: the Input Manager (Player setting Active Input Handling "Input Manager" or
"Both"), or the Input System package (`com.unity.inputsystem`), which the assembly picks up through a version define.
With neither, forward your own keys (`HandleKeys = false`, then `Toggle()` and the overlay methods). The panel adds
an EventSystem with the matching input module only when the scene has none, active or not.

## API

| Member | Purpose |
|---|---|
| `KhrCharacterSemanticDebug.Show()`, `Hide()`, `Toggle()`, `Shown` | Panel visibility. Nothing is built before the first `Show()`; later it is hidden with a `CanvasGroup`, never deactivated |
| `HandleKeys`, `ToggleKey`, `FrustaKey`, `GazeKey`, `RolesKey`, `FreezeKey`, `InputBlocked` | Built-in keys; set `HandleKeys = false` to forward your own |
| `HiddenByHost` | Hide panel and overlays for a "hide all UI" action without losing their state |
| `SetAvailability(DebugTool, ToolAvailability, note)` | Which tools are offered and which start open. Notes the views act on: `expanded` (D1 adds, per capability, status → cause → file fact, and the missing roles), `file-only` (D2 shows no live columns), `look rows` (D2 starts filtered to "look"), `marker` (D5 shows the file's markers without the gaze adapter), `missing roles` (D6 lists only roles the Humanoid adapter did not use); any other note is shown in the section title only |
| `ShowGlyphCheck` | Adds a legend row of the Unicode glyphs, to check the font draws them |
| `ToggleFrusta()`, `ToggleGaze()`, `ToggleRoles()`, `ToggleFreeze()`, `Frozen` | Overlay and readout switches |
| `OverlayDrawn(DebugTool)`, `OverlayPoints(DebugTool, List<Vector3>)` | Whether a tool's 3D overlay draws now, and the world points it draws (Look-at: the markers, and the gaze target when it is a scene object, never the camera), so a host can keep them in view |
| `AppliedFileProjection`, `AppliedFileCamera`, `ProjectionChanged` | Whether the Camera hints card applied a file lens to Main Camera ("Use the file lens of camera <i> on Main Camera (app action)"), the index of that file camera, and an event when either changes. "Restore lens (app action)" gives back the lens Main Camera had before the first apply (projection, size, field of view, near and far planes) |
| `HostDraw` | A host callback (`Action<KhrDebugDraw>`) called each frame the panel draws, after the views' overlays and before the labels are placed, so the host can add its own lines and labels. An exception is logged once |
| `HostViewNote` | A host sentence about how the app moves Main Camera; a POLICY row on the Camera hints card and, in the gaze adapter's Camera mode, on the Look-at card. Empty hides it |
| `Panel` (`KhrDebugPanel`): `Group`, `Subject`, `SelectSubject()`, `SetOpen()`, `DockRight(top, bottom, right)`, `DockRect(Rect)` | The canvas once built. The panel fills the screen's right column (480 px wide, 10 px margins) and follows the screen height; `DockRight` moves its insets. `DockRect` puts it at a rect from the host's own layout, in canvas units from the top-left; the host calls it again when its layout changes |
| `UiScale.Value`, `Offered`, `Follow(CanvasScaler)` | One UI size for every canvas: 100% (default; no DPI auto-scale), 115% or 125%. The panel's canvas follows it; layout is in logical units (`Screen.width / Value`) |
| `KhrSourceJson`: `SetSourceJson`, `SetSourceBytes`, `SetSourcePath`, `Facts`, `ParseError`, `Policy`, `Credit` | Source JSON, host-reported choices and a footer credit per subject (the footer falls back to the file's `asset.copyright`) |
| `KhrDebugLog.EnsureInstalled()` | Collect UnityGLTF's `[KHR_character]` console messages before the first `Show()` (for example during import) |
| `FileFacts.Parse` / `FromGlb` / `FromFile`, `.Summary()` | FILE and SPEC-CALC facts; `Summary()` is the shared `khr-character-semantics/1` snapshot |
| `ProvenanceCard.Build(...)`, `DegradedCauses.Explain(...)` | The card rows as data |
| `KhrDebugTheme` | The panel look for other uGUI panels: `PanelShell<TDrag>` (rounded panel, 32 px title bar, move and resize), `OverlayCanvas(go, order)` (with the `Sort*` order constants and `UiScale`), `Dropdown`, chips and styled controls. Chrome colours are greys: `ChromeSelected` (`SetSelected`), `ChromeDimmed` (`SetDimmed`), `ControlOutline`, `UvTrack`; the type scale is `TitleFontSize` 16, `SectionTitleFontSize` 14, `BodyFontSize` 13, `SmallFontSize` 12 and `ChipFontSize` 11 (chip words only) |

## Unity-only deviations from token values

`Shared~/debug-tokens.json` does not change, but this Unity build stops following these token values. Other
tools can choose to follow them or not.

| Token value | Unity uses | Reason |
|---|---|---|
| `classes.violation.text` #D55E00 for `[X] SPEC` row text | TextPrimary, plus a 3 px #D55E00 rule and the chip | #D55E00 is 4.17:1 on the #1E2128 card surface |
| `panel.accent` #56B4E9 for chrome | `ChromeSelected` (TextPrimary, bold, 2 px underline, hover fill) | Blue means only FILE and SPEC-CALC |
| `panel.fontSizeSmall` 11 for secondary text | 12 (chip words stay 11) | No text under 12 px except chip words |
| (no token) u/v bar track | `UvTrack` #3A404C, no stroke | Track contrast without a second outline: on the bar, an outline means u |
| `rules[1]`: tool warnings "worded '<tool> says ...'" | Hub plugin rows "UnityGLTF settings: ..." | This app reads `GLTFSettings`; UnityGLTF does not report the state, so "UnityGLTF says" would overclaim. Parse-error rows follow the rule ("This debug tool says ...") |

## Shared data

`Shared~/` (ignored by the Unity importer) holds the vendored cross-tool foundation: `debug-tokens.json`
(`khr-debug-tokens/1`, mirrored by `SemanticDebugStyle`), the `khr-character-semantics-1` snapshot schema, the
reference summariser `x1_summary.py` and its goldens. The tests in `Tests/` check the C# copies against them. A
golden may list `_redacted` paths whose values it stores as null (the pubchar goldens drop skeleton node names, which
belong to the source rig); the test nulls the same values before comparing.
