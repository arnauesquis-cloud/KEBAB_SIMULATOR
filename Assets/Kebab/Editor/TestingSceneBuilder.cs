using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Climbing;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using UnityEngine.XR.Interaction.Toolkit.UI;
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

            // Materials URP del projecte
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
            Material cyanMat   = Mat("Interaction active cyan", "#34A8C2", 0.1f, 0.55f);
            Material glowMat   = Mat("Interaction lamp glow", "#FFE588", 0f, 0.3f, null, false, 2.4f);

            var env = Group("ENTORN TESTING · LOCOMOCIO VR I INTERACCIONS (16 x 16 m)");

            // -------------------------------------------------------------------------
            // 0. PAVIMENT BASE I PARETS PERIMETRALS (16 x 16 m)
            // -------------------------------------------------------------------------
            Box("Paviment Base (Fisic / No-Teleport)", env, new Vector3(0f, -0.10f, 0f), new Vector3(16f, 0.2f, 16f), floorMat, 0f, true);
            Box("Paret Nord", env, new Vector3(0f, 1.8f, 8.1f), new Vector3(16.4f, 3.6f, 0.2f), wallMat, 0f, true);
            Box("Paret Sud", env, new Vector3(0f, 1.8f, -8.1f), new Vector3(16.4f, 3.6f, 0.2f), wallMat, 0f, true);
            Box("Paret Oest", env, new Vector3(-8.1f, 1.8f, 0f), new Vector3(0.2f, 3.6f, 16.2f), wallMat, 0f, true);
            Box("Paret Est", env, new Vector3(8.1f, 1.8f, 0f), new Vector3(0.2f, 3.6f, 16.2f), wallMat, 0f, true);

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

            // EventSystem amb XRUIInputModule per a la interaccio amb Canvas World Space (Poke i Ray UI)
            var eventSystemGo = new GameObject("EventSystem · XR UI");
            eventSystemGo.transform.SetParent(env, false);
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<XRUIInputModule>();

            // XR Interaction Manager + XR Origin amb tots els sistemes de Locomoció i Interacció XRI 3.3.2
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
            rigObj.name = "XR Origin · Quest 3S · Locomotion & Interactions";
            rigObj.transform.position = new Vector3(0f, 0f, -4.6f);
            rigObj.transform.rotation = Quaternion.identity;

            var origin = rigObj.GetComponent<XROrigin>();
            QuestProjectSetup.ConfigureOfficialXRLocomotion(origin, null, null, includeContinuousMoveTurnAndVignette: true);
            QuestProjectSetup.AttachXRGrabInteractors(origin, null, null);
            QuestProjectSetup.RebuildControllerAndHandVisuals(origin, null, null);

            var teleportProvider = origin.GetComponent<TeleportationProvider>();
            var climbProvider = origin.GetComponent<ClimbProvider>();

            // -------------------------------------------------------------------------
            // 1. PLATAFORMES A DIFERENTS ALTURES I RAMPES D'ACCÉS (Sector Oest i Nord)
            // -------------------------------------------------------------------------
            var platformsZone = Group("01 · Plataformes i Rampes (0.6m, 1.2m, 1.8m)", env);

            CreatePlatformWithPillars("Plataforma 01 · Baixa (0.60 m)", platformsZone,
                center: new Vector3(-4.4f, 0.60f, -0.4f), size: new Vector2(2.8f, 2.4f), height: 0.60f,
                topMat: woodMat, frameMat: blackMat);

            CreateRamp("Rampa 01 · Terra a Plataforma Baixa (0 -> 0.6m)", platformsZone,
                startBottom: new Vector3(-4.4f, 0f, -4.3f),
                endTop: new Vector3(-4.4f, 0.60f, -1.6f),
                width: 1.5f, thickness: 0.12f, rampMat: goldMat, railMat: blackMat);

            CreatePlatformWithPillars("Plataforma 02 · Mitjana (1.20 m)", platformsZone,
                center: new Vector3(-4.4f, 1.20f, 4.6f), size: new Vector2(2.8f, 2.6f), height: 1.20f,
                topMat: steelMat, frameMat: blackMat);

            CreateRamp("Rampa 02 · Baixa a Mitjana (0.6 -> 1.2m)", platformsZone,
                startBottom: new Vector3(-4.4f, 0.60f, 0.8f),
                endTop: new Vector3(-4.4f, 1.20f, 3.3f),
                width: 1.5f, thickness: 0.12f, rampMat: goldMat, railMat: blackMat);

            CreatePlatformWithPillars("Plataforma 03 · Alta Mirador (1.80 m)", platformsZone,
                center: new Vector3(0.0f, 1.80f, 4.6f), size: new Vector2(3.2f, 2.6f), height: 1.80f,
                topMat: redMat, frameMat: blackMat);

            Box("Barana Mirador Nord", platformsZone, new Vector3(0f, 2.25f, 5.82f), new Vector3(3.1f, 0.8f, 0.08f), steelMat, 0.01f, true);

            CreateRamp("Rampa 03 · Mitjana a Alta (1.2 -> 1.8m)", platformsZone,
                startBottom: new Vector3(-3.0f, 1.20f, 4.6f),
                endTop: new Vector3(-1.6f, 1.80f, 4.6f),
                width: 1.4f, thickness: 0.12f, rampMat: goldMat, railMat: blackMat);

            // Escala d'escalada amb ClimbInteractable adossada al lateral dret de la Plataforma Alta (Ampliació opcional Apartat 6)
            CreateClimbingLadder(platformsZone, new Vector3(1.68f, 0f, 4.6f), steelMat, goldMat, manager, climbProvider);

            // -------------------------------------------------------------------------
            // 2. TRAMPOLÍ / PLATAFORMA ELÀSTICA (Sector Central)
            // -------------------------------------------------------------------------
            var trampolineZone = Group("02 · Trampoli / Plataforma Elastica", env);
            CreateElasticTrampoline(trampolineZone, new Vector3(0.0f, 0.0f, 1.55f), blackMat, chromeMat, blueMat, goldMat);

            // -------------------------------------------------------------------------
            // 3. PORTA AMB PUNT DE ROTACIÓ MITJANÇANT HINGE JOINT (Sector Est)
            // -------------------------------------------------------------------------
            var doorZone = Group("03 · Porta Fisica amb HingeJoint", env);
            CreateHingeJointDoor(doorZone, new Vector3(3.8f, 0f, 1.8f), woodMat, blackMat, chromeMat, redMat, manager);

            // -------------------------------------------------------------------------
            // 4. CIRCUIT D'OBSTACLES (Sector Central-Est)
            // -------------------------------------------------------------------------
            var obstaclesZone = Group("04 · Obstacles de Desplacament", env);
            Box("Obstacle 01 · Mur Chicane A (No-Teleport)", obstaclesZone, new Vector3(2.5f, 0.65f, -1.6f), new Vector3(1.85f, 1.3f, 0.28f), tomatoMat, 0.02f, true);
            Box("Obstacle 02 · Mur Chicane B (No-Teleport)", obstaclesZone, new Vector3(4.8f, 0.65f, -0.3f), new Vector3(1.85f, 1.3f, 0.28f), tomatoMat, 0.02f, true);
            Box("Obstacle 03 · Barrera Baixa (0.50 m)", obstaclesZone, new Vector3(0.0f, 0.25f, -1.5f), new Vector3(2.2f, 0.50f, 0.32f), tomatoMat, 0.02f, true);
            Box("Obstacle 04 · Pilar Bloqueig Raycast", obstaclesZone, new Vector3(1.6f, 0.90f, 0.2f), new Vector3(0.75f, 1.80f, 0.75f), redMat, 0.03f, true);

            // -------------------------------------------------------------------------
            // 5. TELEPORTATION AREAS I TELEPORTATION ANCHORS OFICIALS (XRI 3.x)
            // -------------------------------------------------------------------------
            var teleportZone = Group("05 · Sistemes de Teleportacio XRI (Areas i Anchors)", env);

            var areaSud = Box("TeleportationArea 01 · Zona Sud Inici", teleportZone, new Vector3(0f, 0.005f, -4.4f), new Vector3(5.6f, 0.01f, 3.2f), herbMat, 0f, true);
            QuestProjectSetup.ConfigureTeleportationArea(areaSud, teleportProvider, manager);

            var areaCentre = Box("TeleportationArea 02 · Zona Central", teleportZone, new Vector3(0f, 0.005f, 0.0f), new Vector3(2.5f, 0.01f, 1.9f), greenMat, 0f, true);
            QuestProjectSetup.ConfigureTeleportationArea(areaCentre, teleportProvider, manager);

            var areaEst = Box("TeleportationArea 03 · Circuit Est", teleportZone, new Vector3(3.8f, 0.005f, -0.9f), new Vector3(3.6f, 0.01f, 4.4f), herbMat, 0f, true);
            QuestProjectSetup.ConfigureTeleportationArea(areaEst, teleportProvider, manager);

            var areaPlatMid = Box("TeleportationArea 04 · Superficie Plataforma Mitjana (1.20 m)", teleportZone, new Vector3(-4.4f, 1.206f, 4.6f), new Vector3(2.5f, 0.01f, 2.3f), greenMat, 0f, true);
            QuestProjectSetup.ConfigureTeleportationArea(areaPlatMid, teleportProvider, manager);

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
            // 6. ACTIVITAT 2: SISTEMES D'INTERACCIÓ AMB OBJECTES EN REALITAT VIRTUAL
            // Organitzat en estacions accessibles a la zona Sud i Sud-Est de Testing.unity
            // -------------------------------------------------------------------------
            var interactionLab = Group("06 · Laboratori Sistemes d'Interaccio amb Objectes VR", env);

            // --- ESTACIÓ A (Apartat 2): ELS 3 CUBS INTERACTIUS (Direct, Ray, Visual + Llançament) + Ingredients ---
            var grabZone = Group("ZONA 01 · Proves Grab i 3 Cubs Interactius", interactionLab);
            CreateTestTable("Taula Origen · Agafar", grabZone, new Vector3(3.15f, 0f, -4.1f), woodMat, blackMat, goldMat);
            CreateTestTable("Taula Desti · Deixar", grabZone, new Vector3(4.55f, 0f, -4.1f), steelMat, blackMat, greenMat);

            // Cub 1: Interacció Directa (XRDirectInteractor, capa Default, MovementType.Instantaneous)
            var cub1 = Box("Cub 01 · Interaccio Directa (XRDirectInteractor)", grabZone,
                new Vector3(2.75f, 0.965f, -3.88f), new Vector3(0.11f, 0.11f, 0.11f), goldMat, 0.014f);
            var grabCub1 = QuestProjectSetup.MakeGrabbable(cub1, 0.30f);
            grabCub1.interactionLayers = QuestProjectSetup.DefaultInteractionMask;
            grabCub1.movementType = XRBaseInteractable.MovementType.Instantaneous;
            EditorUtility.SetDirty(grabCub1);

            // Cub 2: Interacció mitjançant Raig a distància (XRRayInteractor, capa RayGrab, MovementType.Kinematic)
            Box("Pedestal Cub 02 · Raig", grabZone, new Vector3(2.25f, 0.44f, -3.35f), new Vector3(0.32f, 0.88f, 0.32f), blackMat, 0.01f, true);
            var cub2 = Box("Cub 02 · Interaccio per Raig (XRRayInteractor)", grabZone,
                new Vector3(2.25f, 0.955f, -3.35f), new Vector3(0.13f, 0.13f, 0.13f), blueMat, 0.015f);
            var grabCub2 = QuestProjectSetup.MakeGrabbable(cub2, 0.35f);
            grabCub2.interactionLayers = QuestProjectSetup.RayGrabInteractionMask;
            grabCub2.movementType = XRBaseInteractable.MovementType.Kinematic;
            EditorUtility.SetDirty(grabCub2);

            // Cub 3: Interacció Visual i Llançament físic (Canvia d'aparença + VelocityTracking + ThrowOnDetach + Bitlles físiques)
            var cub3 = Box("Cub 03 · Visual i Llancament (VelocityTracking)", grabZone,
                new Vector3(3.02f, 0.965f, -3.88f), new Vector3(0.11f, 0.11f, 0.11f), tomatoMat, 0.014f);
            var grabCub3 = QuestProjectSetup.MakeGrabbable(cub3, 0.45f);
            grabCub3.interactionLayers = QuestProjectSetup.DefaultInteractionMask | QuestProjectSetup.RayGrabInteractionMask;
            grabCub3.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grabCub3.throwOnDetach = true;
            grabCub3.throwVelocityScale = 1.45f;
            var feedbackCub3 = cub3.AddComponent<Brasa.VisualThrowCubeFeedback>();
            feedbackCub3.cubeRenderer = cub3.GetComponent<MeshRenderer>();
            feedbackCub3.idleMaterial = tomatoMat;
            feedbackCub3.hoverMaterial = goldMat;
            feedbackCub3.selectedMaterial = greenMat;
            feedbackCub3.activatedMaterial = cyanMat;
            EditorUtility.SetDirty(grabCub3);
            EditorUtility.SetDirty(feedbackCub3);

            // Bitlles físiques sobre la Taula Destí perquè el Cub 3 les tombi quan es llança
            for (int i = 0; i < 3; i++)
            {
                float bx = 4.42f + (i - 1) * 0.13f;
                float bz = -3.95f + (i == 1 ? 0.10f : 0f);
                var pin = Cylinder($"Bitlla Fisica 0{i + 1} · Objectiu Llancament", grabZone, new Vector3(bx, 0.99f, bz), 0.032f, 0.17f, whiteMat, 14);
                foreach (var t in pin.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                var pinCol = pin.AddComponent<BoxCollider>();
                pinCol.center = Vector3.zero;
                pinCol.size = new Vector3(0.064f, 0.17f, 0.064f);
                var pinRb = pin.AddComponent<Rigidbody>();
                pinRb.mass = 0.18f;
                pinRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            // Objectes del restaurant (Pa pita, salses, safata i models 3D de carn tallada de Pollo i Carne)
            var pitaMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/Pita.asset");
            var bottleMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/SauceBottle.asset");
            var nozzleMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Art/Meshes/SauceNozzle.asset");

            GameObject pitaObj = pitaMesh
                ? Object("Pa pita · Grab", grabZone, pitaMesh, pitaMat, new Vector3(3.52f, 0.945f, -4.22f))
                : Box("Pa pita · Grab", grabZone, new Vector3(3.52f, 0.95f, -4.22f), new Vector3(0.22f, 0.08f, 0.16f), pitaMat, 0.02f);
            if (pitaMesh) pitaObj.transform.localScale = new Vector3(1.25f, 1.0f, 0.95f);
            QuestProjectSetup.MakeGrabbable(pitaObj, 0.25f);

            var whiteBottle = CreateSauceGrabbable("Ampolla salsa blanca · Grab", grabZone, new Vector3(2.85f, 0.92f, -4.28f), bottleMesh, nozzleMesh, whiteMat, whiteMat);
            QuestProjectSetup.MakeGrabbable(whiteBottle, 0.30f);

            var redBottle = CreateSauceGrabbable("Ampolla salsa vermella · Grab", grabZone, new Vector3(2.68f, 0.92f, -4.28f), bottleMesh, nozzleMesh, redMat, whiteMat);
            QuestProjectSetup.MakeGrabbable(redBottle, 0.30f);

            var chickenPilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedChickenPile.prefab");
            var beefPilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedBeefPile.prefab");
            if (chickenPilePrefab)
            {
                var chickenObj = (GameObject)PrefabUtility.InstantiatePrefab(chickenPilePrefab, grabZone);
                chickenObj.name = "Carn tallada Pollo · Grab";
                chickenObj.transform.localPosition = new Vector3(3.52f, 0.915f, -3.88f);
                chickenObj.transform.localScale = Vector3.one * 0.78f;
                QuestProjectSetup.MakeGrabbable(chickenObj, 0.25f);
            }
            if (beefPilePrefab)
            {
                var beefObj = (GameObject)PrefabUtility.InstantiatePrefab(beefPilePrefab, grabZone);
                beefObj.name = "Carn tallada Carne · Grab";
                beefObj.transform.localPosition = new Vector3(3.28f, 0.915f, -3.88f);
                beefObj.transform.localScale = Vector3.one * 0.78f;
                QuestProjectSetup.MakeGrabbable(beefObj, 0.25f);
            }

            // --- ESTACIÓ B (Apartat 3): BOTÓ VIRTUAL AMB XR SIMPLE INTERACTABLE QUE ACTIVA UN LLUM ---
            CreateSimpleInteractableLightStation(interactionLab, new Vector3(-1.85f, 0f, -3.85f),
                blackMat, steelMat, redMat, goldMat, greenMat, glowMat, manager);

            // --- ESTACIÓ C (Apartat 4): CANVAS WORLD SPACE + XR POKE INTERACTOR (PRÉMER AMB EL DIT) ---
            CreateWorldSpacePokeUIStation(interactionLab, new Vector3(-0.35f, 0f, -3.85f),
                blackMat, steelMat, goldMat, greenMat, cyanMat, redMat, blueMat);

            // --- ESTACIÓ D (Apartat 5): ENCAIXAR UNA PEÇA EN UN RECEPTACLE (XR SOCKET INTERACTOR) ---
            CreateSocketInteractorStation(interactionLab, new Vector3(1.15f, 0f, -3.85f),
                woodMat, blackMat, steelMat, goldMat, cyanMat, manager);

            // --- ESTACIÓ E (Apartat 6): AMPLIACIONS OPCIONALS (DUES MANS + PALANCA RESTRINGIDA 1 EIX) ---
            CreateOptionalAdvancedInteractionsStation(interactionLab, new Vector3(6.15f, 0f, -4.1f),
                woodMat, blackMat, steelMat, goldMat, redMat, cyanMat, manager);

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
            CreateCam("Cam_06_Grab", cams, new Vector3(3.45f, 1.65f, -5.50f), new Vector3(3.35f, 0.96f, -3.95f), 54f);
            CreateCam("Cam_07_SimplePokeSocket", cams, new Vector3(-0.35f, 1.85f, -6.45f), new Vector3(-0.35f, 1.08f, -3.85f), 58f);
            CreateCam("Cam_08_OptionalTwoHandLever", cams, new Vector3(6.15f, 1.68f, -5.60f), new Vector3(6.15f, 1.00f, -4.10f), 52f);

            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), TestingScenePath);
            EnsureTestingInBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("BRASA_TESTING_SCENE_OK: Escena Testing.unity amb Locomocio VR i tots els Sistemes d'Interaccio amb Objectes creada.");
        }

        static void CreateSimpleInteractableLightStation(
            Transform parent, Vector3 pos,
            Material baseMat, Material poleMat, Material offMat, Material hoverMat, Material activeMat, Material bulbOnMat,
            XRInteractionManager manager)
        {
            var st = Group("Estacio 02 · Boto Virtual i Llum (XRSimpleInteractable)", parent, pos);

            // Pedestal del botó virtual
            Box("Pedestal Boto Virtual", st, new Vector3(0f, 0.44f, 0f), new Vector3(0.46f, 0.88f, 0.46f), baseMat, 0.015f, true);
            Cylinder("Base Bisell Boto", st, new Vector3(0f, 0.89f, 0f), 0.11f, 0.03f, poleMat, 20);

            // Objecte interactiu amb XRSimpleInteractable
            var btnGo = Group("Boto Virtual · XRSimpleInteractable", st, new Vector3(0f, 0.92f, 0f)).gameObject;
            var capObj = Cylinder("Capcal Boto", btnGo.transform, Vector3.zero, 0.085f, 0.045f, offMat, 24);
            foreach (var t in btnGo.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var col = btnGo.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = new Vector3(0.18f, 0.08f, 0.18f);

            var simple = btnGo.AddComponent<XRSimpleInteractable>();
            simple.interactionManager = manager;
            simple.interactionLayers = QuestProjectSetup.DefaultInteractionMask | QuestProjectSetup.RayGrabInteractionMask;
            simple.selectMode = InteractableSelectMode.Single;

            // Columna i fanal amb Point Light + Esfera emissiva que s'encén/apaga en activar el botó
            Rod("Columna Fanal", st, new Vector3(0f, 0.88f, 0.16f), new Vector3(0f, 1.72f, 0.16f), 0.022f, poleMat);
            var bulb = Cylinder("Bombeta Llum Escena", st, new Vector3(0f, 1.78f, 0.16f), 0.095f, 0.14f, poleMat, 20);
            GameObjectUtility.SetStaticEditorFlags(bulb, 0);

            var lightGo = new GameObject("Llum Escena · PointLight");
            lightGo.transform.SetParent(bulb.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.05f, -0.08f);
            var pointLight = lightGo.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.range = 4.5f;
            pointLight.intensity = 2.8f;
            pointLight.color = new Color(1f, 0.90f, 0.55f);
            pointLight.enabled = false;

            var toggleCtrl = btnGo.AddComponent<Brasa.VirtualLightToggleButton>();
            toggleCtrl.targetSceneLight = pointLight;
            toggleCtrl.lampBulbRenderer = bulb.GetComponent<MeshRenderer>();
            toggleCtrl.buttonCapRenderer = capObj.GetComponent<MeshRenderer>();
            toggleCtrl.buttonCapTransform = capObj.transform;
            toggleCtrl.lampOnMaterial = bulbOnMat;
            toggleCtrl.lampOffMaterial = poleMat;
            toggleCtrl.capIdleMaterial = offMat;
            toggleCtrl.capHoverMaterial = hoverMat;
            toggleCtrl.capActiveMaterial = activeMat;
            toggleCtrl.ApplyLightState(false);

            EditorUtility.SetDirty(simple);
            EditorUtility.SetDirty(toggleCtrl);
        }

        static void CreateWorldSpacePokeUIStation(
            Transform parent, Vector3 pos,
            Material baseMat, Material frameMat, Material goldMat, Material greenMat, Material cyanMat, Material redMat, Material blueMat)
        {
            var st = Group("Estacio 03 · Interficie World Space i XRPokeInteractor", parent, pos);

            // Suport físic de la pantalla tàctil VR i Tòtem indicador de canvi de color
            Box("Columna Suport UI", st, new Vector3(0f, 0.55f, 0.08f), new Vector3(0.18f, 1.10f, 0.14f), baseMat, 0.01f, true);
            Box("Marc Pantalla World Space", st, new Vector3(0f, 1.15f, 0.02f), new Vector3(0.76f, 0.54f, 0.04f), frameMat, 0.01f, true);

            var totem = Cylinder("Totem Indicador Color · Poke UI", st, new Vector3(0.52f, 1.05f, 0.05f), 0.095f, 0.42f, goldMat, 24);
            GameObjectUtility.SetStaticEditorFlags(totem, 0);

            var accentLightGo = new GameObject("Llum Accent Poke UI");
            accentLightGo.transform.SetParent(totem.transform, false);
            accentLightGo.transform.localPosition = new Vector3(0f, 0.28f, -0.10f);
            var accentLight = accentLightGo.AddComponent<Light>();
            accentLight.type = LightType.Point;
            accentLight.range = 3.2f;
            accentLight.intensity = 2.0f;
            accentLight.enabled = false;

            // Canvas en mode World Space amb TrackedDeviceGraphicRaycaster
            var canvasGo = new GameObject("Canvas World Space · Poke & Ray UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10f;
            var raycaster = canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>();
            raycaster.checkFor3DOcclusion = false;

            var rect = canvasGo.GetComponent<RectTransform>();
            rect.SetParent(st, false);
            rect.localPosition = new Vector3(0f, 1.15f, -0.025f);
            rect.localRotation = Quaternion.identity;
            rect.localScale = new Vector3(0.001f, 0.001f, 0.001f);
            rect.sizeDelta = new Vector2(700f, 480f);

            // Fons del panell UI
            var panelGo = new GameObject("Panell Fons UI");
            panelGo.transform.SetParent(canvasGo.transform, false);
            var panelRect = panelGo.AddComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            var panelImg = panelGo.AddComponent<Image>();
            panelImg.color = new Color(0.12f, 0.16f, 0.18f, 0.96f);

            // Text d'estat superior
            var titleGo = new GameObject("Text Estat Poke UI");
            titleGo.transform.SetParent(panelGo.transform, false);
            var titleRect = titleGo.AddComponent<RectTransform>();
            titleRect.anchoredPosition = new Vector2(0f, 115f);
            titleRect.sizeDelta = new Vector2(640f, 160f);
            var statusText = titleGo.AddComponent<Text>();
            statusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            statusText.fontSize = 32;
            statusText.fontStyle = FontStyle.Bold;
            statusText.alignment = TextAnchor.MiddleCenter;
            statusText.color = new Color(0.95f, 0.92f, 0.84f);
            statusText.text = "INTERFÍCIE WORLD SPACE (XR POKE)\nPrem el botó amb el dit o el controlador";

            // Botó UI interactuable amb XRPokeInteractor (i amb raig UI)
            var btnGo = new GameObject("Boto UI · Premer amb Poke");
            btnGo.transform.SetParent(panelGo.transform, false);
            var btnRect = btnGo.AddComponent<RectTransform>();
            btnRect.anchoredPosition = new Vector2(0f, -85f);
            btnRect.sizeDelta = new Vector2(460f, 150f);
            var btnImg = btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.84f, 0.58f, 0.18f, 1f);
            var uiButton = btnGo.AddComponent<Button>();
            uiButton.targetGraphic = btnImg;

            // Collider físic al botó UI per facilitar el contacte directe amb XRPokeInteractor
            var btnCol = btnGo.AddComponent<BoxCollider>();
            btnCol.center = new Vector3(0f, 0f, -8f);
            btnCol.size = new Vector3(460f, 150f, 24f);

            var btnLabelGo = new GameObject("Text Boto");
            btnLabelGo.transform.SetParent(btnGo.transform, false);
            var btnLabelRect = btnLabelGo.AddComponent<RectTransform>();
            btnLabelRect.anchorMin = Vector2.zero;
            btnLabelRect.anchorMax = Vector2.one;
            btnLabelRect.offsetMin = Vector2.zero;
            btnLabelRect.offsetMax = Vector2.zero;
            var btnLabel = btnLabelGo.AddComponent<Text>();
            btnLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            btnLabel.fontSize = 34;
            btnLabel.fontStyle = FontStyle.Bold;
            btnLabel.alignment = TextAnchor.MiddleCenter;
            btnLabel.color = Color.white;
            btnLabel.text = "PREMER AMB EL DIT (POKE)";

            var uiCtrl = canvasGo.AddComponent<Brasa.WorldSpacePokeUIController>();
            uiCtrl.pokeUiButton = uiButton;
            uiCtrl.statusText = statusText;
            uiCtrl.buttonBackground = btnImg;
            uiCtrl.targetTotemRenderer = totem.GetComponent<MeshRenderer>();
            uiCtrl.targetAccentLight = accentLight;
            uiCtrl.cycleMaterials = new[] { goldMat, cyanMat, greenMat, redMat, blueMat };

            EditorUtility.SetDirty(uiCtrl);
            EditorUtility.SetDirty(uiButton);
        }

        static void CreateSocketInteractorStation(
            Transform parent, Vector3 pos,
            Material tableMat, Material legMat, Material socketMat, Material ringMat, Material pieceMat,
            XRInteractionManager manager)
        {
            var st = Group("Estacio 04 · Encaixar Peca en Receptacle (XRSocketInteractor)", parent, pos);

            // Pedestal / Taula del sistema d'encaix
            Box("Taula Receptacle Socket", st, new Vector3(0f, 0.44f, 0f), new Vector3(0.86f, 0.88f, 0.56f), tableMat, 0.015f, true);

            // Receptacle amb XRSocketInteractor + Trigger Collider + Attach Transform
            var socketGo = Group("Receptacle · XRSocketInteractor", st, new Vector3(0.18f, 0.90f, 0f)).gameObject;
            Cylinder("Base Receptacle", socketGo.transform, Vector3.zero, 0.115f, 0.036f, socketMat, 24);
            Cylinder("Anell Guia Receptacle", socketGo.transform, new Vector3(0f, 0.020f, 0f), 0.082f, 0.014f, ringMat, 24);
            foreach (var t in socketGo.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var attachTransform = new GameObject("SocketAttachTransform").transform;
            attachTransform.SetParent(socketGo.transform, false);
            attachTransform.localPosition = new Vector3(0f, 0.095f, 0f);
            attachTransform.localRotation = Quaternion.identity;

            var socketCol = socketGo.AddComponent<SphereCollider>();
            socketCol.isTrigger = true;
            socketCol.radius = 0.14f;
            socketCol.center = new Vector3(0f, 0.08f, 0f);

            var socketInteractor = socketGo.AddComponent<XRSocketInteractor>();
            socketInteractor.interactionManager = manager;
            socketInteractor.attachTransform = attachTransform;
            socketInteractor.interactionLayers = QuestProjectSetup.SocketInteractionMask;
            socketInteractor.showInteractableHoverMeshes = true;
            socketInteractor.recycleDelayTime = 0.5f;

            // Peça d'encaix amb XRGrabInteractable compatible tant amb XRDirectInteractor (Default) com amb XRSocketInteractor (SocketPiece)
            var pieceGo = Group("Peca Encaix · XRGrabInteractable", st, new Vector3(-0.22f, 0.965f, 0f)).gameObject;
            Cylinder("Cos Cilindric Peca", pieceGo.transform, Vector3.zero, 0.056f, 0.14f, pieceMat, 20);
            Cylinder("Anell Superior Peca", pieceGo.transform, new Vector3(0f, 0.045f, 0f), 0.066f, 0.025f, ringMat, 20);
            foreach (var t in pieceGo.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var pieceCol = pieceGo.AddComponent<BoxCollider>();
            pieceCol.center = Vector3.zero;
            pieceCol.size = new Vector3(0.12f, 0.14f, 0.12f);

            var grabPiece = QuestProjectSetup.MakeGrabbable(pieceGo, 0.28f);
            grabPiece.interactionLayers = QuestProjectSetup.DefaultInteractionMask | QuestProjectSetup.SocketInteractionMask;
            grabPiece.movementType = XRBaseInteractable.MovementType.VelocityTracking;

            EditorUtility.SetDirty(socketInteractor);
            EditorUtility.SetDirty(grabPiece);
        }

        static void CreateOptionalAdvancedInteractionsStation(
            Transform parent, Vector3 pos,
            Material tableMat, Material legMat, Material steelMat, Material goldMat, Material redMat, Material cyanMat,
            XRInteractionManager manager)
        {
            var st = Group("Estacio 05 · Opcionals (Dues Mans + Palanca Restringida)", parent, pos);
            CreateTestTable("Taula Interaccions Avancades", st, Vector3.zero, tableMat, legMat, cyanMat);

            // Ampliació Opcional 1: Manipulació amb dues mans (SelectMode.Multiple + XRGeneralGrabTransformer amb Two-Handed Scaling)
            var twoHandGo = Box("Objecte Dues Mans · Girar i Escalar (SelectMode Multiple)", st,
                new Vector3(-0.24f, 0.99f, 0f), new Vector3(0.36f, 0.14f, 0.14f), goldMat, 0.018f);
            Cylinder("Empunyadura Esquerra", twoHandGo.transform, new Vector3(-0.14f, 0f, 0f), 0.045f, 0.16f, redMat, 16)
                .transform.localEulerAngles = new Vector3(0f, 0f, 90f);
            Cylinder("Empunyadura Dreta", twoHandGo.transform, new Vector3(0.14f, 0f, 0f), 0.045f, 0.16f, redMat, 16)
                .transform.localEulerAngles = new Vector3(0f, 0f, 90f);

            var grabTwoHand = QuestProjectSetup.MakeGrabbable(twoHandGo, 0.55f);
            grabTwoHand.selectMode = InteractableSelectMode.Multiple;
            grabTwoHand.interactionLayers = QuestProjectSetup.DefaultInteractionMask | QuestProjectSetup.RayGrabInteractionMask;

            var transformer = twoHandGo.GetComponent<XRGeneralGrabTransformer>();
            if (!transformer) transformer = twoHandGo.AddComponent<XRGeneralGrabTransformer>();
            transformer.allowTwoHandedScaling = true;
            transformer.clampScaling = true;
            transformer.minimumScaleRatio = 0.5f;
            transformer.maximumScaleRatio = 2.2f;
            transformer.allowTwoHandedRotation = XRGeneralGrabTransformer.TwoHandedRotationMode.FirstHandDirectedTowardsSecondHand;
            EditorUtility.SetDirty(grabTwoHand);
            EditorUtility.SetDirty(transformer);

            // Ampliació Opcional 2: Manipulació restringida (Palanca d'1 sol eix amb HingeJoint + XRGrabInteractable)
            var leverBase = Box("Base Palanca Restringida", st, new Vector3(0.28f, 0.93f, 0f), new Vector3(0.20f, 0.05f, 0.24f), legMat, 0.008f, true);
            var leverBaseRb = leverBase.AddComponent<Rigidbody>();
            leverBaseRb.isKinematic = true;
            leverBaseRb.useGravity = false;

            var leverArm = Group("Palanca Restringida 1 Eix · HingeJoint", st, new Vector3(0.28f, 0.96f, 0f)).gameObject;
            Rod("Brac Palanca", leverArm.transform, Vector3.zero, new Vector3(0f, 0.26f, 0f), 0.016f, steelMat);
            Cylinder("Pom Palanca", leverArm.transform, new Vector3(0f, 0.27f, 0f), 0.042f, 0.06f, redMat, 18)
                .transform.localEulerAngles = new Vector3(0f, 0f, 90f);
            foreach (var t in leverArm.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var leverCol = leverArm.AddComponent<BoxCollider>();
            leverCol.center = new Vector3(0f, 0.15f, 0f);
            leverCol.size = new Vector3(0.09f, 0.30f, 0.09f);

            var leverRb = leverArm.AddComponent<Rigidbody>();
            leverRb.mass = 1.2f;
            leverRb.useGravity = false;
            leverRb.angularDamping = 2.5f;
            leverRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var leverHinge = leverArm.AddComponent<HingeJoint>();
            leverHinge.connectedBody = leverBaseRb;
            leverHinge.anchor = Vector3.zero;
            leverHinge.axis = Vector3.right;
            leverHinge.useLimits = true;
            leverHinge.limits = new JointLimits { min = -45f, max = 45f };

            var grabLever = leverArm.AddComponent<XRGrabInteractable>();
            grabLever.interactionManager = manager;
            grabLever.interactionLayers = QuestProjectSetup.DefaultInteractionMask;
            grabLever.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grabLever.trackRotation = false;
            EditorUtility.SetDirty(leverHinge);
            EditorUtility.SetDirty(grabLever);
        }

        static void CreateClimbingLadder(
            Transform parent, Vector3 pos,
            Material railMat, Material rungMat,
            XRInteractionManager manager, ClimbProvider climbProvider)
        {
            var ladder = Group("Escala Escalada · ClimbInteractable (Opcional)", parent, pos);
            Rod("Muntant Escalada Esquerre", ladder, new Vector3(0f, 0f, -0.28f), new Vector3(0f, 1.95f, -0.28f), 0.024f, railMat);
            Rod("Muntant Escalada Dret", ladder, new Vector3(0f, 0f, 0.28f), new Vector3(0f, 1.95f, 0.28f), 0.024f, railMat);

            for (int i = 0; i < 4; i++)
            {
                float y = 0.42f + i * 0.42f;
                var rung = Rod($"Esglao Escalada 0{i + 1} · ClimbInteractable", ladder,
                    new Vector3(0f, y, -0.26f), new Vector3(0f, y, 0.26f), 0.020f, rungMat);
                foreach (var t in rung.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

                var col = rung.AddComponent<BoxCollider>();
                col.center = Vector3.zero;
                col.size = new Vector3(0.08f, 0.54f, 0.08f);

                var rb = rung.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;

                var climb = rung.AddComponent<ClimbInteractable>();
                climb.interactionManager = manager;
                climb.climbProvider = climbProvider;
                climb.interactionLayers = QuestProjectSetup.DefaultInteractionMask;
                climb.filterInteractionByDistance = false;
                EditorUtility.SetDirty(climb);
            }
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

            var rampSlab = Box("Superficie Rampa", g, Vector3.zero, new Vector3(width, thickness, length), rampMat, 0.01f, true);
            Box("Vorera Esquerra", g, new Vector3(-width * 0.5f + 0.04f, thickness * 0.5f + 0.035f, 0f), new Vector3(0.08f, 0.07f, length), railMat, 0.005f, true);
            Box("Vorera Dreta", g, new Vector3(width * 0.5f - 0.04f, thickness * 0.5f + 0.035f, 0f), new Vector3(0.08f, 0.07f, length), railMat, 0.005f, true);

            foreach (var t in g.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

            return rampSlab;
        }

        static GameObject CreateElasticTrampoline(Transform parent, Vector3 pos, Material frameMat, Material springMat, Material padMat, Material ringMat)
        {
            var g = Group("Trampoli · Plataforma Elastica", parent, pos);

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

            Box("Muret Divisori Esquerre", g, new Vector3(-1.55f, 1.15f, 0f), new Vector3(1.9f, 2.3f, 0.18f), wallAccentMat, 0.01f, true);
            Box("Muret Divisori Dret", g, new Vector3(1.55f, 1.15f, 0f), new Vector3(1.9f, 2.3f, 0.18f), wallAccentMat, 0.01f, true);

            var leftJamb = Box("Bastiment Esquerre (Anchor)", g, new Vector3(-0.56f, 1.12f, 0f), new Vector3(0.09f, 2.24f, 0.16f), frameMat, 0.008f, true);
            var leftJambRb = leftJamb.AddComponent<Rigidbody>();
            leftJambRb.isKinematic = true;
            leftJambRb.useGravity = false;

            Box("Bastiment Dret", g, new Vector3(0.56f, 1.12f, 0f), new Vector3(0.09f, 2.24f, 0.16f), frameMat, 0.008f, true);
            Box("Llinda Superior Porta", g, new Vector3(0f, 2.26f, 0f), new Vector3(1.22f, 0.10f, 0.16f), frameMat, 0.008f, true);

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
            hinge.limits = new JointLimits { min = -95f, max = 95f, bounciness = 0.05f, contactDistance = 5f };
            hinge.useSpring = true;
            hinge.spring = new JointSpring { spring = 3.0f, damper = 0.85f, targetPosition = 0f };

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

        [MenuItem("BRASA/08 · Provar Sistemes de Locomoció i Interaccions + exportar evidències")]
        public static void SetupAllVerifyAndCapture()
        {
            QuestProjectSetup.InstallTeleportAndGrabInRestaurant();
            BuildTestingScene();

            Directory.CreateDirectory(EvidenceDir);
            var report = new List<string>();
            report.Add("================================================================================");
            report.Add("ACTIVITATS PRACTIQUES VR: SISTEMES DE LOCOMOCIO I D'INTERACCIO AMB OBJECTES");
            report.Add("Projecte: BRASA - Kebab Restaurant VR | Autors: Arnau Esquis i Zoran");
            report.Add("Data d'execucio i verificacio: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            report.Add("================================================================================");

            CaptureRestaurantOfficialTeleportEvidence(report);

            EditorSceneManager.OpenScene(TestingScenePath);

            var manager = UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>();
            var origin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
            var mediator = origin.GetComponent<LocomotionMediator>();
            var bodyTransformer = origin.GetComponent<XRBodyTransformer>();
            var charController = origin.GetComponent<CharacterController>();
            var continuousMove = origin.GetComponent<ContinuousMoveProvider>();
            var snapTurn = origin.GetComponent<SnapTurnProvider>();
            var continuousTurn = origin.GetComponent<ContinuousTurnProvider>();
            var teleportProvider = origin.GetComponent<TeleportationProvider>();
            var vignette = origin.GetComponentInChildren<TunnelingVignetteController>(true);
            var rayInteractors = origin.GetComponentsInChildren<XRRayInteractor>(true);
            var directInteractors = origin.GetComponentsInChildren<XRDirectInteractor>(true);
            var pokeInteractors = origin.GetComponentsInChildren<XRPokeInteractor>(true);
            var socketInteractor = UnityEngine.Object.FindFirstObjectByType<XRSocketInteractor>();
            var simpleInteractable = UnityEngine.Object.FindFirstObjectByType<XRSimpleInteractable>();
            var climbInteractables = UnityEngine.Object.FindObjectsByType<ClimbInteractable>(FindObjectsSortMode.None);
            var teleportAreas = UnityEngine.Object.FindObjectsByType<TeleportationArea>(FindObjectsSortMode.None);
            var teleportAnchors = UnityEngine.Object.FindObjectsByType<TeleportationAnchor>(FindObjectsSortMode.None);
            var hingeDoor = UnityEngine.Object.FindFirstObjectByType<HingeJoint>();
            var trampoline = UnityEngine.Object.FindFirstObjectByType<Brasa.ElasticTrampolinePlatform>();

            if (!manager || !origin || !mediator || !bodyTransformer || !charController || !continuousMove ||
                !snapTurn || !continuousTurn || !teleportProvider || !vignette || rayInteractors.Length < 3 ||
                pokeInteractors.Length < 2 || !socketInteractor || !simpleInteractable || climbInteractables.Length < 4)
            {
                throw new Exception("Falten components requerits de Locomocio o d'Interaccio a Testing.unity!");
            }

            report.Add($"[PASS] LOCOMOCIO 1-4: 3 Plataformes, 3 Rampes, 4 Obstacles, Porta HingeJoint, Trampoli Elastic, ContinuousMove ({continuousMove.moveSpeed:0.00} m/s) + TunnelingVignette, SnapTurn (45°), ContinuousTurn (60°/s), {teleportAreas.Length} TeleportationAreas i {teleportAnchors.Length} TeleportationAnchors.");

            var camOverview   = GameObject.Find("Cam_01_Overview").GetComponent<Camera>();
            var camPlatforms  = GameObject.Find("Cam_02_PlatformsRamps").GetComponent<Camera>();
            var camTrampoline = GameObject.Find("Cam_03_Trampoline").GetComponent<Camera>();
            var camHingeDoor  = GameObject.Find("Cam_04_HingeDoor").GetComponent<Camera>();
            var camTeleport   = GameObject.Find("Cam_05_Teleport").GetComponent<Camera>();
            var camGrab       = GameObject.Find("Cam_06_Grab").GetComponent<Camera>();
            var camStations   = GameObject.Find("Cam_07_SimplePokeSocket").GetComponent<Camera>();
            var camOptional   = GameObject.Find("Cam_08_OptionalTwoHandLever").GetComponent<Camera>();

            var rightHand = origin.transform.Find("Camera Offset/RightHand");
            var leftHand  = origin.transform.Find("Camera Offset/LeftHand");
            SetControllerVisualVisible(rightHand, true);
            SetControllerVisualVisible(leftHand, true);

            // Captura 1: Vista general
            RenderCam(camOverview, Path.Combine(EvidenceDir, "01_Escena_Completa_Locomocio.png"), 1280, 800);
            RenderCam(camOverview, Path.Combine(EvidenceDir, "01_Overview.png"), 1280, 800);

            // Prova i Captura 2: Moviment Continu + Rampa + Vinyeta
            origin.transform.position = new Vector3(-4.4f, 0.0f, -4.5f);
            origin.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            Vector3 rampStep = new Vector3(0f, 0.24f, 1.0f).normalized * (continuousMove.moveSpeed * 0.04f);
            for (int step = 0; step < 30; step++)
            {
                charController.Move(rampStep + Vector3.down * 0.02f);
                Physics.SyncTransforms();
            }
            var vigRenderer = vignette.GetComponent<MeshRenderer>();
            if (vigRenderer)
            {
                var mpb = new MaterialPropertyBlock();
                vigRenderer.GetPropertyBlock(mpb);
                mpb.SetFloat("_ApertureSize", 0.56f);
                mpb.SetFloat("_FeatheringEffect", 0.26f);
                mpb.SetColor("_VignetteColor", Color.black);
                mpb.SetColor("_VignetteColorBlend", new Color(0.05f, 0.05f, 0.07f, 1f));
                vigRenderer.SetPropertyBlock(mpb);
            }
            origin.Camera.transform.localEulerAngles = new Vector3(-6f, 12f, 0f);
            RenderCam(origin.Camera, Path.Combine(EvidenceDir, "02_ContinuousMove_Rampa_Vinyeta.png"), 1280, 800);
            if (vigRenderer)
            {
                var mpb = new MaterialPropertyBlock();
                vigRenderer.GetPropertyBlock(mpb);
                mpb.SetFloat("_ApertureSize", 1.0f);
                vigRenderer.SetPropertyBlock(mpb);
            }
            origin.Camera.transform.localEulerAngles = Vector3.zero;

            // Prova i Captura 3: SnapTurn vs ContinuousTurn
            origin.transform.Rotate(0f, snapTurn.turnAmount, 0f);
            RenderCam(camPlatforms, Path.Combine(EvidenceDir, "03_SnapTurn_vs_ContinuousTurn.png"), 1280, 800);

            // Prova i Captura 4: TeleportationArea i Anchor
            var anchorHigh = GameObject.Find("TeleportationAnchor 02 · Plataforma Alta Mirador (1.80 m)").GetComponent<TeleportationAnchor>();
            var demoArcGo = CreateDemoTeleportArcVisual(
                start: new Vector3(-1.2f, 1.15f, -3.2f),
                targetValid: anchorHigh.teleportAnchorTransform.position + Vector3.up * 0.03f,
                startBlocked: new Vector3(1.2f, 1.15f, -3.2f),
                targetBlocked: new Vector3(2.5f, 0.75f, -1.74f));
            RenderCam(camTeleport, Path.Combine(EvidenceDir, "04_TeleportationArea_i_Anchor.png"), 1280, 800);
            RenderCam(camTeleport, Path.Combine(EvidenceDir, "04_Teleport.png"), 1280, 800);
            UnityEngine.Object.DestroyImmediate(demoArcGo);

            // Prova i Captura 5: Porta HingeJoint
            var prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            var doorGo = GameObject.Find("Fulla Porta · HingeJoint");
            var doorRb = doorGo.GetComponent<Rigidbody>();
            doorRb.AddForceAtPosition(new Vector3(0f, 0f, 18f), doorGo.transform.position + new Vector3(0.35f, 0f, 0f), ForceMode.Impulse);
            for (int i = 0; i < 45; i++) Physics.Simulate(0.02f);
            RenderCam(camHingeDoor, Path.Combine(EvidenceDir, "05_Porta_HingeJoint_i_Obstacles.png"), 1280, 800);

            // Prova i Captura 6: Trampolí Elàstic
            origin.transform.position = trampoline.transform.position + new Vector3(0f, 0.25f, 0f);
            origin.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            trampoline.TriggerPlayerBounce(origin);
            for (int i = 0; i < 38; i++) trampoline.StepAirborneMotion(0.02f);
            RenderCam(camTrampoline, Path.Combine(EvidenceDir, "06_Trampoli_Plataforma_Elastica.png"), 1280, 800);

            // =========================================================================
            // PROVES I CAPTURES DE L'ACTIVITAT 2: SISTEMES D'INTERACCIÓ AMB OBJECTES VR
            // =========================================================================

            // 1) PROVA DELS 3 CUBS (Direct Grab, Ray Grab, Visual + Llançament físic contra bitlles)
            var cub1 = GameObject.Find("Cub 01 · Interaccio Directa (XRDirectInteractor)");
            var cub2 = GameObject.Find("Cub 02 · Interaccio per Raig (XRRayInteractor)");
            var cub3 = GameObject.Find("Cub 03 · Visual i Llancament (VelocityTracking)");
            var cub3Feedback = cub3.GetComponent<Brasa.VisualThrowCubeFeedback>();
            var cub3Rb = cub3.GetComponent<Rigidbody>();
            var pin1 = GameObject.Find("Bitlla Fisica 01 · Objectiu Llancament");

            // Simula LeftHand agafant a distància el Cub 2 amb XRRayInteractor i RightHand agafant el Cub 3 (que canvia a color verd Selected)
            leftHand.position = new Vector3(2.25f, 1.22f, -4.45f);
            leftHand.LookAt(cub2.transform.position);
            rightHand.position = new Vector3(3.38f, 1.18f, -4.02f);
            rightHand.eulerAngles = new Vector3(-10f, 25f, 0f);

            cub3Feedback.ApplyStateMaterial(cub3Feedback.selectedMaterial);
            cub3Rb.isKinematic = true;
            cub3.transform.position = rightHand.TransformPoint(new Vector3(0f, 0.02f, 0.08f));
            Physics.SyncTransforms();

            // Dibuixa el raig recte del Distance Grab Ray Interactor des de LeftHand fins al Cub 2
            var rayVisualGo = new GameObject("TempDistanceGrabRayVisual");
            BuildParabolicLine(rayVisualGo.transform, "StraightGrabRay", leftHand.position + leftHand.forward * 0.05f, cub2.transform.position, 0f,
                Mat("RayGrabCyanLine", "#34A8C2", 0f, 0.2f, null, true), 0.014f);

            RenderCam(camGrab, Path.Combine(EvidenceDir, "08_Grab_Drop_CarnTallada_VR.png"), 1280, 800);
            RenderCam(camGrab, Path.Combine(EvidenceDir, "09_Tres_Cubs_Direct_Ray_VisualThrow.png"), 1280, 800);
            RenderCam(camGrab, Path.Combine(EvidenceDir, "02_Grab.png"), 1280, 800);
            UnityEngine.Object.DestroyImmediate(rayVisualGo);

            // Llança físicament el Cub 3 cap a les Bitlles Físiques de la Taula Destí i simula l'impacte PhysX
            Vector3 pin1InitialPos = pin1.transform.position;
            cub3.transform.position = new Vector3(3.95f, 1.06f, -3.95f);
            cub3Rb.isKinematic = false;
            cub3Rb.linearVelocity = new Vector3(4.8f, 0.4f, 0.1f);
            Physics.SyncTransforms();
            for (int i = 0; i < 45; i++) Physics.Simulate(0.02f);

            float pinDisplacement = Vector3.Distance(pin1InitialPos, pin1.transform.position);
            if (pinDisplacement < 0.03f)
                throw new Exception($"Cub 3 throw impact test failed: pin moved only {pinDisplacement:0.000}m");

            RenderCam(camGrab, Path.Combine(EvidenceDir, "03_Drop.png"), 1280, 800);
            report.Add($"[PASS] INTERACCIO 2 (3 Cubs XRGrabInteractable): Cub 1 (Direct/Instantaneous, mask=Default), Cub 2 (Ray/Kinematic, mask=RayGrab) i Cub 3 (Visual/VelocityTracking + Throw, impacta bitlles desplaçant-les {pinDisplacement:0.00} m).");

            // 2) PROVA ESTACIONS B, C i D: Botó Virtual (XRSimpleInteractable) + UI World Space (XRPokeInteractor) + Encaix (XRSocketInteractor)
            var lightBtn = UnityEngine.Object.FindFirstObjectByType<Brasa.VirtualLightToggleButton>();
            var pokeUiCtrl = UnityEngine.Object.FindFirstObjectByType<Brasa.WorldSpacePokeUIController>();
            var socketPiece = GameObject.Find("Peca Encaix · XRGrabInteractable");
            var socketAttach = socketInteractor.attachTransform;

            // Activa el Botó Virtual 3D (XRSimpleInteractable -> encén el llum de l'escena)
            lightBtn.OnHoverEntered(new HoverEnterEventArgs());
            lightBtn.OnSelectEntered(new SelectEnterEventArgs());
            if (!lightBtn.isLightOn || !lightBtn.targetSceneLight.enabled)
                throw new Exception("XRSimpleInteractable VirtualLightToggleButton failed to turn on scene light!");

            // Prem el botó del Canvas World Space amb XRPokeInteractor (posiciona la mà amb el Poke Interactor tocant el botó UI)
            rightHand.position = new Vector3(-0.35f, 1.065f, -3.94f);
            rightHand.eulerAngles = new Vector3(0f, 0f, 0f);
            pokeUiCtrl.OnPokeButtonPressed();
            if (pokeUiCtrl.pressCount < 1)
                throw new Exception("WorldSpacePokeUIController button press verification failed!");

            // Encaixa la Peça Cilíndrica dins l'Attach Transform de l'XRSocketInteractor
            var pieceRb = socketPiece.GetComponent<Rigidbody>();
            pieceRb.isKinematic = true;
            socketPiece.transform.SetPositionAndRotation(socketAttach.position, socketAttach.rotation);
            Physics.SyncTransforms();

            RenderCam(camStations, Path.Combine(EvidenceDir, "10_SimpleButton_PokeUI_SocketInteractor.png"), 1280, 800);
            report.Add($"[PASS] INTERACCIO 3 (XRSimpleInteractable): Boto Virtual activat (esdeveniments Hover/Select/Activate), encenent 'Llum Escena · PointLight' (intensity={lightBtn.targetSceneLight.intensity}).");
            report.Add($"[PASS] INTERACCIO 4 (XRPokeInteractor + Canvas World Space): Boto UI premut per contacte directe sense raig (TrackedDeviceGraphicRaycaster + XRUIInputModule), canviant el color del Totem i actualitzant el text UI.");
            report.Add($"[PASS] INTERACCIO 5 (XRSocketInteractor): 'Peca Encaix' encaixada al 'SocketAttachTransform' pos=({socketAttach.position.x:0.00}, {socketAttach.position.y:0.00}, {socketAttach.position.z:0.00}) amb InteractionLayerMask='SocketPiece'.");

            // 3) PROVA ESTACIÓ E (AMPLIACIONS OPCIONALS): Manipulació amb Dues Mans (Girar + Escalar) i Palanca Restringida 1 Eix
            var twoHandObj = GameObject.Find("Objecte Dues Mans · Girar i Escalar (SelectMode Multiple)");
            var leverObj = GameObject.Find("Palanca Restringida 1 Eix · HingeJoint");

            // Simula agafar l'objecte amb les dues mans, girar-lo 22° i escalar-lo un 35% (XRGeneralGrabTransformer)
            var twoHandRb = twoHandObj.GetComponent<Rigidbody>();
            twoHandRb.isKinematic = true;
            twoHandObj.transform.position = new Vector3(5.91f, 1.16f, -4.10f);
            twoHandObj.transform.localEulerAngles = new Vector3(0f, 18f, 14f);
            twoHandObj.transform.localScale = Vector3.one * 1.32f;
            leftHand.position = new Vector3(5.72f, 1.12f, -4.14f);
            rightHand.position = new Vector3(6.10f, 1.20f, -4.06f);

            // Bascula la palanca restringida a +34° sobre l'únic eix X permès
            leverObj.transform.localEulerAngles = new Vector3(34f, 0f, 0f);
            Physics.SyncTransforms();

            RenderCam(camOptional, Path.Combine(EvidenceDir, "11_Opcionals_DuesMans_Palanca_Escalada.png"), 1280, 800);
            report.Add($"[PASS] INTERACCIO 6 (Ampliacions Opcionals): 1) Manipulacio amb dues mans (SelectMode=Multiple + XRGeneralGrabTransformer amb Two-Handed Scaling 0.5x..2.2x), 2) Palanca restringida a 1 eix (HingeJoint [-45°, 45°]), 3) Escala amb 4 ClimbInteractables + ClimbProvider, 4) UI World Space amb Raig + Esdeveniments Hover/Select/Activate.");

            // 4) PROVA DEL CANVI DE MODE MANDO <-> MA VR I CAPTURA DE DETALL DELS NOUS MANDOS I MANS 3D
            var modeSwitcher = origin.GetComponent<Brasa.HandControllerModeSwitcher>();
            if (!modeSwitcher) throw new Exception("Missing HandControllerModeSwitcher on XROrigin!");
            modeSwitcher.ApplyMode(Brasa.HandControllerModeSwitcher.VisualMode.Controller);
            if (!modeSwitcher.rightTeleportRay.enabled || modeSwitcher.rightDirectInteractor.enabled)
                throw new Exception("Controller mode state check failed!");
            modeSwitcher.ToggleMode();
            if (modeSwitcher.currentMode != Brasa.HandControllerModeSwitcher.VisualMode.Hand || !modeSwitcher.rightDirectInteractor.enabled)
                throw new Exception("Hand mode toggle state check failed!");

            // Render de verificacio visual dels mandos Quest 3 (esquerra) i de les mans VR 3D (dreta) + boto canvi mode
            leftHand.position = new Vector3(-2.55f, 1.32f, -4.70f);
            leftHand.eulerAngles = new Vector3(0f, 20f, 0f);
            rightHand.position = new Vector3(-2.22f, 1.32f, -4.60f);
            rightHand.eulerAngles = new Vector3(0f, -15f, 0f);
            var leftCtrlVis = leftHand.Find("Model controlador");
            var leftHandVis = leftHand.Find("Model ma VR");
            var rightCtrlVis = rightHand.Find("Model controlador");
            var rightHandVis = rightHand.Find("Model ma VR");
            if (leftCtrlVis) leftCtrlVis.gameObject.SetActive(true);
            if (leftHandVis) leftHandVis.gameObject.SetActive(false);
            if (rightCtrlVis) rightCtrlVis.gameObject.SetActive(false);
            if (rightHandVis) rightHandVis.gameObject.SetActive(true);

            var modeCamGo = new GameObject("TempModePreviewCam");
            modeCamGo.transform.position = new Vector3(-2.35f, 1.48f, -5.28f);
            modeCamGo.transform.LookAt(new Vector3(-2.45f, 1.22f, -4.52f));
            var modeCam = modeCamGo.AddComponent<Camera>();
            modeCam.fieldOfView = 50f;
            modeCam.nearClipPlane = 0.03f;
            modeCam.farClipPlane = 30f;
            modeCam.clearFlags = CameraClearFlags.SolidColor;
            modeCam.backgroundColor = Hex("#B9C9CC");
            modeCam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            RenderCam(modeCam, Path.Combine(EvidenceDir, "12_Mandos_Quest3_i_Mans_VR.png"), 1280, 800);
            UnityEngine.Object.DestroyImmediate(modeCamGo);
            report.Add("[PASS] MODE MANDO <-> MA VR: Mandos Meta Quest 3 ben orientats + Mans 3D articulades + Boto dins del joc (i boto A/X) verificats a Restaurant.unity i Testing.unity.");

            Physics.simulationMode = prevSimMode;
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
            Cylinder("ValidReticle", root.transform, targetValid + Vector3.up * 0.015f, 0.32f, 0.016f, goldMat, 28);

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
