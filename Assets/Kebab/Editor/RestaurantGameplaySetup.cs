using System;
using System.Collections.Generic;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Feedback;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using static Brasa.Editor.QuestProjectSetup;

namespace Brasa.Editor
{
    public static class RestaurantGameplaySetup
    {
        internal const int GrabLayers = DefaultInteractionMask | RayGrabInteractionMask;
        internal const string KitchenName = "03 · Cuina i taulell";

        [MenuItem("BRASA/11 · Actualitzar controls i tall de carn del restaurant")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);
            var origin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
            if (!origin) throw new InvalidOperationException("Falta l'XR Origin del restaurant.");

            ConfigureOfficialXRLocomotion(origin, null, null, includeContinuousMoveTurnAndVignette: false);
            AttachXRGrabInteractors(origin, null, null);
            ConfigureControls(origin);
            ConfigureKitchen();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("No s'ha pogut desar l'escena del restaurant.");
            Debug.Log("BRASA_RESTAURANT_GAMEPLAY_OK");
        }

        internal static void ConfigureControls(XROrigin origin)
        {
            var manager = EnsureInteractionManager();
            var switcher = origin.GetComponent<HandControllerModeSwitcher>();
            if (!switcher) switcher = origin.gameObject.AddComponent<HandControllerModeSwitcher>();
            switcher.switchInteractionMode = false;

            var snapTurn = origin.GetComponent<SnapTurnProvider>();
            if (!snapTurn) snapTurn = origin.gameObject.AddComponent<SnapTurnProvider>();
            snapTurn.mediator = origin.GetComponent<LocomotionMediator>();
            snapTurn.turnAmount = 30f;
            snapTurn.debounceTime = 0.45f;
            snapTurn.enableTurnLeftRight = true;
            snapTurn.enableTurnAround = false;
            snapTurn.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            snapTurn.rightHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
            var turn = new InputAction("Girar", InputActionType.Value, expectedControlType: "Vector2");
            turn.AddBinding("<XRController>{RightHand}/thumbstick", processors: "stickDeadzone(min=0.55,max=0.95)");
            snapTurn.rightHandTurnInput.inputAction = turn;

            foreach (var handedness in new[] { InteractorHandedness.Left, InteractorHandedness.Right })
            {
                bool right = handedness == InteractorHandedness.Right;
                string handName = right ? "RightHand" : "LeftHand";
                string controllerPath = $"<XRController>{{{handName}}}";
                var offset = origin.CameraFloorOffsetObject.transform;
                var hand = offset.Find(handName);
                var aim = offset.Find(handName + "Aim");
                if (!aim)
                {
                    aim = new GameObject(handName + "Aim").transform;
                    aim.SetParent(offset, false);
                    Track(aim.gameObject, controllerPath + "/pointerPosition", controllerPath + "/pointerRotation",
                        controllerPath + "/trackingState");
                }

                var direct = hand.GetComponent<XRDirectInteractor>();
                direct.enabled = true;
                SetButton(direct.selectInput, controllerPath + "/grip", handName + "Grip", analog: true);
                SetButton(direct.activateInput, controllerPath + "/trigger", handName + "Trigger", analog: true);

                var ray = ConfigureDistanceGrabRayInteractor(hand, handName, handedness, manager);
                ray.rayOriginTransform = aim;
                ray.maxRaycastDistance = 4f;
                ray.hitDetectionType = XRRayInteractor.HitDetectionType.SphereCast;
                ray.sphereCastRadius = 0.025f;
                ray.hitClosestOnly = true;
                ray.raycastTriggerInteraction = QueryTriggerInteraction.Ignore;
                ray.enableUIInteraction = false;
                ray.allowHoveredActivate = false;
                SetButton(ray.selectInput, controllerPath + "/grip", handName + "RayGrip", analog: true);
                SetButton(ray.activateInput, controllerPath + "/trigger", handName + "RayTrigger", analog: true);

                var rayLine = ray.GetComponent<XRInteractorLineVisual>();
                rayLine.overrideInteractorLineLength = false;
                rayLine.stopLineAtFirstRaycastHit = true;
                rayLine.enabled = false;
                var rayRenderer = ray.GetComponent<LineRenderer>();
                rayRenderer.sharedMaterial = LoadMaterial("RayGrabCyanLine");
                rayRenderer.enabled = false;
                var rayVisuals = ray.gameObject.AddComponent<RestaurantRayVisuals>();
                rayVisuals.grabRay = ray;
                rayVisuals.grabLine = rayLine;

                var group = hand.GetComponent<XRInteractionGroup>();
                if (!group) group = hand.gameObject.AddComponent<XRInteractionGroup>();
                group.interactionManager = manager;
                group.startingGroupMembers = new List<UnityEngine.Object> { direct, ray };

                var haptics = hand.GetComponent<HapticImpulsePlayer>();
                if (!haptics) haptics = hand.gameObject.AddComponent<HapticImpulsePlayer>();
                haptics.hapticOutput.inputSourceMode = XRInputHapticImpulseProvider.InputSourceMode.InputAction;
                haptics.hapticOutput.inputAction = new InputAction(handName + "Haptics", binding: controllerPath + "/haptic");
                foreach (var interactor in new XRBaseInputInteractor[] { direct, ray })
                {
                    var feedback = interactor.GetComponent<SimpleHapticFeedback>();
                    if (!feedback) feedback = interactor.gameObject.AddComponent<SimpleHapticFeedback>();
                    feedback.hapticImpulsePlayer = haptics;
                    feedback.playSelectEntered = true;
                    feedback.selectEnteredData = new HapticImpulseData { amplitude = 0.28f, duration = 0.065f };
                }

                if (right)
                {
                    var teleport = hand.Find("Teleport Ray Interactor").GetComponent<XRRayInteractor>();
                    teleport.rayOriginTransform = aim;
                    teleport.keepSelectedTargetValid = false;
                    teleport.hitClosestOnly = true;
                    teleport.selectActionTrigger = XRBaseInputInteractor.InputTriggerType.State;
                    SetButton(teleport.selectInput, controllerPath + "/primaryButton", "ApuntarTeletransport", analog: false);
                    rayVisuals.teleportRay = teleport;
                    rayVisuals.teleportLine = teleport.GetComponent<XRInteractorLineVisual>();
                    rayVisuals.teleportLine.enabled = false;
                    rayVisuals.teleportRenderer = teleport.GetComponent<LineRenderer>();
                    rayVisuals.teleportRenderer.enabled = false;
                    rayVisuals.validTeleportMaterial = LoadMaterial("TeleportValidPreview");
                    rayVisuals.blockedTeleportMaterial = LoadMaterial("TeleportBlockedPreview");
                    rayVisuals.teleportRenderer.sharedMaterial = rayVisuals.blockedTeleportMaterial;
                    switcher.rightTeleportRay = teleport;
                }
            }

            var environment = GameObject.Find("RESTAURANT · BRASA KEBAB · 12 × 10,5 m").transform;
            CreateGuide(environment, "Controls Quest 3", new Vector3(0.72f, 1.49f, -2.12f),
                "CONTROLS QUEST\nGrip lateral · Agafa amb la mà o el raig blau\nJoystick dret ← → · Gira\nMantén A, apunta i deixa anar · Teletransport\nB / Y · Canvia l’aspecte de les mans");
        }

        static Material LoadMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"Assets/Kebab/Art/Materials/{name}.mat");

        static void SetButton(XRInputButtonReader reader, string path, string name, bool analog)
        {
            var action = new InputAction(name, InputActionType.Button);
            action.AddBinding(path, interactions: analog ? "press(pressPoint=0.45)" : null);
            reader.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            reader.inputActionPerformed = action;
            reader.inputActionValue = new InputAction(name + "Value", InputActionType.Value, path, expectedControlType: "Axis");
        }

        internal static void ConfigureKitchen()
        {
            var kitchen = GameObject.Find(KitchenName).transform;
            var slicer = kitchen.GetComponentInChildren<TalladorKebabVR>();
            if (!slicer)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KebabSlicerModels.PrefabPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, kitchen);
                instance.name = "Tallador electric de kebab";
                instance.transform.localPosition = new Vector3(2.24f, 0.945f, 4.18f);
                instance.transform.localEulerAngles = new Vector3(0f, 128f, 0f);
                slicer = instance.GetComponent<TalladorKebabVR>();
            }

            var bladeFace = GetOrCreateChild(slicer.transform, "Cara de tall", new Vector3(0f, 0.132f, 0.092f));
            slicer.caraDeTall = bladeFace;
            var spits = kitchen.Cast<Transform>().Where(child => child.name == "DonerRotisserie")
                .OrderBy(child => child.localPosition.x).ToArray();
            if (spits.Length != 2) throw new InvalidOperationException("Calen dos rostidors de döner a la cuina.");
            slicer.rostidors = new[] {
                ConfigureStation(spits[0], "Beef", "Ració tallada de vedella"),
                ConfigureStation(spits[1], "Chicken", "Ració tallada de pollastre")
            };
            foreach (var name in new[] { "Carn tallada al plat · Carne", "Carn tallada al plat · Pollo" })
            {
                var old = kitchen.Find(name);
                if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }

            foreach (var grab in UnityEngine.Object.FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None))
            {
                bool meatPortion = grab.name.StartsWith("Racio carn tallada", StringComparison.Ordinal);
                int recipeLayers = grab.interactionLayers.value & TortillaDispenser.TortillaInteractionMask;
                if (meatPortion) recipeLayers |= DonerMeatStation.MeatInteractionMask;
                grab.interactionLayers = GrabLayers | recipeLayers;
                grab.attachEaseInTime = 0.12f;
                grab.throwVelocityScale = 0.65f;
                grab.throwAngularVelocityScale = 0.65f;
                Record(grab);
            }
            Record(slicer);
            CreateGuide(kitchen, "Com tallar el döner", new Vector3(1.81f, 2.45f, 4.10f),
                "TALLAR EL DÖNER\nAgafa el tallador amb el grip lateral.\nMantén el gallet i acosta la fulla a la carn.\nRecull la ració del plat amb el grip.");
            KebabAssemblySetup.Configure(kitchen);
        }

        static DonerMeatStation ConfigureStation(Transform spit, string meatAsset, string portionName)
        {
            var meat = spit.Cast<Transform>().First(child => child.name == "Carn laminada / doner");
            var surface = meat.GetComponent<MeshCollider>();
            if (!surface) surface = meat.gameObject.AddComponent<MeshCollider>();
            surface.sharedMesh = meat.GetComponent<MeshFilter>().sharedMesh;

            var plate = spit.Find("Plat recollida");
            var plateCollider = plate.GetComponent<BoxCollider>();
            if (!plateCollider) plateCollider = plate.gameObject.AddComponent<BoxCollider>();
            var plateBounds = plate.GetComponent<MeshFilter>().sharedMesh.bounds;
            plateCollider.center = plateBounds.center;
            plateCollider.size = plateBounds.size;

            var station = spit.GetComponent<DonerMeatStation>();
            if (!station) station = spit.gameObject.AddComponent<DonerMeatStation>();
            station.meatSurface = surface;
            station.collectionPoint = GetOrCreateChild(spit, "Caiguda de carn",
                new Vector3(0f, 0.195f, -0.365f));
            station.portionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Kebab/Prefabs/Sliced{meatAsset}Pile.prefab");
            if (!station.portionPrefab) throw new InvalidOperationException("Falta el model de " + portionName);
            station.portionName = portionName;
            station.interactionLayers = GrabLayers;
            Record(station);
            return station;
        }

        static Transform GetOrCreateChild(Transform parent, string name, Vector3 position)
        {
            var child = parent.Find(name);
            if (!child)
            {
                child = new GameObject(name).transform;
                child.SetParent(parent, false);
            }
            child.localPosition = position;
            return child;
        }

        static void Record(Component component)
        {
            EditorUtility.SetDirty(component);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        internal static void CreateGuide(Transform parent, string name, Vector3 position, string instructions,
            float yaw = 0f)
        {
            if (parent.Find(name)) return;
            var panel = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(Image));
            var rect = panel.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.localPosition = position;
            rect.localRotation = Quaternion.Euler(0f, yaw, 0f);
            rect.localScale = Vector3.one * 0.001f;
            rect.sizeDelta = new Vector2(740f, 275f);
            panel.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var background = panel.GetComponent<Image>();
            background.color = new Color(0.10f, 0.14f, 0.16f, 0.97f);
            background.raycastTarget = false;

            var text = new GameObject("Instruccions", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(rect, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(26f, 16f);
            text.rectTransform.offsetMax = new Vector2(-26f, -16f);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 33;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = new Color(1f, 0.95f, 0.84f);
            text.raycastTarget = false;
            text.text = instructions;
        }
    }
}
