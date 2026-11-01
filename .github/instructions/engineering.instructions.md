---
description: "Use when editing Riftstorm C# code, isometric Unity gameplay, UI, data loading, physics, assets or networking."
applyTo: "Assets/Scripts/**/*.cs,Assets/StreamingAssets/**/*.json,Assets/**/*.uxml,Assets/**/*.uss"
---
# Riftstorm Engineering

## C# And Ownership

- Prefer explicit types; var is acceptable only when the right-hand type is obvious.
- Use target-typed construction: `List<Thing> things = new();`. Do not prescribe
  `new(TypeName)` or claim an unmeasured IL performance benefit.
- Add XML documentation to new types, methods and public members.
- Instance fields use m_PascalCase, static fields s_PascalCase, public members
  PascalCase, locals camelCase. Preserve established constant naming locally.
- Use clear guards, specific errors, small cohesive methods and immutable data
  where practical. No speculative interfaces or unrelated cleanup.
- Aim below 400 lines per type/file; evaluate decomposition near 500 and require
  it near 800. Partial files alone do not prove responsibility separation.

## Architecture

- Preserve scene MVC (BaseApplication, Model, View, Controller), typed events and
  the existing CRTP state-machine abstractions in Runtime/Core.
- Managers own current state and orchestrate. Loaders load; appliers apply concrete
  data. States coordinate transitions; views render and emit user intentions.
- Pure shared services use the existing ServiceLocator, registered by the
  application composition root. Internal helpers are owned by their manager.
- Gameplay receives direct dependencies/data/events. Do not add chains through
  ApplicationEntryPoint.Singleton or new global gameplay locators.
- Keep NGO/MonoBehaviour adapters thin; do not force a large architectural rewrite
  into a small behavior change.

## Unity Lifecycle And Assets

- Use events, callbacks, state machines and cancellable async workflows, not
  coroutines or Update polling for initialization/sequence control.
- Rendering updates and deliberate fixed simulation steps are legitimate loops.
  Tick-based cooldown/lifetime values are not arbitrary timer-driven sequences.
- Give subscriptions, native handles, pooled objects and cancellation sources an
  explicit owner; unsubscribe and cancel/dispose symmetrically on teardown.
- Use only the new Input System, including editor/debug input tools.
- Runtime configuration belongs in StreamingAssets JSON using Newtonsoft.Json.
  Reuse local loader/cache/fallback patterns and preserve existing async asset
  loaders instead of converting everything to synchronous I/O.
- No Resources folder or Resources.Load. Prefabs use PrefabManager/Addressables;
  registries and handles are not bypassed. Serialized asset references are
  appropriate for fonts, materials, prefabs and Tile assets.
- Unity Tile/Palette assets are legitimate engine assets, not a replacement for
  JSON gameplay configuration. Do not store gameplay state in ScriptableObjects.

## Isometric World And UI

- Read [the map contract](../../docs/ISOMETRIC_MAP.md) before world/rendering work.
- Movement, picking, range checks and projectiles use XY/Physics2D. Keep Z as
  render depth and collision cells at Z=0. The orthographic camera is not tilted.
- Reuse WorldCollision2D for shared authority/prediction/replay foot sweeps.
  Do not add Rigidbody force movement or a separate client collision model.
- Separate floor/building/roof/detail visuals from solid footprints. Preserve
  terrain phase continuity, foot pivots and SortingGroup layer ordering.
- PlayerCombat/NpcController facing is data, not sprite-root rotation.
- Preserve UI Toolkit and existing HUD/view/input routing; no parallel UI framework
  or duplicated manager state in UI.

## Networking And Performance

- Validate intentions server-side: movement, targets, resources, cooldowns, hits
  and malformed input. Never trust client damage or final positions.
- Preserve owner prediction/reconciliation and remote interpolation contracts.
  Cover server-only, owner, remote and late-join paths for network changes.
- Use persistent state for late join and minimal events for transient effects.
  Do not make each visual projectile/particle a NetworkObject.
- New authoritative simulation should use fixed server ticks; the existing
  command/frame-time movement path is a migration target, not already fixed.
- Current scale target: about 15 players and a few hundred enemies. Avoid hot-path
  LINQ, reflection, boxing and per-frame allocations. Cache lookups, reuse buffers
  and existing pooling; measure optimization claims.
- Combat silhouettes and telegraphs outrank particle volume. Keep release logging
  quiet and never log credentials or authentication tokens.

Reviewed: 2026-11-01