using System.Collections.Generic;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using B = Mowtow.EditorTools.MowtowJ0Builder;
using Random = System.Random;

namespace Mowtow.EditorTools
{
    /// <summary>
    /// Immeuble de la joueuse (Nuit 1) : appartement 3B au 3e étage, d'après le prefab de référence
    /// <c>Assets/_PREFABS/Appartment.prefab</c> (positions reprises à l'échelle 0,6), couloir aux néons
    /// avec les portes des voisins, ascenseur, hall d'entrée, puis la rue où la moto est garée.
    /// Repère monde : +Z vers le nord (la rue et le début de la route), appartement au sud du couloir.
    /// </summary>
    public static partial class MowtowJ4Builder
    {
        private const float AptY = 9f;          // plancher du 3e étage
        private const float AptH = 2.7f;        // hauteur sous plafond de l'étage
        private const float LobbyH = 2.8f;      // hauteur sous plafond du hall
        private const float FacadeH = 12.4f;    // 4 niveaux + acrotère
        private const float HallZ0 = 5.45f, HallZ1 = 7.15f, HallX1 = 14.5f;
        private const float LiftZ = 6.3f;       // axe de l'ascenseur (au bout est du couloir)
        // Emprise de l'immeuble (faces extérieures)
        private const float BldX0 = -3.2f, BldX1 = 17.3f, BldZ0 = -5.45f, BldZ1 = 13.45f;
        private const float EntranceX = 11.35f;
        private const float AptDoorX = 1.67f;

        private class AptMats
        {
            public Material Facade, Band, HallWall, LobbyTile, BathTile, KitchenTile, AptCeiling, Poster, PosterB, Mattress, Mat, Plaque, ExitSign;
        }

        private static AptMats BuildAptMaterials() => new AptMats
        {
            Facade = B.Mat("M_ImmeubleFacade", B.Hex("7D7A72"), 0.1f),
            Band = B.Mat("M_ImmeubleBandeau", B.Hex("5B5952"), 0.15f),
            // Couloir : peinture vert d'eau fatiguée, comme à la clinique
            HallWall = B.Mat("M_CouloirMur", B.Hex("9AA592"), 0.18f),
            LobbyTile = B.Mat("M_HallCarrelage", B.Hex("6E6A62"), 0.45f),
            BathTile = B.Mat("M_SdbFaience", B.Hex("D8DCD6"), 0.7f),
            KitchenTile = B.Mat("M_CuisineCarrelage", B.Hex("8C8478"), 0.4f),
            AptCeiling = B.Mat("M_AppartPlafond", B.Hex("D9D3C6"), 0.1f),
            Poster = B.Mat("M_AfficheMoto", B.Hex("1E3FAF"), 0.3f),
            PosterB = B.Mat("M_AfficheFilm", B.Hex("6B1414"), 0.3f),
            Mattress = B.Mat("M_MatelasMezzanine", B.Hex("D7D0C2"), 0.1f),
            Mat = B.Mat("M_Paillasson", B.Hex("4A3A28"), 0.02f),
            Plaque = B.Mat("M_PlaqueLaiton", B.Hex("A8893E"), 0.7f, 0.8f),
            ExitSign = B.Mat("M_SortieSecours", B.Hex("0E3A1C"), 0.6f, 0f, B.Hex("2EE070") * 1.6f),
        };

        /// <summary>Construit l'immeuble ; renvoie le point d'apparition, la place de la moto et le lit.</summary>
        private static House BuildApartmentBuilding(Transform env, Transform lighting, Scene scene, Mt m, A a)
        {
            var am = BuildAptMaterials();
            var root = new GameObject("Immeuble").transform;
            root.SetParent(env);
            var doorPrefab = Load<GameObject>(PrefabDir + "/Horror/Door.prefab");
            var neonPrefab = Load<GameObject>(PrefabDir + "/World/NeonTube.prefab");

            // Dalle de la rue / parking (sous l'immeuble aussi)
            B.Box(root, "Dalle_Rue", new Vector3(8f, -0.5f, 9f), new Vector3(44f, 1f, 40f), m.Gravel, true);
            BuildFacade(root, m, am);

            var lobby = B.Child(root, "Hall_RDC", Vector3.zero);
            BuildLobby(lobby, scene, m, a, am, doorPrefab, neonPrefab, lighting);

            var floor = B.Child(root, "Etage_3", new Vector3(0f, AptY, 0f));
            // Dalle et plafond de tout l'étage
            B.Box(floor, "Dalle", new Vector3((BldX0 + BldX1) / 2f, -0.16f, (BldZ0 + BldZ1) / 2f), new Vector3(BldX1 - BldX0 - 0.4f, 0.28f, BldZ1 - BldZ0 - 0.4f), m.Dark, true);
            B.Box(floor, "Plafond", new Vector3((BldX0 + BldX1) / 2f, AptH + 0.1f, (BldZ0 + BldZ1) / 2f), new Vector3(BldX1 - BldX0 - 0.4f, 0.2f, BldZ1 - BldZ0 - 0.4f), am.AptCeiling, true);
            BuildHallway(floor, scene, m, a, am, doorPrefab, neonPrefab, lighting);
            var apt = B.Child(floor, "Appartement_3B", Vector3.zero);
            var bed = BuildApartment(apt, scene, m, a, am, doorPrefab);

            // Ascenseur : palier au bout est du couloir et dans le hall (même axe), cabines vers l'est
            Lift(root, new Vector3(HallX1, 0f, LiftZ), Quaternion.Euler(0f, 90f, 0f), 0.1f, (HallZ1 - HallZ0) / 2f, am.HallWall, m, a,
                ("RDC", "Cabine_RDC", 0f, LobbyH), ("3e", "Cabine_3e", AptY, AptH));

            var spawn = B.Child(apt, "PlayerSpawn", new Vector3(1.9f, 0f, -0.4f));
            spawn.rotation = Quaternion.Euler(0f, 228f, 0f);
            var bikeSpot = B.Child(root, "BikeSpot", new Vector3(EntranceX - 0.2f, 0f, 16.6f));
            bikeSpot.rotation = Quaternion.Euler(0f, -8f, 0f);
            // L'immeuble entier (appartement, couloir, hall) est remis comme au départ au retour de la clinique
            var reset = root.gameObject.AddComponent<StateReset>();
            return new House { PlayerSpawn = spawn, BikeSpot = bikeSpot, Bed = bed, Sofa = FindDeep(apt, "Canape"), Reset = reset };
        }

        // ------------------------------------------------------------------ Façades

        private static void BuildFacade(Transform root, Mt m, AptMats am)
        {
            var shell = B.Child(root, "Facades", Vector3.zero);
            float zc = (BldZ0 + BldZ1) / 2f, zl = BldZ1 - BldZ0, xc = (BldX0 + BldX1) / 2f, xl = BldX1 - BldX0;
            B.Box(shell, "Facade_Ouest", new Vector3(BldX0 + 0.1f, FacadeH / 2f, zc), new Vector3(0.2f, FacadeH, zl), am.Facade, true);
            B.Box(shell, "Facade_Est", new Vector3(BldX1 - 0.1f, FacadeH / 2f, zc), new Vector3(0.2f, FacadeH, zl), am.Facade, true);
            // Sud : percée de la fenêtre de l'appartement (3e étage)
            const float wx0 = -0.67f, wx1 = 1.43f, wy0 = AptY + 0.85f, wy1 = AptY + 2.2f;
            float zs = BldZ0 + 0.1f;
            B.Box(shell, "Facade_Sud_O", new Vector3((BldX0 + wx0) / 2f, FacadeH / 2f, zs), new Vector3(wx0 - BldX0, FacadeH, 0.2f), am.Facade, true);
            B.Box(shell, "Facade_Sud_E", new Vector3((wx1 + BldX1) / 2f, FacadeH / 2f, zs), new Vector3(BldX1 - wx1, FacadeH, 0.2f), am.Facade, true);
            B.Box(shell, "Facade_Sud_Allege", new Vector3((wx0 + wx1) / 2f, wy0 / 2f, zs), new Vector3(wx1 - wx0, wy0, 0.2f), am.Facade, true);
            B.Box(shell, "Facade_Sud_Linteau", new Vector3((wx0 + wx1) / 2f, (wy1 + FacadeH) / 2f, zs), new Vector3(wx1 - wx0, FacadeH - wy1, 0.2f), am.Facade, true);
            // Nord : porte d'entrée de l'immeuble
            float zn = BldZ1 - 0.1f, ex0 = EntranceX - 0.57f, ex1 = EntranceX + 0.57f;
            B.Box(shell, "Facade_Nord_O", new Vector3((BldX0 + ex0) / 2f, FacadeH / 2f, zn), new Vector3(ex0 - BldX0, FacadeH, 0.2f), am.Facade, true);
            B.Box(shell, "Facade_Nord_E", new Vector3((ex1 + BldX1) / 2f, FacadeH / 2f, zn), new Vector3(BldX1 - ex1, FacadeH, 0.2f), am.Facade, true);
            B.Box(shell, "Facade_Nord_Linteau", new Vector3(EntranceX, (2.2f + FacadeH) / 2f, zn), new Vector3(1.14f, FacadeH - 2.2f, 0.2f), am.Facade, true);
            B.Box(shell, "Toit", new Vector3(xc, 12.05f, zc), new Vector3(xl - 0.4f, 0.2f, zl - 0.4f), m.Roof, true);
            // Bandeaux d'étage
            for (int k = 1; k <= 4; k++)
            {
                float y = k * 3f;
                B.Box(shell, "Bandeau_N", new Vector3(xc, y, BldZ1 + 0.04f), new Vector3(xl + 0.16f, 0.16f, 0.08f), am.Band, false);
                B.Box(shell, "Bandeau_S", new Vector3(xc, y, BldZ0 - 0.04f), new Vector3(xl + 0.16f, 0.16f, 0.08f), am.Band, false);
                B.Box(shell, "Bandeau_O", new Vector3(BldX0 - 0.04f, y, zc), new Vector3(0.08f, 0.16f, zl), am.Band, false);
                B.Box(shell, "Bandeau_E", new Vector3(BldX1 + 0.04f, y, zc), new Vector3(0.08f, 0.16f, zl), am.Band, false);
            }

            // Fenêtres des autres logements : quelques-unes encore allumées, la plupart noires
            var rng = new Random(5);
            Material Pane() => rng.NextDouble() < 0.28 ? m.WindowWarm : m.Glass;
            for (int floor = 1; floor <= 3; floor++)
            {
                float y = floor * 3f + 1.5f;
                for (float x = BldX0 + 1.6f; x < BldX1 - 1f; x += 2.7f)
                    B.Box(shell, "Fenetre_N", new Vector3(x, y, BldZ1 + 0.012f), new Vector3(1.1f, 1.3f, 0.02f), Pane(), false);
                for (float z = BldZ0 + 1.6f; z < BldZ1 - 1f; z += 2.8f)
                {
                    B.Box(shell, "Fenetre_O", new Vector3(BldX0 - 0.012f, y, z), new Vector3(0.02f, 1.3f, 1.1f), Pane(), false);
                    B.Box(shell, "Fenetre_E", new Vector3(BldX1 + 0.012f, y, z), new Vector3(0.02f, 1.3f, 1.1f), Pane(), false);
                }
            }
            // Rez-de-chaussée : vitrage du hall de part et d'autre de la porte
            foreach (float x in new[] { EntranceX - 1.6f, EntranceX + 1.6f })
                B.Box(shell, "Vitrage_Hall", new Vector3(x, 1.3f, BldZ1 + 0.012f), new Vector3(1.2f, 1.6f, 0.02f), m.Glass, false);
        }

        // ------------------------------------------------------------------ Hall du rez-de-chaussée

        private static void BuildLobby(Transform lobby, Scene scene, Mt m, A a, AptMats am, GameObject doorPrefab, GameObject neonPrefab, Transform lighting)
        {
            const float x0 = 8.2f, z0 = HallZ0, z1 = BldZ1 - 0.2f;
            float x1 = HallX1;
            B.Box(lobby, "Sol", new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.02f, z1 - z0), am.LobbyTile, true);
            B.Box(lobby, "Plafond", new Vector3((x0 + x1) / 2f, LobbyH + 0.1f, (z0 + z1) / 2f), new Vector3(x1 - x0 + 0.4f, 0.2f, z1 - z0 + 0.4f), am.AptCeiling, true);
            B.Box(lobby, "Mur_Ouest", new Vector3(x0 - 0.1f, LobbyH / 2f, (z0 + z1) / 2f), new Vector3(0.2f, LobbyH, z1 - z0 + 0.2f), am.HallWall, true);
            // Mur sud : porte de l'escalier (condamnée)
            WallRunX(lobby, "Mur_Sud", x0 - 0.2f, x1 + 0.2f, z0 - 0.1f, 0f, LobbyH, 0.2f, am.HallWall, true, 10f);
            // Mur est : le palier de l'ascenseur occupe z0..HallZ1
            B.Box(lobby, "Mur_Est", new Vector3(x1 + 0.1f, LobbyH / 2f, (HallZ1 + z1) / 2f), new Vector3(0.2f, LobbyH, z1 - HallZ1), am.HallWall, true);
            // Face intérieure de la façade nord (peinture du hall)
            WallRunX(lobby, "Doublage_Nord", x0, x1, z1 - 0.005f, 0f, LobbyH, 0.01f, am.HallWall, false, EntranceX);

            var entrance = Instance(doorPrefab, scene, lobby, new Vector3(EntranceX, 0f, BldZ1 - 0.1f), Quaternion.identity);
            entrance.name = "Porte_Immeuble";
            SetB(entrance.GetComponent<Door>(), "startOpen", false);
            var stairs = Instance(doorPrefab, scene, lobby, new Vector3(10f, 0f, z0 - 0.1f), Quaternion.identity);
            stairs.name = "Porte_Escalier";
            Plate(lobby, "Plaque_Escalier", new Vector3(10.85f, 1.55f, z0 + 0.01f), Quaternion.Euler(0f, 180f, 0f), "ESCALIER\nhors service", m, am);
            LockAtStart(stairs);

            // Boîtes aux lettres sur le mur ouest
            var boxes = B.Child(lobby, "Boites_Aux_Lettres", new Vector3(x0 + 0.16f, 0f, 9.6f));
            for (int c = 0; c < 4; c++)
                for (int r = 0; r < 3; r++)
                {
                    var p = new Vector3(0f, 1.05f + r * 0.3f, -0.48f + c * 0.32f);
                    B.Box(boxes, "Boite", p, new Vector3(0.3f, 0.27f, 0.3f), m.Steel, false);
                    B.Box(boxes, "Fente", p + new Vector3(0.151f, 0.07f, 0f), new Vector3(0.005f, 0.015f, 0.18f), m.Dark, false);
                    // Une boîte qui déborde de prospectus
                    if (c == 2 && r == 1) Rot(B.Box(boxes, "Prospectus", p + new Vector3(0.18f, 0.06f, 0f), new Vector3(0.08f, 0.01f, 0.2f), m.Paper, false), 0f, 0f, -25f);
                }
            var boxCol = B.Child(boxes, "Collision", new Vector3(0f, 1.35f, 0f)).gameObject.AddComponent<BoxCollider>();
            boxCol.size = new Vector3(0.3f, 0.9f, 1.28f);
            // Panneau d'affichage, plante, paillasson
            B.Box(lobby, "Panneau_Liege", new Vector3(x0 + 0.02f, 1.6f, 7.4f), new Vector3(0.03f, 0.7f, 1f), m.Cardboard, false);
            Rot(B.Box(lobby, "Avis_Syndic", new Vector3(x0 + 0.04f, 1.7f, 7.2f), new Vector3(0.005f, 0.3f, 0.21f), m.Paper, false), 3f, 0f, 0f);
            Rot(B.Box(lobby, "Avis_Chat", new Vector3(x0 + 0.04f, 1.5f, 7.65f), new Vector3(0.005f, 0.21f, 0.15f), m.Paper, false), -6f, 0f, 0f);
            Text3D(lobby, "Avis_Texte", new Vector3(x0 + 0.045f, 1.78f, 7.2f), Quaternion.Euler(0f, -90f, 0f), "Merci de ne pas\nclaquer la porte\nla nuit", 0.12f, B.Hex("202020"), new Vector2(0.2f, 0.12f));
            var plant = B.Child(lobby, "Plante", new Vector3(x1 - 0.4f, 0f, z1 - 0.45f));
            P(plant, "Pot", PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.36f, 0.22f, 0.36f), Vector3.zero, m.Dark);
            P(plant, "Feuillage", PrimitiveType.Sphere, new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 0.7f, 0.55f), Vector3.zero, m.Plant);
            B.Box(lobby, "Paillasson", new Vector3(EntranceX, 0.016f, z1 - 0.55f), new Vector3(1f, 0.012f, 0.6f), am.Mat, false);
            B.Box(lobby, "Sortie_Fond", new Vector3(EntranceX, 2.45f, z1 - 0.02f), new Vector3(0.42f, 0.16f, 0.03f), am.ExitSign, false);
            Text3D(lobby, "Sortie_Texte", new Vector3(EntranceX, 2.45f, z1 - 0.04f), Quaternion.Euler(0f, 180f, 0f), "SORTIE", 0.9f, Color.white, new Vector2(0.4f, 0.14f));

            // Néons : l'un des deux grésille
            var n1 = Instance(neonPrefab, scene, lighting, new Vector3((x0 + x1) / 2f, LobbyH - 0.03f, 8.2f), Quaternion.Euler(0f, 90f, 0f)).GetComponent<NeonLight>();
            var n2 = Instance(neonPrefab, scene, lighting, new Vector3((x0 + x1) / 2f, LobbyH - 0.03f, 11.4f), Quaternion.Euler(0f, 90f, 0f)).GetComponent<NeonLight>();
            SetF(n1, "flickerAmount", 0.1f);
            SetF(n2, "flickerAmount", 0.55f);

            // Dehors : auvent et applique au-dessus de la porte, interphone, poubelles, grillons
            var outside = B.Child(lobby, "Exterieur", Vector3.zero);
            B.Box(outside, "Auvent", new Vector3(EntranceX, 2.6f, BldZ1 + 0.6f), new Vector3(2.2f, 0.1f, 1.2f), am.Band, true);
            B.Box(outside, "Marche", new Vector3(EntranceX, 0.06f, BldZ1 + 0.5f), new Vector3(2f, 0.12f, 1f), am.Band, true);
            var porch = B.Child(outside, "Applique_Entree", new Vector3(EntranceX, 2.45f, BldZ1 + 0.9f));
            P(porch, "Globe", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.16f, Vector3.zero, m.WindowWarm);
            WarmLight(porch, new Vector3(0f, -0.2f, 0.2f), 1.8f, 10f);
            var intercom = B.Child(outside, "Interphone", new Vector3(EntranceX + 0.85f, 1.35f, BldZ1 + 0.02f));
            B.Box(intercom, "Plaque", Vector3.zero, new Vector3(0.16f, 0.3f, 0.03f), m.Steel, false);
            for (int i = 0; i < 6; i++)
                B.Box(intercom, "Bouton", new Vector3(0f, 0.1f - i * 0.04f, 0.017f), new Vector3(0.1f, 0.025f, 0.005f), m.Dark, false);
            for (int i = 0; i < 2; i++)
            {
                var bin = B.Child(outside, "Poubelle", new Vector3(BldX1 - 1.4f - i * 1.1f, 0f, BldZ1 + 0.7f));
                B.Box(bin, "Cuve", new Vector3(0f, 0.55f, 0f), new Vector3(0.9f, 1.1f, 0.8f), i == 0 ? m.Plant : m.Dark, true);
                Rot(B.Box(bin, "Couvercle", new Vector3(0f, 1.13f, -0.02f), new Vector3(0.94f, 0.05f, 0.86f), m.Dark, false), i == 0 ? -12f : 0f, 0f, 0f);
            }
            var lamp = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PrefabDir + "/World/StreetLamp.prefab"), scene);
            lamp.transform.SetParent(outside);
            lamp.transform.SetPositionAndRotation(new Vector3(EntranceX + 4.5f, 0f, 19.5f), Quaternion.Euler(0f, 180f, 0f));
            var crickets = B.Child(outside, "Grillons", new Vector3(EntranceX, 1f, 24f)).gameObject.AddComponent<AudioSource>();
            crickets.clip = a.Crickets; crickets.loop = true; crickets.playOnAwake = true; crickets.volume = 0.28f;
            crickets.spatialBlend = 1f; crickets.minDistance = 8f; crickets.maxDistance = 45f;
        }

        // ------------------------------------------------------------------ Couloir du 3e

        private static void BuildHallway(Transform floor, Scene scene, Mt m, A a, AptMats am, GameObject doorPrefab, GameObject neonPrefab, Transform lighting)
        {
            var hall = B.Child(floor, "Couloir_3e", Vector3.zero);
            const float x0 = BldX0 + 0.2f;
            float x1 = HallX1, zc = (HallZ0 + HallZ1) / 2f;
            B.Box(hall, "Sol", new Vector3((x0 + x1) / 2f, -0.01f, zc), new Vector3(x1 - x0, 0.02f, HallZ1 - HallZ0), m.ClinicFloor, true);
            B.Box(hall, "Plafond_Couloir", new Vector3((x0 + x1) / 2f, AptH - 0.005f, zc), new Vector3(x1 - x0, 0.01f, HallZ1 - HallZ0), m.ClinicCeiling, false);

            // Portes des voisins : au nord tout le long, au sud après la cuisine de l'appartement
            float[] north = { -1.2f, 3.4f, 7.9f, 12f };
            string[] northLabels = { "3E", "3F", "3G", "3H" };
            float[] south = { 8.6f, 12.3f };
            string[] southLabels = { "3C", "3D" };
            WallRunX(hall, "Mur_Nord", x0, x1 + 0.2f, HallZ1 + 0.1f, 0f, AptH, 0.2f, am.HallWall, true, north);
            // Côté sud, la paroi de l'appartement est construite avec lui ; ici le doublage peint et la suite du mur
            WallRunX(hall, "Doublage_Sud_Appart", x0, 6.28f, HallZ0 + 0.005f, 0f, AptH, 0.01f, am.HallWall, false, AptDoorX);
            WallRunX(hall, "Mur_Sud", 6.28f, x1 + 0.2f, HallZ0 - 0.1f, 0f, AptH, 0.2f, am.HallWall, true, south);
            B.Box(hall, "Doublage_Ouest", new Vector3(x0 + 0.005f, AptH / 2f, zc), new Vector3(0.01f, AptH, HallZ1 - HallZ0), am.HallWall, false);
            // Plinthes sombres
            B.Box(hall, "Plinthe_N", new Vector3((x0 + x1) / 2f, 0.05f, HallZ1 - 0.006f), new Vector3(x1 - x0, 0.1f, 0.012f), m.Dark, false);

            var rng = new Random(33);
            for (int i = 0; i < north.Length; i++)
            {
                var d = Instance(doorPrefab, scene, hall, hall.TransformPoint(new Vector3(north[i], 0f, HallZ1 + 0.1f)), Quaternion.Euler(0f, 180f, 0f));
                d.name = "Porte_" + northLabels[i];
                HideDoorWindow(d);
                LockAtStart(d);
                Plate(hall, "Plaque_" + northLabels[i], new Vector3(north[i] + 0.8f, 1.5f, HallZ1 - 0.01f), Quaternion.identity, northLabels[i], m, am);
                if (i != 2) B.Box(hall, "Paillasson_" + northLabels[i], new Vector3(north[i], 0.006f, HallZ1 - 0.4f), new Vector3(0.8f, 0.012f, 0.5f), am.Mat, false);
            }
            for (int i = 0; i < south.Length; i++)
            {
                var d = Instance(doorPrefab, scene, hall, hall.TransformPoint(new Vector3(south[i], 0f, HallZ0 - 0.1f)), Quaternion.identity);
                d.name = "Porte_" + southLabels[i];
                HideDoorWindow(d);
                LockAtStart(d);
                Plate(hall, "Plaque_" + southLabels[i], new Vector3(south[i] - 0.8f, 1.5f, HallZ0 + 0.01f), Quaternion.Euler(0f, 180f, 0f), southLabels[i], m, am);
                B.Box(hall, "Paillasson_" + southLabels[i], new Vector3(south[i], 0.006f, HallZ0 + 0.4f), new Vector3(0.8f, 0.012f, 0.5f), am.Mat, false);
            }
            Plate(hall, "Plaque_3B", new Vector3(AptDoorX - 0.8f, 1.5f, HallZ0 + 0.01f), Quaternion.Euler(0f, 180f, 0f), "3B", m, am);
            B.Box(hall, "Paillasson_3B", new Vector3(AptDoorX, 0.006f, HallZ0 + 0.4f), new Vector3(0.8f, 0.012f, 0.5f), am.Mat, false);

            // De la lumière sous la porte du 3F (quelqu'un est debout derrière ?), un sac poubelle devant le 3G
            B.Box(hall, "Lueur_Sous_Porte_3F", new Vector3(north[1], 0.008f, HallZ1 - 0.03f), new Vector3(0.9f, 0.012f, 0.06f), m.WindowWarm, false);
            var under = B.Child(hall, "Lumiere_Sous_Porte_3F", new Vector3(north[1], 0.05f, HallZ1 - 0.1f)).gameObject.AddComponent<Light>();
            under.type = LightType.Point; under.color = B.HeadlightWarm; under.intensity = 0.35f; under.range = 1.1f; under.shadows = LightShadows.None;
            P(hall, "Sac_Poubelle", PrimitiveType.Sphere, new Vector3(north[2] + 0.35f, 0.22f, HallZ1 - 0.3f), new Vector3(0.45f, 0.45f, 0.4f), Vector3.zero, m.Dark);
            // Extincteur et radiateur
            B.Box(hall, "Extincteur_Boitier", new Vector3(5.8f, 1.2f, HallZ1 - 0.08f), new Vector3(0.35f, 0.6f, 0.14f), m.Can, false);
            B.Box(hall, "Radiateur", new Vector3(-2.2f, 0.45f, HallZ0 + 0.06f), new Vector3(0.9f, 0.55f, 0.08f), m.Steel, false);

            // Néons au plafond : l'un grésille franchement, un autre hésite
            float[] neonX = { -0.5f, 3.6f, 7.8f, 12f };
            float[] flicker = { 0.08f, 0.12f, 0.7f, 0.3f };
            for (int i = 0; i < neonX.Length; i++)
            {
                var n = Instance(neonPrefab, scene, lighting, floor.TransformPoint(new Vector3(neonX[i], AptH - 0.03f, zc)), Quaternion.Euler(0f, 90f, 0f)).GetComponent<NeonLight>();
                n.name = "Neon_Couloir_" + (i + 1);
                SetF(n, "flickerAmount", flicker[i]);
            }
            // Ronronnement de l'immeuble (tuyaux, VMC)
            var tone = B.Child(hall, "Ambiance_Couloir", new Vector3(6f, 1.5f, zc)).gameObject.AddComponent<AudioSource>();
            tone.clip = a.RoomTone; tone.loop = true; tone.playOnAwake = true; tone.volume = 0.22f; tone.pitch = 0.8f;
            tone.spatialBlend = 1f; tone.minDistance = 4f; tone.maxDistance = 14f;
            _ = rng;
        }

        // ------------------------------------------------------------------ Appartement 3B

        /// <summary>
        /// Studio en L (repère local, plancher en y = 0) : pièce principale x -3..3,08 / z -5,25..5,25,
        /// coin cuisine x 3,08..6,08 / z -0,75..5,25, salle de bain au nord-ouest, porte d'entrée au nord (x 1,67).
        /// </summary>
        private static Transform BuildApartment(Transform apt, Scene scene, Mt m, A a, AptMats am, GameObject doorPrefab)
        {
            var rng = new Random(12);
            // --- Sols
            B.Box(apt, "Parquet_Sud", new Vector3(0.04f, -0.01f, -2.55f), new Vector3(6.08f, 0.02f, 5.4f), m.HouseFloor, true);
            B.Box(apt, "Parquet_Nord", new Vector3(1.69f, -0.01f, 2.7f), new Vector3(2.78f, 0.02f, 5.1f), m.HouseFloor, true);
            B.Box(apt, "Carrelage_Sdb", new Vector3(-1.35f, -0.01f, 2.7f), new Vector3(3.3f, 0.02f, 5.1f), am.BathTile, true);
            B.Box(apt, "Carrelage_Cuisine", new Vector3(4.58f, -0.01f, 2.25f), new Vector3(3f, 0.02f, 6f), am.KitchenTile, true);

            // --- Murs (la façade ouest et sud sert de mur extérieur, doublée de papier peint)
            WallRunX(apt, "Mur_Couloir", -3f, 6.28f, 5.35f, 0f, AptH, 0.2f, m.HouseWall, true, AptDoorX);
            B.Box(apt, "Mur_Cuisine_Est", new Vector3(6.18f, AptH / 2f, 2.3f), new Vector3(0.2f, AptH, 6.3f), m.HouseWall, true);
            B.Box(apt, "Mur_Cuisine_Sud", new Vector3(4.68f, AptH / 2f, -0.85f), new Vector3(3.2f, AptH, 0.2f), m.HouseWall, true);
            B.Box(apt, "Mur_Piece_Est", new Vector3(3.18f, AptH / 2f, -3.05f), new Vector3(0.2f, AptH, 4.6f), m.HouseWall, true);
            B.Box(apt, "Demi_Mur_Entree", new Vector3(3.08f, AptH / 2f, 4.5f), new Vector3(0.1f, AptH, 1.5f), m.HouseWall, true);
            B.Box(apt, "Doublage_Ouest", new Vector3(-2.995f, AptH / 2f, -2.55f), new Vector3(0.01f, AptH, 5.4f), m.HouseWall, false);
            // Mur sud doublé, avec la fenêtre (x -0,67..1,43, allège 0,85, haut 2,2)
            B.Box(apt, "Doublage_Sud_O", new Vector3(-1.835f, AptH / 2f, -5.245f), new Vector3(2.33f, AptH, 0.01f), m.HouseWall, false);
            B.Box(apt, "Doublage_Sud_E", new Vector3(2.255f, AptH / 2f, -5.245f), new Vector3(1.65f, AptH, 0.01f), m.HouseWall, false);
            B.Box(apt, "Doublage_Sud_Allege", new Vector3(0.38f, 0.425f, -5.245f), new Vector3(2.1f, 0.85f, 0.01f), m.HouseWall, false);
            B.Box(apt, "Doublage_Sud_Linteau", new Vector3(0.38f, (2.2f + AptH) / 2f, -5.245f), new Vector3(2.1f, AptH - 2.2f, 0.01f), m.HouseWall, false);

            // --- Porte d'entrée (s'ouvre vers l'intérieur)
            var front = Instance(doorPrefab, scene, apt, apt.TransformPoint(new Vector3(AptDoorX, 0f, 5.35f)), Quaternion.identity);
            front.name = "Porte_Appartement";
            HideDoorWindow(front);
            SetB(front.GetComponent<Door>(), "startOpen", false);

            BuildWindow(apt, m);
            BuildBathroom(B.Child(apt, "Salle_De_Bain", Vector3.zero), scene, m, am, doorPrefab);
            var bed = BuildLoft(B.Child(apt, "Coin_Nuit", Vector3.zero), m, am);
            BuildDesk(B.Child(apt, "Bureau", Vector3.zero), m);
            BuildKitchen(B.Child(apt, "Cuisine", Vector3.zero), m, a, rng);

            var props = B.Child(apt, "Desordre", Vector3.zero);
            // Table à manger (contre le mur est de la pièce)
            var table = B.Child(props, "Table_Manger", new Vector3(2.4f, 0f, -2.8f));
            B.Box(table, "Plateau", new Vector3(0f, 0.74f, 0f), new Vector3(0.9f, 0.04f, 1.25f), m.Wood, true);
            foreach (var c in new[] { new Vector2(-0.4f, -0.56f), new Vector2(0.4f, -0.56f), new Vector2(-0.4f, 0.56f), new Vector2(0.4f, 0.56f) })
                B.Box(table, "Pied", new Vector3(c.x, 0.36f, c.y), new Vector3(0.04f, 0.72f, 0.04f), m.Wood, false);
            Chair(table, new Vector3(0f, 0f, 0.9f), 0f, m);
            Chair(table, new Vector3(0f, 0f, -0.9f), 180f, m);
            Rot(B.Box(table, "Boite_Pizza", new Vector3(0.05f, 0.785f, 0.2f), new Vector3(0.42f, 0.05f, 0.42f), m.Cardboard, false), 0f, 17f, 0f);
            Rot(B.Box(table, "Boite_Pizza_2", new Vector3(0.08f, 0.835f, 0.18f), new Vector3(0.42f, 0.05f, 0.42f), m.Cardboard, false), 0f, -8f, 0f);
            for (int i = 0; i < 3; i++)
                P(table, "Canette", PrimitiveType.Cylinder, new Vector3(-0.25f + i * 0.08f, 0.82f, -0.35f + (i % 2) * 0.1f), new Vector3(0.065f, 0.06f, 0.065f), Vector3.zero, m.Can);
            Rot(B.Box(table, "Cours_Imprimes", new Vector3(-0.15f, 0.77f, -0.3f), new Vector3(0.3f, 0.02f, 0.4f), m.Paper, false), 0f, 12f, 0f);

            // Tapis, linge par terre, chaussures et casque près de l'entrée
            B.Box(props, "Tapis", new Vector3(0.9f, 0.006f, -1.6f), new Vector3(1.8f, 0.01f, 2.4f), m.Rug, false);
            for (int i = 0; i < 7; i++)
            {
                var pos = new Vector3(0.4f + (float)rng.NextDouble() * 2.3f, 0.02f, -4.4f + (float)rng.NextDouble() * 4.2f);
                if (Mathf.Abs(pos.x - 2.4f) < 0.6f && Mathf.Abs(pos.z + 2.8f) < 0.8f) continue;
                Rot(B.Box(props, "Vetement", pos, new Vector3(0.35f + (float)rng.NextDouble() * 0.3f, 0.04f, 0.3f + (float)rng.NextDouble() * 0.2f), i % 2 == 0 ? m.ClothA : m.ClothB, false),
                    (float)rng.NextDouble() * 6f, (float)rng.NextDouble() * 360f, 0f);
            }
            foreach (var (x, z, r) in new[] { (2.3f, 4.75f, 20f), (2.55f, 4.6f, -35f), (2.8f, 4.85f, 80f) })
                Rot(B.Box(props, "Chaussure", new Vector3(x, 0.05f, z), new Vector3(0.11f, 0.1f, 0.28f), m.Dark, false), 0f, r, 0f);
            // Console d'entrée (entre la salle de bain et la porte) : clefs, gants, casque
            B.Box(props, "Console_Entree", new Vector3(0.8f, 0.45f, 5.07f), new Vector3(0.5f, 0.9f, 0.35f), m.Wood, true);
            Drawer(props, "Tiroir_Console", "le tiroir", new Vector3(0.8f, 0.72f, 4.885f), Vector3.back, 0.42f, 0.16f, 0.3f, m.Wood, m, a, out var tray);
            B.Box(tray, "Clefs", new Vector3(0.02f, -0.05f, -0.08f), new Vector3(0.05f, 0.01f, 0.07f), m.Chrome, false);
            B.Box(tray, "Gants", new Vector3(-0.08f, -0.05f, 0.04f), new Vector3(0.12f, 0.03f, 0.2f), m.Dark, false);
            P(props, "Casque", PrimitiveType.Sphere, new Vector3(0.8f, 1.06f, 5.05f), new Vector3(0.3f, 0.28f, 0.32f), Vector3.zero, m.Helmet);
            // Portemanteau sur le demi-mur
            for (int i = 0; i < 3; i++)
                P(props, "Patere", PrimitiveType.Cylinder, new Vector3(3.0f, 1.7f, 4.0f + i * 0.35f), new Vector3(0.03f, 0.05f, 0.03f), new Vector3(0f, 0f, 90f), m.Chrome);
            Rot(B.Box(props, "Blouson", new Vector3(2.95f, 1.35f, 4.35f), new Vector3(0.12f, 0.7f, 0.45f), m.Helmet, false), 0f, 0f, 3f);
            // Affiches : une moto au-dessus de la table, un film d'horreur près du lit
            B.Box(props, "Affiche_Moto", new Vector3(3.07f, 1.6f, -4.45f), new Vector3(0.01f, 0.7f, 0.5f), am.Poster, false);
            // Télé accrochée au mur au-dessus de la table (pas trop haut)
            var tv = B.Child(props, "Television", new Vector3(3.04f, 1.5f, -2.8f));
            B.Box(tv, "Cadre", Vector3.zero, new Vector3(0.05f, 0.6f, 1.02f), m.TV, true);
            B.Box(tv, "Ecran", new Vector3(-0.026f, 0f, 0f), new Vector3(0.005f, 0.54f, 0.96f), m.TVGlow, false);
            B.Box(tv, "Support", new Vector3(0.03f, 0f, 0f), new Vector3(0.02f, 0.2f, 0.3f), m.Dark, false);
            var tvLight = B.Child(tv, "Lueur", new Vector3(-0.6f, 0f, 0f)).gameObject.AddComponent<Light>();
            tvLight.type = LightType.Point; tvLight.color = new Color(0.45f, 0.6f, 1f); tvLight.intensity = 0.6f; tvLight.range = 2.5f; tvLight.shadows = LightShadows.None;
            B.Box(props, "Affiche_Film", new Vector3(-2.985f, 1.15f, -4.3f), new Vector3(0.01f, 0.6f, 0.42f), am.PosterB, false);

            // Lumières chaudes
            var ceiling = B.Child(props, "Plafonnier", new Vector3(1.2f, AptH - 0.15f, -2.2f));
            P(ceiling, "Abat-jour", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.4f, 0.22f, 0.4f), Vector3.zero, m.Blanket);
            WarmLight(ceiling, new Vector3(0f, -0.2f, 0f), 2.8f, 8f);
            var entry = B.Child(props, "Spot_Entree", new Vector3(AptDoorX, AptH - 0.05f, 4.4f));
            P(entry, "Spot", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.12f, 0.02f, 0.12f), Vector3.zero, m.WindowWarm);
            WarmLight(entry, new Vector3(0f, -0.15f, 0f), 0.9f, 4f);

            var roomTone = B.Child(props, "Ambiance_Interieur", new Vector3(0.5f, 1.3f, -1f)).gameObject.AddComponent<AudioSource>();
            roomTone.clip = a.RoomTone; roomTone.loop = true; roomTone.playOnAwake = true; roomTone.volume = 0.18f;
            roomTone.spatialBlend = 1f; roomTone.minDistance = 3f; roomTone.maxDistance = 8f;
            return bed;
        }

        private static void BuildWindow(Transform apt, Mt m)
        {
            var w = B.Child(apt, "Fenetre", new Vector3(0.38f, 0f, -5.35f));
            B.Box(w, "Vitre", new Vector3(0f, 1.525f, 0f), new Vector3(2.1f, 1.35f, 0.02f), m.Glass, true);
            B.Box(w, "Cadre_Haut", new Vector3(0f, 2.18f, 0.06f), new Vector3(2.1f, 0.05f, 0.08f), m.Fridge, false);
            B.Box(w, "Cadre_Bas", new Vector3(0f, 0.87f, 0.06f), new Vector3(2.1f, 0.05f, 0.08f), m.Fridge, false);
            B.Box(w, "Meneau", new Vector3(0f, 1.525f, 0.06f), new Vector3(0.05f, 1.35f, 0.08f), m.Fridge, false);
            B.Box(w, "Rebord", new Vector3(0f, 0.84f, 0.2f), new Vector3(2.2f, 0.04f, 0.22f), m.Fridge, true);
            // Rideaux tirés à moitié
            B.Box(w, "Rideau_G", new Vector3(-1.05f, 1.35f, 0.17f), new Vector3(0.55f, 2.3f, 0.03f), m.ClothA, false);
            B.Box(w, "Rideau_D", new Vector3(1.15f, 1.35f, 0.17f), new Vector3(0.4f, 2.3f, 0.03f), m.ClothA, false);
            P(w, "Tringle", PrimitiveType.Cylinder, new Vector3(0f, 2.5f, 0.17f), new Vector3(0.02f, 1.35f, 0.02f), new Vector3(0f, 0f, 90f), m.Chrome);
            P(w, "Plante_Morte", PrimitiveType.Cylinder, new Vector3(0.6f, 0.93f, 0.2f), new Vector3(0.14f, 0.07f, 0.14f), Vector3.zero, m.Cardboard);
        }

        /// <summary>Salle de bain : x -3..0,3 / z 0,15..5,25, porte sur le mur est (z 3), qui s'ouvre vers l'intérieur.</summary>
        private static void BuildBathroom(Transform bath, Scene scene, Mt m, AptMats am, GameObject doorPrefab)
        {
            WallRunZ(bath, "Mur_Sdb_Est", 0.15f, 5.25f, 0.4f, 0f, AptH, 0.2f, m.HouseWall, true, 3f);
            B.Box(bath, "Mur_Sdb_Sud", new Vector3(-1.25f, AptH / 2f, 0.05f), new Vector3(3.5f, AptH, 0.2f), m.HouseWall, true);
            // Faïence sur toutes les faces intérieures
            B.Box(bath, "Faience_O", new Vector3(-2.985f, AptH / 2f, 2.7f), new Vector3(0.01f, AptH, 5.1f), am.BathTile, false);
            B.Box(bath, "Faience_S", new Vector3(-1.35f, AptH / 2f, 0.16f), new Vector3(3.3f, AptH, 0.01f), am.BathTile, false);
            B.Box(bath, "Faience_N", new Vector3(-1.35f, AptH / 2f, 5.24f), new Vector3(3.3f, AptH, 0.01f), am.BathTile, false);
            WallRunZ(bath, "Faience_E", 0.15f, 5.25f, 0.295f, 0f, AptH, 0.01f, am.BathTile, false, 3f);

            var door = Instance(doorPrefab, scene, bath, bath.TransformPoint(new Vector3(0.4f, 0f, 3f)), bath.rotation * Quaternion.Euler(0f, 90f, 0f));
            door.name = "Porte_Salle_De_Bain";
            HideDoorWindow(door);
            SetB(door.GetComponent<Door>(), "startOpen", false);

            // Baignoire contre le mur sud, rideau et barre
            // Toute la longueur du mur sud (x -3..0,3), comme sur la référence
            var tub = B.Child(bath, "Baignoire", new Vector3(-1.35f, 0f, 0.6f));
            B.Box(tub, "Cuve", new Vector3(0f, 0.27f, 0f), new Vector3(3.28f, 0.54f, 0.85f), m.Ceramic, true);
            B.Box(tub, "Fond", new Vector3(0f, 0.545f, 0f), new Vector3(3.1f, 0.01f, 0.7f), m.FridgeInside, false);
            B.Box(tub, "Rideau", new Vector3(-0.55f, 1.35f, 0.43f), new Vector3(2.1f, 1.6f, 0.01f), m.Curtain, false);
            P(tub, "Barre", PrimitiveType.Cylinder, new Vector3(0f, 2.2f, 0.43f), new Vector3(0.02f, 1.64f, 0.02f), new Vector3(0f, 0f, 90f), m.Chrome);
            // Grille à produits au-dessus du bout est de la baignoire
            var rack = B.Child(tub, "Grille_Produits", new Vector3(1.05f, 1.9f, 0f));
            B.Box(rack, "Cadre_Avant", new Vector3(0f, 0f, 0.4f), new Vector3(0.55f, 0.015f, 0.015f), m.Chrome, false);
            B.Box(rack, "Cadre_Arriere", new Vector3(0f, 0f, -0.4f), new Vector3(0.55f, 0.015f, 0.015f), m.Chrome, false);
            for (int i = 0; i < 6; i++)
                B.Box(rack, "Barreau", new Vector3(-0.26f + i * 0.104f, 0f, 0f), new Vector3(0.012f, 0.012f, 0.8f), m.Chrome, false);
            for (int i = 0; i < 4; i++)
                P(rack, "Flacon", PrimitiveType.Cylinder, new Vector3(-0.15f + (i % 2) * 0.22f, 0.08f, -0.25f + i * 0.16f), new Vector3(0.06f, 0.075f, 0.06f), Vector3.zero, i % 3 == 0 ? m.Bottle : m.ClothB);
            P(rack, "Eponge", PrimitiveType.Cube, new Vector3(0.12f, 0.03f, 0.3f), new Vector3(0.1f, 0.045f, 0.07f), Vector3.zero, m.Blanket);
            // Lavabo et miroir sur le mur ouest, WC au nord, chauffe-eau en hauteur
            var sink = B.Child(bath, "Meuble_Lavabo", new Vector3(-2.72f, 0f, 3f));
            B.Box(sink, "Meuble", new Vector3(0f, 0.4f, 0f), new Vector3(0.5f, 0.8f, 0.9f), m.Cabinet, true);
            B.Box(sink, "Vasque", new Vector3(0.02f, 0.83f, 0f), new Vector3(0.46f, 0.06f, 0.6f), m.Ceramic, false);
            B.Box(sink, "Miroir", new Vector3(-0.26f, 1.5f, 0f), new Vector3(0.01f, 0.7f, 0.6f), m.Glass, false);
            P(sink, "Brosse_A_Dents", PrimitiveType.Cylinder, new Vector3(0.05f, 0.92f, 0.36f), new Vector3(0.05f, 0.06f, 0.05f), Vector3.zero, m.Ceramic);
            var wc = B.Child(bath, "Toilettes", new Vector3(-2.4f, 0f, 4.85f));
            B.Box(wc, "Reservoir", new Vector3(0f, 0.65f, 0.25f), new Vector3(0.42f, 0.4f, 0.18f), m.Ceramic, true);
            B.Box(wc, "Cuvette", new Vector3(0f, 0.2f, -0.05f), new Vector3(0.38f, 0.4f, 0.55f), m.Ceramic, true);
            B.Box(wc, "Abattant", new Vector3(0f, 0.41f, -0.05f), new Vector3(0.38f, 0.02f, 0.52f), m.Ceramic, false);
            P(bath, "Chauffe_Eau", PrimitiveType.Cylinder, new Vector3(-0.3f, 1.95f, 4.75f), new Vector3(0.5f, 0.4f, 0.5f), Vector3.zero, m.Fridge);
            // Ampoule nue, un peu faible
            var bulb = B.Child(bath, "Ampoule", new Vector3(-1.35f, AptH - 0.2f, 2.7f));
            P(bulb, "Verre", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.08f, Vector3.zero, m.WindowWarm);
            WarmLight(bulb, new Vector3(0f, -0.1f, 0f), 1.1f, 4.5f);
            B.Box(bath, "Tapis_Bain", new Vector3(-1.9f, 0.006f, 1.4f), new Vector3(0.7f, 0.01f, 0.45f), m.ClothB, false);
        }

        /// <summary>Lit mezzanine au-dessus du canapé (x -2,95..-0,35 / z -3,1..-0,1), échelle côté est. Renvoie le lit (pour dormir).</summary>
        private static Transform BuildLoft(Transform corner, Mt m, AptMats am)
        {
            var loft = B.Child(corner, "Lit_Mezzanine", Vector3.zero);
            const float top = 1.55f, xa = -2.95f, xb = -0.35f, za = -3.1f, zb = -0.1f;
            B.Box(loft, "Plancher", new Vector3((xa + xb) / 2f, top - 0.03f, (za + zb) / 2f), new Vector3(xb - xa, 0.06f, zb - za), m.Wood, true);
            foreach (var (x, z) in new[] { (xa + 0.05f, za + 0.05f), (xb - 0.05f, za + 0.05f), (xa + 0.05f, zb - 0.05f), (xb - 0.05f, zb - 0.05f) })
                B.Box(loft, "Poteau", new Vector3(x, (top + 0.45f) / 2f, z), new Vector3(0.08f, top + 0.45f, 0.08f), m.Wood, true);
            // Garde-corps : au sud, et à l'est sauf l'arrivée de l'échelle
            B.Box(loft, "Garde_Corps_Sud", new Vector3((xa + xb) / 2f, top + 0.3f, za + 0.03f), new Vector3(xb - xa, 0.05f, 0.04f), m.Wood, true);
            const float railEnd = -0.95f; // l'échelle arrive entre -0,95 et zb
            B.Box(loft, "Garde_Corps_Est", new Vector3(xb - 0.03f, top + 0.3f, (za + railEnd) / 2f), new Vector3(0.04f, 0.05f, railEnd - za), m.Wood, true);
            B.Box(loft, "Garde_Corps_Est_Bas", new Vector3(xb - 0.03f, top + 0.12f, (za + railEnd) / 2f), new Vector3(0.04f, 0.05f, railEnd - za), m.Wood, false);
            // Matelas sur toute la planche
            B.Box(loft, "Matelas", new Vector3((xa + xb) / 2f, top + 0.1f, (za + zb) / 2f), new Vector3(xb - xa - 0.04f, 0.2f, zb - za - 0.04f), am.Mattress, true);
            Rot(B.Box(loft, "Couette", new Vector3(-1.75f, top + 0.23f, -2.05f), new Vector3(2.2f, 0.07f, 1.9f), m.Blanket, false), 0f, 3f, 1f);
            Rot(B.Box(loft, "Oreiller", new Vector3(-2.3f, top + 0.26f, -0.55f), new Vector3(0.7f, 0.12f, 0.4f), m.Ceramic, false), 0f, -6f, 0f);
            Rot(B.Box(loft, "Oreiller_2", new Vector3(-1.4f, top + 0.26f, -0.6f), new Vector3(0.7f, 0.12f, 0.4f), m.Ceramic, false), 0f, 8f, 0f);
            Rot(B.Box(loft, "Peluche", new Vector3(-1.2f, top + 0.12f, -0.6f), new Vector3(0.2f, 0.24f, 0.16f), m.ClothB, false), 0f, 30f, 0f);
            // Échelle inclinée : en haut au bord du plancher, en bas 0,4 m plus à l'est
            var ladder = B.Child(loft, "Echelle", new Vector3(xb + 0.2f, 0f, -0.55f));
            foreach (float z in new[] { -0.3f, 0.3f })
            {
                var rail = B.Box(ladder, "Montant", new Vector3(0f, top / 2f + 0.1f, z), new Vector3(0.05f, top + 0.3f, 0.05f), m.Wood, true);
                Rot(rail, 0f, 0f, 14f);
            }
            for (int i = 0; i < 5; i++)
            {
                float y = 0.3f + i * 0.3f;
                // Sur l'axe des montants (inclinés de 14° autour de leur milieu)
                P(ladder, "Barreau", PrimitiveType.Cylinder, new Vector3((top / 2f + 0.1f - y) * Mathf.Tan(14f * Mathf.Deg2Rad), y, 0f), new Vector3(0.035f, 0.3f, 0.035f), new Vector3(90f, 0f, 0f), m.Wood);
            }

            // Sous la mezzanine : canapé dos au mur ouest, plaid et manuel de soins
            // Canapé-lit comme sur la référence : assise profonde (1,9 m, du mur jusque sous le bord de la mezzanine),
            // dossier incliné contre le mur ouest. Repère : x le long du mur, z vers la pièce.
            var sofa = B.Child(corner, "Canape", new Vector3(-2.45f, 0f, -1.5f));
            sofa.localRotation = Quaternion.Euler(0f, 90f, 0f);
            B.Box(sofa, "Assise", new Vector3(0f, 0.24f, 0.55f), new Vector3(1.5f, 0.36f, 1.9f), m.Sofa, true);
            foreach (var (x, z) in new[] { (-0.68f, -0.32f), (0.68f, -0.32f), (-0.68f, 1.42f), (0.68f, 1.42f) })
                B.Box(sofa, "Pied", new Vector3(x, 0.03f, z), new Vector3(0.06f, 0.06f, 0.06f), m.Dark, false);
            Rot(B.Box(sofa, "Dossier", new Vector3(0f, 0.68f, -0.3f), new Vector3(1.5f, 0.6f, 0.18f), m.Sofa, true), -14f, 0f, 0f);
            Rot(B.Box(sofa, "Coussin_1", new Vector3(-0.38f, 0.56f, -0.1f), new Vector3(0.5f, 0.38f, 0.14f), m.ClothB, false), -20f, 6f, 0f);
            Rot(B.Box(sofa, "Coussin_2", new Vector3(0.4f, 0.56f, -0.1f), new Vector3(0.5f, 0.38f, 0.14f), m.ClothA, false), -18f, -8f, 0f);
            Rot(B.Box(sofa, "Plaid", new Vector3(0.25f, 0.45f, 0.9f), new Vector3(1f, 0.06f, 0.9f), m.Blanket, false), 0f, 12f, 3f);
            Rot(B.Box(sofa, "Manuel_Soins", new Vector3(-0.4f, 0.44f, 0.6f), new Vector3(0.3f, 0.03f, 0.22f), m.Book, false), 0f, -25f, 0f);
            // Guirlande lumineuse sous le plancher de la mezzanine
            var fairy = B.Child(corner, "Guirlande", new Vector3(-1.65f, top - 0.1f, -1.6f));
            for (int i = 0; i < 9; i++)
                P(fairy, "Ampoule", PrimitiveType.Sphere, new Vector3(-1.1f + i * 0.27f, -0.04f * Mathf.Sin(i * 1.3f), 1.3f), Vector3.one * 0.03f, Vector3.zero, m.WindowWarm);
            var fl = B.Child(fairy, "Lueur", new Vector3(0f, -0.2f, 0.8f)).gameObject.AddComponent<Light>();
            fl.type = LightType.Point; fl.color = new Color(1f, 0.7f, 0.4f); fl.intensity = 0.7f; fl.range = 2.5f; fl.shadows = LightShadows.None;
            return loft;
        }

        /// <summary>Bureau au sud de la mezzanine, face à la fenêtre.</summary>
        private static void BuildDesk(Transform desk, Mt m)
        {
            var d = B.Child(desk, "Table", new Vector3(-1.75f, 0f, -3.65f));
            d.localRotation = Quaternion.Euler(0f, 180f, 0f); // on s'assoit côté fenêtre, face à la pièce
            B.Box(d, "Plateau", new Vector3(0f, 0.74f, 0f), new Vector3(2.3f, 0.04f, 0.7f), m.Wood, true);
            foreach (var c in new[] { new Vector2(-1.1f, -0.3f), new Vector2(1.1f, -0.3f), new Vector2(-1.1f, 0.3f), new Vector2(1.1f, 0.3f) })
                P(d, "Pied", PrimitiveType.Cylinder, new Vector3(c.x, 0.36f, c.y), new Vector3(0.04f, 0.36f, 0.04f), Vector3.zero, m.Chrome);
            // Ordinateur portable ouvert (écran qui éclaire un peu), lampe, livres, mug
            var laptop = B.Child(d, "Portable", new Vector3(0.2f, 0.76f, 0f));
            B.Box(laptop, "Clavier", new Vector3(0f, 0.01f, 0.05f), new Vector3(0.34f, 0.02f, 0.24f), m.TV, false);
            // Écran : coque sombre au dos, dalle lumineuse seulement côté clavier
            var lid = B.Child(laptop, "Ecran", new Vector3(0f, 0.12f, -0.09f));
            lid.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            B.Box(lid, "Coque", Vector3.zero, new Vector3(0.34f, 0.23f, 0.01f), m.TV, false);
            B.Box(lid, "Dalle", new Vector3(0f, 0f, 0.0058f), new Vector3(0.32f, 0.21f, 0.0015f), m.TVGlow, false);
            var glow = B.Child(laptop, "Lueur", new Vector3(0f, 0.2f, 0.25f)).gameObject.AddComponent<Light>();
            glow.type = LightType.Point; glow.color = new Color(0.45f, 0.6f, 1f); glow.intensity = 0.5f; glow.range = 1.6f; glow.shadows = LightShadows.None;
            var lamp = B.Child(d, "Lampe", new Vector3(-0.85f, 0.76f, -0.15f));
            P(lamp, "Pied", PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.02f, 0.2f, 0.02f), Vector3.zero, m.Dark);
            P(lamp, "Abat-jour", PrimitiveType.Cylinder, new Vector3(0f, 0.42f, 0f), new Vector3(0.2f, 0.07f, 0.2f), Vector3.zero, m.Blanket);
            WarmLight(lamp, new Vector3(0f, 0.36f, 0f), 1.2f, 3f);
            for (int i = 0; i < 3; i++)
                Rot(B.Box(d, "Livre", new Vector3(0.75f, 0.78f + i * 0.035f, 0.1f), new Vector3(0.24f, 0.034f, 0.18f), i == 1 ? m.Book : m.ClothA, false), 0f, i * 9f, 0f);
            P(d, "Mug", PrimitiveType.Cylinder, new Vector3(-0.35f, 0.81f, 0.15f), new Vector3(0.08f, 0.05f, 0.08f), Vector3.zero, m.Ceramic);
            Rot(B.Box(d, "Post_It", new Vector3(-0.2f, 0.762f, -0.25f), new Vector3(0.07f, 0.002f, 0.07f), m.Blanket, false), 0f, 20f, 0f);
            Chair(d, new Vector3(0.1f, 0f, 0.75f), 0f, m);
        }

        /// <summary>Coin cuisine : plan en L (mur nord et mur est), frigo, plaques, évier, suspension.</summary>
        private static void BuildKitchen(Transform k, Mt m, A a, Random rng)
        {
            CabinetRun(k, "Placards_Bas_Nord", "le placard", new Vector3(4.7f, 0f, 4.9f), 0f, 4, 0.64f, 0f, 0.9f, 0.7f, 1, m.Cabinet, m.Cabinet, m, a, true,
                (f, c, w, d) =>
                {
                    if (c.y < 0.2f) P(f, "Casserole", PrimitiveType.Cylinder, c + new Vector3(-0.08f, 0.06f, 0f), new Vector3(0.22f, 0.06f, 0.22f), Vector3.zero, m.Chrome);
                    else B.Box(f, "Paquet", c + new Vector3(0.1f, 0.1f, 0.05f), new Vector3(0.12f, 0.2f, 0.08f), rng.Next(2) == 0 ? m.Cardboard : m.ClothB, false);
                });
            B.Box(k, "Plan_Nord", new Vector3(4.7f, 0.92f, 4.88f), new Vector3(2.56f, 0.04f, 0.74f), m.Counter, true);
            CabinetRun(k, "Placards_Bas_Est", "le placard", new Vector3(5.73f, 0f, 3.27f), 90f, 4, 0.64f, 0f, 0.9f, 0.7f, 1, m.Cabinet, m.Cabinet, m, a, true,
                (f, c, w, d) => { if (c.y > 0.2f) B.Box(f, "Paquet", c + new Vector3(-0.1f, 0.12f, 0f), new Vector3(0.14f, 0.24f, 0.07f), m.Cardboard, false); });
            B.Box(k, "Plan_Est", new Vector3(5.71f, 0.92f, 3.27f), new Vector3(0.74f, 0.04f, 2.56f), m.Counter, true);
            CabinetRun(k, "Placards_Hauts", "le placard", new Vector3(4.7f, 0f, 5.075f), 0f, 4, 0.64f, 1.5f, 0.7f, 0.35f, 1, m.Cabinet, m.Cabinet, m, a, false,
                (f, c, w, d) =>
                {
                    if (c.y < 1.6f) for (int i = 0; i < 4; i++) P(f, "Assiette", PrimitiveType.Cylinder, c + new Vector3(-0.1f, 0.006f + i * 0.014f, 0f), new Vector3(0.22f, 0.006f, 0.22f), Vector3.zero, m.Ceramic);
                    else B.Box(f, "Cereales", c + new Vector3(-0.08f, 0.13f, 0.02f), new Vector3(0.2f, 0.26f, 0.07f), m.Cardboard, false);
                });
            Fridge(k, "Frigo", new Vector3(5.73f, 0f, 1.55f), 90f, 0.7f, 1.8f, 0.7f, m, a, 31);
            var hum = B.Child(k, "Ronron_Frigo", new Vector3(5.7f, 1f, 1.55f)).gameObject.AddComponent<AudioSource>();
            hum.clip = a.Fridge; hum.loop = true; hum.playOnAwake = true; hum.volume = 0.12f;
            hum.spatialBlend = 1f; hum.minDistance = 1f; hum.maxDistance = 9f;

            // Évier plein de vaisselle, plaques de cuisson, bouilloire
            B.Box(k, "Evier", new Vector3(4.1f, 0.946f, 4.85f), new Vector3(0.55f, 0.012f, 0.45f), m.Chrome, false);
            // Pile de vaisselle sale : assiettes de travers, bols, poêle, verres
            var dishes = B.Child(k, "Pile_Vaisselle", new Vector3(4.1f, 0.952f, 4.85f));
            for (int i = 0; i < 9; i++)
                P(dishes, "Assiette", PrimitiveType.Cylinder, new Vector3(-0.03f + (float)rng.NextDouble() * 0.05f, 0.006f + i * 0.017f, -0.02f + (float)rng.NextDouble() * 0.04f),
                    new Vector3(0.24f, 0.007f, 0.24f), new Vector3((float)rng.NextDouble() * 6f - 3f, 0f, (float)rng.NextDouble() * 6f - 3f), m.Ceramic);
            P(dishes, "Bol", PrimitiveType.Sphere, new Vector3(0.02f, 0.19f, 0.01f), new Vector3(0.15f, 0.07f, 0.15f), new Vector3(8f, 0f, 0f), m.Ceramic);
            P(dishes, "Bol_2", PrimitiveType.Sphere, new Vector3(-0.01f, 0.235f, -0.01f), new Vector3(0.13f, 0.06f, 0.13f), new Vector3(-6f, 0f, 5f), m.ClothB);
            P(dishes, "Poele", PrimitiveType.Cylinder, new Vector3(0.17f, 0.04f, -0.08f), new Vector3(0.26f, 0.02f, 0.26f), new Vector3(0f, 0f, 18f), m.Dark);
            Rot(B.Box(dishes, "Poele_Manche", new Vector3(0.36f, 0.1f, -0.08f), new Vector3(0.2f, 0.02f, 0.03f), m.Dark, false), 0f, 0f, 18f);
            for (int i = 0; i < 3; i++)
                P(dishes, "Verre", PrimitiveType.Cylinder, new Vector3(-0.2f + i * 0.07f, 0.06f, 0.12f), new Vector3(0.065f, 0.06f, 0.065f), Vector3.zero, m.Glass);
            Rot(B.Box(dishes, "Couverts", new Vector3(-0.15f, 0.02f, -0.12f), new Vector3(0.18f, 0.01f, 0.03f), m.Chrome, false), 0f, 30f, 0f);
            B.Box(k, "Plaques", new Vector3(5.71f, 0.946f, 2.6f), new Vector3(0.55f, 0.012f, 0.6f), m.TV, false);
            foreach (var (x, z) in new[] { (-0.13f, -0.15f), (0.13f, -0.15f), (-0.13f, 0.15f), (0.13f, 0.15f) })
                P(k, "Foyer", PrimitiveType.Cylinder, new Vector3(5.71f + x, 0.953f, 2.6f + z), new Vector3(0.18f, 0.002f, 0.18f), Vector3.zero, m.Dark);
            P(k, "Bouilloire", PrimitiveType.Cylinder, new Vector3(5.6f, 1.06f, 3.6f), new Vector3(0.16f, 0.11f, 0.16f), Vector3.zero, m.Chrome);
            for (int i = 0; i < 3; i++)
                P(k, "Tasse", PrimitiveType.Cylinder, new Vector3(5.2f + i * 0.18f, 0.99f, 4.75f), new Vector3(0.08f, 0.05f, 0.08f), Vector3.zero, m.Ceramic);
            var pendant = B.Child(k, "Suspension", new Vector3(4.6f, AptH - 0.45f, 2.6f));
            P(pendant, "Abat-jour", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.35f, 0.1f, 0.35f), Vector3.zero, m.Dark);
            P(pendant, "Fil", PrimitiveType.Cylinder, new Vector3(0f, 0.25f, 0f), new Vector3(0.01f, 0.2f, 0.01f), Vector3.zero, m.Dark);
            WarmLight(pendant, new Vector3(0f, -0.15f, 0f), 2f, 5.5f);
        }

        // ------------------------------------------------------------------ Petits éléments

        private static void Chair(Transform parent, Vector3 pos, float yaw, Mt m)
        {
            var c = B.Child(parent, "Chaise", pos);
            c.localRotation = Quaternion.Euler(0f, yaw, 0f);
            B.Box(c, "Assise", new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.04f, 0.42f), m.Wood, true);
            B.Box(c, "Dossier", new Vector3(0f, 0.72f, 0.19f), new Vector3(0.42f, 0.5f, 0.03f), m.Wood, true);
            foreach (var p in new[] { new Vector2(-0.18f, -0.18f), new Vector2(0.18f, -0.18f), new Vector2(-0.18f, 0.18f), new Vector2(0.18f, 0.18f) })
                B.Box(c, "Pied", new Vector3(p.x, 0.22f, p.y), new Vector3(0.03f, 0.44f, 0.03f), m.Wood, false);
        }

        /// <summary>Plaque murale (face vers -Z du repère <paramref name="rot"/>).</summary>
        private static void Plate(Transform parent, string name, Vector3 pos, Quaternion rot, string text, Mt m, AptMats am)
        {
            var plate = B.Child(parent, name, pos);
            plate.localRotation = rot;
            B.Box(plate, "Support", new Vector3(0f, 0f, 0.004f), new Vector3(0.18f, 0.1f, 0.008f), am.Plaque, false);
            Text3D(plate, "Texte", new Vector3(0f, 0f, -0.002f), Quaternion.identity, text, text.Length > 3 ? 0.16f : 0.5f, B.Hex("1A1608"), new Vector2(0.17f, 0.09f));
        }

        private static void HideDoorWindow(GameObject door)
        {
            // Portes d'appartement pleines : pas de hublot comme à la clinique
            foreach (var r in door.GetComponentsInChildren<Renderer>(true))
                if (r.name == "Window") r.enabled = false;
        }

        private static void LockAtStart(GameObject door)
        {
            SetB(door.GetComponent<Door>(), "startOpen", false);
            var ev = Ev<DoorEvent>(door.transform, "Verrou", 0f, 0f);
            B.Set(ev, "door", door.GetComponent<Door>());
            SetI(ev, "action", (int)DoorEvent.Action.Lock);
            SetB(ev, "playOnStart", true);
        }

        /// <summary>Mur le long de X, percé de portes (1,14 × 2,2 m) centrées sur <paramref name="doors"/>.</summary>
        private static void WallRunX(Transform p, string name, float xa, float xb, float z, float y0, float h, float thick, Material mat, bool solid, params float[] doors)
        {
            float x = xa;
            foreach (float d in doors)
            {
                Seg(p, name, new Vector3((x + d - DoorHalf) / 2f, y0 + h / 2f, z), new Vector3(d - DoorHalf - x, h, thick), mat, solid);
                Seg(p, name + "_Linteau", new Vector3(d, y0 + (2.2f + h) / 2f, z), new Vector3(DoorHalf * 2f, h - 2.2f, thick), mat, solid);
                x = d + DoorHalf;
            }
            Seg(p, name, new Vector3((x + xb) / 2f, y0 + h / 2f, z), new Vector3(xb - x, h, thick), mat, solid);
        }

        /// <summary>Mur le long de Z, percé de portes centrées sur <paramref name="doors"/>.</summary>
        private static void WallRunZ(Transform p, string name, float za, float zb, float x, float y0, float h, float thick, Material mat, bool solid, params float[] doors)
        {
            float z = za;
            foreach (float d in doors)
            {
                Seg(p, name, new Vector3(x, y0 + h / 2f, (z + d - DoorHalf) / 2f), new Vector3(thick, h, d - DoorHalf - z), mat, solid);
                Seg(p, name + "_Linteau", new Vector3(x, y0 + (2.2f + h) / 2f, d), new Vector3(thick, h - 2.2f, DoorHalf * 2f), mat, solid);
                z = d + DoorHalf;
            }
            Seg(p, name, new Vector3(x, y0 + h / 2f, (z + zb) / 2f), new Vector3(thick, h, zb - z), mat, solid);
        }

        private static void Seg(Transform p, string name, Vector3 pos, Vector3 size, Material mat, bool solid)
        {
            if (size.x < 0.005f || size.y < 0.005f || size.z < 0.005f) return;
            var go = B.Box(p, name, pos, size, mat, solid);
            if (!solid) go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
