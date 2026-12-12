---
name: project-mowtow-ticoun
description: "ProjectXMas = \"Mowtow ticoun\", Unity 6.6 URP FPS horror gift game for the user's girlfriend, due Christmas 2026"
metadata:
  node_type: memory
  type: project
  originSessionId: 69525261-24d8-4c1a-b84b-482c061ccdd2
  modified: 2026-12-07T01:40:00.000Z
---

Game "Mowtow ticoun": Unity 6000.6 URP, 3D FPS, PC. Surprise gift for the user's girlfriend, release for Christmas (2026-12-24/25).
She likes motorcycles, psychological/disturbing horror, medicine (wants to be a nurse).
Look: low-poly semi-realistic, Fears to Fathom vibe. Juice, visuals and sound are top priority.
Story: light psychological horror, no heavy lore.
Decided 2026-12-03: Concept A "Garde de nuit" (nursing student rides to night clinic, 3 nights, twist = she's the coma patient after a bike crash, tender ending). The bike must be a Yamaha R7. Design in Docs/GDD.md.
J0 (foundations) built 2026-12-03 via editor tool Assets/_Game/Editor/MowtowJ0Builder.cs (menu Mowtow/Builders); Unity driven with `unity command` (com.unity.pipeline installed).
J1 (bike + RoadTest scene) built 2026-12-03 via MowtowJ1Builder.cs. User then supplied a Sketchfab "2015 Yamaha YZF-R6" GLB (dragos12_, CC-BY-4.0 — must stay credited, see Docs/CREDITS.md) and said "intègre la R6": it replaced the primitive R7 (glTFast installed), bike must be black. Prefab still named YamahaR7. User wants a gentle lean animation, not a sharp one.
J2 (5 nursing care mini-games + CareTest scene) built 2026-12-03 via MowtowJ2Builder.cs; all 5 verified in Play mode.
J3 (horror: StressManager, TriggerZone, HorrorEvent subclasses, Door, HeartMonitor, TitleCard, HorrorTest scene) built 2026-12-03 on a second PC via MowtowJ3Builder.cs; verified in Play mode with captures.
Realism pass 2026-12-03 (user request before J4): real Freesound CC0 sounds via Editor/MowtowRealAudio.cs (tagged "mowtow:real", builders skip them); Renderpeople CC-BY patients (Claudia, Carla; user downloaded the GLBs in their own Chrome) posed lying by Editor/MowtowPatientBuilder.cs, used in J2 beds (Claudia). Film grain lowered. User still has to judge sounds by ear. Next: J4 Night 1 vertical slice.
J4 Night01 built 2026-12-03 via MowtowJ4Builder.cs (house → road → clinic, random cares per PatientBed prefab, alarm, ride home + fade); flow verified in Play mode, awaiting the user's playtest. Next: J5 Nights 2-3 + ending.
J4 playtest fixes 2026-12-04: bigger clinic (ground floor + upper floor, elevator, 8 rooms), NightRoster random 3-6 patients with 1-3 to admit at the reception desk (AdmissionStation: check file vs ID card, stamps), notebook UI (TAB = patients tab, Esc = pause tab, colored tabs), pills care fixed (starts at desk, view orientation), z-fights/house furniture fixed. Only 2 Renderpeople models, so faces repeat.
J4 "Ajustements" round 2026-12-04: pill table in every room (prescription seeded by care combination, 6 pill kinds, hold 2), deer replaced by WatcherEvent silhouette (bike autopilot + forced camera), whiteboard step in admission, notebook slides from left and only ducks audio, Openable furniture, AudioOcclusion, elevator displays/music. Moving parts must be non-static (static batching froze the elevator doors). Old Deer.prefab left unused. Follow-up: user rejected the autopilot → WatcherEvent now uses slow motion (timeScale 0.15) + forced look, violin-stab screech. Perf: shadowed point lights caused ~13 FPS near clinic; LightBudget keeps shadows on the 3 nearest lights only (→130 FPS). Keep new lights shadowless or let the budget handle them.
A 2026-12-06 Blender attempt at extra low-poly patients (forked session) was never saved to the project; only Claudia + Carla exist.
Round 3 (2026-12-06/07): user chose "variants of the 2 current models" (no men yet) → PatientLook recolored looks (gown/hair/skin, 5 per model). Draped sheet mesh (MowtowSheetBuilder). Notebook replaced by a Fears-to-Fathom phone (Phone.cs, apps Patients/Nuit/Messages/Réglages, Receive()/PhoneMessageEvent for scripted SMS — user plans future story messages). End of night: ride 15 s → fade → home → sleep on sofa (SleepSpot/SleepEvent) → alarm → "NUIT 2" card (Night02 scene not built yet). Silhouette = black-tinted Renderpeople body with glowing eyes. Bike rider arms hidden when on foot. IV target exactly 30, 1 per wheel notch.
Round 4 (2026-12-07): silhouette stare shortened (she bolts), phone hides patient files until arrival (RevealPatients), ClinicParking (auto-stop on arrival, bike respawned parked facing the road at first patient), patients can move to rooms while player faces the whiteboard, sheet collider removed (was blocking syringe raycasts).
Round 5 (2026-12-07): whiteboard click fixed (MouseRay skips player capsule), assisted parking brake from Entree_Freinage (player keeps steering), IV rate random 18-45 shown on prescription, sheet rebuilt so the whole care arm lies on top (flank wall outside the body, double-sided), room plaques beside doors, clinic renamed "Clinique des Pains", floor-1 rooms reversed (Salle 9 at the end, Chambre 5 by the elevator), silhouette 0.3 s + running steps, ride-home fade on a road zone (Zone_Fondu_Retour). Still open: random wound position for the dressing mini-game (user said "si possible"), user's own playtest of round 5, then J5.
Apartment (2026-12-13): user supplied a rough reference prefab Assets/_PREFABS/Appartment.prefab (positions only, ~2x scale) → Editor/MowtowJ4Apartment.cs (partial of MowtowJ4Builder) builds "Immeuble": flat 3B on floor 3 (scale 0.6 of the prefab; loft bed with full-size mattress over a deep sofa-bed, desk facing the room, dining table with TV on the wall, full-length bathtub + product rack, L kitchen, dish pile), neon hallway with locked neighbor doors, elevator (generalized Lift(), shared with the clinic), lobby, bike parked at the entrance; road start moved there. Player can sleep on bed or sofa. User's next TODO (commit e803fd2): "commencer la vraie mise en scène".
Handoff for the user's other PC: .claude/handoff/HANDOFF.md (kept up to date on request).
Testing tip: to simulate mouse in Play mode, temporarily set InputSystem.settings.editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView and keep press/release in separate frames (restore afterwards).

**Why:** personal gift, hard deadline.
**How to apply:** scope milestones to fit before Christmas; see [[dev-rules-mowtow]].
