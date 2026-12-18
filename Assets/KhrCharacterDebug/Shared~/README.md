# Shared debug-tool foundation (vendor these, do not fork them)

- `debug-tokens.json` — the one visual vocabulary (plan §1.2): class colours, badge words, shapes, panel theme,
  motion-credit lines. Copy verbatim into each tool with its version string `khr-debug-tokens/1`.
- `khr-character-semantics-1.schema.json` — the X-1 snapshot shape (plan §1.4).
- `x1_summary.py` — reference summariser for the `file` and `spec-calc` sections. Run with `python3 -I`.
- `goldens/*.semantics.json` — its output for pubchar, pubchar_arkit, proxy, SC-FacePlus, SC-Body, VH-Primitive
  (testbed `e6686fc`). A tool's file/spec-calc sections must equal these, ignoring `tool`, `file`, `derived`,
  `policy`, `events`.
