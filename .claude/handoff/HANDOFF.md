# Mowtow ticoun — passation de session (13 décembre 2026)

> **À Claude, sur l'autre poste :** lis ce fichier en entier, puis `Docs/GDD.md` (source de vérité du design et de ce qui est implémenté).
> **État :** J0 à J4 (Nuit 1 jouable de bout en bout) sont faits, avec cinq rondes d'ajustements.
> Le 13 décembre, l'appartement de départ a été refait d'après le prefab de référence de l'utilisateur, avec une ronde de retouches (section 3.5).
> **Attends la prochaine instruction de l'utilisateur.** D'après son dernier commit (`e803fd2`), la suite prévue est de
> « commencer la vraie mise en scène ». Autres pistes :
> - de nouveaux ajustements de l'appartement après son test ;
> - la blessure aléatoire du pansement ;
> - J5 (Nuits 2-3 + fin).

Contenu de ce dossier :
- `HANDOFF.md` : ce résumé. C'est la source principale, à lire en premier.
- `memory/` : les mémoires persistantes à jour. Recopie-les dans le dossier mémoire du nouveau poste.
- `conversation-2026-12-13.jsonl` : la transcription brute de la dernière session (rondes 3 à 5 et appartement, environ 48 Mo).
  Ne la consulte que pour retrouver un détail précis, avec `grep`. Ne la lis pas en entier.
- `conversation-2026-12-03.jsonl` : la transcription des jalons J0 à J2 (ancienne).

---

## 1. Le projet

- **Jeu** : « Mowtow ticoun », FPS narratif d'horreur psychologique pour PC, sous Unity **6000.6.0f1**, URP et Input System.
- **Destinataire** : un cadeau de Noël surprise de l'utilisateur pour sa copine. Échéance : **24-25 décembre 2026**.
- **Ce qu'elle aime** : les motos, l'horreur psychologique et dérangeante, la médecine (elle veut devenir infirmière).
- **Style** : low poly assez réaliste, façon *Fears to Fathom*. Le juice, les visuels et le son sont prioritaires.
- **Concept « Garde de nuit »** : une étudiante infirmière va en moto à une clinique de nuit, sur 3 nuits.
  - Le twist : la patiente du lit 7, c'est elle, dans le coma après un accident de moto.
  - La fin est tendre, avec un message de Noël.
- **Crédits obligatoires** (`Docs/CREDITS.md`) :
  - le modèle Sketchfab « 2015 YAMAHA YZF-R6 » de dragos12_ (CC-BY-4.0) ;
  - les scans Renderpeople (CC-BY) des patientes Claudia et Carla ;
  - les sons Freesound CC0.

## 2. Règles de l'utilisateur (impératives)

1. **Ne jamais toucher à git ni à GitHub** : pas de commit, de push ni de remote. L'utilisateur gère les deux.
2. **Pas de script unique qui instancie tout.** Les objets vivent dans la scène et en prefabs, réglables dans l'Inspector.
   Ils sont générés par des **builders éditeur** (menu `Mowtow/Builders/...`).
3. **Développement par jalons.** L'utilisateur valide les choix de design avant qu'on les construise.
4. **Langue** : réponds en français. Textes du jeu et commentaires de code en français.
5. **Téléchargements** : demander l'autorisation à chaque fois. Ne jamais saisir de mot de passe ni de jeton.
6. **Moto** : elle reste **noire**. Le prefab garde le nom `YamahaR7` même si c'est le modèle R6. L'inclinaison doit rester douce.

## 3. Avancement

| Jalon | État | Où |
|---|---|---|
| J0 Fondations | ✅ | `Editor/MowtowJ0Builder.cs`, scène `Sandbox` |
| J1 Moto | ✅ | `MowtowJ1Builder.cs`, scène `RoadTest` |
| J2 Soins (5 mini-jeux) | ✅ | `MowtowJ2Builder.cs`, scène `CareTest` |
| J3 Horreur (stress, événements, portes, moniteur) | ✅ | `MowtowJ3Builder.cs`, scène `HorrorTest` |
| J4 Nuit 1 complète + 5 rondes d'ajustements | ✅ | `MowtowJ4Builder.cs`, scène **`Night01`** |
| J5 Nuits 2-3 + fin | ⏭️ à faire | `Night02` n'existe pas encore : le carton « NUIT 2 » affiche « À suivre... » |
| J6 Shell & polish (menu, options, sauvegarde, crédits, build) | à faire | |

Tous les chemins sont relatifs à `Assets/_Game/`. Le détail de chaque système est dans `Docs/GDD.md`.

### 3.1 Déroulé de la Nuit 1 (`Night01`)
1. Appartement 3B au 3e étage, couloir aux néons, ascenseur, hall, puis la moto garée devant l'immeuble.
2. Route d'environ 1,3 km. La silhouette au bord de la route (`WatcherEvent`) arrive en chemin.
3. **Clinique des Pains**.
   - Freinage assisté au parking.
   - Admissions à l'accueil (dossier contre carte d'identité, tampons, tableau blanc).
4. Soins tirés au hasard dans les chambres. Le téléphone tient lieu de carnet et de pause.
5. Fin de garde, retour en moto avec fondu sur une zone de la route.
6. Retour à l'appartement : dormir dans le lit mezzanine ou sur le canapé, réveil, carton « NUIT 2 ».

### 3.2 Ronde 3 (6-7 décembre)
- **Variantes d'apparence** (`PatientLook`) : 5 par modèle. Il n'existe que 2 modèles, Claudia et Carla.
- **Drap drapé** : maillage généré par `Editor/MowtowSheetBuilder.cs`.
- **Téléphone** (`Scripts/Night/Phone.cs`) : il remplace le carnet, avec 4 applis :
  - Patients ;
  - Nuit ;
  - Messages : `Receive(contact, texte, deMoi)` ou `PhoneMessageEvent`. L'utilisateur prévoit des SMS scénarisés plus tard ;
  - Réglages : sert de pause.
- **Fin de nuit** : `SleepSpot` / `SleepEvent`.

### 3.3 Ronde 4 (7 décembre)
- La silhouette détale plus vite.
- Les dossiers patients n'apparaissent dans le téléphone qu'à l'arrivée.
- `ClinicParking` remet la moto garée, tournée vers la route, à la première patiente prise en charge.
- Les patientes peuvent rejoindre leur chambre pendant qu'on écrit au tableau.
- Le collider du drap est supprimé : il bloquait la seringue.

### 3.4 Ronde 5 (7 décembre)
- **Tableau blanc** : `CareStation.MouseRay` ignore la capsule du joueur. Avant, on ne pouvait cliquer que sur les bords.
- **Moto** : le freinage assisté commence en franchissant `Entree_Freinage`, ou plus tôt si l'arrivée est trop rapide.
  - La joueuse garde la direction.
  - Le code est dans `MotorcycleController.Assisted`, `AssistBrake` et `AssistThrottle`.
- **Perfusion** :
  - l'afficheur du débit est réparé ;
  - le débit visé est aléatoire, entre 18 et 45 gouttes/min (`IVStation.randomRate`) ;
  - il est écrit sur la fiche de prescription.
- **Drap** : tout le bras de soin repose dessus. La retombée le long du flanc passe hors du corps (`MaxFilter`), et le matériau est double face.
  - Vérifié en rendu pour Claudia et Carla.
- **Plaquettes murales** `Plaquette_<salle>` à côté des portes. Elles remplacent les pancartes au-dessus des portes.
- **Renommage** : la clinique s'appelle « Clinique des Pains ».
- **Étage** : la Salle 9 est au fond, la Chambre 5 devant l'ascenseur.
- **Silhouette** : on la regarde environ 0,3 s, puis des bruits de pas dans les fourrés quand elle s'enfuit.
- **Retour** : le fondu se déclenche dans la zone `Zone_Fondu_Retour`, à environ 85 % de la route. `rideDuration` vaut 45 s et sert de secours.
- **Non testé à la main** : clic au tableau, freinage assisté, zone de fondu. La reconstruction est complète et le mode Play ne lève aucune erreur.
- **Non fait** : la **position aléatoire de la blessure du pansement**. L'utilisateur avait dit « si possible ».
  - Il faut plusieurs variantes de position : texture de plaie, saleté (`WoundDirt`), `WoundCenter`, `WoundCollider`.
  - La plaie est dans `MowtowPatientBuilder` et `MowtowJ2Builder` (`DressingStation`).

### 3.5 Appartement et immeuble (13 décembre, le plus récent)
- **Référence** : l'utilisateur a fourni `Assets/_PREFABS/Appartment.prefab`.
  - Il ne donne que les positions approximatives, environ deux fois trop grand.
  - On le garde tel quel, sans le modifier.
- **Code** : `Editor/MowtowJ4Apartment.cs`, un `partial` de `MowtowJ4Builder`. L'ancienne maison (`BuildHouse`) a été supprimée.
  - Il construit l'objet `Immeuble` : façades sur 4 niveaux, appartement 3B au 3e étage (y = 9), couloir du 3e, ascenseur, hall et rue.
- **Appartement** : positions du prefab à l'échelle 0,6.
  - Salle de bain : baignoire sur toute la longueur, rideau, grille à produits.
  - Lit mezzanine (plancher à 1,55 m, matelas sur toute la planche, échelle) au-dessus d'un canapé-lit profond.
  - Bureau tourné vers la pièce. L'écran de l'ordinateur n'éclaire que côté clavier.
  - Table avec une chaise à chaque bout, télé au mur au-dessus de la table.
  - Cuisine en L (placards et frigo qui s'ouvrent, pile de vaisselle).
  - Console d'entrée (tiroir avec les clés), affiches.
- **Couloir** :
  - néons, dont un qui grésille ;
  - 6 portes de voisins verrouillées par `LockAtStart` ;
  - lumière sous la porte du 3F.
- **Ascenseur** : `Lift(...)` est la version généralisée de l'ascenseur de la clinique, dont le comportement ne change pas. Arrêts RDC et 3e.
  - Testé en Play : appel, trajet, arrivée portes ouvertes.
- **Hall** : boîtes aux lettres, escalier condamné, panneau SORTIE.
- **Dehors** : auvent, interphone, lampadaire.
- **La route** démarre maintenant devant l'immeuble, au point (11, 0, 19,5).
- **Fin de nuit** : on peut dormir sur le lit ou sur le canapé (deux `SleepSpot`). L'objectif s'appelle « Aller dormir (lit ou canapé) ».
- **Non joué à la main** par Claude. Vérifié par des rendus et des tests simulés.

## 4. Piloter Unity depuis Claude

- On utilise la CLI Unity (package `com.unity.pipeline`). Les skills `using-unity` et `unity-pipeline` sont disponibles.
  ```bash
  U="unity command --caller plugin --skill unity-cli --project-path ."
  $U script eval --timeout 600 -- --code 'Mowtow.EditorTools.MowtowJ2Builder.Build(true); return "ok";'
  $U script eval --timeout 120 -- --file chemin/script.cs     # scripts plus longs
  $U editor.playmode start / stop
  $U console get -- --level error --tail 10
  ```
- **Espace de noms des builders** : `Mowtow.EditorTools` (par exemple `Mowtow.EditorTools.MowtowJ4Builder.Build()`).
- **Après une modification de script** :
  1. Lancer `AssetDatabase.Refresh()`, puis attendre environ 40 s.
  2. Vérifier `"compilationFailed":false` dans la sortie de `console get`.
  3. **Si la compilation échoue, les builders tournent avec l'ancien code sans prévenir.**
- **Ordre de reconstruction complète** :
  1. `MowtowPatientBuilder.BuildAll()` (seulement si les corps changent) ;
  2. `MowtowJ2Builder.Build(true)` ;
  3. `MowtowJ3Builder.Build(true)` ;
  4. `MowtowJ4Builder.Build()`.
- **Pour ne refaire que les lits** : `MowtowJ2Builder.BuildPatientBed("Claudia")` et `BuildPatientBed("Carla")`. Les lits de la scène suivent le prefab.
- **Bruit de console à ignorer** : les erreurs Burst « Can't find file \\.\pipe\unity-burst... » sont sans conséquence.
- **Filtrer les sorties** : retirer les lignes « hint » avec `grep -v hint`.
- **Contrôle visuel** : créer une `Camera` temporaire avec une `RenderTexture`, puis `cam.Render()` et `EncodeToPNG` dans `Temp/`. On combine les images avec PIL (python est disponible sur ce poste).
- **Simuler la souris en Play mode** :
  1. Mettre temporairement `InputSystem.settings.editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView`.
  2. Envoyer l'appui et le relâchement dans des frames séparées.
  3. Tout restaurer ensuite.
- **Performances** : garder les nouvelles lumières sans ombres, ou laisser `LightBudget` gérer : seules les 3 plus proches projettent des ombres.
- **Pièces mobiles** (portes, ascenseur) : elles doivent être **non statiques**, sinon le static batching les fige.

## 5. Reprendre sur l'autre poste

1. **Récupérer le projet.** L'utilisateur s'en charge via git.
   - Dernier commit connu : `e803fd2`. Le travail sur l'appartement (13 décembre) n'est pas commité : `MowtowJ4Apartment.cs`, `MowtowJ4Builder.cs`, `Night01`, le GDD, `Assets/_PREFABS/` et les nouveaux matériaux.
     L'utilisateur doit le commiter ou le copier avant de changer de poste.
   - Le dossier `Library/` n'a pas besoin d'être copié.
2. **Ouvrir le projet dans Unity 6000.6.0f1** et laisser l'import se terminer.
3. **Recopier les mémoires.** Copier `.claude/handoff/memory/*` dans `~/.claude/projects/<chemin-du-projet-encodé>/memory/`.
   - Le nom du dossier encode le chemin du projet. Sur ce poste, c'est `G---Projets-Project-Xmas` pour `G:\_Projets\Project-Xmas`.
4. **Option : reprendre la conversation brute.** Copier `conversation-2026-12-13.jsonl` dans `~/.claude/projects/<chemin-encodé>/`, puis lancer `claude --resume`.
5. **Ou plus simplement** : ouvrir une nouvelle session et dire « Lis `.claude/handoff/HANDOFF.md` et reprends ».
