---
name: dev-rules-mowtow
description: "User's dev rules for ProjectXMas - never touch git/GitHub, scene-placed GameObjects + prefabs, milestone-based dev"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 69525261-24d8-4c1a-b84b-482c061ccdd2
  modified: 2026-12-03T10:17:54.953Z
---

- Never touch git or GitHub (no init, commit, push, remote) — the user manages both.
- No single bootstrap script instantiating everything: GameObjects live in the scene and as prefabs, configured in the Inspector.
- Develop by milestones (jalons), progressively; the user validates design choices (e.g. genre) before building.

**Why:** user's explicit rules for [[project-mowtow-ticoun]].
**How to apply:** build scenes/prefabs via editor tooling or ask the user to place them; propose, then wait for validation on design.
