using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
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
using UnityEngine.XR.Interaction.Toolkit.UI;
using Unity.XR.CoreUtils;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    public static class QuestProjectSetup
    {
        public const int DefaultInteractionLayer = 0;
        public const int TeleportInteractionLayer = 1;
        public const int RayGrabInteractionLayer = 2;
        public const int SocketInteractionLayer = 3;
        public const int DefaultInteractionMask = 1 << DefaultInteractionLayer;
        public const int TeleportInteractionMask = 1 << TeleportInteractionLayer;
        public const int RayGrabInteractionMask = 1 << RayGrabInteractionLayer;
        public const int SocketInteractionMask = 1 << SocketInteractionLayer;
        public const string XriInputActionsPath = "Assets/Kebab/Input/XRI Default Input Actions.inputactions";
        public const string VignettePrefabPath = "Assets/Kebab/Art/TunnelingVignette/TunnelingVignette.prefab";
        public const string VignetteMatPath = "Assets/Kebab/Art/TunnelingVignette/TunnelingVignette.mat";
        public const string VignetteMeshPath = "Assets/Kebab/Art/TunnelingVignette/TunnelingVignetteHemisphere.fbx";

        [MenuItem("BRASA/02 · Configurar Quest 3 i Link")]
        public static void Configure()
        {
            PlayerSettings.companyName="Arnau i Zoran";PlayerSettings.productName="BRASA - Kebab Restaurant";PlayerSettings.bundleVersion="0.2.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.arnauzoran.brasakebab");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.androidTVCompatibility=false;PlayerSettings.Android.minifyRelease=false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.Vulkan});
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D11});
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
            PlayerSettings.runInBackground=true;PlayerSettings.stereoRenderingPath=StereoRenderingPath.Instancing;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android,ManagedStrippingLevel.Low);
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android,true);
            EditorUserBuildSettings.androidBuildSubtarget=MobileTextureSubtarget.ASTC;
            EditorUserBuildSettings.buildAppBundle=false;
            var player=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            player.FindProperty("activeInputHandler").intValue=1;player.ApplyModifiedPropertiesWithoutUndo();

            EnsureTeleportInteractionLayer();

            if(!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,out XRGeneralSettingsPerBuildTarget all))
            {
                all=ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(all,Root+"/Settings/XRGeneralSettings.asset");EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey,all,true);
            }
            foreach(var target in new[]{BuildTargetGroup.Standalone,BuildTargetGroup.Android})
            {
                if(!all.HasSettingsForBuildTarget(target))all.CreateDefaultSettingsForBuildTarget(target);
                if(!all.HasManagerSettingsForBuildTarget(target))all.CreateDefaultManagerSettingsForBuildTarget(target);
                var general=all.SettingsForBuildTarget(target);general.InitManagerOnStart=true;
                var manager=general.Manager;manager.automaticLoading=true;manager.automaticRunning=true;
                if(!XRPackageMetadataStore.AssignLoader(manager,typeof(OpenXRLoader).FullName,target))throw new Exception("Cannot assign OpenXR loader to "+target);
                var settings=EnsureOpenXRSettings(target);FeatureHelpers.RefreshFeatures(target);
                settings.renderMode=OpenXRSettings.RenderMode.SinglePassInstanced;
                if(target==BuildTargetGroup.Android)settings.latencyOptimization=OpenXRSettings.LatencyOptimization.PrioritizeInputPolling;
                foreach(var f in settings.GetFeatures())
                {
                    f.enabled=f is OculusTouchControllerProfile||f is MetaQuestTouchPlusControllerProfile||(target==BuildTargetGroup.Android&&f is MetaQuestFeature);
                    EditorUtility.SetDirty(f);
                }
                EditorUtility.SetDirty(settings);EditorUtility.SetDirty(manager);EditorUtility.SetDirty(general);
            }
            EditorUtility.SetDirty(all);AssetDatabase.SaveAssets();Debug.Log("BRASA_XR_CONFIGURED: Android + Windows OpenXR, Quest 3 Touch Plus, ARM64/IL2CPP/Vulkan.");
        }

        public static void EnsureTeleportInteractionLayer()
        {
            var settingsType = typeof(InteractionLayerMask).Assembly.GetType("UnityEngine.XR.Interaction.Toolkit.InteractionLayerSettings", false);
            if (settingsType == null) return;
            var instanceProp = settingsType.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var settingsObj = instanceProp?.GetValue(null) as ScriptableObject;
            if (!settingsObj) return;

            var so = new SerializedObject(settingsObj);
            var layersProp = so.FindProperty("m_LayerNames");
            if (layersProp != null && layersProp.isArray && layersProp.arraySize > SocketInteractionLayer)
            {
                bool changed = false;
                (int idx, string name)[] desired =
                {
                    (DefaultInteractionLayer, "Default"),
                    (TeleportInteractionLayer, "Teleport"),
                    (RayGrabInteractionLayer, "RayGrab"),
                    (SocketInteractionLayer, "SocketPiece")
                };
                foreach (var (idx, name) in desired)
                {
                    var elem = layersProp.GetArrayElementAtIndex(idx);
                    if (elem.stringValue != name)
                    {
                        elem.stringValue = name;
                        changed = true;
                    }
                }
                if (changed)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(settingsObj);
                }
            }
        }

        static OpenXRSettings EnsureOpenXRSettings(BuildTargetGroup group)
        {
            var type=typeof(FeatureHelpers).Assembly.GetType("UnityEditor.XR.OpenXR.OpenXRPackageSettings",true);
            var package=(ScriptableObject)type.GetMethod("GetOrCreateInstance",BindingFlags.Static|BindingFlags.Public).Invoke(null,null);
            var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if(settings)return settings;
            var dictionary=(Dictionary<BuildTargetGroup,OpenXRSettings>)type.GetField("Settings",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(package);
            settings=ScriptableObject.CreateInstance<OpenXRSettings>();settings.name=group.ToString();dictionary[group]=settings;
            AssetDatabase.AddObjectToAsset(settings,package);EditorUtility.SetDirty(package);AssetDatabase.SaveAssets();return settings;
        }

        /// <summary>
        /// Crea l'XR Origin del joc principal (Restaurant.unity): nomes teletransport oficial d'XRI + Grab,
        /// SENSE gir artificial (Snap/Continuous Turn) i SENSE moviment continu ni vinyeta.
        /// </summary>
        public static void CreateRig()
        {
            EnsureTeleportInteractionLayer();
            var rig=Group("XR Origin · Quest 3 · teleport",null,new(0,0,-3.8f));
            var offset=Group("Camera Offset",rig);
            var cameraObject=Group("Main Camera",offset,new(0,1.65f,0)).gameObject;cameraObject.tag="MainCamera";
            var camera=cameraObject.AddComponent<Camera>();camera.nearClipPlane=.05f;camera.farClipPlane=60;camera.fieldOfView=78;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Hex("#A8B9BC");cameraObject.AddComponent<AudioListener>();camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            Track(cameraObject,"<XRHMD>/centerEyePosition","<XRHMD>/centerEyeRotation","<XRHMD>/trackingState");
            var origin=rig.gameObject.AddComponent<XROrigin>();origin.Camera=camera;origin.CameraFloorOffsetObject=offset.gameObject;origin.CameraYOffset=1.65f;origin.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.Floor;
            Transform leftHand=null,rightHand=null;
            foreach(var hand in new[]{"LeftHand","RightHand"})
            {
                var controller=Group(hand,offset);Track(controller.gameObject,$"<XRController>{{{hand}}}/devicePosition",$"<XRController>{{{hand}}}/deviceRotation",$"<XRController>{{{hand}}}/trackingState");
                if(hand=="LeftHand")leftHand=controller;else rightHand=controller;
            }

            // Configura nomes el teletransport oficial XRI i els interactors de Grab (sense moviment continu ni gir artificial)
            ConfigureOfficialXRLocomotion(origin, leftHand, rightHand, includeContinuousMoveTurnAndVignette: false);
            AttachXRGrabInteractors(origin,leftHand,rightHand);
            RebuildControllerAndHandVisuals(origin, leftHand, rightHand);
            PrefabUtility.SaveAsPrefabAsset(rig.gameObject,Root+"/Prefabs/Quest3TrackingRig.prefab");
        }

        /// <summary>
        /// Reconstrueix els models 3D dels mandos Meta Quest 3 (ben orientats a la posicio OpenXR Grip Pose,
        /// amb empunyadura inclinada, placa negra superior, joystick, botons A/B o X/Y, trigger i grip)
        /// i els models 3D de les mans VR (palmell, puny, 4 dits articulats i polze) i connecta el
        /// component HandControllerModeSwitcher per canviar de Mando a Ma dins del joc.
        /// </summary>
        public static Brasa.HandControllerModeSwitcher RebuildControllerAndHandVisuals(XROrigin origin, Transform leftHand, Transform rightHand)
        {
            leftHand = leftHand ? leftHand : origin.transform.Find("Camera Offset/LeftHand");
            rightHand = rightHand ? rightHand : origin.transform.Find("Camera Offset/RightHand");

            var shellMat   = Mat("Controller pearl", "#E5E4DF", 0.06f, 0.35f);
            var darkMat    = Mat("Controller charcoal", "#23282B", 0.12f, 0.32f);
            var btnMat     = Mat("Controller button", "#15181A", 0.15f, 0.45f);
            var accentMat  = Mat("Controller accent", "#C5C7C4", 0.2f, 0.5f);
            var skinMat    = Mat("VR hand skin", "#DFB495", 0.0f, 0.18f);
            var cuffMat    = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Enamel oxblood.mat") ?? Mat("Enamel oxblood", "#84383F", 0.1f, 0.32f);
            var trimMat    = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Powder coated charcoal.mat") ?? Mat("Powder coated charcoal", "#263333", 0.25f, 0.3f);

            Brasa.TrackedControllerVisual leftVis = null;
            Brasa.TrackedControllerVisual rightVis = null;

            foreach (var (handT, isLeft) in new[] { (leftHand, true), (rightHand, false) })
            {
                if (!handT) continue;
                float side = isLeft ? -1f : 1f; // -1 esquerra, +1 dreta

                foreach (var oldName in new[] { "Model controlador", "Model ma VR" })
                {
                    var old = handT.Find(oldName);
                    if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
                }

                // -----------------------------------------------------------------
                // 1. MODEL MANDO META QUEST 3 / 3S TOUCH PLUS (ben rotat en OpenXR)
                // En OpenXR Grip Pose: +Z = endavant (gallet), +Y = amunt (placa), +X = dreta
                // -----------------------------------------------------------------
                var ctrlRoot = Group("Model controlador", handT, Vector3.zero);

                // Empunyadura ergonomica inclinada cap avall i enrere (+26 graus en X)
                var gripPivot = Group("Empunyadura Pivot", ctrlRoot, new Vector3(0f, -0.028f, -0.014f));
                gripPivot.localEulerAngles = new Vector3(26f, 0f, -side * 5f);
                Lathe("Empunyadura Q3", gripPivot, Vector3.zero, new[]
                {
                    new Vector2(0.015f, -0.068f),
                    new Vector2(0.019f, -0.042f),
                    new Vector2(0.022f, -0.008f),
                    new Vector2(0.024f,  0.024f),
                    new Vector2(0.020f,  0.040f)
                }, shellMat, 22, true, "Quest3Grip");

                // Boto Grip lateral interior (dit del mig)
                var gripBtn = Box("Boto Grip", gripPivot, new Vector3(-side * 0.019f, 0.004f, 0.006f), new Vector3(0.010f, 0.028f, 0.016f), darkMat, 0.004f);
                gripBtn.transform.localEulerAngles = new Vector3(0f, 0f, side * 10f);

                // Gallet frontal (Index Trigger) mirant cap endavant (+Z)
                var triggerPivot = Group("Gallet Trigger", ctrlRoot, new Vector3(0f, -0.010f, 0.024f));
                triggerPivot.localEulerAngles = new Vector3(32f, 0f, 0f);
                Box("Trigger Palanca", triggerPivot, Vector3.zero, new Vector3(0.018f, 0.028f, 0.012f), darkMat, 0.005f);

                // Capcal superior Touch Plus inclinat cap als ulls de l'usuari (-20 graus en X)
                var headPivot = Group("Capcal Q3", ctrlRoot, new Vector3(side * 0.004f, 0.022f, 0.018f));
                headPivot.localEulerAngles = new Vector3(-20f, 0f, -side * 6f);

                // Carcassa blanca arrodonida + placa negra superior
                Box("Carcassa Capcal", headPivot, new Vector3(0f, -0.006f, 0f), new Vector3(0.068f, 0.026f, 0.072f), shellMat, 0.012f);
                Cylinder("Placa Superior Negra", headPivot, new Vector3(0f, 0.008f, 0.002f), 0.031f, 0.005f, darkMat, 24);

                // Joystick (costat interior del polze)
                Cylinder("Base Joystick", headPivot, new Vector3(-side * 0.011f, 0.013f, 0.008f), 0.005f, 0.009f, btnMat, 14);
                Cylinder("Capcal Joystick", headPivot, new Vector3(-side * 0.011f, 0.019f, 0.008f), 0.0095f, 0.004f, btnMat, 16);

                // Dos botons principals (A/B a la dreta, X/Y a l'esquerra)
                Cylinder("Boto Primari A_X", headPivot, new Vector3(side * 0.012f, 0.012f, -0.005f), 0.0055f, 0.005f, accentMat, 14);
                Cylinder("Boto Secundari B_Y", headPivot, new Vector3(side * 0.017f, 0.012f, 0.009f), 0.0055f, 0.005f, btnMat, 14);

                // Boto Menu / Meta
                Cylinder("Boto Menu", headPivot, new Vector3(-side * 0.005f, 0.0115f, -0.014f), 0.0042f, 0.003f, btnMat, 12);

                foreach (var t in ctrlRoot.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

                // -----------------------------------------------------------------
                // 2. MODEL MA VR 3D (orientacio natural de presa OpenXR + dits articulats)
                // -side * 62 graus en Z posa el palmell cap endins i el polze a dalt (+Y)
                // -----------------------------------------------------------------
                var handRoot = Group("Model ma VR", handT, new Vector3(0f, 0f, 0.010f));
                handRoot.localEulerAngles = new Vector3(10f, 0f, -side * 62f);

                // Puny / maniga uniforme BRASA al canell
                Box("Maniga Uniforme", handRoot, new Vector3(0f, 0f, -0.088f), new Vector3(0.068f, 0.044f, 0.048f), cuffMat, 0.016f);
                Box("Vora Puny", handRoot, new Vector3(0f, 0f, -0.062f), new Vector3(0.064f, 0.040f, 0.012f), trimMat, 0.005f);

                // Palmell arrodonit
                Box("Palmell", handRoot, new Vector3(0f, 0f, -0.012f), new Vector3(0.076f, 0.024f, 0.084f), skinMat, 0.010f);

                // 4 dits articulats amb pivot als artells (Index, Mig, Anular, Petit)
                var fingerPivots = new Transform[4];
                float[] xOffsets = { -side * 0.026f, -side * 0.008f, side * 0.010f, side * 0.027f };
                float[] lengths  = { 0.066f, 0.074f, 0.068f, 0.054f };
                float[] widths   = { 0.015f, 0.0155f, 0.0145f, 0.013f };
                string[] fNames  = { "Dit Index", "Dit Mig", "Dit Anular", "Dit Petit" };

                for (int i = 0; i < 4; i++)
                {
                    var pivot = Group(fNames[i] + " Pivot", handRoot, new Vector3(xOffsets[i], 0.001f, 0.028f));
                    // Lleugera curvatura natural en repos
                    pivot.localEulerAngles = new Vector3(12f, 0f, 0f);
                    float len = lengths[i];
                    float w = widths[i];
                    Box(fNames[i] + " Falange1", pivot, new Vector3(0f, 0f, len * 0.28f), new Vector3(w, w * 0.92f, len * 0.56f), skinMat, w * 0.38f);
                    var tip = Box(fNames[i] + " Falange2", pivot, new Vector3(0f, -0.004f, len * 0.72f), new Vector3(w * 0.9f, w * 0.85f, len * 0.48f), skinMat, w * 0.36f);
                    tip.transform.localEulerAngles = new Vector3(14f, 0f, 0f);
                    fingerPivots[i] = pivot;
                }

                // Polze oposable al lateral interior
                var thumbPivot = Group("Polze Pivot", handRoot, new Vector3(-side * 0.036f, -0.003f, -0.012f));
                thumbPivot.localEulerAngles = new Vector3(8f, -side * 24f, -side * 16f);
                Box("Polze Falange1", thumbPivot, new Vector3(0f, 0f, 0.018f), new Vector3(0.018f, 0.016f, 0.034f), skinMat, 0.007f);
                var thumbTip = Box("Polze Falange2", thumbPivot, new Vector3(0f, -0.003f, 0.042f), new Vector3(0.016f, 0.015f, 0.026f), skinMat, 0.006f);
                thumbTip.transform.localEulerAngles = new Vector3(12f, 0f, 0f);

                foreach (var t in handRoot.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

                // Configura TrackedControllerVisual amb tots dos models i els pivots dels dits
                var vis = handT.GetComponent<Brasa.TrackedControllerVisual>();
                if (!vis) vis = handT.gameObject.AddComponent<Brasa.TrackedControllerVisual>();
                vis.node = isLeft ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand;
                vis.model = ctrlRoot.gameObject;
                vis.handModel = handRoot.gameObject;
                vis.fingerPivots = fingerPivots;
                vis.thumbPivot = thumbPivot;
                vis.isHandMode = false;
                ctrlRoot.gameObject.SetActive(false);
                handRoot.gameObject.SetActive(false);
                EditorUtility.SetDirty(vis);

                if (isLeft) leftVis = vis; else rightVis = vis;
            }

            // Afegeix i enllaca el HandControllerModeSwitcher a l'XROrigin
            var switcher = origin.GetComponent<Brasa.HandControllerModeSwitcher>();
            if (!switcher) switcher = origin.gameObject.AddComponent<Brasa.HandControllerModeSwitcher>();
            switcher.leftHandVisual = leftVis;
            switcher.rightHandVisual = rightVis;
            switcher.leftDirectInteractor = leftHand ? leftHand.GetComponent<XRDirectInteractor>() : null;
            switcher.rightDirectInteractor = rightHand ? rightHand.GetComponent<XRDirectInteractor>() : null;
            var rightTp = rightHand ? rightHand.Find("Teleport Ray Interactor") : null;
            switcher.rightTeleportRay = rightTp ? rightTp.GetComponent<XRRayInteractor>() : null;
            switcher.currentMode = Brasa.HandControllerModeSwitcher.VisualMode.Controller;
            EditorUtility.SetDirty(switcher);
            return switcher;
        }

        /// <summary>
        /// Crea un boto dins del joc (fisic 3D + pantalla World Space) per canviar entre Mode Mando i Mode Ma VR.
        /// Funciona apuntant amb el raig (RightHand), tocant-lo amb la ma VR, prement-lo amb Poke o amb el boto A/X del mando.
        /// </summary>
        public static GameObject CreateInGameModeSwitchButton(
            Transform parent,
            Vector3 position,
            float yawDegrees,
            Brasa.HandControllerModeSwitcher switcher,
            XRInteractionManager manager,
            bool withPedestal)
        {
            var root = Group("Boto Canvi Mode · Mando / Ma VR", parent, position);
            root.localEulerAngles = new Vector3(0f, yawDegrees, 0f);

            var baseMat  = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Powder coated charcoal.mat") ?? Mat("Powder coated charcoal", "#263333");
            var steelMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Brushed stainless steel.mat") ?? Mat("Brushed stainless steel", "#AFBABC");
            var goldMat  = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Mustard shell.mat") ?? Mat("Mustard shell", "#DDA83F");
            var greenMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Fresh lettuce.mat") ?? Mat("Fresh lettuce", "#79A74C");

            float topY = 0f;
            if (withPedestal)
            {
                Box("Pedestal Canvi Mode", root, new Vector3(0f, 0.44f, 0f), new Vector3(0.42f, 0.88f, 0.38f), baseMat, 0.014f, true);
                topY = 0.88f;
            }

            // Base de la consola del boto
            Box("Base Consola Mode", root, new Vector3(0f, topY + 0.03f, 0f), new Vector3(0.34f, 0.06f, 0.24f), steelMat, 0.01f, true);

            // Boto 3D clicable amb XRSimpleInteractable (compatible amb Default, Teleport i RayGrab per poder-lo premer sempre)
            var btnGo = Group("Boto 3D · Canvi Mando a Ma", root, new Vector3(0f, topY + 0.075f, -0.02f)).gameObject;
            var cap = Cylinder("Capcal Boto Mode", btnGo.transform, Vector3.zero, 0.075f, 0.042f, goldMat, 24);
            foreach (var t in btnGo.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var col = btnGo.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = new Vector3(0.18f, 0.08f, 0.18f);

            var simple = btnGo.AddComponent<XRSimpleInteractable>();
            simple.interactionManager = manager;
            simple.interactionLayers = DefaultInteractionMask | TeleportInteractionMask | RayGrabInteractionMask;
            simple.selectMode = InteractableSelectMode.Single;

            var btnScript = btnGo.AddComponent<Brasa.ModeSwitchInGameButton>();
            btnScript.switcher = switcher;

            // Retol World Space clar damunt del boto
            Box("Marc Retol Mode", root, new Vector3(0f, topY + 0.24f, 0.08f), new Vector3(0.44f, 0.22f, 0.024f), baseMat, 0.006f, false);

            var canvasGo = new GameObject("Canvas Retol Mode Mando_Ma");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
            canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>().checkFor3DOcclusion = false;

            var cRect = canvasGo.GetComponent<RectTransform>();
            cRect.SetParent(root, false);
            cRect.localPosition = new Vector3(0f, topY + 0.24f, 0.065f);
            cRect.localRotation = Quaternion.identity;
            cRect.localScale = new Vector3(0.001f, 0.001f, 0.001f);
            cRect.sizeDelta = new Vector2(410f, 190f);

            var bgGo = new GameObject("Fons Retol");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRect = bgGo.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero; bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero; bgRect.offsetMax = Vector2.zero;
            bgGo.AddComponent<Image>().color = new Color(0.12f, 0.16f, 0.18f, 0.96f);

            var uiBtnGo = new GameObject("Boto UI Canvi Mode");
            uiBtnGo.transform.SetParent(bgGo.transform, false);
            var uiBtnRect = uiBtnGo.AddComponent<RectTransform>();
            uiBtnRect.anchorMin = Vector2.zero; uiBtnRect.anchorMax = Vector2.one;
            uiBtnRect.offsetMin = new Vector2(10f, 10f); uiBtnRect.offsetMax = new Vector2(-10f, -10f);
            var uiBtnImg = uiBtnGo.AddComponent<Image>();
            uiBtnImg.color = new Color(0.18f, 0.24f, 0.26f, 0.92f);
            var uiBtn = uiBtnGo.AddComponent<Button>();
            uiBtn.targetGraphic = uiBtnImg;
            btnScript.uiButton = uiBtn;

            var txtGo = new GameObject("Text Mode Actual");
            txtGo.transform.SetParent(uiBtnGo.transform, false);
            var txtRect = txtGo.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero; txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(8f, 8f); txtRect.offsetMax = new Vector2(-8f, -8f);
            var txt = txtGo.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 24;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.97f, 0.94f, 0.86f);
            txt.text = "MODE ACTUAL: MANDO\n(Teletransport)\nPrem per passar a MÀ VR";

            if (switcher)
            {
                switcher.toggleButtonRenderer = cap.GetComponent<MeshRenderer>();
                switcher.controllerModeMat = goldMat;
                switcher.handModeMat = greenMat;
                switcher.modeLabelText = txt;
                EditorUtility.SetDirty(switcher);
            }

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            EditorUtility.SetDirty(simple);
            EditorUtility.SetDirty(btnScript);
            return root.gameObject;
        }

        internal static XRInteractionManager EnsureInteractionManager()
        {
            var manager=UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>();
            if(!manager)
            {
                var go=new GameObject("XR Interaction Manager");
                manager=go.AddComponent<XRInteractionManager>();
            }
            return manager;
        }

        /// <summary>
        /// Configura els components oficials d'XR Interaction Toolkit 3.x a l'XROrigin.
        /// - Si includeContinuousMoveTurnAndVignette == false (Restaurant.unity):
        ///   Nomes activa LocomotionMediator + XRBodyTransformer + TeleportationProvider + XRRayInteractor (Teleport).
        ///   Elimina qualsevol ContinuousMoveProvider, SnapTurnProvider, ContinuousTurnProvider o TunnelingVignette.
        /// - Si includeContinuousMoveTurnAndVignette == true (Testing.unity):
        ///   Afegeix tambe CharacterController, GravityProvider, ContinuousMoveProvider, TunnelingVignetteController,
        ///   SnapTurnProvider (actiu, 45 graus) i ContinuousTurnProvider (configurat i desactivat per defecte per alternar).
        /// </summary>
        public static void ConfigureOfficialXRLocomotion(
            XROrigin origin,
            Transform leftHand,
            Transform rightHand,
            bool includeContinuousMoveTurnAndVignette)
        {
            EnsureTeleportInteractionLayer();
            var manager = EnsureInteractionManager();

            leftHand = leftHand ? leftHand : origin.transform.Find("Camera Offset/LeftHand");
            rightHand = rightHand ? rightHand : origin.transform.Find("Camera Offset/RightHand");

            // Elimina l'antic script personalitzat PointTeleportLocomotion si hi era
            var legacyTeleport = origin.GetComponent<Brasa.PointTeleportLocomotion>();
            if (legacyTeleport) UnityEngine.Object.DestroyImmediate(legacyTeleport);
            foreach (var oldChildName in new[] { "TeleportArc", "TeleportReticle" })
            {
                var oldChild = origin.transform.Find(oldChildName);
                if (oldChild) UnityEngine.Object.DestroyImmediate(oldChild.gameObject);
            }

            // 1. InputActionManager amb l'asset oficial XRI Default Input Actions
            var inputManager = origin.GetComponent<InputActionManager>();
            if (!inputManager) inputManager = origin.gameObject.AddComponent<InputActionManager>();
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(XriInputActionsPath);
            if (inputAsset)
            {
                inputManager.actionAssets = new List<InputActionAsset> { inputAsset };
            }
            EditorUtility.SetDirty(inputManager);

            // 2. XRBodyTransformer + LocomotionMediator
            var bodyTransformer = origin.GetComponent<XRBodyTransformer>();
            if (!bodyTransformer) bodyTransformer = origin.gameObject.AddComponent<XRBodyTransformer>();
            bodyTransformer.xrOrigin = origin;
            bodyTransformer.useCharacterControllerIfExists = includeContinuousMoveTurnAndVignette;
            EditorUtility.SetDirty(bodyTransformer);

            var mediator = origin.GetComponent<LocomotionMediator>();
            if (!mediator) mediator = origin.gameObject.AddComponent<LocomotionMediator>();
            EditorUtility.SetDirty(mediator);

            // 3. TeleportationProvider (sempre actiu tant a Restaurant com a Testing)
            var teleportProvider = origin.GetComponent<TeleportationProvider>();
            if (!teleportProvider) teleportProvider = origin.gameObject.AddComponent<TeleportationProvider>();
            teleportProvider.mediator = mediator;
            teleportProvider.delayTime = 0f;
            EditorUtility.SetDirty(teleportProvider);

            // 4. XRRayInteractor dedicat a Teleport nomes a una ma (RightHand, InteractionLayerMask = Teleport)
            if (leftHand)
            {
                var oldLeftTp = leftHand.Find("Teleport Ray Interactor");
                if (oldLeftTp) UnityEngine.Object.DestroyImmediate(oldLeftTp.gameObject);
            }
            ConfigureTeleportRayInteractor(rightHand, "RightHand", InteractorHandedness.Right, manager, inputAsset);

            if (!includeContinuousMoveTurnAndVignette)
            {
                // A Restaurant.unity NO volem moviment continu, ni gir artificial, ni vinyeta
                var cc = origin.GetComponent<CharacterController>();
                if (cc) UnityEngine.Object.DestroyImmediate(cc);
                var gp = origin.GetComponent<GravityProvider>();
                if (gp) UnityEngine.Object.DestroyImmediate(gp);
                var cmp = origin.GetComponent<ContinuousMoveProvider>();
                if (cmp) UnityEngine.Object.DestroyImmediate(cmp);
                var stp = origin.GetComponent<SnapTurnProvider>();
                if (stp) UnityEngine.Object.DestroyImmediate(stp);
                var ctp = origin.GetComponent<ContinuousTurnProvider>();
                if (ctp) UnityEngine.Object.DestroyImmediate(ctp);
                var clp = origin.GetComponent<ClimbProvider>();
                if (clp) UnityEngine.Object.DestroyImmediate(clp);
                foreach (var h in new[] { leftHand, rightHand })
                {
                    if (!h) continue;
                    var dRay = h.Find("Distance Grab Ray Interactor");
                    if (dRay) UnityEngine.Object.DestroyImmediate(dRay.gameObject);
                    var poke = h.Find("Poke Interactor");
                    if (poke) UnityEngine.Object.DestroyImmediate(poke.gameObject);
                }
                if (origin.Camera)
                {
                    var vig = origin.Camera.transform.Find("TunnelingVignette");
                    if (vig) UnityEngine.Object.DestroyImmediate(vig.gameObject);
                }
                return;
            }

            // --- EXCLUSIU PER A L'ESCENA DE PROVES (Testing.unity) ---

            // 5. CharacterController + GravityProvider per a moviment continu, rampes i col·lisions
            var charController = origin.GetComponent<CharacterController>();
            if (!charController) charController = origin.gameObject.AddComponent<CharacterController>();
            charController.height = 1.60f;
            charController.radius = 0.24f;
            charController.center = new Vector3(0f, 0.82f, 0f);
            charController.slopeLimit = 45f;
            charController.stepOffset = 0.25f;
            charController.skinWidth = 0.03f;
            EditorUtility.SetDirty(charController);

            var gravityProvider = origin.GetComponent<GravityProvider>();
            if (!gravityProvider) gravityProvider = origin.gameObject.AddComponent<GravityProvider>();
            gravityProvider.mediator = mediator;
            gravityProvider.useGravity = true;
            gravityProvider.updateCharacterControllerCenterEachFrame = true;
            EditorUtility.SetDirty(gravityProvider);

            // 6. ContinuousMoveProvider (Joystick esquerre, direccio relativa a la Main Camera)
            var continuousMove = origin.GetComponent<ContinuousMoveProvider>();
            if (!continuousMove) continuousMove = origin.gameObject.AddComponent<ContinuousMoveProvider>();
            continuousMove.mediator = mediator;
            continuousMove.moveSpeed = 2.65f;
            continuousMove.enableStrafe = true;
            continuousMove.enableFly = false;
            continuousMove.forwardSource = origin.Camera ? origin.Camera.transform : origin.transform;

            var leftMoveAction = new InputAction("LeftHandContinuousMove", InputActionType.Value, expectedControlType: "Vector2");
            leftMoveAction.AddBinding("<XRController>{LeftHand}/thumbstick");
            leftMoveAction.AddBinding("<XRController>{LeftHand}/primary2DAxis");
            continuousMove.leftHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
            continuousMove.leftHandMoveInput.inputAction = leftMoveAction;

            var rightMoveUnused = new InputAction("RightHandContinuousMoveUnused", InputActionType.Value, expectedControlType: "Vector2");
            continuousMove.rightHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
            continuousMove.rightHandMoveInput.inputAction = rightMoveUnused;
            EditorUtility.SetDirty(continuousMove);

            // 7. SnapTurnProvider (Joystick dret, 45 graus per impuls, sense repeticio continua, ACTIU per defecte)
            var snapTurn = origin.GetComponent<SnapTurnProvider>();
            if (!snapTurn) snapTurn = origin.gameObject.AddComponent<SnapTurnProvider>();
            snapTurn.mediator = mediator;
            snapTurn.turnAmount = 45f;
            snapTurn.debounceTime = 0.45f;
            snapTurn.enableTurnLeftRight = true;
            snapTurn.enableTurnAround = false;
            snapTurn.delayTime = 0f;
            snapTurn.enabled = true;

            var rightSnapAction = new InputAction("RightHandSnapTurn", InputActionType.Value, expectedControlType: "Vector2");
            rightSnapAction.AddBinding("<XRController>{RightHand}/thumbstick");
            rightSnapAction.AddBinding("<XRController>{RightHand}/primary2DAxis");
            snapTurn.rightHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
            snapTurn.rightHandTurnInput.inputAction = rightSnapAction;

            var leftSnapUnused = new InputAction("LeftHandSnapTurnUnused", InputActionType.Value, expectedControlType: "Vector2");
            snapTurn.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
            snapTurn.leftHandTurnInput.inputAction = leftSnapUnused;
            EditorUtility.SetDirty(snapTurn);

            // 8. ContinuousTurnProvider (Joystick dret, 60 graus/s, DESACTIVAT per defecte per evitar conflicte amb SnapTurn i poder alternar-los)
            var continuousTurn = origin.GetComponent<ContinuousTurnProvider>();
            if (!continuousTurn) continuousTurn = origin.gameObject.AddComponent<ContinuousTurnProvider>();
            continuousTurn.mediator = mediator;
            continuousTurn.turnSpeed = 60f;
            continuousTurn.enableTurnLeftRight = true;
            continuousTurn.enableTurnAround = false;
            continuousTurn.enabled = false; // Es pot activar desactivant SnapTurnProvider per comparar-los

            var rightContTurnAction = new InputAction("RightHandContinuousTurn", InputActionType.Value, expectedControlType: "Vector2");
            rightContTurnAction.AddBinding("<XRController>{RightHand}/thumbstick");
            rightContTurnAction.AddBinding("<XRController>{RightHand}/primary2DAxis");
            continuousTurn.rightHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
            continuousTurn.rightHandTurnInput.inputAction = rightContTurnAction;

            var leftContTurnUnused = new InputAction("LeftHandContinuousTurnUnused", InputActionType.Value, expectedControlType: "Vector2");
            continuousTurn.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
            continuousTurn.leftHandTurnInput.inputAction = leftContTurnUnused;
            EditorUtility.SetDirty(continuousTurn);

            // 9. TunnelingVignetteController a la Main Camera (vinculat a ContinuousMoveProvider i als TurnProviders)
            if (origin.Camera)
            {
                ConfigureTunnelingVignette(origin.Camera.transform, continuousMove, snapTurn, continuousTurn);
            }

            // 10. ClimbProvider per a l'ampliacio opcional d'escalada (ClimbInteractable)
            var climbProvider = origin.GetComponent<ClimbProvider>();
            if (!climbProvider) climbProvider = origin.gameObject.AddComponent<ClimbProvider>();
            climbProvider.mediator = mediator;
            EditorUtility.SetDirty(climbProvider);

            // 11. Interactors d'interaccio avancada a les mans (XRRayInteractor de distancia per a Cub 2 / UI + XRPokeInteractor per al Canvas World Space)
            ConfigureDistanceGrabRayInteractor(leftHand, "LeftHand", InteractorHandedness.Left, manager);
            ConfigureDistanceGrabRayInteractor(rightHand, "RightHand", InteractorHandedness.Right, manager);
            ConfigurePokeInteractor(leftHand, "LeftHand", InteractorHandedness.Left, manager);
            ConfigurePokeInteractor(rightHand, "RightHand", InteractorHandedness.Right, manager);
        }

        static void ConfigureDistanceGrabRayInteractor(
            Transform hand,
            string handTag,
            InteractorHandedness handedness,
            XRInteractionManager manager)
        {
            if (!hand) return;
            string objName = "Distance Grab Ray Interactor";
            var existing = hand.Find(objName);
            if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var rayGo = new GameObject(objName);
            rayGo.transform.SetParent(hand, false);
            rayGo.transform.localPosition = new Vector3(0f, 0.008f, 0.045f);
            rayGo.transform.localRotation = Quaternion.identity;

            var lr = rayGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.008f;
            lr.numCapVertices = 4;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var lineMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Ceramic ivory.mat")
                          ?? Mat("Ceramic ivory", "#F3E9D4");
            lr.sharedMaterial = lineMat;

            var rayInteractor = rayGo.AddComponent<XRRayInteractor>();
            rayInteractor.interactionManager = manager;
            rayInteractor.handedness = handedness;
            // Interactua amb la capa RayGrab (Cub 2, Cub 3 i Boto Virtual XRSimpleInteractable) i amb la UI World Space
            rayInteractor.interactionLayers = RayGrabInteractionMask;
            rayInteractor.lineType = XRRayInteractor.LineType.StraightLine;
            rayInteractor.maxRaycastDistance = 8.0f;
            rayInteractor.raycastMask = ~0;
            rayInteractor.enableUIInteraction = true;
            rayInteractor.useForceGrab = true;
            rayInteractor.allowHoveredActivate = true;
            rayInteractor.selectActionTrigger = XRBaseInputInteractor.InputTriggerType.StateChange;

            var selectPerformed = new InputAction($"{handTag}RayGrabSelect", InputActionType.Button);
            selectPerformed.AddBinding($"<XRController>{{{handTag}}}/gripPressed");
            var selectValue = new InputAction($"{handTag}RayGrabSelectValue", InputActionType.Value, expectedControlType: "Axis");
            selectValue.AddBinding($"<XRController>{{{handTag}}}/grip");
            rayInteractor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            rayInteractor.selectInput.inputActionPerformed = selectPerformed;
            rayInteractor.selectInput.inputActionValue = selectValue;

            var actPerformed = new InputAction($"{handTag}RayGrabActivate", InputActionType.Button);
            actPerformed.AddBinding($"<XRController>{{{handTag}}}/triggerPressed");
            var actValue = new InputAction($"{handTag}RayGrabActivateValue", InputActionType.Value, expectedControlType: "Axis");
            actValue.AddBinding($"<XRController>{{{handTag}}}/trigger");
            rayInteractor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            rayInteractor.activateInput.inputActionPerformed = actPerformed;
            rayInteractor.activateInput.inputActionValue = actValue;

            var uiPressPerformed = new InputAction($"{handTag}RayUIPress", InputActionType.Button);
            uiPressPerformed.AddBinding($"<XRController>{{{handTag}}}/triggerPressed");
            var uiPressValue = new InputAction($"{handTag}RayUIPressValue", InputActionType.Value, expectedControlType: "Axis");
            uiPressValue.AddBinding($"<XRController>{{{handTag}}}/trigger");
            rayInteractor.uiPressInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            rayInteractor.uiPressInput.inputActionPerformed = uiPressPerformed;
            rayInteractor.uiPressInput.inputActionValue = uiPressValue;

            var lineVisual = rayGo.AddComponent<XRInteractorLineVisual>();
            lineVisual.lineWidth = 0.008f;
            lineVisual.overrideInteractorLineLength = true;
            lineVisual.lineLength = 4.5f;

            EditorUtility.SetDirty(rayInteractor);
            EditorUtility.SetDirty(lineVisual);
        }

        static void ConfigurePokeInteractor(
            Transform hand,
            string handTag,
            InteractorHandedness handedness,
            XRInteractionManager manager)
        {
            if (!hand) return;
            string objName = "Poke Interactor";
            var existing = hand.Find(objName);
            if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var pokeGo = new GameObject(objName);
            pokeGo.transform.SetParent(hand, false);
            // Situat a la punta frontal del controlador / dit per premer botons per contacte
            pokeGo.transform.localPosition = new Vector3(0f, 0.008f, 0.068f);
            pokeGo.transform.localRotation = Quaternion.identity;

            var attach = new GameObject("PokeAttachPoint").transform;
            attach.SetParent(pokeGo.transform, false);
            attach.localPosition = Vector3.zero;

            // Esfera visual petita a la punta del Poke Interactor
            var tipSphere = Cylinder("Punta Poke Visual", pokeGo.transform, Vector3.zero, 0.009f, 0.014f,
                AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Mustard shell.mat") ?? Mat("Mustard shell", "#DDA83F"), 12);
            tipSphere.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            foreach (var t in pokeGo.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var pokeInteractor = pokeGo.AddComponent<XRPokeInteractor>();
            pokeInteractor.interactionManager = manager;
            pokeInteractor.handedness = handedness;
            pokeInteractor.attachTransform = attach;
            pokeInteractor.interactionLayers = DefaultInteractionMask | RayGrabInteractionMask;
            pokeInteractor.pokeDepth = 0.08f;
            pokeInteractor.pokeWidth = 0.015f;
            pokeInteractor.pokeSelectWidth = 0.025f;
            pokeInteractor.pokeHoverRadius = 0.030f;
            pokeInteractor.pokeInteractionOffset = 0.005f;
            pokeInteractor.physicsLayerMask = ~0;
            pokeInteractor.enableUIInteraction = true;

            EditorUtility.SetDirty(pokeInteractor);
        }

        static void ConfigureTunnelingVignette(
            Transform cameraTransform,
            ContinuousMoveProvider continuousMove,
            SnapTurnProvider snapTurn,
            ContinuousTurnProvider continuousTurn)
        {
            var existing = cameraTransform.Find("TunnelingVignette");
            if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            GameObject vignetteGo = null;
            var vignettePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VignettePrefabPath);
            if (vignettePrefab)
            {
                vignetteGo = (GameObject)PrefabUtility.InstantiatePrefab(vignettePrefab, cameraTransform);
            }
            else
            {
                vignetteGo = new GameObject("TunnelingVignette");
                vignetteGo.transform.SetParent(cameraTransform, false);
            }

            vignetteGo.name = "TunnelingVignette";
            vignetteGo.transform.localPosition = Vector3.zero;
            vignetteGo.transform.localRotation = Quaternion.identity;
            vignetteGo.transform.localScale = Vector3.one;

            var mf = vignetteGo.GetComponent<MeshFilter>();
            if (!mf) mf = vignetteGo.AddComponent<MeshFilter>();
            if (!mf.sharedMesh)
            {
                var hemiMesh = AssetDatabase.LoadAssetAtPath<Mesh>(VignetteMeshPath);
                if (hemiMesh) mf.sharedMesh = hemiMesh;
            }

            var mr = vignetteGo.GetComponent<MeshRenderer>();
            if (!mr) mr = vignetteGo.AddComponent<MeshRenderer>();
            var vigMat = AssetDatabase.LoadAssetAtPath<Material>(VignetteMatPath);
            if (vigMat) mr.sharedMaterial = vigMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var controller = vignetteGo.GetComponent<TunnelingVignetteController>();
            if (!controller) controller = vignetteGo.AddComponent<TunnelingVignetteController>();

            controller.defaultParameters.apertureSize = 0.62f;
            controller.defaultParameters.featheringEffect = 0.24f;
            controller.defaultParameters.easeInTime = 0.22f;
            controller.defaultParameters.easeOutTime = 0.28f;
            controller.defaultParameters.vignetteColor = Color.black;
            controller.defaultParameters.vignetteColorBlend = new Color(0.05f, 0.05f, 0.06f, 1f);

            controller.locomotionVignetteProviders = new List<LocomotionVignetteProvider>
            {
                new LocomotionVignetteProvider
                {
                    locomotionProvider = continuousMove,
                    enabled = true,
                    overrideDefaultParameters = false
                },
                new LocomotionVignetteProvider
                {
                    locomotionProvider = snapTurn,
                    enabled = true,
                    overrideDefaultParameters = false
                },
                new LocomotionVignetteProvider
                {
                    locomotionProvider = continuousTurn,
                    enabled = true,
                    overrideDefaultParameters = false
                }
            };

            EditorUtility.SetDirty(controller);
        }

        static void ConfigureTeleportRayInteractor(
            Transform hand,
            string handTag,
            InteractorHandedness handedness,
            XRInteractionManager manager,
            InputActionAsset inputAsset)
        {
            if (!hand) return;

            string rayObjName = "Teleport Ray Interactor";
            var existing = hand.Find(rayObjName);
            if (existing) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var rayGo = new GameObject(rayObjName);
            rayGo.transform.SetParent(hand, false);
            rayGo.transform.localPosition = new Vector3(0f, 0.005f, 0.035f);
            rayGo.transform.localRotation = Quaternion.identity;

            // LineRenderer + XRInteractorLineVisual + XRRayInteractor oficials
            var lr = rayGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.014f;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 4;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var lineMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Mustard shell.mat")
                          ?? Mat("Mustard shell", "#DDA83F", 0.05f, 0.32f);
            lr.sharedMaterial = lineMat;

            var rayInteractor = rayGo.AddComponent<XRRayInteractor>();
            rayInteractor.interactionManager = manager;
            rayInteractor.handedness = handedness;
            // Nomes interactua amb la capa d'interaccio "Teleport" (TeleportationArea i TeleportationAnchor)
            rayInteractor.interactionLayers = TeleportInteractionMask;
            rayInteractor.lineType = XRRayInteractor.LineType.ProjectileCurve;
            rayInteractor.velocity = 7.2f;
            rayInteractor.acceleration = 9.81f;
            rayInteractor.additionalFlightTime = 0.5f;
            rayInteractor.sampleFrequency = 28;
            rayInteractor.hitDetectionType = XRRayInteractor.HitDetectionType.Raycast;
            rayInteractor.raycastMask = ~0;
            rayInteractor.raycastTriggerInteraction = QueryTriggerInteraction.Ignore;
            rayInteractor.enableUIInteraction = false;
            rayInteractor.allowHoveredActivate = true;
            rayInteractor.selectActionTrigger = XRBaseInputInteractor.InputTriggerType.StateChange;

            // Accio de seleccio de teletransport (Gallet o Joystick endavant)
            var tpSelectPerformed = new InputAction($"{handTag}TeleportSelect", InputActionType.Button);
            tpSelectPerformed.AddBinding($"<XRController>{{{handTag}}}/triggerPressed");
            tpSelectPerformed.AddBinding($"<XRController>{{{handTag}}}/thumbstickClicked");
            var tpSelectValue = new InputAction($"{handTag}TeleportSelectValue", InputActionType.Value, expectedControlType: "Axis");
            tpSelectValue.AddBinding($"<XRController>{{{handTag}}}/trigger");
            rayInteractor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            rayInteractor.selectInput.inputActionPerformed = tpSelectPerformed;
            rayInteractor.selectInput.inputActionValue = tpSelectValue;

            var lineVisual = rayGo.AddComponent<XRInteractorLineVisual>();
            lineVisual.lineWidth = 0.014f;
            lineVisual.overrideInteractorLineLength = false;

            var validGrad = new Gradient();
            validGrad.SetKeys(
                new[] { new GradientColorKey(Hex("#57C868"), 0f), new GradientColorKey(Hex("#DDA83F"), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(1f, 1f) });
            lineVisual.validColorGradient = validGrad;

            var invalidGrad = new Gradient();
            invalidGrad.SetKeys(
                new[] { new GradientColorKey(Hex("#C84638"), 0f), new GradientColorKey(Hex("#8F261E"), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.95f, 1f) });
            lineVisual.invalidColorGradient = invalidGrad;
            lineVisual.blockedColorGradient = invalidGrad;

            EditorUtility.SetDirty(rayInteractor);
            EditorUtility.SetDirty(lineVisual);
        }

        internal static void AttachXRGrabInteractors(XROrigin origin,Transform leftHand,Transform rightHand)
        {
            var manager=EnsureInteractionManager();
            leftHand=leftHand?leftHand:origin.transform.Find("Camera Offset/LeftHand");
            rightHand=rightHand?rightHand:origin.transform.Find("Camera Offset/RightHand");
            ConfigureDirectInteractor(leftHand,"LeftHand",InteractorHandedness.Left,manager);
            ConfigureDirectInteractor(rightHand,"RightHand",InteractorHandedness.Right,manager);
        }

        static void ConfigureDirectInteractor(Transform hand,string handTag,InteractorHandedness handedness,XRInteractionManager manager)
        {
            if(!hand)return;
            var sphere=hand.GetComponent<SphereCollider>();
            if(!sphere)sphere=hand.gameObject.AddComponent<SphereCollider>();
            sphere.isTrigger=true;
            sphere.radius=0.13f;
            sphere.center=new Vector3(0f,0f,0.02f);

            var interactor=hand.GetComponent<XRDirectInteractor>();
            if(!interactor)interactor=hand.gameObject.AddComponent<XRDirectInteractor>();
            interactor.interactionManager=manager;
            interactor.handedness=handedness;
            interactor.improveAccuracyWithSphereCollider=true;
            interactor.physicsLayerMask=~0;
            // Nomes agafa objectes de la capa "Default" (1 << 0), sense interferir amb la capa "Teleport" (1 << 1)
            interactor.interactionLayers=DefaultInteractionMask;
            interactor.selectActionTrigger=XRBaseInputInteractor.InputTriggerType.StateChange;

            var selectPerformed=new InputAction($"{handTag}GrabSelect",InputActionType.Button);
            selectPerformed.AddBinding($"<XRController>{{{handTag}}}/gripPressed");
            selectPerformed.AddBinding($"<XRController>{{{handTag}}}/grip",interactions:"press(pressPoint=0.5)");
            var selectValue=new InputAction($"{handTag}GrabSelectValue",InputActionType.Value,expectedControlType:"Axis");
            selectValue.AddBinding($"<XRController>{{{handTag}}}/grip");
            interactor.selectInput.inputSourceMode=XRInputButtonReader.InputSourceMode.InputAction;
            interactor.selectInput.inputActionPerformed=selectPerformed;
            interactor.selectInput.inputActionValue=selectValue;

            var actPerformed=new InputAction($"{handTag}GrabActivate",InputActionType.Button);
            actPerformed.AddBinding($"<XRController>{{{handTag}}}/triggerPressed");
            actPerformed.AddBinding($"<XRController>{{{handTag}}}/trigger",interactions:"press(pressPoint=0.5)");
            var actValue=new InputAction($"{handTag}GrabActivateValue",InputActionType.Value,expectedControlType:"Axis");
            actValue.AddBinding($"<XRController>{{{handTag}}}/trigger");
            interactor.activateInput.inputSourceMode=XRInputButtonReader.InputSourceMode.InputAction;
            interactor.activateInput.inputActionPerformed=actPerformed;
            interactor.activateInput.inputActionValue=actValue;

            EditorUtility.SetDirty(sphere);
            EditorUtility.SetDirty(interactor);
        }

        internal static XRGrabInteractable MakeGrabbable(GameObject go,float mass=0.35f)
        {
            if(!go)return null;
            foreach(var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject,0);

            if(!go.GetComponent<Collider>())
            {
                var renderers=go.GetComponentsInChildren<MeshRenderer>(true);
                if(renderers.Length>0)
                {
                    Bounds b=renderers[0].bounds;
                    for(int i=1;i<renderers.Length;i++)b.Encapsulate(renderers[i].bounds);
                    var col=go.AddComponent<BoxCollider>();
                    col.center=go.transform.InverseTransformPoint(b.center);
                    Vector3 worldSize=b.size;
                    Vector3 lossy=go.transform.lossyScale;
                    col.size=new Vector3(
                        Mathf.Max(0.05f,Mathf.Abs(lossy.x)>0.001f?worldSize.x/Mathf.Abs(lossy.x):worldSize.x),
                        Mathf.Max(0.05f,Mathf.Abs(lossy.y)>0.001f?worldSize.y/Mathf.Abs(lossy.y):worldSize.y),
                        Mathf.Max(0.05f,Mathf.Abs(lossy.z)>0.001f?worldSize.z/Mathf.Abs(lossy.z):worldSize.z));
                }
            }

            var rb=go.GetComponent<Rigidbody>();
            if(!rb)rb=go.AddComponent<Rigidbody>();
            rb.mass=mass;
            rb.useGravity=true;
            rb.isKinematic=false;
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation=RigidbodyInterpolation.Interpolate;

            var grab=go.GetComponent<XRGrabInteractable>();
            if(!grab)grab=go.AddComponent<XRGrabInteractable>();
            grab.movementType=XRBaseInteractable.MovementType.VelocityTracking;
            grab.useDynamicAttach=true;
            grab.throwOnDetach=true;
            grab.interactionLayers=DefaultInteractionMask;
            grab.interactionManager=EnsureInteractionManager();

            EditorUtility.SetDirty(rb);
            EditorUtility.SetDirty(grab);
            return grab;
        }

        public static TeleportationArea ConfigureTeleportationArea(
            GameObject surfaceGo,
            TeleportationProvider provider,
            XRInteractionManager manager,
            BaseTeleportationInteractable.TeleportTrigger trigger = BaseTeleportationInteractable.TeleportTrigger.OnSelectExited)
        {
            if (!surfaceGo) return null;
            if (!surfaceGo.GetComponent<Collider>())
                surfaceGo.AddComponent<BoxCollider>();

            var area = surfaceGo.GetComponent<TeleportationArea>();
            if (!area) area = surfaceGo.AddComponent<TeleportationArea>();
            area.interactionManager = manager;
            area.teleportationProvider = provider;
            area.interactionLayers = TeleportInteractionMask;
            area.teleportTrigger = trigger;
            area.matchOrientation = MatchOrientation.WorldSpaceUp;
            area.colliders.Clear();
            foreach (var c in surfaceGo.GetComponents<Collider>())
                area.colliders.Add(c);
            EditorUtility.SetDirty(area);
            return area;
        }

        public static TeleportationAnchor CreateTeleportationAnchor(
            string name,
            Transform parent,
            Vector3 position,
            float yawDegrees,
            TeleportationProvider provider,
            XRInteractionManager manager,
            Material ringMat,
            Material arrowMat)
        {
            var root = Group(name, parent, position);
            root.localEulerAngles = new Vector3(0f, yawDegrees, 0f);

            // Base circular i fletxa d'orientacio predeterminada
            Cylinder("Anell exterior Anchor", root, new Vector3(0f, 0.008f, 0f), 0.36f, 0.012f, ringMat, 28);
            Cylinder("Disc central Anchor", root, new Vector3(0f, 0.014f, 0f), 0.22f, 0.010f, arrowMat, 24);
            Box("Fletxa direccio · cos", root, new Vector3(0f, 0.022f, 0.06f), new Vector3(0.07f, 0.012f, 0.24f), ringMat, 0.003f);
            Box("Fletxa direccio · punta E", root, new Vector3(-0.045f, 0.022f, 0.16f), new Vector3(0.05f, 0.012f, 0.12f), ringMat, 0.002f)
                .transform.localEulerAngles = new Vector3(0f, 38f, 0f);
            Box("Fletxa direccio · punta D", root, new Vector3(0.045f, 0.022f, 0.16f), new Vector3(0.05f, 0.012f, 0.12f), ringMat, 0.002f)
                .transform.localEulerAngles = new Vector3(0f, -38f, 0f);

            var dest = Group("AnchorDestination", root, Vector3.zero);
            dest.localRotation = Quaternion.identity;

            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.02f, 0f);
            col.size = new Vector3(0.74f, 0.04f, 0.74f);

            var anchor = root.gameObject.AddComponent<TeleportationAnchor>();
            anchor.interactionManager = manager;
            anchor.teleportationProvider = provider;
            anchor.teleportAnchorTransform = dest;
            anchor.interactionLayers = TeleportInteractionMask;
            anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
            anchor.teleportTrigger = BaseTeleportationInteractable.TeleportTrigger.OnSelectExited;
            anchor.colliders.Clear();
            anchor.colliders.Add(col);

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            EditorUtility.SetDirty(anchor);
            return anchor;
        }

        [MenuItem("BRASA/06 · Activar teletransport oficial XRI i Grab al restaurant")]
        public static void InstallTeleportAndGrabInRestaurant()
        {
            EnsureTeleportInteractionLayer();
            EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);
            var origin=UnityEngine.Object.FindFirstObjectByType<XROrigin>();
            if(!origin)throw new Exception("No XROrigin found in Restaurant scene");
            origin.gameObject.name="XR Origin · Quest 3 · teleport + grab";

            var manager = EnsureInteractionManager();
            // Configura nomes el teletransport oficial XRI (SENSE moviment continu, SENSE gir artificial, SENSE vinyeta)
            ConfigureOfficialXRLocomotion(origin, null, null, includeContinuousMoveTurnAndVignette: false);
            AttachXRGrabInteractors(origin,null,null);
            var modeSwitcher = RebuildControllerAndHandVisuals(origin, null, null);

            // Assegura EventSystem amb XRUIInputModule per poder clicar el boto de canvi Mando/Ma
            if (!UnityEngine.Object.FindFirstObjectByType<EventSystem>())
            {
                var esGo = new GameObject("EventSystem · XR UI");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<XRUIInputModule>();
            }

            // Elimina qualsevol boto fisic anterior del taulell (el canvi Mando <-> Ma es fa amb el boto B / Y del mando)
            var oldSwitchBtn = GameObject.Find("Boto Canvi Mode · Mando / Ma VR");
            if (oldSwitchBtn) UnityEngine.Object.DestroyImmediate(oldSwitchBtn);

            var teleportProvider = origin.GetComponent<TeleportationProvider>();

            // Configura el paviment del restaurant com a TeleportationArea oficial
            var floorGo = GameObject.Find("Paviment · 126 m2");
            if (floorGo)
            {
                ConfigureTeleportationArea(floorGo, teleportProvider, manager);
            }

            // Afegeix TeleportationAnchors oficials als punts clau de treball del restaurant
            var oldAnchors = GameObject.Find("06 · Punts Teleportation Anchor (XRI)");
            if (oldAnchors) UnityEngine.Object.DestroyImmediate(oldAnchors);
            var env = GameObject.Find("RESTAURANT · BRASA KEBAB · 12 × 10,5 m")?.transform;
            var anchorsGroup = Group("06 · Punts Teleportation Anchor (XRI)", env);
            var goldMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Mustard shell.mat") ?? Mat("Mustard shell", "#DDA83F");
            var redMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Enamel oxblood.mat") ?? Mat("Enamel oxblood", "#84383F");

            CreateTeleportationAnchor("Anchor 01 · Taulell Caixa", anchorsGroup, new Vector3(1.55f, 0.002f, 2.38f), 180f, teleportProvider, manager, goldMat, redMat);
            CreateTeleportationAnchor("Anchor 02 · Rostidors Doner", anchorsGroup, new Vector3(1.80f, 0.002f, 3.35f), 0f, teleportProvider, manager, goldMat, redMat);
            CreateTeleportationAnchor("Anchor 03 · Taula Preparacio", anchorsGroup, new Vector3(4.35f, 0.002f, 3.15f), 90f, teleportProvider, manager, goldMat, redMat);
            CreateTeleportationAnchor("Anchor 04 · Entrada Client", anchorsGroup, new Vector3(0f, 0.002f, -3.60f), 0f, teleportProvider, manager, goldMat, redMat);

            // Fa agafables amb XRGrabInteractable els objectes reals del taulell, taules i carn tallada
            int grabbableCount=0;
            foreach(var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if(t.name=="Ampolla salsa"||t.name=="Pa pita"||t.name=="Safates apilades"||t.name=="Safata"||
                   t.name.StartsWith("Cubeta carn tallada")||t.name.StartsWith("Racio carn tallada"))
                {
                    if(t.position.y<0.85f&&t.position.y>0.70f)
                        t.position+=new Vector3(0f,0.018f,0f);
                    MakeGrabbable(t.gameObject,t.name=="Safates apilades"||t.name=="Safata"||t.name.StartsWith("Cubeta")?0.45f:0.25f);
                    grabbableCount++;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(origin.gameObject,Root+"/Prefabs/Quest3TrackingRig.prefab");
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),RestaurantBuilder.ScenePath);
            AssetDatabase.SaveAssets();
            Validate();
            Debug.Log($"BRASA_XRI_GRAB_OK: Official XRI Teleportation (Area + Anchors, no turn/continuous move) + Grab installed in Restaurant. Grabbables={grabbableCount}");
        }

        static void Track(GameObject go,string position,string rotation,string state)
        {
            var t=go.AddComponent<TrackedPoseDriver>();t.updateType=TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            t.positionInput=new InputActionProperty(new InputAction("Position",InputActionType.Value,position,expectedControlType:"Vector3"));
            t.rotationInput=new InputActionProperty(new InputAction("Rotation",InputActionType.Value,rotation,expectedControlType:"Quaternion"));
            t.trackingStateInput=new InputActionProperty(new InputAction("Tracking State",InputActionType.Value,state,expectedControlType:"Integer"));
        }

        [MenuItem("BRASA/03 · Validar escena i XR")]
        public static void Validate()
        {
            EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);
            var lines=new List<string>();int errors=0;
            foreach(var group in new[]{BuildTargetGroup.Android,BuildTargetGroup.Standalone})
            {
                var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if(!settings){errors++;lines.Add("ERROR: missing OpenXR settings "+group);continue;}
                var xr=XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
                bool loader=xr&&xr.Manager&&xr.Manager.activeLoaders.Any(x=>x is OpenXRLoader);
                if(!loader)errors++;
                lines.Add(group+" loader="+loader+", stereo="+settings.renderMode);
                lines.Add("Enabled: "+string.Join(", ",settings.GetFeatures().Where(f=>f.enabled).Select(f=>f.GetType().Name)));
                var issues=new List<OpenXRFeature.ValidationRule>();
                var previouslySelected=EditorUserBuildSettings.selectedBuildTargetGroup;
                try
                {
                    EditorUserBuildSettings.selectedBuildTargetGroup=group;
                    OpenXRProjectValidation.GetCurrentValidationIssues(issues,group);
                }
                finally { EditorUserBuildSettings.selectedBuildTargetGroup=previouslySelected; }
                foreach(var issue in issues){lines.Add((issue.error?"ERROR ":"ADVICE ")+group+": "+issue.message);if(issue.error)errors++;}
            }
            var all=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            int missing=all.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));errors+=missing;lines.Add("Missing scripts="+missing);
            foreach(var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))if(r.sharedMaterials.Any(m=>!m||!m.shader)){errors++;lines.Add("ERROR material: "+r.name);}
            var origin=UnityEngine.Object.FindFirstObjectByType<XROrigin>();if(!origin||!origin.Camera){errors++;lines.Add("ERROR camera rig");}
            var camera=origin.Camera;Physics.SyncTransforms();
            var spawnHits=Physics.OverlapSphere(camera.transform.position,.22f);lines.Add("Spawn obstacles="+spawnHits.Length);if(spawnHits.Length>0)errors++;
            lines.Add("Android Build Support installed="+BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android));
            lines.Add("Hardware tracking and performance: NOT TESTED; headset required.");lines.Add("Validation errors="+errors);
            File.WriteAllLines("Documentation/XR-Validation.txt",lines);foreach(var l in lines)Debug.Log(l);
            if(errors>0)throw new Exception("BRASA validation failed: "+errors);Debug.Log("BRASA_VALIDATION_OK");
        }

        [MenuItem("BRASA/05 · Crear APK per a Quest 3")]
        public static void BuildQuestAPK()
        {
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))
                throw new BuildFailedException("Instal·la Android Build Support + Android SDK & NDK Tools + OpenJDK a Unity Hub > Installs > 6000.3.24f1 > Add modules. Després torna a executar aquest menú.");
            Configure();Validate();Directory.CreateDirectory("Builds/Quest3");
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{RestaurantBuilder.ScenePath},target=BuildTarget.Android,locationPathName="Builds/Quest3/BrasaRestaurant.apk",options=BuildOptions.None});
            if(result.summary.result!=BuildResult.Succeeded)throw new BuildFailedException(result.summary.result.ToString());
            Debug.Log("BRASA_APK_OK: Builds/Quest3/BrasaRestaurant.apk");
        }
    }
}
