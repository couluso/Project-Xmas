---
name: project-mowtow-ticoun
description: "ProjectXMas = \"Mowtow ticoun\", Unity 6.6 URP FPS horror gift game for the user's girlfriend, due Christmas 2026"
metadata:
  node_type: memory
  type: project
  originSessionId: 69525261-24d8-4c1a-b84b-482c061ccdd2
  modified: 2026-12-03T12:03:42.808Z
---

Game "Mowtow ticoun": Unity 6000.6 URP, 3D FPS, PC. Surprise gift for the user's girlfriend, release for Christmas (2026-12-24/25).
She likes motorcycles, psychological/disturbing horror, medicine (wants to be a nurse).
Look: low-poly semi-realistic, Fears to Fathom vibe. Juice, visuals and sound are top priority.
Story: light psychological horror, no heavy lore.
Decided 2026-12-03: Concept A "Garde de nuit" (nursing student rides to night clinic, 3 nights, twist = she's the coma patient after a bike crash, tender ending). The bike must be a Yamaha R7. Design in Docs/GDD.md.
J0 (foundations) built 2026-12-03 via editor tool Assets/_Game/Editor/MowtowJ0Builder.cs (menu Mowtow/Builders); Unity driven with `unity command` (com.unity.pipeline installed).
J1 (bike + RoadTest scene) built 2026-12-03 via MowtowJ1Builder.cs. User then supplied a Sketchfab "2015 Yamaha YZF-R6" GLB (dragos12_, CC-BY-4.0 — must stay credited, see Docs/CREDITS.md) and said "intègre la R6": it replaced the primitive R7 (glTFast installed), bike must be black. Prefab still named YamahaR7. User wants a gentle lean animation, not a sharp one.
J2 (5 nursing care mini-games + CareTest scene) built 2026-12-03 via MowtowJ2Builder.cs; all 5 verified in Play mode. Next: J3 horror (TriggerZone, HorrorEvent, stress → post-process), only when user says go.
Testing tip: to simulate mouse in Play mode, temporarily set InputSystem.settings.editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView and keep press/release in separate frames (restore afterwards).

**Why:** personal gift, hard deadline.
**How to apply:** scope milestones to fit before Christmas; see [[dev-rules-mowtow]].
