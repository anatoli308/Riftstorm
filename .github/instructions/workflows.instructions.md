---
description: "Use when implementing, debugging, reviewing, testing or refactoring Riftstorm changes."
applyTo: "Assets/Scripts/**/*.cs,Assets/StreamingAssets/**/*.json,Packages/*.json,ProjectSettings/*.asset,Tools/**"
---
# Implementation And Verification

1. Inspect user changes, the narrow affected implementation and owning documentation.
2. State a local hypothesis and a cheap check that could disprove it.
3. Make the smallest scoped change; preserve serialized fields, GUIDs and public
   contracts unless the task requires changing them.
4. Run focused verification immediately, before expanding the edit.
5. Update affected documentation in the same change and record actual test limits.

## Verification Gates

- Existing focused tests first. Prefer EditMode for engine-free logic; Unity
  object/lifecycle/physics behavior needs engine-based checks.
- `dotnet build Riftstorm.Game.csproj -nologo -clp:ErrorsOnly` is a supplementary
  type check, not proof of Unity/NGO runtime correctness.
- Unity compilation is authoritative, including NGO post-processing and relevant
  server/client defines. Regenerate stale projects through Unity, not committed
  manual modifications to generated project files.
- Gameplay changes need relevant Play Mode checks. Network changes need server,
  owner, remote and late-join coverage; report untested roles explicitly.
- World edits need actual Collider2D checks and rendered inspection. Reuse the
  Riftstorm/Maps validation menu and the capture and comparison tools described
  in docs/ISOMETRIC_MAP.md.
- Do not call compilation a gameplay test, server health a successful MCP tool
  call, or a screenshot proof of server authority.

## Reviews

- Review is read-only unless fixes are requested. Lead with severity-ordered bugs,
  regression risks and missing tests, using file/line evidence.
- Separate confirmed findings from hypotheses and untested behavior.
- Prioritize authority, subscription/disposal ownership, prediction parity, XY
  coordinate mistakes, GUID loss and documentation drift.

## Workspace Boundaries

- Never revert unrelated user edits, commit or create branches unasked.
- SoF/FLARE/Dreadmyst sources and older audits are read-only references unless the
  user explicitly requests changes there.
- Library, Temp, Logs, obj, UserSettings and generated csproj/solutions are outputs,
  not maintained source. Generating previews/logs is fine; do not hand-edit caches
  or replace Unity build artifacts to simulate a successful build.
- New Assets files get .meta from Unity; move/rename assets with their .meta.
- Prefer Unity/MCP/SerializedObject/Undo for scenes and prefabs. Save/back up before
  map regeneration; refuse unsaved scenes. No hidden InitializeOnLoad mutations.
- Package, project-setting, backend and MCP changes need relevant task scope.
  Do not enable installed services, swap networking stacks or upload assets silently.
- Use Python for nontrivial analysis/automation instead of long PowerShell scripts;
  short shell inspections are fine.

Reviewed: 2026-11-01