# Crédits — Mowtow ticoun

À reprendre dans l'écran de crédits du jeu (J6).

## Modèles 3D

- **"2015 YAMAHA YZF-R6"** par **dragos12_** (Sketchfab), sous licence
  [CC-BY-4.0](https://creativecommons.org/licenses/by/4.0/).
  Modifications : livrée repeinte en noir, verre des rétroviseurs assombri, béquille d'atelier retirée,
  gants et avant-bras ajoutés.
  Fichier : `Assets/_Game/Art/Models/Source/R6/Yamaha_R6_2015.glb`

- **"Claudia Rigged 002"** et **"Carla Rigged 001"** par **Renderpeople** (Sketchfab), sous licence
  [CC-BY-4.0](https://creativecommons.org/licenses/by/4.0/).
  Modifications : posées allongées (squelette), manche gauche retroussée (texture repeinte),
  texture réduite en 512 px.
  Fichiers : `Assets/_Game/Art/Models/Source/Patients/Claudia.glb`, `Carla.glb`

- **"Eric Rigged 001"**, **"Nathan Animated 003"**, **"Manuel Animated 001"** et **"Sophia Animated 003"**
  par **Renderpeople** (Sketchfab), sous licence [CC-BY-4.0](https://creativecommons.org/licenses/by/4.0/).
  Pages : [Eric](https://sketchfab.com/3d-models/a46bc9f67aaa415bb4f3241eef900e7f),
  [Nathan](https://sketchfab.com/3d-models/143a2b1ea5eb4385ae90a73657aca3bc),
  [Manuel](https://sketchfab.com/3d-models/e65e0fef4e0743868c8d5bff36d61116),
  [Sophia](https://sketchfab.com/3d-models/dc448c3be0e74f96a55fb475a13433cf).
  Modifications : posés allongés et assis (squelette), normales des mains corrigées, manche retroussée,
  textures recolorées (tenues) et réduites.
  Fichiers : `Assets/_Game/Art/Models/Source/Patients/Eric.glb`, `Nathan.glb`, `Manuel.glb`, `Sophia.glb`

## Sons

Enregistrements [Freesound](https://freesound.org) sous licence **CC0** (domaine public : pas d'obligation,
mais on remercie quand même). Découpés et nettoyés par `Editor/MowtowRealAudio.cs` ;
sources dans `Assets/_Game/Audio/Source/Freesound/` (`{id}__{auteur}.mp3`).

| Son | Auteur (id Freesound) |
|-----|-----------------------|
| Moteur ralenti, démarreur | Sclolex (211668) |
| Moteur mi-régime / haut régime | martian (181161) |
| Pétarades | mudflea2 (705363) |
| Chute moto, impact | qubodup (151624) |
| Raclement métal | magnuswaker (530075) |
| Passage de vitesse | What4candles (449441) |
| Vent | keirofinch (376534) |
| Grillons | hdfreema (333221) |
| Pas | SpliceSound (170506) |
| Réception | DylanTheFish (417994) |
| Interrupteur | FillSoko (257958) |
| Prise d'objet | Rudmer_Rotteveel (536418) |
| Néon (bourdonnement) | ftpalad (119910) |
| Néon (grésillement) | TemperMode (484157) |
| Ambiance de pièce vide | gchase (144046) |
| Moniteur cardiaque, asystolie | gustavo.hanke (517508) |
| Brassard : poire, scratch, valve, battement | Jofae (361771), kbnevel (119862), davidlay1 (416080), Lunardrive (22417) |
| Seringue, aiguille | taure (465495), lordvanye (362649) |
| Perfusion : poche, goutte, molette | SpliceSound (218337), Mega-X-stream (546279), pooky1 (398235) |
| Pansement : compresse, sparadrap | dynamique (554561), Mrthenoronha (369915), ekfink (235499) |
| Pilules | Millavsb (197878), gneube (315836) |
| Cœur (stress) | FenrirFangs (213181) |
| Portes : grincement, fermeture, claquement, verrouillée | JarredGibb (219499), SignatureSoundsOrg (872998), NachtmahrTV (571797), Kodack (256606) |
| Coups dans le mur | wjtaylor (268500) |
| Impact grave (stinger) | anonyme (177242) |

Téléchargés mais pas encore utilisés (réserve J4-J5) : martian (83155), danroka (813521), richwise (361404)
— passages de motos ; klankbeeld (611197) ; EverydaySounds (125064), harrisonlace (871465), sandb1ns (558969)
— néons ; tferrino (618354) ; khenshom (534473) ; nickrave (112557) ; daandraait (249716) ; tlcolbe (406635) ; melnjay87 (315809) ;
mrmonkeychunkey (727367) ; WeeJee_vdH (267713).

Restent synthétisés : klaxon, acouphène, sons de réussite / d'échec des soins.

## Packages

- glTFast (`com.unity.cloud.gltfast`) : import du modèle GLB.
