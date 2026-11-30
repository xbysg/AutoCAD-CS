# Gameplay expansion implementation plan

> **For agentic workers:** Use test-driven development and execute tasks in
> order. Each task has a headless behavioral check before implementation.

**Goal:** Add grenades, bomb rounds, a training arena, and bot settings.

**Architecture:** The simulation owns mutable state and passes immutable
snapshots to the vector renderer. Distinct AutoCAD launch commands select a
scene and mode; shared combat, controls and translations remain reusable.

**Tech stack:** C#, .NET Framework 4.7/4.8, .NET 8/10, AutoCAD .NET API,
JSON scene data, existing preview checks.

**Spec:** `docs/superpowers/specs/2026-11-30-gameplay-expansion-design.md`

## Global constraints

- Keep existing elimination game and default team sizes operational.
- New user-facing messages support Chinese, English and Russian.
- Gameplay logic runs without an AutoCAD host in the preview checks.

## Review focus

- Actions must stop on death, menus, pause, or round reset.
- Smoke, flashes, explosions and bomb damage must respect visibility/walls.
- A planted bomb survives T elimination and cannot both explode and defuse.
- Map selection must not race an existing background renderer.
- Bot count and team changes must never create empty spawns or invalid paths.

### Task 1: Grenades

Files: `src/Combat.cs`, `src/GameDrawing.cs`, `src/Scene.cs`, new focused
combat helper, `tests/preview`, project include lists and user guide.

- [ ] Add failing checks for purchase limits, single throw per click, blast
      damage, flash duration, smoke visibility and reset; run and observe red.
- [ ] Implement inventory, projectile movement, effects and localized HUD.
- [ ] Run focused grenade checks and existing combat/round checks.

### Task 2: Bomb mode

Files: `src/RoundPlay.cs`, combat helper, input capture, CAD commands, HUD,
`tests/preview`, project include lists and user guide.

- [ ] Add failing checks for site-limited timed planting, interruption,
      timed defuse, explosion, winner and T elimination after planting.
- [ ] Implement player and bot objective behavior, new launch command and HUD.
- [ ] Run focused bomb checks and the existing elimination regression checks.

### Task 3: Training arena

Files: `assets/training-scene.json`, `src/Scene.cs`, CAD commands, navigation
goals, spectator view, project include lists, tests and user guide.

- [ ] Add failing checks for loading, spawning, wall/floor collision, bot
      paths, rendering and the second-map launch selection.
- [ ] Implement a compact original arena with matching scene data.
- [ ] Run the map checks and both game modes on the existing map.

### Task 4: Bot settings

Files: `src/Combat.cs`, `src/RoundPlay.cs`, input/actions and HUD, tests and
user guide.

- [ ] Add failing checks for balanced counts, team changes, follow and reset.
- [ ] Implement a localized settings menu with supported count choices and an
      optional follow behavior; keep H for difficulty.
- [ ] Run focused checks, the full preview suite and compatibility builds.

### Delivery

- [ ] Review changes and verify game checks on supported runtimes.
- [ ] Build and package the updated version; state whether CAD 2026 GUI testing
      was possible, and update the user's existing branch when authorized.
