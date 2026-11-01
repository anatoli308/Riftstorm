# Copilot Instructions - Riftstorm

Riftstorm is an isometric 2D MMORPG/ARPG using Unity, FLARE artwork, Netcode for
GameObjects and data-driven combat. Team discussion is German; code and identifiers
are English. Adapt the project in front of you, not FPS/Quake patterns.

This is the workspace entry point. Topic rules live in separate instruction files
with real VS Code applyTo frontmatter. One rule has one authoritative home.

## Instruction Index

| File | Responsibility |
|---|---|
| [Engineering](instructions/engineering.instructions.md) | C#, ownership, lifecycle, XY physics, networking, data and performance |
| [Workflows](instructions/workflows.instructions.md) | Implementation, debugging, review, focused verification and project boundaries |
| [Documentation](instructions/documentation.instructions.md) | Same-change updates, evidence, dates and historical references |
| [MCP Security](instructions/mcp-security.instructions.md) | Local tooling, project selection, permissions and untrusted tool output |

## Starting Context

- Read [README](../README.md), the [documentation index](../docs/README.md) and
  only the affected system's documentation and nearby implementation.
- Package facts come from Packages/manifest.json and packages-lock.json; editor
  version comes from ProjectSettings/ProjectVersion.txt, not older prose.
- Gameplay is XY/Physics2D. Z is render depth; Isometric Z As Y is a rendering
  layout, not permission to move gameplay back to XZ.
- Preserve MVC, state machines, events and manager/loader/applier ownership.
  Service Locator assembles engine services; do not spread it through gameplay.
- Clients send intentions; the server owns gameplay outcomes.
- Distinguish implemented, verified, historical and planned. Do not describe MMO
  persistence, streaming or fixed-tick migration as finished without evidence.

This setup adapts RemakeSoF's organization, not its gameplay, package constraints,
namespaces or reference documents.

Reviewed: 2026-11-01