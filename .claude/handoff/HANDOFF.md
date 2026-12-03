# Mowtow ticoun — passation de session (3 décembre 2026)

> **À Claude, sur le nouvel ordinateur :** lis ce fichier en entier, puis `Docs/GDD.md`.
> **La prochaine instruction de l'utilisateur est : « Go J3 ».**
> Ne refais pas J0–J2 : ils sont faits et vérifiés. Démarre directement J3.

Contenu de ce dossier :
- `HANDOFF.md` : ce résumé. C'est la source principale, à lire en premier.
- `memory/` : les mémoires persistantes de la session d'origine. Recopie-les dans le dossier mémoire du nouveau poste.
- `conversation-2026-12-03.jsonl` : la transcription brute et complète (22 Mo). Ne la consulte que pour retrouver un détail précis, avec une recherche (`grep`), pas en la lisant en entier.

---

## 1. Le projet

- **Jeu** : « Mowtow ticoun », FPS narratif d'horreur psychologique pour PC, sous Unity **6000.6.0f1**, URP 17.6 et Input System 1.20.
- **Destinataire** : un cadeau de Noël surprise de l'utilisateur pour sa copine. Échéance : 24-25 décembre 2026.
- **Ce qu'elle aime** : les motos, l'horreur psychologique et visuellement dérangeante, la médecine (elle veut devenir infirmière).
- **Style** : low poly assez réaliste, façon *Fears to Fathom*. Le **juice**, les visuels et le son sont prioritaires.
- **Concept retenu : A, « Garde de nuit »**.
  - Une étudiante infirmière va en moto à une clinique de nuit, pendant 3 nuits.
  - Le twist : la patiente du lit 7, c'est elle, dans le coma après un accident de moto.
  - La fin est tendre, avec un message de Noël.
- **Design complet** : `Docs/GDD.md` (piliers, nuits, mécaniques, palette, jalons).
- **Crédits** : `Docs/CREDITS.md`. Le modèle « 2015 YAMAHA YZF-R6 » de dragos12_ (Sketchfab) est sous licence **CC-BY-4.0** et doit rester crédité.

## 2. Règles de l'utilisateur (impératives)

1. **Ne jamais toucher à git ni à GitHub** : pas d'init, de commit, de push ni de remote. L'utilisateur gère les deux.
2. **Pas de script unique qui instancie tout dans la scène.** Les GameObjects sont présents dans la scène et en prefabs, réglables dans l'Inspector.
   - On procède avec des **builders éditeur** (menu `Mowtow/Builders/...`). Ils génèrent prefabs, matériaux, sons et scènes une seule fois.
   - Le résultat est fait de prefabs et d'objets de scène normaux.
3. **Développement par jalons.** L'utilisateur valide les choix de design avant qu'on les construise.
4. **Langue** : l'utilisateur écrit en français. Réponds en français, et rédige textes de jeu et commentaires de code en français.

## 3. Préférences exprimées

- **Moto** : elle doit être **noire**.
  - L'inclinaison doit être **douce**. C'est l'animation de bascule qui était « trop violente », pas la vitesse de rotation.
  - Réglage actuel : SmoothDamp, 0,45 s, 55 °/s max, 38° max. La caméra est adoucie aussi.
- **Modèle** : l'utilisateur a demandé une R7, puis a fourni le GLB de la **R6** et dit « intègre la R6 ».
  - Le prefab s'appelle toujours `YamahaR7.prefab`, pour garder les références.
  - Si le GLB manque, le builder reconstruit la moto en primitives.
- **Soins** : il a choisi « peaufiner les soins » avant J3. C'est fait (voir 4.4).

## 4. État d'avancement

| Jalon | État | Où |
|---|---|---|
| J0 Fondations | ✅ | `Editor/MowtowJ0Builder.cs`, scène `Sandbox` |
| J1 Moto | ✅ | `Editor/MowtowJ1Builder.cs`, scène `RoadTest` |
| J2 Soins (5 mini-jeux) + finition | ✅ | `Editor/MowtowJ2Builder.cs`, scène `CareTest` |
| **J3 Horreur** | ⏭️ **prochaine étape** | — |
| J4 Nuit 1 complète (vertical slice) | à faire | |
| J5 Nuits 2-3 + fin | à faire | |
| J6 Shell & polish (menu, options, sauvegarde, crédits, build) | à faire | |

Tous les chemins ci-dessous sont relatifs à `Assets/_Game/`.

### 4.1 J0 : fondations
- **Joueur** (`Scripts/Player/`)
  - Scripts : `PlayerInputHandler`, `FirstPersonController`, `FirstPersonLook`.
  - `PlayerInputHandler.CursorFree` sert aux soins : le curseur n'est alors plus reverrouillé au clic.
- **Juice** (`Scripts/Feel/`)
  - Scripts : `HeadBob`, `CameraSway`, `CameraShaker` (statique `ShakeAll(amount)`), `FovKick` (`ExternalOffset`, `Punch`) et `PunchScale`.
- **Interaction** (`Scripts/Interaction/`)
  - `Interactable` est une classe abstraite. Elle expose `Prompt`, `CanInteract`, `OnInteract` et `SetInteractable`.
  - Autres scripts : `PlayerInteractor` (sphere cast depuis la caméra, propriété `Locked`), `InteractableHighlight` (gère `_BaseColor` et `baseColorFactor` glTF), `SimpleInteractable` et `LightSwitch`.
- **Monde, UI, audio**
  - Scripts : `World/NeonLight` (champ `flickerAmount`), `UI/InteractionHUD`, `UI/ScreenFader` (`FadeTo`), `Audio/FootstepAudio` et `SurfaceData`.
- **Rendu**
  - Une Renderer Feature plein écran « RetroScreen » applique le shader VHS `Art/Shaders/RetroScreen.shader`.
    - Effets : pixellisation, dither, aberration, scanlines, wobble.
    - Le paramètre `_Distortion` est prévu pour le stress.
  - S'y ajoutent un profil Volume global (`MowtowJ0Builder.BuildVolumeProfile()`) et un brouillard ExponentialSquared.
- **Palette** (constantes publiques de `MowtowJ0Builder`) : `NightTeal #0E1A24`, `ClinicNeon #B8D8C0`, `DirtyWhite #D9D4C7`, `DarkBlood #7A1414`, `HeadlightWarm #FFD27A`, `YamahaBlue #1E3FAF`.
- **Helpers internes réutilisables** de `MowtowJ0Builder` : `Child`, `Box`, `SavePrefab`, `Set`, `SetArray`, `Hex`, `Mat`, `ConfigureClip`.
- **Sons placeholder** : synthétisés en WAV par `Editor/MowtowAudioSynth.cs` (`WriteWav`, `Rate = 44100`).

### 4.2 J1 : moto
- **Scripts** (`Scripts/Vehicles/`)
  - `MotorcycleController` gère la physique arcade.
    - Boîte 6 vitesses automatique et inclinaison `atan(v·ω/g)`.
    - Os du modèle pilotés via `steerAxis` / `wheelSpinAxis`, avec rotations de base mémorisées.
  - Autres scripts : `BikeInput`, `BikeCamera`, `MotorcycleRider` (`Mount`/`Dismount`), `BikeMountInteractable`, `EngineAudio`, `BikeDashboard`, `BikeEffects`, `BikeCrashHandler` et `GaugeNeedle`.
- **Route** : `World/RoadPath` génère une route en spline Catmull-Rom. Ses rails ont des colliders épais invisibles.
- **Modèle R6** : `Art/Models/Source/R6/Yamaha_R6_2015.glb`, importé avec glTFast (`com.unity.cloud.gltfast` 6.21).
  - Livrée repeinte en noir, rétros assombris.
  - Les os pilotés sont `BONE_HANDLE_47`, `BONE_F_VIS_WHEEL_40`, `BONE_B_VIS_WHEEL_25` et `BONE_RPM_NEEDLE_49`.
- **Sons** : `Editor/MowtowBikeSynth.cs` (moteur bicylindre à 270°, vent, frottement, etc.).
- **Non vérifié visuellement** : le sens de rotation des roues et le sens de balayage de l'aiguille.

### 4.3 J2 : soins (`Scripts/Care/`, prefabs dans `Prefabs/Care/Care_*.prefab`)
- **`CareStation`** est la classe abstraite, dérivée d'`Interactable`.
  - À l'interaction, la caméra glisse vers `viewPoint` et le joueur est figé.
  - La souris devient un curseur dessiné par le HUD. Clic droit ou Échap pour quitter.
  - Helpers fournis : `MouseRay`, `MouseOver`, `MouseOnPlane`, `SetHover`, `Step`, `Instruction`, `Progress`, `Fail`, `Complete`, `Fly`, `LockExit` et `CanGlow`.
  - Événement : `Completed`.
- **Les 5 postes**
  - `VitalsStation` : brassard, poire, valve, battements de Korotkoff, tension « TA 12/8 ».
  - `InjectionStation` : viser la veine au pli du coude (curseur vert), ralenti à la piqûre, piston.
  - `IVStation` : poche, molette jusqu'à 30 gouttes/min.
  - `DressingStation` : frotter la plaie (mousse), pansement à lisser pli par pli.
  - `PillStation` + `Pill` : pilulier Matin / Midi / Soir, ordonnance « lit 7 ».
- **Autres scripts**
  - `CareHUD` : consigne, « ÉTAPE n / N », barre de progression, curseur, tampon « SOIN VALIDÉ », erreurs, « GARDE n / 5 ».
  - `ShiftTracker` : expose l'UnityEvent `onShiftComplete`, **pas encore branché**. À relier en J3/J4.
  - `PatientBreathing` : respiration sous le drap, tête et main.
    - Propriétés **`RateMultiplier`** et **`Stillness`** prévues pour les événements d'horreur de J3.
- **Sons** : `Editor/MowtowCareSynth.cs`.
- **Scène de test** : `Scenes/CareTest.unity`, une salle avec 4 lits, un bureau, des néons (dont un qui clignote) et un moniteur cardiaque.
- **Tests** : les 5 soins ont été joués de bout en bout en Play mode avec une souris simulée.
- **Difficulté** : pas encore calibrée à la vraie souris (tolérance sur la veine, quantité de frottement, etc.).

## 5. Piloter Unity depuis Claude

- On utilise la CLI Unity (package `com.unity.pipeline`). Le skill `using-unity`, sous `.claude/skills`, contient la référence `unity-cli`.
  ```bash
  U="unity command --caller plugin --skill unity-cli --project-path ."
  $U script recompile ; unity status --until-ready --project-path .
  $U script eval -- --code 'Mowtow.EditorTools.MowtowJ2Builder.Build(true); "ok"'   # true = reconstruit aussi la scène
  $U editor.playmode start / stop
  $U capture game_view -- --output-path <png>
  $U console get -- --since <cursor> --level error
  ```
- **Sortie de `eval`** : lire avec `head -1`, la dernière ligne est vide.
- **Après une recompilation** : la CLI peut perdre l'instance quelques secondes. Attendre avec `unity status --until-ready`.
- **Bruit de console à ignorer** : « Event in buffer is already marked as handled » vient de l'Input System.
- **Simuler la souris en Play mode** :
  - Mettre temporairement `InputSystem.settings.editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView`.
  - Remplacer la vraie souris par une souris virtuelle (`InputSystem.AddDevice<Mouse>("TestMouse")` puis `MakeCurrent`, en désactivant la vraie).
  - Envoyer `QueueStateEvent` avec appui et relâchement **dans des frames séparées**.
  - Le delta doit être fourni explicitement.
  - **Tout restaurer ensuite.**
- **Clavier simulé** : `InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.D))` avec `Cursor.lockState = Locked`.
- **Pas de node ni de python** sur le poste d'origine. Utiliser PowerShell ou Bash, mais les scripts `.ps1` sont bloqués par la politique d'exécution.

## 6. Prochaine étape : J3 Horreur (« Go J3 »)

D'après le GDD, à proposer et construire :
- **Déclencheurs** : `TriggerZone` et des composants `HorrorEvent` posés dans la scène, sans spawner global.
  - Exemples d'événements : une porte qui se referme, un néon qui meurt, un bip cardiaque désynchronisé, une patiente qui se fige (`PatientBreathing.Stillness`), une respiration qui s'emballe.
- **Stress** : une valeur 0→1, cachée au joueur.
  - Elle pilote le post-process (vignette, aberration, grain, distorsion de l'objectif, désaturation et `_Distortion` du shader RetroScreen), un acouphène et la respiration.
- **Lumières** : néons qui clignotent et vacillent.
- **Brancher la garde** : relier `ShiftTracker.onShiftComplete` à un événement de fin de garde.
- **Test** : une scène de test ou un ajout à `CareTest` pour essayer les événements.
- Comme pour J0–J2, passer par un `Editor/MowtowJ3Builder.cs` qui produit prefabs et scène. Vérifier ensuite en Play mode avec des captures.

## 7. Reprendre sur le nouvel ordinateur

1. **Ouvrir le projet dans Unity 6000.6.0f1.** Les packages `com.unity.pipeline` et `com.unity.cloud.gltfast` sont dans le manifest.
2. **Recopier les mémoires.** Copier les fichiers de `.claude/handoff/memory/` dans le dossier mémoire de Claude Code pour ce projet sur le nouveau poste : `~/.claude/projects/<chemin-du-projet-encodé>/memory/`.
3. **(Optionnel) Reprendre la conversation brute.** Copier `conversation-2026-12-03.jsonl` dans `~/.claude/projects/<chemin-du-projet-encodé>/`, puis lancer `claude --resume`.
   - Le nom du dossier encode le chemin du projet. Il change si le projet n'est pas au même emplacement.
4. **Ou plus simplement** : ouvrir une nouvelle session et dire « Lis `.claude/handoff/HANDOFF.md` et continue : Go J3 ».
