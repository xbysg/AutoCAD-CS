# Gameplay expansion design

## Intent

Extend the Simplified Chinese edition for full AutoCAD 2026 with grenades,
bomb objectives, a second training map, and configurable bots. Preserve the
existing Dust 2 elimination game and its Russian and English text.

## Approach

1. Keep game simulation independent of AutoCAD and expose immutable render
   snapshots. This preserves the existing headless test harness and UI thread
   model; host-only gameplay or a separate game engine would duplicate logic.
2. Add grenade inventory and simulated projectile/effect state to combat,
   using the existing vector renderer for visible projectiles and effects.
   Support HE, flash, and smoke with purchase, selection, and finite supplies.
3. Add an explicit bomb-mode launch command so the existing CS16 elimination
   rules remain available. T can plant at a marked site, CT can defuse, and a
   planted bomb overrides elimination until defused or exploded. Bots should
   play the objective when the human is on the other team.
4. Add a small, original training arena as a second embedded scene with its
   own collision, team spawn points, navigation, goals, and spectator overview.
   Provide a separate launch command instead of replacing a live scene while
   the background rendering worker is using it.
5. Add a bot settings menu for team-balanced counts and an optional follow
   behavior. Keep the existing H difficulty controls and default 5-vs-5 game.

## Constraints

- Full AutoCAD on Windows x64; AutoCAD 2025–2026 uses .NET 8.
- Chinese remains the default; all new menus and messages support Chinese,
  English and Russian.
- No new paid assets or external services. Existing assets and other host
  versions remain supported.
- Preserve original game controls and state at round restarts; prevent duplicate
  throws, interrupted planting/defusing, and bomb wins after a successful defuse.
- Validate behavior in the existing headless simulation and separately report
  whether the AutoCAD 2026 graphical host could be tested.
