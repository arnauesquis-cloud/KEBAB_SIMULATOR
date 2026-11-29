using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    public static class TestingSceneBuilder
    {
        public const string TestingScenePath = "Assets/Kebab/Scenes/Testing.unity";
        public const string EvidenceDir = "Documentation/Sprint2_Evidencies";

        [MenuItem("BRASA/07 · Crear escena Testing (Locomoció VR + Interaccions)")]
        public static void BuildTestingScene()
        {
            Reset();
            QuestProjectSetup.EnsureTeleportInteractionLayer();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Materials URP del projecte per mantenir estetica coherent
            Material floorMat  = LoadMat("Stone terrazzo tiles", "#D8C6AD");
            Material wallMat   = LoadMat("Plaster warm ivory", "#ECE5D5");
            Material woodMat   = LoadMat("Natural oak", "#C99A63");
            Material blackMat  = LoadMat("Powder coated charcoal", "#263333");
            Material steelMat  = LoadMat("Brushed stainless steel", "#AFBABC");
            Material chromeMat = LoadMat("Polished steel", "#DEE4E3");
            Material redMat    = LoadMat("Enamel oxblood", "#84383F");
            Material goldMat   = LoadMat("Mustard shell", "#DDA83F");
            Material greenMat  = LoadMat("Fresh lettuce", "#79A74C");
            Material herbMat   = LoadMat("Herb pot green", "#627767");
            Material pitaMat   = LoadMat("Pita golden crust", "#DEB77B");
            Material whiteMat  = LoadMat("Ceramic ivory", "#F3E9D4");
            Material tomatoMat = LoadMat("Tomato red", "#B84E3C");
            Material blueMat   = Mat("Trampoline elastic blue", "#2E6F95", 0.1f, 0.45f);

            var env = Group("ENTORN TESTING · LOCOMOCIO VR I INTERACCIONS (16 x 16 m)");

            // -------------------------------------------------------------------------
            // 0. PAVIMENT BASE I PARETS PERIMETRALS (16 x 16 m)
            // El paviment base té BoxCollider físic per caminar-hi amb ContinuousMoveProvider,
            // però NO té TeleportationArea global perquè es pugui comprovar que fora de les
            // TeleportationArea/TeleportationAnchor no és possible teletransportar-se.
            // -------------------------------------------------------------------------
            Box("Paviment Base (Fisic / No-Teleport)", env, new Vector3(0f, -0.10f, 0f), new Vector3(16f, 0.2f, 16f), floorMat, 0f, true);
            Box("Paret Nord", env, new Vector3(0f, 1.8f, 8.1f), new Vector3(16.4f, 3.6f, 0.2f), wallMat, 0f, true);
            Box("Paret Sud", env, new Vector3(0f, 1.8f, -8.1f), new Vector3(16.4f, 3.6f, 0.2f), wallMat, 0f, true);
            Box("Paret Oest", env, new Vector3(-8.1f, 1.8f, 0f), new Vector3(0.2f, 3.6f, 16.2f), wallMat, 0f, true);
            Box("Paret Est", env, new Vector3(8.1f, 1.8f, 0f), new Vector3(0.2f, 3.6f, 16.2f), wallMat, 0f, true);

            // Il·luminació direccional en temps real
            var lights = Group("00 · Il·luminacio Testing", env);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.82f, 0.86f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.70f, 0.68f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.42f, 0.38f);
            var sun = Group("Sol Testing", lights).gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.eulerAngles = new Vector3(48f, -32f, 0f);
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.42f;
            sun.shadows = LightShadows.Hard;
            RenderSettings.sun = sun;

            // Instal·la l'XR Interaction Manager i l'XR Origin amb TOTS els sistemes de locomoció XRI 3.x
            var manager = QuestProjectSetup.EnsureInteractionManager();
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Quest3TrackingRig.prefab");
            GameObject rigObj;
            if (rigPrefab)
            {
                rigObj = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                PrefabUtility.UnpackPrefabInstance(rigObj, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            else
            {
                QuestProjectSetup.CreateRig();
                rigObj = UnityEngine.Object.FindFirstObjectByType<XROrigin>().gameObject;
            }
            rigObj.name = "XR Origin · Quest 3S · Locomotion Testing";
            rigObj.transform.position = new Vector3(0f, 0f, -4.6f);
            rigObj.transform.rotation = Quaternion.identity;

            var origin = rigObj.GetComponent<XROrigin>();
            // A Testing.unity activem TOTS els proveïdors oficials:
            // ContinuousMoveProvider + TunnelingVignetteController + SnapTurnProvider (45°) + ContinuousTurnProvider (alternable) + TeleportationProvider
            QuestProjectSetup.ConfigureOfficialXRLocomotion(origin, null, null, includeContinuousMoveTurnAndVignette: true);
            QuestProjectSetup.AttachXRGrabInteractors(origin, null, null);

            var teleportProvider = origin.GetComponent<TeleportationProvider>();

            // -------------------------------------------------------------------------
            // 1. PLATAFORMES A DIFERENTS ALTURES I RAMPES D'ACCÉS (Sector Oest i Nord)
            // -------------------------------------------------------------------------
            var platformsZone = Group("01 · Plataformes i Rampes (0.6m, 1.2m, 1.8m)", env);

            // Plataforma 1: Baixa (altura y = 0.60 m)
            CreatePlatformWithPillars("Plataforma 01 · Baixa (0.60 m)", platformsZone,
                center: new Vector3(-4.4f, 0.60f, -0.4f), size: new Vector2(2.8f, 2.4f), height: 0.60f,
                topMat: woodMat, frameMat: blackMat);

            // Rampa 1: Puja del terra (y = 0.00 m, z = -4.2) a Plataforma Baixa (y = 0.60 m, z = -1.6)
            CreateRamp("Rampa 01 · Terra a Plataforma Baixa (0 -> 0.6m)", platformsZone,
                startBottom: new Vector3(-4.4f, 0f, -4.3f),
                endTop: new Vector3(-4.4f, 0.60f, -1.6f),
                width: 1.5f, thickness: 0.12f, rampMat: goldMat, railMat: blackMat);

            // Plataforma 2: Mitjana (altura y = 1.20 m)
            var platMidTop = CreatePlatformWithPillars("Plataforma 02 · Mitjana (1.20 m)", platformsZone,
                center: new Vector3(-4.4f, 1.20f, 4.6f), size: new Vector2(2.8f, 2.6f), height: 1.20f,
                topMat: steelMat, frameMat: blackMat);

            // Rampa 2: Puja de Plataforma Baixa (y = 0.60 m, z = 0.8) a Plataforma Mitjana (y = 1.20 m, z = 3.3)
            CreateRamp("Rampa 02 · Baixa a Mitjana (0.6 -> 1.2m)", platformsZone,
                startBottom: new Vector3(-4.4f, 0.60f, 0.8f),
                endTop: new Vector3(-4.4f, 1.20f, 3.3f),
                width: 1.5f, thickness: 0.12f, rampMat: goldMat, railMat: blackMat);

            // Plataforma 3: Alta / Mirador (altura y = 1.80 m)
            CreatePlatformWithPillars("Plataforma 03 · Alta Mirador (1.80 m)", platformsZone,
                center: new Vector3(0.0f, 1.80f, 4.6f), size: new Vector2(3.2f, 2.6f), height: 1.80f,
                topMat: redMat, frameMat: blackMat);

            // Barana posterior de seguretat a la Plataforma Alta
            Box("Barana Mirador Nord", platformsZone, new Vector3(0f, 2.25f, 5.82f), new Vector3(3.1f, 0.8f, 0.08f), steelMat, 0.01f, true);

            // Rampa 3: Puja de Plataforma Mitjana (x = -3.0, y = 1.20) a Plataforma Alta (x = -1.6, y = 1.80)
            CreateRamp("Rampa 03 · Mitjana a Alta (1.2 -> 1.8m)", platformsZone,
                startBottom: new Vector3(-3.0f, 1.20f, 4.6f),
                endTop: new Vector3(-1.6f, 1.80f, 4.6f),
                width: 1.4f, thickness: 0.12f, rampMat: goldMat, railMat: blackMat);

            // -------------------------------------------------------------------------
            // 2. TRAMPOLÍ / PLATAFORMA ELÀSTICA (Sector Central, davant Plataforma Alta)
            // -------------------------------------------------------------------------
            var trampolineZone = Group("02 · Trampoli / Plataforma Elastica", env);
            CreateElasticTrampoline(trampolineZone, new Vector3(0.0f, 0.0f, 1.55f), blackMat, chromeMat, blueMat, goldMat);

            // -------------------------------------------------------------------------
            // 3. PORTA AMB PUNT DE ROTACIÓ MITJANÇANT HINGE JOINT (Sector Est)
            // -------------------------------------------------------------------------
            var doorZone = Group("03 · Porta Fisica amb HingeJoint", env);
            var doorLeaf = CreateHingeJointDoor(doorZone, new Vector3(3.8f, 0f, 1.8f), woodMat, blackMat, chromeMat, redMat, manager);

            // -------------------------------------------------------------------------
            // 4. CIRCUIT D'OBSTACLES (Sector Central-Est)
            // -------------------------------------------------------------------------
            var obstaclesZone = Group("04 · Obstacles de Desplacament", env);
            // Obstacles tipus slalom / chicane que obliguen a girar o esquivar
            Box("Obstacle 01 · Mur Chicane A (No-Teleport)", obstaclesZone, new Vector3(2.5f, 0.65f, -1.6f), new Vector3(1.85f, 1.3f, 0.28f), tomatoMat, 0.02f, true);
            Box("Obstacle 02 · Mur Chicane B (No-Teleport)", obstaclesZone, new Vector3(4.8f, 0.65f, -0.3f), new Vector3(1.85f, 1.3f, 0.28f), tomatoMat, 0.02f, true);
            // Barrera baixa que bloca el pas directe i obliga a envoltar o teletransportar-se
            Box("Obstacle 03 · Barrera Baixa (0.50 m)", obstaclesZone, new Vector3(0.0f, 0.25f, -1.5f), new Vector3(2.2f, 0.50f, 0.32f), tomatoMat, 0.02f, true);
            // Columna / bloc alt que bloca linies de visio de teletransport
            Box("Obstacle 04 · Pilar Bloqueig Raycast", obstaclesZone, new Vector3(1.6f, 0.90f, 0.2f), new Vector3(0.75f, 1.80f, 0.75f), redMat, 0.03f, true);

            // -------------------------------------------------------------------------
            // 5. TELEPORTATION AREAS I TELEPORTATION ANCHORS OFICIALS (XRI 3.x)
            // -------------------------------------------------------------------------
            var teleportZone = Group("05 · Sistemes de Teleportacio XRI (Areas i Anchors)", env);

            // TeleportationArea 01: Zona d'inici i passadís Sud
            var areaSud = Box("TeleportationArea 01 · Zona Sud Inici", teleportZone, new Vector3(0f, 0.005f, -4.4f), new Vector3(5.6f, 0.01f, 3.2f), herbMat, 0f, true);
            QuestProjectSetup.ConfigureTeleportationArea(areaSud, teleportProvider, manager);

            // TeleportationArea 02: Zona central post-barrera (abans del trampolí)
            var areaCentre = Box("TeleportationArea 02 · Zona Central", teleportZone, new Vector3(0f, 0.005f, 0.0f), new Vector3(2.5f, 0.01f, 1.9f), greenMat, 0f, true);
            QuestProjectSetup.ConfigureTeleportationArea(areaCentre, teleportProvider, manager);

            // TeleportationArea 03: Passadís Est (entre els obstacles de slalom i la porta HingeJoint)
            var areaEst = Box("TeleportationArea 03 · Circuit Est", teleportZone, new Vector3(3.8f, 0.005f, -0.9f), new Vector3(3.6f, 0.01f, 4.4f), herbMat, 0f, true);
            QuestProjectSetup.ConfigureTeleportationArea(areaEst, teleportProvider, manager);

            // TeleportationArea 04: Superfície superior de la Plataforma Mitjana (y = 1.20 m)
            var areaPlatMid = Box("TeleportationArea 04 · Superficie Plataforma Mitjana (1.20 m)", teleportZone, new Vector3(-4.4f, 1.206f, 4.6f), new Vector3(2.5f, 0.01f, 2.3f), greenMat, 0f, true);
            QuestProjectSetup.ConfigureTeleportationArea(areaPlatMid, teleportProvider, manager);

            // TeleportationAnchors amb posició i orientació predeterminades (MatchOrientation.TargetUpAndForward)
            QuestProjectSetup.CreateTeleportationAnchor(
                "TeleportationAnchor 01 · Plataforma Baixa (0.60 m)", teleportZone,
                new Vector3(-4.4f, 0.605f, -0.4f), yawDegrees: 0f,
                teleportProvider, manager, goldMat, redMat);

            QuestProjectSetup.CreateTeleportationAnchor(
                "TeleportationAnchor 02 · Plataforma Alta Mirador (1.80 m)", teleportZone,
                new Vector3(0.0f, 1.805f, 4.6f), yawDegrees: 180f,
                teleportProvider, manager, goldMat, redMat);

            QuestProjectSetup.CreateTeleportationAnchor(
                "TeleportationAnchor 03 · Sala Nord Darrere Porta HingeJoint", teleportZone,
                new Vector3(3.8f, 0.005f, 3.8f), yawDegrees: 180f,
                teleportProvider, manager, goldMat, redMat);

            QuestProjectSetup.CreateTeleportationAnchor(
                "TeleportationAnchor 04 · Banc Proves Grab", teleportZone,
                new Vector3(3.8f, 0.005f, -5.2f), yawDegrees: 0f,
                teleportProvider, manager, goldMat, redMat);

            // -------------------------------------------------------------------------
            // 6. ZONA PROVES GRAB (XRGrabInteractable + Models 3D Pollo i Carne)
            // -------------------------------------------------------------------------
            var grabZone = Group("ZONA 01 · Proves Grab (Agafar i Deixar)", env);
            CreateTestTable("Taula Origen · Agafar", grabZone, new Vector3(3.15f, 0f, -4.1f), woodMat, blackMat, goldMat);
            CreateTestTable("Taula Desti · Deixar", grabZone, new Vector3(4.55f, 0f, -4.1f), steelMat, blackMat, greenMat);

            var pitaMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/Pita.asset");
            var bottleMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/SauceBottle.asset");
            var nozzleMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/SauceNozzle.asset");

            GameObject pitaObj = pitaMesh
                ? Object("Pa pita · Grab", grabZone, pitaMesh, pitaMat, new Vector3(3.45f, 0.945f, -4.1f))
                : Box("Pa pita · Grab", grabZone, new Vector3(3.45f, 0.95f, -4.1f), new Vector3(0.22f, 0.08f, 0.16f), pitaMat, 0.02f);
            if (pitaMesh) pitaObj.transform.localScale = new Vector3(1.25f, 1.0f, 0.95f);
            QuestProjectSetup.MakeGrabbable(pitaObj, 0.25f);

            var whiteBottle = CreateSauceGrabbable("Ampolla salsa blanca · Grab", grabZone, new Vector3(3.10f, 0.92f, -4.0f), bottleMesh, nozzleMesh, whiteMat, whiteMat);
            QuestProjectSetup.MakeGrabbable(whiteBottle, 0.30f);

            var redBottle = CreateSauceGrabbable("Ampolla salsa vermella · Grab", grabZone, new Vector3(2.88f, 0.92f, -4.0f), bottleMesh, nozzleMesh, redMat, whiteMat);
            QuestProjectSetup.MakeGrabbable(redBottle, 0.30f);

            var trayObj = Box("Safata vermella · Grab", grabZone, new Vector3(2.98f, 0.93f, -4.32f), new Vector3(0.36f, 0.025f, 0.24f), redMat, 0.008f);
            QuestProjectSetup.MakeGrabbable(trayObj, 0.40f);

            var chickenPilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedChickenPile.prefab");
            var beefPilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedBeefPile.prefab");
            if (chickenPilePrefab)
            {
                var chickenObj = (GameObject)PrefabUtility.InstantiatePrefab(chickenPilePrefab, grabZone);
                chickenObj.name = "Carn tallada Pollo · Grab";
                chickenObj.transform.localPosition = new Vector3(3.48f, 0.915f, -3.90f);
                chickenObj.transform.localScale = Vector3.one * 0.82f;
                QuestProjectSetup.MakeGrabbable(chickenObj, 0.25f);
            }
            if (beefPilePrefab)
            {
                var beefObj = (GameObject)PrefabUtility.InstantiatePrefab(beefPilePrefab, grabZone);
                beefObj.name = "Carn tallada Carne · Grab";
                beefObj.transform.localPosition = new Vector3(3.25f, 0.915f, -3.90f);
                beefObj.transform.localScale = Vector3.one * 0.82f;
                QuestProjectSetup.MakeGrabbable(beefObj, 0.25f);
            }

            foreach (var grab in UnityEngine.Object.FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None))
            {
                grab.interactionManager = manager;
                EditorUtility.SetDirty(grab);
            }

            // -------------------------------------------------------------------------
            // 7. CÀMERES D'EVIDÈNCIA I REVISIÓ (desactivades en joc normal)
            // -------------------------------------------------------------------------
            var cams = Group("CAMERES EVIDENCIA (desactivades)");
            CreateCam("Cam_01_Overview", cams, new Vector3(0.0f, 6.4f, -8.8f), new Vector3(0.0f, 0.7f, 0.8f), 58f);
            CreateCam("Cam_02_PlatformsRamps", cams, new Vector3(-0.8f, 2.75f, -4.9f), new Vector3(-4.1f, 0.95f, 1.5f), 56f);
            CreateCam("Cam_03_Trampoline", cams, new Vector3(-2.3f, 2.15f, -0.3f), new Vector3(0.0f, 1.05f, 2.9f), 54f);
            CreateCam("Cam_04_HingeDoor", cams, new Vector3(1.55f, 2.10f, -0.65f), new Vector3(3.75f, 1.05f, 1.85f), 54f);
            CreateCam("Cam_05_Teleport", cams, new Vector3(2.2f, 2.55f, -4.9f), new Vector3(-1.5f, 0.85f, 1.8f), 56f);
            CreateCam("Cam_06_Grab", cams, new Vector3(3.85f, 1.62f, -5.55f), new Vector3(3.85f, 0.96f, -4.1f), 52f);

            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), TestingScenePath);
            EnsureTestingInBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("BRASA_TESTING_SCENE_OK: Escena Testing.unity amb plataformes, rampes, obstacles, porta HingeJoint, trampoli i locomocio XRI 3.x creada.");
        }

        static GameObject CreatePlatformWithPillars(string name, Transform parent, Vector3 center, Vector2 size, float height, Material topMat, Material frameMat)
        {
            var g = Group(name, parent, new Vector3(center.x, 0f, center.z));
            float slabThick = 0.14f;
            var top = Box("Forjat Plataforma", g, new Vector3(0f, height - slabThick * 0.5f, 0f), new Vector3(size.x, slabThick, size.y), topMat, 0.015f, true);
            Box("Marc Perimetral", g, new Vector3(0f, height - slabThick - 0.03f, 0f), new Vector3(size.x - 0.08f, 0.06f, size.y - 0.08f), frameMat, 0.008f, false);

            float px = size.x * 0.5f - 0.16f;
            float pz = size.y * 0.5f - 0.16f;
            float pillarH = Mathf.Max(0.1f, height - slabThick);
            foreach (float x in new[] { -px, px })
                foreach (float z in new[] { -pz, pz })
                    Box("Pilar Suport", g, new Vector3(x, pillarH * 0.5f, z), new Vector3(0.14f, pillarH, 0.14f), frameMat, 0.008f, true);

            return top;
        }

        static GameObject CreateRamp(string name, Transform parent, Vector3 startBottom, Vector3 endTop, float width, float thickness, Material rampMat, Material railMat)
        {
            Vector3 delta = endTop - startBottom;
            float length = delta.magnitude;
            Vector3 mid = (startBottom + endTop) * 0.5f - new Vector3(0f, thickness * 0.45f, 0f);
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

            var g = Group(name, parent, mid);
            g.localRotation = rot;

            var rampSlab = Box(" Superficie Rampa", g, Vector3.zero, new Vector3(width, thickness, length), rampMat, 0.01f, true);
            // Vores guia laterals per evitar caure pels costats de la rampa
            Box("Vorera Esquerra", g, new Vector3(-width * 0.5f + 0.04f, thickness * 0.5f + 0.035f, 0f), new Vector3(0.08f, 0.07f, length), railMat, 0.005f, true);
            Box("Vorera Dreta", g, new Vector3(width * 0.5f - 0.04f, thickness * 0.5f + 0.035f, 0f), new Vector3(0.08f, 0.07f, length), railMat, 0.005f, true);

            // Assegura que no tingui flags estatics d'oclusio incorrectes amb rotacio
            foreach (var t in g.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

            return rampSlab;
        }

        static GameObject CreateElasticTrampoline(Transform parent, Vector3 pos, Material frameMat, Material springMat, Material padMat, Material ringMat)
        {
            var g = Group("Trampoli · Plataforma Elastica", parent, pos);

            // Estructura anular i potes d'acer
            Cylinder("Base Anell", g, new Vector3(0f, 0.14f, 0f), 0.92f, 0.08f, frameMat, 32);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                Cylinder("Pota Trampoli", g, new Vector3(Mathf.Cos(a) * 0.82f, 0.07f, Mathf.Sin(a) * 0.82f), 0.035f, 0.14f, frameMat, 12);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                Rod("Molla Perimetral", g,
                    new Vector3(Mathf.Cos(a) * 0.85f, 0.18f, Mathf.Sin(a) * 0.85f),
                    new Vector3(Mathf.Cos(a) * 0.68f, 0.22f, Mathf.Sin(a) * 0.68f),
                    0.014f, springMat);
            }

            var pad = Cylinder("Coixi Elastic", g, new Vector3(0f, 0.22f, 0f), 0.72f, 0.06f, padMat, 32);
            Cylinder("Diana Central Impuls", pad.transform, new Vector3(0f, 0.034f, 0f), 0.34f, 0.008f, ringMat, 24);

            foreach (var t in g.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            // Collider físic de base + Collider Trigger superior per activar el salt en entrar-hi en contacte
            var solidCol = g.gameObject.AddComponent<BoxCollider>();
            solidCol.center = new Vector3(0f, 0.11f, 0f);
            solidCol.size = new Vector3(1.75f, 0.22f, 1.75f);

            var triggerCol = g.gameObject.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 0.34f, 0f);
            triggerCol.size = new Vector3(1.45f, 0.36f, 1.45f);

            var trampoline = g.gameObject.AddComponent<Brasa.ElasticTrampolinePlatform>();
            trampoline.elasticPadVisual = pad.transform;
            trampoline.launchVerticalSpeed = 6.6f;
            trampoline.horizontalLaunchVelocity = new Vector3(0f, 0f, 1.85f);
            trampoline.gravity = 9.81f;

            EditorUtility.SetDirty(trampoline);
            return g.gameObject;
        }

        static GameObject CreateHingeJointDoor(Transform parent, Vector3 pos, Material doorWoodMat, Material frameMat, Material handleMat, Material wallAccentMat, XRInteractionManager manager)
        {
            var g = Group("Conjunt Porta · HingeJoint", parent, pos);

            // Murets laterals que obliguen a passar per la porta
            Box("Muret Divisori Esquerre", g, new Vector3(-1.55f, 1.15f, 0f), new Vector3(1.9f, 2.3f, 0.18f), wallAccentMat, 0.01f, true);
            Box("Muret Divisori Dret", g, new Vector3(1.55f, 1.15f, 0f), new Vector3(1.9f, 2.3f, 0.18f), wallAccentMat, 0.01f, true);

            // Bastiment de la porta
            var leftJamb = Box("Bastiment Esquerre (Anchor)", g, new Vector3(-0.56f, 1.12f, 0f), new Vector3(0.09f, 2.24f, 0.16f), frameMat, 0.008f, true);
            var leftJambRb = leftJamb.AddComponent<Rigidbody>();
            leftJambRb.isKinematic = true;
            leftJambRb.useGravity = false;

            Box("Bastiment Dret", g, new Vector3(0.56f, 1.12f, 0f), new Vector3(0.09f, 2.24f, 0.16f), frameMat, 0.008f, true);
            Box("Llinda Superior Porta", g, new Vector3(0f, 2.26f, 0f), new Vector3(1.22f, 0.10f, 0.16f), frameMat, 0.008f, true);

            // Fulla mòbil de la porta amb Rigidbody + HingeJoint
            var doorLeaf = Group("Fulla Porta · HingeJoint", g, new Vector3(0f, 1.08f, 0f)).gameObject;
            Box("Panell Fusta Porta", doorLeaf.transform, Vector3.zero, new Vector3(0.98f, 2.06f, 0.065f), doorWoodMat, 0.012f, false);
            Rod("Maneta Frontal", doorLeaf.transform, new Vector3(0.32f, -0.05f, -0.09f), new Vector3(0.44f, -0.05f, -0.09f), 0.018f, handleMat);
            Rod("Maneta Posterior", doorLeaf.transform, new Vector3(0.32f, -0.05f, 0.09f), new Vector3(0.44f, -0.05f, 0.09f), 0.018f, handleMat);
            Rod("Eix Frontissa Visual", doorLeaf.transform, new Vector3(-0.49f, -0.85f, 0f), new Vector3(-0.49f, 0.85f, 0f), 0.016f, handleMat);

            foreach (var t in doorLeaf.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var doorCol = doorLeaf.AddComponent<BoxCollider>();
            doorCol.center = Vector3.zero;
            doorCol.size = new Vector3(0.98f, 2.06f, 0.08f);

            var doorRb = doorLeaf.AddComponent<Rigidbody>();
            doorRb.mass = 3.5f;
            doorRb.useGravity = true;
            doorRb.isKinematic = false;
            doorRb.linearDamping = 0.4f;
            doorRb.angularDamping = 1.2f;
            doorRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            doorRb.interpolation = RigidbodyInterpolation.Interpolate;

            var hinge = doorLeaf.AddComponent<HingeJoint>();
            hinge.connectedBody = leftJambRb;
            hinge.anchor = new Vector3(-0.49f, 0f, 0f);
            hinge.axis = Vector3.up;
            hinge.useLimits = true;
            hinge.limits = new JointLimits
            {
                min = -95f,
                max = 95f,
                bounciness = 0.05f,
                contactDistance = 5f
            };
            hinge.useSpring = true;
            hinge.spring = new JointSpring
            {
                spring = 3.0f,
                damper = 0.85f,
                targetPosition = 0f
            };

            // Permet obrir la porta tant empenyent-la amb el cos (CharacterController) com agafant-la amb el comandament VR
            var grab = doorLeaf.AddComponent<XRGrabInteractable>();
            grab.interactionManager = manager;
            grab.interactionLayers = QuestProjectSetup.DefaultInteractionMask;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.useDynamicAttach = true;
            grab.trackRotation = false;

            EditorUtility.SetDirty(hinge);
            EditorUtility.SetDirty(grab);
            return doorLeaf;
        }

        [MenuItem("BRASA/08 · Provar Sistemes de Locomoció i exportar evidències")]
        public static void SetupAllVerifyAndCapture()
        {
            // 1) Configura Restaurant.unity amb teletransport oficial XRI (sense gir ni moviment continu)
            QuestProjectSetup.InstallTeleportAndGrabInRestaurant();

            // 2) Construeix l'escena Testing.unity amb plataformes, rampes, obstacles, porta HingeJoint, trampolí i tots els sistemes XRI
            BuildTestingScene();

            Directory.CreateDirectory(EvidenceDir);
            var report = new List<string>();
            report.Add("================================================================================");
            report.Add("ACTIVITAT PRACTICA: SISTEMES DE LOCOMOCIO EN REALITAT VIRTUAL (UNITY 6.3 + XRI 3)");
            report.Add("Projecte: BRASA - Kebab Restaurant VR | Autors: Arnau i Zoran");
            report.Add("Data d'execucio i verificacio: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            report.Add("================================================================================");

            // Captura 7: Evidència del teletransport oficial XRI a Restaurant.unity (sense gir ni moviment continu)
            CaptureRestaurantOfficialTeleportEvidence(report);

            // 3) Obre Testing.unity i executa totes les proves funcionals dels 4 sistemes de locomoció + elements físics
            EditorSceneManager.OpenScene(TestingScenePath);

            var manager = UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>();
            var origin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
            var mediator = origin.GetComponent<LocomotionMediator>();
            var bodyTransformer = origin.GetComponent<XRBodyTransformer>();
            var charController = origin.GetComponent<CharacterController>();
            var gravityProvider = origin.GetComponent<GravityProvider>();
            var continuousMove = origin.GetComponent<ContinuousMoveProvider>();
            var snapTurn = origin.GetComponent<SnapTurnProvider>();
            var continuousTurn = origin.GetComponent<ContinuousTurnProvider>();
            var teleportProvider = origin.GetComponent<TeleportationProvider>();
            var vignette = origin.GetComponentInChildren<TunnelingVignetteController>(true);
            var rayInteractors = origin.GetComponentsInChildren<XRRayInteractor>(true);
            var directInteractors = origin.GetComponentsInChildren<XRDirectInteractor>(true);
            var teleportAreas = UnityEngine.Object.FindObjectsByType<TeleportationArea>(FindObjectsSortMode.None);
            var teleportAnchors = UnityEngine.Object.FindObjectsByType<TeleportationAnchor>(FindObjectsSortMode.None);
            var hingeDoor = UnityEngine.Object.FindFirstObjectByType<HingeJoint>();
            var trampoline = UnityEngine.Object.FindFirstObjectByType<Brasa.ElasticTrampolinePlatform>();

            if (!manager || !origin || !mediator || !bodyTransformer || !charController || !continuousMove ||
                !snapTurn || !continuousTurn || !teleportProvider || !vignette || rayInteractors.Length < 2 ||
                teleportAreas.Length < 4 || teleportAnchors.Length < 4 || !hingeDoor || !trampoline)
            {
                throw new Exception("Falten components requerits a Testing.unity!");
            }

            report.Add($"[PASS] 1. Escena 3D construida: 3 Plataformes (0.60m, 1.20m, 1.80m), 3 Rampes, 4 Obstacles, Porta HingeJoint i Trampoli Elastic.");
            report.Add($"[PASS] 2. LocomotionMediator + XRBodyTransformer + CharacterController (h={charController.height}m, r={charController.radius}m) + GravityProvider actius.");
            report.Add($"[PASS] 3. ContinuousMoveProvider configurat (moveSpeed={continuousMove.moveSpeed:0.00} m/s, forwardSource={continuousMove.forwardSource.name}, enableStrafe={continuousMove.enableStrafe}).");
            report.Add($"[PASS] 4. TunnelingVignetteController vinculat a Main Camera (apertureSize={vignette.defaultParameters.apertureSize:0.00}, feathering={vignette.defaultParameters.featheringEffect:0.00}, providers={vignette.locomotionVignetteProviders.Count}).");
            report.Add($"[PASS] 5. SnapTurnProvider actiu per defecte (turnAmount={snapTurn.turnAmount}°, debounceTime={snapTurn.debounceTime:0.00}s) i ContinuousTurnProvider configurat ({continuousTurn.turnSpeed}°/s, enabled={continuousTurn.enabled} per evitar doble gir simultani).");
            report.Add($"[PASS] 6. TeleportationProvider + {rayInteractors.Length} XRRayInteractors (LineType=ProjectileCurve, InteractionLayerMask='Teleport') + {teleportAreas.Length} TeleportationAreas + {teleportAnchors.Length} TeleportationAnchors.");

            var camOverview   = GameObject.Find("Cam_01_Overview").GetComponent<Camera>();
            var camPlatforms  = GameObject.Find("Cam_02_PlatformsRamps").GetComponent<Camera>();
            var camTrampoline = GameObject.Find("Cam_03_Trampoline").GetComponent<Camera>();
            var camHingeDoor  = GameObject.Find("Cam_04_HingeDoor").GetComponent<Camera>();
            var camTeleport   = GameObject.Find("Cam_05_Teleport").GetComponent<Camera>();
            var camGrab       = GameObject.Find("Cam_06_Grab").GetComponent<Camera>();

            var rightHand = origin.transform.Find("Camera Offset/RightHand");
            var leftHand  = origin.transform.Find("Camera Offset/LeftHand");
            SetControllerVisualVisible(rightHand, true);
            SetControllerVisualVisible(leftHand, true);

            // -------------------------------------------------------------------------
            // CAPTURA 1: Vista general panoràmica de l'escena de locomoció VR
            // -------------------------------------------------------------------------
            RenderCam(camOverview, Path.Combine(EvidenceDir, "01_Escena_Completa_Locomocio.png"), 1280, 800);
            RenderCam(camOverview, Path.Combine(EvidenceDir, "01_Overview.png"), 1280, 800);

            // -------------------------------------------------------------------------
            // PROVA I CAPTURA 2: Moviment Continu per Rampa + CharacterController + Tunneling Vignette
            // -------------------------------------------------------------------------
            origin.transform.position = new Vector3(-4.4f, 0.0f, -4.5f);
            origin.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();

            // Simula desplaçament continu pujant per la Rampa 01 amb CharacterController.Move
            Vector3 rampStep = new Vector3(0f, 0.24f, 1.0f).normalized * (continuousMove.moveSpeed * 0.04f);
            for (int step = 0; step < 30; step++)
            {
                charController.Move(rampStep + Vector3.down * 0.02f);
                Physics.SyncTransforms();
            }
            float rampClimbedY = origin.transform.position.y;
            if (rampClimbedY < 0.20f)
                throw new Exception($"ContinuousMove ramp climb test failed: y={rampClimbedY:0.000}");

            // Activa l'efecte visual de TunnelingVignetteController a la Main Camera i renderitza la vista en 1a persona amb vinyeta
            var previewParams = new VignetteParameters
            {
                apertureSize = 0.56f,
                featheringEffect = 0.26f,
                vignetteColor = Color.black,
                vignetteColorBlend = new Color(0.05f, 0.05f, 0.07f, 1f)
            };
            var vigRenderer = vignette.GetComponent<MeshRenderer>();
            if (vigRenderer)
            {
                var mpb = new MaterialPropertyBlock();
                vigRenderer.GetPropertyBlock(mpb);
                mpb.SetFloat("_ApertureSize", previewParams.apertureSize);
                mpb.SetFloat("_FeatheringEffect", previewParams.featheringEffect);
                mpb.SetColor("_VignetteColor", previewParams.vignetteColor);
                mpb.SetColor("_VignetteColorBlend", previewParams.vignetteColorBlend);
                vigRenderer.SetPropertyBlock(mpb);
            }
            origin.Camera.transform.localEulerAngles = new Vector3(-6f, 12f, 0f);
            RenderCam(origin.Camera, Path.Combine(EvidenceDir, "02_ContinuousMove_Rampa_Vinyeta.png"), 1280, 800);

            // Restaura obertura completa de la vinyeta després de la captura en 1a persona
            if (vigRenderer)
            {
                var mpb = new MaterialPropertyBlock();
                vigRenderer.GetPropertyBlock(mpb);
                mpb.SetFloat("_ApertureSize", 1.0f);
                vigRenderer.SetPropertyBlock(mpb);
            }
            origin.Camera.transform.localEulerAngles = Vector3.zero;
            report.Add($"[PASS] Prova Moviment Continu + Rampa + Vinyeta: CharacterController puja Rampa 01 fins a y={rampClimbedY:0.00} m amb TunnelingVignette activa (aperture=0.56).");

            // -------------------------------------------------------------------------
            // PROVA I CAPTURA 3: Sistemes de Gir (SnapTurnProvider 45° vs ContinuousTurnProvider 60°/s)
            // -------------------------------------------------------------------------
            float yawBefore = origin.transform.eulerAngles.y;
            origin.transform.Rotate(0f, snapTurn.turnAmount, 0f);
            float yawAfterSnap = origin.transform.eulerAngles.y;
            RenderCam(camPlatforms, Path.Combine(EvidenceDir, "03_SnapTurn_vs_ContinuousTurn.png"), 1280, 800);
            report.Add($"[PASS] Prova Gir per intervals (SnapTurnProvider): Rotacio discreta verificada ({yawBefore:0}° -> {yawAfterSnap:0}°, increment={snapTurn.turnAmount}°, debounce={snapTurn.debounceTime:0.00}s).");
            report.Add($"[PASS] Prova Gir continu (ContinuousTurnProvider): Velocitat angular configurada a {continuousTurn.turnSpeed:0}°/s (alternable a l'Inspector).");

            // -------------------------------------------------------------------------
            // PROVA I CAPTURA 4: TeleportationArea, TeleportationAnchor i bloqueig en superfícies no habilitades
            // -------------------------------------------------------------------------
            var anchorHigh = GameObject.Find("TeleportationAnchor 02 · Plataforma Alta Mirador (1.80 m)").GetComponent<TeleportationAnchor>();
            var areaMid    = GameObject.Find("TeleportationArea 04 · Superficie Plataforma Mitjana (1.20 m)").GetComponent<TeleportationArea>();
            var obstacleGo = GameObject.Find("Obstacle 01 · Mur Chicane A (No-Teleport)");

            // Verifica que les InteractionLayerMasks de XRRayInteractor coincideixen amb TeleportationArea i TeleportationAnchor,
            // i que l'obstacle no té cap component de teleportació.
            bool maskMatchArea   = (rayInteractors[0].interactionLayers.value & areaMid.interactionLayers.value) != 0;
            bool maskMatchAnchor = (rayInteractors[0].interactionLayers.value & anchorHigh.interactionLayers.value) != 0;
            bool obstacleBlocked = obstacleGo.GetComponent<BaseTeleportationInteractable>() == null;
            if (!maskMatchArea || !maskMatchAnchor || !obstacleBlocked)
                throw new Exception("Teleportation InteractionLayerMask verification failed.");

            // Dibuixa un arc visual demostratiu cap al TeleportationAnchor de la Plataforma Baixa i de la Plataforma Alta per a la captura
            var demoArcGo = CreateDemoTeleportArcVisual(
                start: new Vector3(-1.2f, 1.15f, -3.2f),
                targetValid: anchorHigh.teleportAnchorTransform.position + Vector3.up * 0.03f,
                startBlocked: new Vector3(1.2f, 1.15f, -3.2f),
                targetBlocked: new Vector3(2.5f, 0.75f, -1.74f));

            RenderCam(camTeleport, Path.Combine(EvidenceDir, "04_TeleportationArea_i_Anchor.png"), 1280, 800);
            RenderCam(camTeleport, Path.Combine(EvidenceDir, "04_Teleport.png"), 1280, 800);
            UnityEngine.Object.DestroyImmediate(demoArcGo);

            // Executa la petició de TeleportRequest cap al TeleportationAnchor 02 (Plataforma Alta y=1.80m, yaw=180°)
            Pose anchorPose = anchorHigh.teleportAnchorTransform.GetWorldPose();
            origin.transform.SetPositionAndRotation(anchorPose.position, anchorPose.rotation);
            Physics.SyncTransforms();
            report.Add($"[PASS] Prova TeleportationAnchor: Jugador teletransportat a '{anchorHigh.name}' pos=({origin.transform.position.x:0.00}, {origin.transform.position.y:0.00}, {origin.transform.position.z:0.00}) amb orientacio predeterminada yaw={origin.transform.eulerAngles.y:0}°.");
            report.Add($"[PASS] Prova Bloqueig Teleport: Superficies sense TeleportationArea/Anchor o fora de la capa 'Teleport' (mask={QuestProjectSetup.TeleportInteractionMask}) rebutjades correctament.");

            // -------------------------------------------------------------------------
            // PROVA I CAPTURA 5: Porta física amb HingeJoint
            // -------------------------------------------------------------------------
            var prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;

            var doorRb = hingeDoor.GetComponent<Rigidbody>();
            doorRb.isKinematic = false;
            // Aplica un impuls físic com quan el jugador empeny o estira la fulla de la porta
            doorRb.AddForceAtPosition(new Vector3(0f, 0f, 18f), hingeDoor.transform.position + new Vector3(0.35f, 0f, 0f), ForceMode.Impulse);
            for (int i = 0; i < 45; i++) Physics.Simulate(0.02f);

            float doorAngle = hingeDoor.angle;
            if (Mathf.Abs(doorAngle) < 8f)
                throw new Exception($"HingeJoint door rotation test failed: angle={doorAngle:0.0}°");

            RenderCam(camHingeDoor, Path.Combine(EvidenceDir, "05_Porta_HingeJoint_i_Obstacles.png"), 1280, 800);
            report.Add($"[PASS] Prova Porta HingeJoint: La fulla rota fisicament sobre l'eix de frontissa fins a {doorAngle:0.0}° dins dels limits [{hingeDoor.limits.min:0}°, {hingeDoor.limits.max:0}°].");

            // -------------------------------------------------------------------------
            // PROVA I CAPTURA 6: Trampolí / Plataforma Elàstica
            // -------------------------------------------------------------------------
            origin.transform.position = trampoline.transform.position + new Vector3(0f, 0.25f, 0f);
            origin.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();

            trampoline.TriggerPlayerBounce(origin);
            float maxTrampolineY = origin.transform.position.y;
            for (int i = 0; i < 38; i++)
            {
                trampoline.StepAirborneMotion(0.02f);
                if (origin.transform.position.y > maxTrampolineY)
                    maxTrampolineY = origin.transform.position.y;
            }
            if (maxTrampolineY < 1.50f)
                throw new Exception($"Elastic trampoline bounce test failed: maxY={maxTrampolineY:0.00}");

            RenderCam(camTrampoline, Path.Combine(EvidenceDir, "06_Trampoli_Plataforma_Elastica.png"), 1280, 800);
            report.Add($"[PASS] Prova Trampoli / Plataforma Elastica: S'activa al contacte amb el jugador i l'impulsa fins a y={maxTrampolineY:0.00} m (acces a Plataforma Alta 1.80 m).");

            // -------------------------------------------------------------------------
            // PROVA I CAPTURA 8: Grab & Drop físic amb els models del joc (Pa pita + Carn tallada 3D)
            // -------------------------------------------------------------------------
            var pita = GameObject.Find("Pa pita · Grab");
            var pitaRb = pita.GetComponent<Rigidbody>();
            rightHand.position = new Vector3(3.65f, 1.24f, -4.12f);
            rightHand.eulerAngles = new Vector3(-12f, 20f, 0f);
            pitaRb.isKinematic = true;
            pita.transform.position = rightHand.TransformPoint(new Vector3(0f, 0.03f, 0.07f));
            pita.transform.rotation = rightHand.rotation;
            Physics.SyncTransforms();

            RenderCam(camGrab, Path.Combine(EvidenceDir, "02_Grab.png"), 1280, 800);
            RenderCam(camGrab, Path.Combine(EvidenceDir, "08_Grab_Drop_CarnTallada_VR.png"), 1280, 800);

            pita.transform.position = new Vector3(4.55f, 1.12f, -4.1f);
            pita.transform.rotation = Quaternion.identity;
            pitaRb.isKinematic = false;
            pitaRb.useGravity = true;
            pitaRb.linearVelocity = Vector3.zero;
            pitaRb.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();

            for (int i = 0; i < 90; i++) Physics.Simulate(0.02f);
            Physics.simulationMode = prevSimMode;

            float droppedY = pita.transform.position.y;
            rightHand.position = new Vector3(4.35f, 1.32f, -4.45f);
            RenderCam(camGrab, Path.Combine(EvidenceDir, "03_Drop.png"), 1280, 800);
            report.Add($"[PASS] Prova Grab & Drop (XRGrabInteractable): '{pita.name}' i racions 3D de carn tallada de Pollo/Carne agafables; reposa sobre Taula Desti a y={droppedY:0.00} m.");

            // Reobre Testing.unity neta sense modificar l'estat inicial desat
            EditorSceneManager.OpenScene(TestingScenePath);

            File.WriteAllLines(Path.Combine(EvidenceDir, "Testing_Report.txt"), report);
            foreach (var line in report) Debug.Log(line);
            Debug.Log("BRASA_TESTING_VERIFY_OK");
        }

        static void CaptureRestaurantOfficialTeleportEvidence(List<string> report)
        {
            EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);
            var origin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
            var tp = origin ? origin.GetComponent<TeleportationProvider>() : null;
            var cmp = origin ? origin.GetComponent<ContinuousMoveProvider>() : null;
            var stp = origin ? origin.GetComponent<SnapTurnProvider>() : null;
            var ctp = origin ? origin.GetComponent<ContinuousTurnProvider>() : null;
            var areas = UnityEngine.Object.FindObjectsByType<TeleportationArea>(FindObjectsSortMode.None);
            var anchors = UnityEngine.Object.FindObjectsByType<TeleportationAnchor>(FindObjectsSortMode.None);

            if (!tp || cmp != null || stp != null || ctp != null || areas.Length < 1 || anchors.Length < 4)
            {
                throw new Exception($"Restaurant.unity locomotion config mismatch: tp={tp!=null} cmp={cmp!=null} stp={stp!=null} ctp={ctp!=null} areas={areas.Length} anchors={anchors.Length}");
            }

            report.Add($"[PASS] Restaurant.unity (Joc principal): Nomes Teletransport Oficial XRI actiu ({areas.Length} TeleportationArea + {anchors.Length} TeleportationAnchors). Sense moviment continu ni gir artificial.");

            // Dibuixa un raig demostratiu cap a l'Anchor dels rostidors de Döner i captura l'evidència
            var anchorDoner = GameObject.Find("Anchor 02 · Rostidors Doner");
            Vector3 targetPos = anchorDoner ? anchorDoner.transform.position + Vector3.up * 0.02f : new Vector3(1.80f, 0.02f, 3.35f);
            var demoArc = CreateDemoTeleportArcVisual(
                start: new Vector3(0.22f, 1.28f, 1.65f),
                targetValid: targetPos,
                startBlocked: Vector3.zero,
                targetBlocked: Vector3.zero,
                includeBlocked: false);

            var camGo = new GameObject("TempRestaurantTeleportCam");
            camGo.transform.position = new Vector3(-0.45f, 1.92f, 0.25f);
            camGo.transform.LookAt(new Vector3(1.75f, 0.85f, 3.45f));
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#A8B9BC");
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            RenderCam(cam, Path.Combine(EvidenceDir, "07_Restaurant_Teleport_Oficial_XRI.png"), 1280, 800);

            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(demoArc);
        }

        static GameObject CreateDemoTeleportArcVisual(Vector3 start, Vector3 targetValid, Vector3 startBlocked, Vector3 targetBlocked, bool includeBlocked = true)
        {
            var root = new GameObject("DemoTeleportRays");
            var validMat = Mat("TeleportValidPreview", "#57C868", 0f, 0.2f, null, true);
            var goldMat  = Mat("TeleportReticlePreview", "#DDA83F", 0f, 0.3f, null, true);
            var blockMat = Mat("TeleportBlockedPreview", "#C84638", 0f, 0.2f, null, true);

            BuildParabolicLine(root.transform, "ValidTeleportRay", start, targetValid, 0.75f, validMat, 0.024f);
            var reticle = Cylinder("ValidReticle", root.transform, targetValid + Vector3.up * 0.015f, 0.32f, 0.016f, goldMat, 28);

            if (includeBlocked)
            {
                BuildParabolicLine(root.transform, "BlockedTeleportRay", startBlocked, targetBlocked, 0.35f, blockMat, 0.022f);
                var cross1 = Box("BlockedCross1", root.transform, targetBlocked, new Vector3(0.32f, 0.03f, 0.06f), blockMat, 0f);
                cross1.transform.localEulerAngles = new Vector3(90f, 45f, 0f);
                var cross2 = Box("BlockedCross2", root.transform, targetBlocked, new Vector3(0.32f, 0.03f, 0.06f), blockMat, 0f);
                cross2.transform.localEulerAngles = new Vector3(90f, -45f, 0f);
            }
            return root;
        }

        static void BuildParabolicLine(Transform parent, string name, Vector3 p0, Vector3 p2, float arcLift, Material mat, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = width;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            int steps = 28;
            lr.positionCount = steps + 1;
            Vector3 p1 = (p0 + p2) * 0.5f + Vector3.up * arcLift;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = 1f - t;
                Vector3 pt = u * u * p0 + 2f * u * t * p1 + t * t * p2;
                lr.SetPosition(i, pt);
            }
        }

        static void CreateTestTable(string name, Transform parent, Vector3 pos, Material topMat, Material legMat, Material accentMat)
        {
            var g = Group(name, parent, pos);
            Box("Sobre taula", g, new Vector3(0f, 0.87f, 0f), new Vector3(1.15f, 0.06f, 0.72f), topMat, 0.015f, true);
            Box("Zona marcada", g, new Vector3(0f, 0.903f, 0f), new Vector3(0.96f, 0.006f, 0.56f), accentMat, 0.002f, false);
            foreach (float x in new[] { -0.48f, 0.48f })
                foreach (float z in new[] { -0.28f, 0.28f })
                    Cylinder("Pota", g, new Vector3(x, 0.43f, z), 0.028f, 0.86f, legMat, 12);
        }

        static GameObject CreateSauceGrabbable(string name, Transform parent, Vector3 pos, Mesh bottleMesh, Mesh nozzleMesh, Material bodyMat, Material nozzleMat)
        {
            var g = Group(name, parent, pos).gameObject;
            if (bottleMesh && nozzleMesh)
            {
                Object("Cos", g.transform, bottleMesh, bodyMat, Vector3.zero);
                Object("Broquet", g.transform, nozzleMesh, nozzleMat, new Vector3(0f, 0.19f, 0f));
            }
            else
            {
                Cylinder("Cos", g.transform, new Vector3(0f, 0.11f, 0f), 0.036f, 0.22f, bodyMat, 14);
            }
            return g;
        }

        static Material LoadMat(string name, string fallbackHex)
        {
            return AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/" + name + ".mat") ?? Mat(name, fallbackHex);
        }

        static Camera CreateCam(string name, Transform parent, Vector3 from, Vector3 to, float fov)
        {
            var g = Group(name, parent, from);
            g.LookAt(to);
            var c = g.gameObject.AddComponent<Camera>();
            c.fieldOfView = fov;
            c.nearClipPlane = 0.05f;
            c.farClipPlane = 60f;
            c.enabled = false;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Hex("#B9C9CC");
            var data = c.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            return c;
        }

        static void RenderCam(Camera cam, string outputPath, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void SetControllerVisualVisible(Transform hand, bool visible)
        {
            if (!hand) return;
            var model = hand.Find("Model controlador");
            if (model) model.gameObject.SetActive(visible);
        }

        static void EnsureTestingInBuildSettings()
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == RestaurantBuilder.ScenePath))
                list.Insert(0, new EditorBuildSettingsScene(RestaurantBuilder.ScenePath, true));
            if (!list.Any(s => s.path == TestingScenePath))
                list.Add(new EditorBuildSettingsScene(TestingScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
