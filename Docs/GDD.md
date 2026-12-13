# MOWTOW TICOUN — Game Design Document

> Cadeau de Noël. FPS narratif d'horreur psychologique, PC, Unity 6.6 URP.
> Durée cible : ~30 min (3 nuits). Esthétique low poly réaliste façon *Fears to Fathom*.

## Pitch
Elle est étudiante infirmière. Chaque nuit, elle enfourche sa **Yamaha R7** pour aller assurer sa garde
dans une petite clinique perdue au bout d'une route de campagne. Chaque nuit, quelque chose dérape un peu plus.
Les patients lui ressemblent. Les dossiers décrivent ses blessures. La perfusion se remplit de noir.
Elle finit par comprendre : la patiente du lit 7, c'est elle.

## Piliers
1. **Toucher satisfaisant** — chaque geste (accélérer, piquer, coller un pansement) a un retour visuel, sonore et caméra.
2. **Malaise progressif** — rien ne saute au visage nuit 1 ; tout se dérègle nuit 3.
3. **Elle** — moto, soins, horreur : les trois passions dans une seule boucle. Fin tendre.

## Boucle d'une nuit
```
Garage (départ) → Trajet R7 (route brumeuse) → Clinique : garde (3-4 soins + exploration)
      → Événement de la nuit → Trajet retour / fondu → Nuit suivante
```

Ordre du jeu (validé le 13/12) : 6 nuits, une scène par nuit (`Night01` à `Night06`), même monde.

| Nuit | Aller | Clinique (chambre 7) | Retour |
|------|-------|----------------------|--------|
| 1 | Classique | Patiente ordinaire, aucun événement | Classique |
| 2 | Une femme se jette sous les roues (noir à la collision) → appeler les secours, la fouiller (portefeuille / carte d'identité en 3D au premier plan, fond flou), donner son identité ; en la reposant, le corps a disparu | Elle, même nom (Claire Moreau), TRÈS blessée ; aucun événement | Classique |
| 3 | Classique | Au 1er soin elle se réveille d'un coup (bruit, stress) et nous suit du regard ; en partant, la porte se rouvre (son fort) → quête la fermer, ascenseur bloqué tant que ce n'est pas fait | Classique |
| 4 | Classique | Regard pendant tout le soin (joueuse figée ~1 s à regarder au début) ; la porte se rouvre → la fermer : elle est debout derrière ; elle se rouvre → « Ignore-la, ne te retourne pas » ; y retourner = bruit sourd, stress, lumières rouges qui clignotent ; 5e fermeture = screamer, mort ; près de l'ascenseur la porte claque, grincements/violons ; dans l'ascenseur, elle est au bout du couloir, en sang, flaque | Classique |
| 5 | Classique | Comme la 4 mais en revenant de fermer la porte elle est dans l'ascenseur (sang, flaque) ; les portes se ferment ; ascenseur normal ensuite ; à la sortie de la clinique elle est à gauche (regard forcé ~1 s) → « PARS » : elle court vers nous, si elle nous attrape = mort | Moto, classique |
| 6 | Avec la silhouette (comme la démo) | Clinique délabrée (lumières mortes, sang, saleté, objets cassés), uniquement elle, un seul soin : « Purifier » (QTE façon Dead by Daylight, elle convulse) | Fondu au blanc → maison, allongée sur le canapé, appel entrant (message de l'auteur) |

Mort : écran « TU ES MORTE » → Recommencer la nuit / Menu principal / Quitter.

**Fin** : fondu au blanc après la purification, retour à l'appartement sur le canapé, appel entrant avec le message de l'auteur.

## Mécaniques

### Déplacement FPS (à pied)
- Marche/sprint/accroupi, head bob, inertie caméra, bruits de pas par surface, respiration selon le stress.
- Interaction : regard + clic (E / clic gauche), objets surlignés, prise en main avec physique douce.

### Yamaha R7 (1re personne)
- Accélération / frein / inclinaison dans les virages (la caméra penche), FOV dynamique, vibration selon le régime.
- Son moteur en couches (ralenti / mi-régime / haut régime) avec pitch, vent qui monte avec la vitesse.
- Pas de chute punitive : sortie de route = fondu + respawn au dernier checkpoint (et un petit glitch inquiétant).
- Tableau de bord visible (compte-tours, vitesse) — modèle low poly inspiré de la R7 (carénage, double optique).

### Soins (mini-jeux diégétiques, en prefabs)
| Soin | Geste | Juice |
|------|-------|-------|
| Constantes | Poser le brassard, gonfler (clic répété), lire la valeur | Aiguille qui tremble, bip, tampon ✓ |
| Injection | Viser la veine (zoom), insérer, pousser le piston (maintien) | Ralenti léger à l'insertion, son « clic », piston qui descend |
| Perfusion | Accrocher la poche, régler le débit (molette) | Gouttes qui tombent au rythme, son goutte |
| Pansement | Désinfecter (frotter), poser, lisser | Particules de mousse, son scotch |
| Médicaments | Trier les pilules dans le pilulier selon l'ordonnance | Pilules physiques, cliquetis |
| Glycémie | Piquer le doigt, presser pour former la goutte (ni trop ni trop peu), y poser la bandelette | Goutte qui perle et bat, bip du lecteur |
| Auscultation | Promener le stéthoscope sur la poitrine, s'immobiliser sur 4 foyers | Battements de plus en plus nets, main qui tremble avec le stress |
| Température | Poser le thermomètre frontal au milieu du front (sans repère) et ne plus bouger pendant la mesure | Bips de mesure, parfois une valeur glacée |
| ECG | Coller 4 électrodes colorées sur leurs repères, enregistrer le tracé au moniteur | Tracé PQRST, parfois un trait plat |

Chaque soin réussi : flash doux, son « validation », la jauge de garde progresse.

**Implémenté (J2)** — `Assets/_Game/Prefabs/Care/Care_*.prefab`, scène de test `CareTest`.
  `CareTest` : les 9 postes isolés (à tester dans n'importe quel ordre) et, au fond de la salle, un « lit de test »
  (`PatientBed_Claudia`, tirage désactivé) où les 9 soins s'enchaînent dans l'ordre comme en garde.
- Interagir (E / clic) avec un poste : la caméra glisse sur le geste, la souris devient un curseur. Clic droit / Échap : quitter (le soin repart de zéro).
- Constantes : enfiler le brassard → pomper la poire jusqu'à la zone verte (trop = « Trop serré ! ») → maintenir la valve, battements audibles entre systolique et diastolique → « TA 12/8 ».
- Injection : prendre la seringue → viser la veine au pli du coude (zoom) → piquer (léger ralenti ; à côté = hématome) → maintenir pour pousser le piston → coton.
- Perfusion : accrocher la poche → molette (1 cran = 1 goutte/min) ou glisser la roulette jusqu'au débit prescrit pile (tiré entre 18 et 45 gouttes/min, `IVStation.randomRate`, affiché sur la fiche de prescription), tenir 2,5 s. Gouttes et afficheur en temps réel, pas de jauge à l'écran.
- Pansement : frotter la plaie avec la compresse (mousse, la plaie s'éclaircit) → poser le pansement → le lisser pli par pli.
- Médicaments : trier les comprimés dans le pilulier Matin/Midi/Soir selon l'ordonnance (« lit 7 »). Aucun panneau de HUD (`hideHudPanel`) : tout se lit sur l'ordonnance.
- Glycémie (`GlucoseStation`) : autopiqueur sur le bout de l'index → clic maintenu sur le doigt (par à-coups si on veut), la taille de la goutte s'affiche sur la jauge (zone verte, zone rouge) → poser le lecteur. Goutte trop petite : « E-3 échantillon insuffisant » ; trop pressé : la goutte coule. Dans les deux cas la patiente grimace (petit pic de stress), on essuie et on repique.
- Auscultation (`AuscultationStation`) : le drap se rabat vers les pieds (`SheetFold`, il remonte à la fin) ; prendre le stéthoscope posé sur le flanc → le pavillon suit le relief de la poitrine (hauteurs mesurées au build) → clic maintenu immobile 2 s sur chacun des 4 foyers ; le cœur s'entend d'autant mieux qu'on est près. La main tremble avec le stress. Une fois sur trois environ, sur le dernier foyer, le cœur se tait… puis repart d'un coup (pic de stress).
- Température (`ThermometerStation`) : prendre le thermomètre sur l'oreiller → le poser au milieu du front (aucun repère, zone de 3,5 cm), clic maintenu immobile 2,5 s (glisser = la mesure repart) → 36-37 °C, parfois de la fièvre, et parfois 34 °C (pic de stress).
- ECG (`EcgStation`) : drap rabattu, carte d'électrodes sur le ventre → coller chaque électrode (rouge, jaune, vert, noir) sur le repère de sa couleur (pastilles opaques cerclées de blanc ; celle de l'électrode tenue bat) (mauvais repère = elle revient) → clic maintenu sur le moniteur pour enregistrer. Parfois le tracé devient plat 2 s avec un bip continu, puis repart (pic de stress).
- Lit de patiente : 9 soins possibles, 1 à 3 tirés par nuit.
- Feedback commun : les objets à utiliser « respirent » (éclat marqué) et s'illuminent fortement au survol ; jauge à zones au-dessus du panneau (`CareHUD.SetGauge` : zone verte, zone rouge, curseur vert/rouge clignotant) pour le brassard et la goutte ; cadran du tensiomètre avec arcs vert (160-200) et rouge (250+) ; curseur qui pulse et se contracte au clic, « ÉTAPE n / N » dans le titre, caméra qui respire légèrement.
- Patients : scans Renderpeople (CC-BY) posés allongés par `Editor/MowtowPatientBuilder.cs` → `Prefabs/Care/PatientBody_<Nom>`
  (femmes : Claudia, Carla, Sophia, 1,60 m ; hommes : Eric, Nathan, Manuel, 1,62 m, pour tenir dans le lit de 1,95 m :
  jambes tendues, genoux relevés si les orteils dépasseraient), bras gauche paume vers le haut, manche retroussée ;
  les mains des scans aux normales incohérentes sont réorientées au build (`PatientMesh_<Nom>.asset`) ; les accessoires de soin (garrot, brassard, cathéter) sont placés
  d'après des coupes du vrai bras (pas de veines modélisées). Le drap (`Editor/MowtowSheetBuilder.cs`) est un maillage
  drapé sur le corps (champ de hauteur lissé, pans qui tombent, plis), tout le bras de soin reste dessus (le drap retombe
  le long du flanc, à l'extérieur du corps) ; tissu double face, sans collider ; il respire avec la poitrine.
- Nuit 1 : chambres 1 Claudia, 2 Eric, 3 Sophia, 4 Nathan, 5 Carla, 6 Manuel, 7 Claudia (« Inconnue »), 8 Sophia.
  `NightRoster` : un modèle d'homme (`Slot.male`) tire un prénom masculin, et le téléphone accorde (« Admis — il rejoint sa chambre »).
- Variantes d'apparence (`PatientLook`) : 5 par modèle (blouse, cheveux, teint ; certaines aux cheveux gris pour les > 65 ans),
  textures recolorées par le builder. `NightRoster` en tire une par patiente, la même couchée et assise. Pas encore d'hommes.
- Variante blessée `PatientBody_Claudia_Blessee` (Prefab Variant) : éraflure peinte dans la texture de l'avant-bras,
  fine couche de saleté `WoundDirt` qui épouse la peau, repère `WoundCenter` (X le long du bras, Y = normale) sur lequel
  se calent la zone à frotter et le pansement.
- (J2 d'origine) corps sous le drap qui respire (`PatientBreathing`), tête qui bouge à peine, doigts qui se crispent parfois. `RateMultiplier` / `Stillness` prévus pour J3.
- `ShiftTracker` compte la garde (« GARDE 2 / 5 ») et lève `onShiftComplete` — à brancher sur l'événement de fin de nuit en J3/J4.

### Stress (santé mentale)
Valeur cachée 0→1 pilotée par la nuit et les événements. Pilote : vignette, aberration chromatique,
grain, distorsion de lentille, désaturation, tinnitus, respiration.

**Implémenté (J3)** — scripts `Assets/_Game/Scripts/Horror/`, prefabs `Prefabs/Horror/`, scène de test `HorrorTest` (salle de CareTest + couloir + porte), builder `Editor/MowtowJ3Builder.cs`.
- `StressManager` (un par scène) : base de la nuit + pics qui retombent. Chaque `HorrorEvent` déclenche un sursaut (`Spike`) : stress ×1,6 (`eventGain`), pas de retour au calme pendant 5 s, flash de vignette, champ de vision qui se pince, coup au cœur. Au-delà de 0,4 la vignette bat au rythme du cœur ; au-delà de 0,55, bruits imaginaires (coups, grincements) derrière la joueuse ; la caméra tangue plus. Pilote le volume `VP_Mowtow_Stress` (poids = stress), la distorsion RetroScreen (globale `_MowtowStress`), acouphène, respiration haletante, cœur, tremblement caméra, FOV qui se resserre.
- `TriggerZone` : zone posée dans la scène, condition de regard facultative (« regarde » / « ne regarde PAS » un point). Calque Ignore Raycast pour ne pas gêner l'interaction.
- Événements `HorrorEvent` (délai, stress, secousse, stinger, UnityEvents de début/fin pour enchaîner) : `DoorEvent` (claque, ferme, verrouille), `NeonEvent` (crise, mort, rallumage), `MonitorEvent` (arythmie, asystolie), `PatientEvent` (s'immobilise, panique, tourne la tête vers le joueur), `SoundEvent`, `SilenceEvent`, `ShiftEndEvent` (carton « FIN DE GARDE », branché sur `ShiftTracker.onShiftComplete`).
- Prefabs : `Door` (interactive, se verrouille), `HeartMonitor` (bips scriptés, écran qui pulse, FC affichée), `StressManager`, `TriggerZone`, `UI/TitleCard`. `StressSource` fait monter le stress près d'un point (lit 7).
- HorrorTest : coups au fond du couloir dans le dos, la porte claque quand on entre, la patiente du lit 1 tourne la tête quand on regarde ailleurs, néon central qui grille + arythmie au centre de la salle, crise des néons + silence + carton en fin de garde. Touches F1–F12 et +/- (`HorrorDebugKeys`) pour tout rejouer.

## Direction artistique (art bible)
- **Style** : low poly réaliste, textures 128-256 px en filtrage Point, pas de lissage ; post-process VHS léger (pixellisation douce, grain, aberration, vignette).
- **Palette** : nuit bleu pétrole `#0E1A24`, néon clinique vert pâle `#B8D8C0`, blanc sale `#D9D4C7`, rouge sang sombre `#7A1414`, phare jaune chaud `#FFD27A`, bleu Yamaha `#1E3FAF` (la R7, seul élément saturé).
- **Lumière** : très sombre, brouillard exponentiel épais, lampes ponctuelles chaudes contre néons froids.

## Son
- Ambiances : vent, grillons, bourdonnement des néons, ventilation, pluie (nuit 2).
- Mixer : Master / Music / SFX / Ambience / UI, paramètres exposés `MusicVol` / `SFXVol`.
- Moments clés en silence total avant un événement.

**Implémenté (sons réels)** — `Editor/MowtowRealAudio.cs` (menu *Mowtow/Builders/Sons réels*) découpe des enregistrements
Freesound CC0 (`Audio/Source/Freesound`) et écrase les WAV placeholder aux mêmes chemins (références conservées).
Ces WAV sont marqués `mowtow:real` : les builders J0-J3 ne les régénèrent plus.
- Moteur : 3 boucles réelles calées sur un nombre entier de cycles d'allumage, régimes d'enregistrement 1500 / 3810 / 7530 tr/min
  (`EngineAudio`, fondu en échelle log entre couches).
- Ambiances épurées pour le sentiment de vide : pas de bruits d'hôpital, juste une pièce vide (-38 dB) et un néon discret (-34 dB).
- Retours de test : pas de respiration de panique, aucun « boom » (stinger) sur les événements ;
  la porte claque toujours et grince quand elle se rouvre.
- Regard : quand la patiente se met à fixer le joueur, elle le suit des yeux pendant tout le soin en cours (`PatientEvent.followDuringCare`).
- Le bras de soin a un collider qui épouse sa forme (`ArmCollider`, généré avec le corps) : compresse et seringue glissent sur la peau.

## Architecture technique
- Tout est **dans la scène et en prefabs** (pas de script d'amorçage qui instancie tout).
- Scènes : `Menu`, `Night01` à `Night06` (+ scènes de test). Nuit suivante préchargée en arrière-plan pendant le noir du réveil (`NightState.Preload`) : pas d'écran de chargement.
- GPU Resident Drawer d'URP désactivé (`PC_RPAsset`) : il faisait planter l'éditeur au changement de scène.
- Événements scénarisés via composants `HorrorEvent` + `TriggerZone` posés dans la scène.
- Données via ScriptableObjects (`PatientData`, `NightData`, `SurfaceData`).

## Jalons
- **J0 Fondations** : dossiers, URP + post-process, prefab Player FPS + juice, interaction, Sandbox.
- **J1 Moto** : prefab R7, conduite, son moteur, route test.
- **J2 Soins** : 5 mini-jeux en prefabs.
- **J3 Horreur** : TriggerZone, HorrorEvent, stress → post-process, lumières.
- **J4 Nuit 1** complète (vertical slice).
  Choix validés : une seule scène `Night01` (appartement → route → clinique, sans chargement).
  Départ dans l'appartement 3B (studio mal rangé, lit mezzanine), couloir aux néons, ascenseur, hall ; R7 garée devant l'immeuble.
  3 à 6 patientes, nombre et types de soins tirés au hasard à chaque partie.
  Fin : retour à la moto, fondu en passant une zone de la route assez tôt (`Zone_Fondu_Retour`), arrivée à l'appartement (remis comme au départ dans le noir par `StateReset` : portes, placards, tiroirs, interrupteurs ; porte de la salle de bain fermée) ; aller dormir
  dans le lit mezzanine ou sur le canapé → noir, réveil qui sonne → carton « NUIT 2 » (chargera `Night02` quand elle existera).
  Implémenté (menu `Mowtow/Builders/J4 - Construire la Nuit 1`, `Editor/MowtowJ4Builder.cs`) :
  - Immeuble (`Editor/MowtowJ4Apartment.cs`, objet `Immeuble`), d'après le prefab de référence `Assets/_PREFABS/Appartment.prefab`
    (positions à l'échelle 0,6) : appartement 3B au 3e étage (salle de bain avec baignoire pleine longueur et grille à produits, lit mezzanine (matelas sur toute la planche) au-dessus d'un canapé-lit profond, télé au mur au-dessus de la table,
    bureau face à la fenêtre, table, coin cuisine en L avec placards et frigo qui s'ouvrent, console d'entrée avec tiroir),
    couloir du 3e (néons dont un qui grésille, portes des voisins verrouillées, lumière sous la porte du 3F), ascenseur
    (`Lift`, même système que la clinique, arrêts RDC et 3e), hall (boîtes aux lettres, escalier condamné, néon qui grésille),
    puis la rue : la moto est garée devant l'entrée, la route démarre juste après.
  - Route « Route_Maison_Clinique » (~1,3 km), clinique « des Pains » :
    RDC + étage reliés par un ascenseur (`Elevator` + `ElevatorButton`, une cabine par étage,
    passage d'une cabine à l'autre portes fermées). Hall avec accueil, salle d'attente (6 chaises),
    tableau blanc derrière l'accueil ; 8 chambres (portes fermées au départ), réserve, salle de pause,
    poste de soins, salle 9 verrouillée (au fond ; Chambre 5 devant l'ascenseur). Chaque porte a une petite plaquette
    murale à côté (`Plaquette_<salle>`). Afficheurs palier/cabine (▲/▼ quand la cabine arrive),
    bouton qui s'enfonce et s'allume, musique d'ascenseur, fermeture automatique des portes.
  - Mobilier interactif (`Openable`, charnière ou tiroir) : cuisine de l'appartement (placards, frigo,
    micro-ondes), tiroirs de la console d'entrée, salle de pause (frigo, placard café, casiers),
    poste de soins (caisson, armoire à pharmacie).
  - Sons continus étouffés derrière les murs (`AudioOcclusion` sur les sources 3D de la scène).
  - Budget d'ombres (`LightBudget`, objet `Budget_Ombres`) : seules les 3 lampes les plus proches
    projettent des ombres (sinon ~13 FPS près de la clinique).
  - Parking (`ClinicParking`, objet `Parking_Moto`) : en franchissant `Entree_Freinage` (ou plus tôt si trop vite), la moto
    freine seule jusqu'au point `Arret_Arrivee` ; la joueuse garde la direction (freinage/gaz assistés) ;
    à la première patiente prise en charge (admise ou soignée, `NightRoster.onFirstPatient`), elle est remise garée sur
    `Place_Retour`, tournée vers la route.
  - `NightRoster` (objet `Patientes`) : tirage de 3 à 6 patientes (noms, naissance, motif, allergies),
    dont 1 à 3 à admettre, assises en salle d'attente ; la patiente du lit 7 est toujours là.
  - Admission (`AdmissionStation`, bureau d'accueil) : comparer dossier et carte d'identité,
    cliquer le champ erroné pour le corriger, tamponner CONFORME puis ADMIS, se retourner et
    cliquer le tableau blanc : le feutre y écrit « Chambre N — Nom (heure) » avec son crissement.
    La patiente rejoint son lit hors du champ de vision (y compris pendant qu'on écrit au tableau, dos à la salle).
  - Téléphone (`Prefabs/UI/Phone.prefab`, script `Phone`), façon Fears to Fathom : objet 3D façon iPhone (maillages arrondis générés `RoundedSlab`,
    boutons en gélule, bloc photo à deux objectifs) rattaché à la caméra, environ la moitié de la hauteur de l'écran ;
    écran en canvas world space style iOS sombre (Dynamic Island, grand titre, cartes, dock givré), exclu de l'effet VHS
    (`Phone` envoie les coins de l'écran au shader `RetroScreen`, qui laisse cette zone nette) ; il monte du bas à droite, le décor derrière se floute (profondeur de champ `VP_Mowtow_Telephone`) et l'écran éclaire faiblement autour,
    applis Patients / Nuit (objectif + historique) / Messages / Réglages (= pause : Reprendre,
    Recommencer la nuit, Quitter). TAB → Patients (ou la conversation non lue), Échap → Réglages.
    Jeu figé, son atténué, indisponible pendant un soin. Heure qui avance avec la garde.
    Les dossiers (appli Patients) n'apparaissent qu'à l'arrivée au parking (`Phone.RevealPatients`).
    Messages : fils éditables dans l'Inspector (`threads`), et pour la mise en scène
    `Phone.Current.Receive(contact, texte, deMoi)` ou l'événement `PhoneMessageEvent` : vibration +
    notification en bas à droite. Exemple : SMS de la clinique en fin de garde (`06b_SMS_FinDeGarde`).
  - Médicaments : une table dans chaque chambre (indice en regardant la patiente). L'ordonnance est
    tirée au hasard mais fixée par la combinaison de soins (même combinaison → même ordonnance).
    6 sortes : comprimé blanc, gélule rouge, bille jaune, gros comprimé bleu, losange vert, gélule
    orange. On peut tenir 2 pilules à la fois.
  - Lits-prefabs `Prefabs/Care/PatientBed_<nom>` : `PatientCare` tire 1 à 3 soins (ordre conservé),
    n'active que le poste en cours et range le matériel du soin fini.
  - Déroulé (objet `Deroule`) : carton « NUIT 1 / 23:47 » → objectifs (`ObjectiveHUD`) →
    `ShiftTracker.onShiftComplete` → `RideHomeEvent` (zone `Zone_Fondu_Retour` à ~85 % de la route, `rideDuration` 45 s en secours) → fondu « 06:31 », moto
    garée devant l'immeuble et joueuse téléportée dans l'appartement → objectif « Aller dormir (lit ou canapé) » → `SleepSpot` sur le
    lit et sur le canapé → `SleepEvent` : noir, silence, réveil, carton « NUIT 2 » (« À suivre... » tant que `Night02`
    n'existe pas dans les Build Settings).
  - Événements : silhouette au bord de la route à l'aller (`WatcherEvent`, `Prefabs/World/Silhouette`,
    vrai corps Renderpeople teint en noir mat, 2 m, à 5,5 m du bord, deux yeux qui brillent) :
    arrivée à sa hauteur, le temps ralentit (×0,15), le regard est happé ~0,3 s, violons stridents ; elle détale aussitôt dans un bruit de pas dans les fourrés et quand
    elle s'enfuit le temps reprend son cours. Pas de pilote auto : la joueuse garde la moto ;
    moniteur désynchronisé, porte qui se referme,
    réserve verrouillée, regard du lit 7.
- **J5 Les 6 nuits** (ordre du jeu ci-dessus) :
  - **J5a Structure** (fait) : `MowtowJ4Builder.Build()` (menu `Mowtow/Builders/J4 - Construire les 6 nuits`) construit `Night01` à `Night06`
    avec le même monde et seulement les événements de la nuit (`NightState` sur l'objet `--- NUIT n ---`, numéro de nuit, sauvegarde
    PlayerPrefs `mowtow.nuit` de la nuit atteinte). Nuit 1 sans aucun événement ; la silhouette est réservée à la nuit 6 ; à partir de la nuit 2,
    le lit 7 est toujours occupé par « Claire Moreau » (`MowtowJ4Builder.Lit7Name`).
    Menu principal (scène `Menu`, `Editor/MowtowJ5Menu.cs`, script `MainMenu`) : la moto garée sous un lampadaire dans le brouillard,
    caméra qui dérive ; Continuer (nuit atteinte) / Nouvelle partie / Quitter ; fondu au noir et préchargement de la nuit.
    Écran de mort (`Prefabs/UI/GameOver.prefab`, `GameOverScreen.Show(message)`) dans chaque nuit.
    Téléphone, Réglages : ajout de « Menu principal ».
  - **J5b** Nuit 2 · **J5c** Nuit 3 · **J5d** Nuit 4 · **J5e** Nuit 5 · **J5f** Nuit 6 et fin.
- **J6 Polish** : options, crédits, build PC.
