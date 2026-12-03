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

| Nuit | Route | Clinique | Dérangement |
|------|-------|----------|-------------|
| 1 | Normale, brouillard, un cerf | 3 patients, tout est « presque » normal | Bip cardiaque désynchronisé, une porte qui se referme |
| 2 | La route boucle, panneau « RENTRE » | Patients sans visage, dossier à son nom | Couloirs qui s'allongent, néons, perfusion noire |
| 3 | Route qui s'effondre en lignes blanches | Un seul patient : elle, lit 7 | Elle se soigne elle-même → réveil |

**Fin** : écran blanc, bip régulier, chambre d'hôpital réelle et chaleureuse. Une voix à son chevet. Message de Noël.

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

Chaque soin réussi : flash doux, son « validation », la jauge de garde progresse.

**Implémenté (J2)** — `Assets/_Game/Prefabs/Care/Care_*.prefab`, scène de test `CareTest`.
- Interagir (E / clic) avec un poste : la caméra glisse sur le geste, la souris devient un curseur. Clic droit / Échap : quitter (le soin repart de zéro).
- Constantes : enfiler le brassard → pomper la poire jusqu'à la zone verte (trop = « Trop serré ! ») → maintenir la valve, battements audibles entre systolique et diastolique → « TA 12/8 ».
- Injection : prendre la seringue → viser la veine au pli du coude (zoom) → piquer (léger ralenti ; à côté = hématome) → maintenir pour pousser le piston → coton.
- Perfusion : accrocher la poche → molette (ou glisser la roulette) jusqu'à 30 gouttes/min, tenir 2,5 s. Gouttes et afficheur en temps réel.
- Pansement : frotter la plaie avec la compresse (mousse, la plaie s'éclaircit) → poser le pansement → le lisser pli par pli.
- Médicaments : trier les comprimés dans le pilulier Matin/Midi/Soir selon l'ordonnance (« lit 7 »).
- Feedback commun : objet survolé qui s'éclaircit, curseur qui pulse et se contracte au clic, « ÉTAPE n / N » dans le titre, caméra qui respire légèrement.
- Patients : corps sous le drap qui respire (`PatientBreathing`), tête qui bouge à peine, doigts qui se crispent parfois. `RateMultiplier` / `Stillness` prévus pour J3.
- `ShiftTracker` compte la garde (« GARDE 2 / 5 ») et lève `onShiftComplete` — à brancher sur l'événement de fin de nuit en J3/J4.

### Stress (santé mentale)
Valeur cachée 0→1 pilotée par la nuit et les événements. Pilote : vignette, aberration chromatique,
grain, distorsion de lentille, désaturation, tinnitus, respiration.

## Direction artistique (art bible)
- **Style** : low poly réaliste, textures 128-256 px en filtrage Point, pas de lissage ; post-process VHS léger (pixellisation douce, grain, aberration, vignette).
- **Palette** : nuit bleu pétrole `#0E1A24`, néon clinique vert pâle `#B8D8C0`, blanc sale `#D9D4C7`, rouge sang sombre `#7A1414`, phare jaune chaud `#FFD27A`, bleu Yamaha `#1E3FAF` (la R7, seul élément saturé).
- **Lumière** : très sombre, brouillard exponentiel épais, lampes ponctuelles chaudes contre néons froids.

## Son
- Ambiances : vent, grillons, bourdonnement des néons, ventilation, pluie (nuit 2).
- Mixer : Master / Music / SFX / Ambience / UI, paramètres exposés `MusicVol` / `SFXVol`.
- Moments clés en silence total avant un événement.

## Architecture technique
- Tout est **dans la scène et en prefabs** (pas de script d'amorçage qui instancie tout).
- Scènes : `MainMenu`, `Night01`, `Night02`, `Night03`, `Ending` (+ `Sandbox` de test).
- Événements scénarisés via composants `HorrorEvent` + `TriggerZone` posés dans la scène.
- Données via ScriptableObjects (`PatientData`, `NightData`, `SurfaceData`).

## Jalons
- **J0 Fondations** : dossiers, URP + post-process, prefab Player FPS + juice, interaction, Sandbox.
- **J1 Moto** : prefab R7, conduite, son moteur, route test.
- **J2 Soins** : 5 mini-jeux en prefabs.
- **J3 Horreur** : TriggerZone, HorrorEvent, stress → post-process, lumières.
- **J4 Nuit 1** complète (vertical slice).
- **J5 Nuits 2-3 + fin**.
- **J6 Shell & polish** : menu, options, sauvegarde, crédits, message secret, build PC.
