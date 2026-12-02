# Riftstorm Documentation

This index separates current project contracts from dated research. A recent file
timestamp does not make an old architecture claim authoritative.

## Current Contracts

| Topic | Owning Document |
|---|---|
| Project overview | [README](../README.md) |
| Maps: prefabs, source data, map changes, collision, NPC placement | [Maps](ISOMETRIC_MAP.md) |
| Architecture / lifecycle / authority / input actions, key bindings, game menu, action bars | [Architecture](ARCHITECTURE.md) |
| Implemented, verified and open work | [Project Status](PROJECT_STATUS.md) |
| FLARE layers / animation / coordinates | [Animation](ANIMATION.md) |
| Combat rules: tuning files, stats, hit rolls, spell effects, mechanics, NPC combat behaviour | [Combat](COMBAT.md) |
| Character creation, levels, known spells, access levels and console commands, items, affixes, drops, ground loot, inventory | [Progression and Items](PROGRESSION_AND_ITEMS.md) |
| Browser client, content shipping, WebSockets | [Web Build](WEB_BUILD.md) |
| Versioning, release publishing, game host deployment | [Distribution](DISTRIBUTION.md) |
| Copilot prompts / local and CI checks | [AI Workflow](AI_WORKFLOW.md) |
| Local editor MCP connection | [Unity MCP](UNITY_MCP.md) |
| Development conventions | [Copilot entry point](../.github/copilot-instructions.md) |

Current code/data remains final evidence. Package versions live in
[the manifest](../Packages/manifest.json), editor version in
[ProjectVersion](../ProjectSettings/ProjectVersion.txt).

## Historical Material

- referenzen/ contains older architecture notes and dated combat/source audits.
  These are provenance, not blanket statements about today's implementation.
  See [the reference index](../referenzen/README.md).
- Root TODO/older README files remain dated planning notes until checked against
  code; do not automatically treat them as active specifications.
- Original-code backups and imported engine sources are read-only references.

## Keeping This Current

Review the affected owning document, change code and documentation together, run
relevant checks and record their limits. Structural checks cannot prove runtime
semantics; do not change historical dates to hide that distinction.

Reviewed: 2026-12-02 (map, combat, progression and architecture entries); 2026-11-30