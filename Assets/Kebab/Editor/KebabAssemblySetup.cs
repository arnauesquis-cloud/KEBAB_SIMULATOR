using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using static Brasa.Editor.QuestProjectSetup;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    public static class KebabAssemblySetup
    {
        const string StationName = "Muntatge del kebab";
        const string TortillaPrefabPath = Root + "/Prefabs/KebabTortilla.prefab";

        [MenuItem("BRASA/12 · Afegir estació de muntatge del kebab")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);
            EnsureTeleportInteractionLayer();
            RestaurantGameplaySetup.ConfigureKitchen();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("No s'ha pogut desar l'estació de muntatge.");

            AssetDatabase.SaveAssets();
            Debug.Log("BRASA_KEBAB_ASSEMBLY_OK");
        }

        internal static void Configure(Transform kitchen)
        {
            if (!kitchen.Find(StationName))
            {
                var station = Group(StationName, kitchen, new Vector3(2.78f, 1.08f, 1.69f));
                var ivory = LoadMaterial("Ceramic ivory");
                var steel = LoadMaterial("Brushed stainless steel");
                var crust = LoadMaterial("Pita golden crust");
                var charcoal = LoadMaterial("Powder coated charcoal");

                var plate = Group("Plat fix de muntatge", station, new Vector3(-0.25f, 0f, 0f));
                Lathe("Ceràmica del plat", plate, Vector3.zero, new[] {
                    new Vector2(0.137f, 0.002f), new Vector2(0.165f, 0.015f),
                    new Vector2(0.173f, 0.022f), new Vector2(0.166f, 0.026f),
                    new Vector2(0.151f, 0.025f), new Vector2(0.128f, 0.012f)
                }, ivory, 36, meshKey: "KebabAssemblyPlate");
                var baseCollider = plate.gameObject.AddComponent<BoxCollider>();
                baseCollider.center = new Vector3(0f, 0.006f, 0f);
                baseCollider.size = new Vector3(0.30f, 0.012f, 0.30f);
                var manager = EnsureInteractionManager();
                AddSocket(plate, "Encaix de la truita", 0.018f, TortillaDispenser.TortillaInteractionMask, manager);
                AddSocket(plate, "Encaix de la carn", 0.024f, DonerMeatStation.MeatInteractionMask, manager);

                var dispenser = Group("Dispensador de truites", station, new Vector3(0.25f, 0f, 0f));
                Cylinder("Safata del dispensador", dispenser, new Vector3(0f, 0.016f, 0f), 0.175f, 0.032f, charcoal, 36);
                var tortilla = GetOrCreateTortillaPrefab(crust);
                var tortillaMesh = tortilla.GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < 5; i++)
                {
                    var position = new Vector3(Mathf.Sin(i * 2f) * 0.005f, 0.035f + i * 0.005f, 0f);
                    Object("Truita apilada", dispenser, tortillaMesh, crust, position);
                }
                var stackCollider = dispenser.gameObject.AddComponent<BoxCollider>();
                stackCollider.center = new Vector3(0f, 0.029f, 0f);
                stackCollider.size = new Vector3(0.29f, 0.058f, 0.29f);
                var pickup = Group("Punt de recollida", dispenser, new Vector3(0f, 0.065f, 0f));
                var first = (GameObject)PrefabUtility.InstantiatePrefab(tortilla.gameObject, station);
                first.transform.SetPositionAndRotation(pickup.position, pickup.rotation);
                dispenser.gameObject.AddComponent<TortillaDispenser>().Configure(pickup, tortilla,
                    first.GetComponent<XRGrabInteractable>());

                var guideAt = new Vector3(0f, 0.31f, -0.26f);
                Box("Suport del rètol", station, new Vector3(0f, 0.09f, -0.26f),
                    new Vector3(0.033f, 0.18f, 0.026f), steel, 0.004f);
                RestaurantGameplaySetup.CreateGuide(station, "Com muntar el kebab", guideAt,
                    "MUNTA EL KEBAB\nAgafa una truita i deixa-la al plat.\nAfegeix-hi la carn tallada.", yaw: 180f);
            }

            var anchors = GameObject.Find("06 · Punts Teleportation Anchor (XRI)")?.transform;
            var provider = UnityEngine.Object.FindFirstObjectByType<TeleportationProvider>();
            const string anchorName = "Anchor 05 · Muntatge del kebab";
            if (anchors && provider && !anchors.Find(anchorName))
                CreateTeleportationAnchor(anchorName, anchors, new Vector3(2.78f, 0.002f, 2.42f), 180f,
                    provider, EnsureInteractionManager(), LoadMaterial("Mustard shell"), LoadMaterial("Enamel oxblood"));
        }

        static void AddSocket(Transform plate, string name, float height, int mask, XRInteractionManager manager)
        {
            var root = Group(name, plate);
            var trigger = root.gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.071f, 0f);
            trigger.size = new Vector3(0.30f, 0.138f, 0.30f);
            var socket = root.gameObject.AddComponent<XRSocketInteractor>();
            socket.interactionManager = manager;
            socket.attachTransform = Group("Punt d'encaix", root, new Vector3(0f, height, 0f));
            socket.interactionLayers = mask;
            socket.showInteractableHoverMeshes = false;
            socket.recycleDelayTime = 0.2f;
        }

        static XRGrabInteractable GetOrCreateTortillaPrefab(Material crust)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TortillaPrefabPath);
            if (prefab) return prefab.GetComponent<XRGrabInteractable>();

            var tortilla = Lathe("Truita de blat", null, Vector3.zero, new[] {
                new Vector2(0.132f, -0.002f), new Vector2(0.139f, 0f),
                new Vector2(0.138f, 0.0033f), new Vector2(0.131f, 0.004f)
            }, crust, 36, meshKey: "KebabTortilla");
            var collider = tortilla.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.27f, 0.011f, 0.27f);
            var grab = MakeGrabbable(tortilla, 0.09f);
            grab.interactionManager = null;
            grab.interactionLayers = RestaurantGameplaySetup.GrabLayers | TortillaDispenser.TortillaInteractionMask;
            grab.attachEaseInTime = 0.12f;
            grab.throwVelocityScale = 0.55f;
            var saved = PrefabUtility.SaveAsPrefabAsset(tortilla, TortillaPrefabPath);
            UnityEngine.Object.DestroyImmediate(tortilla);
            return saved.GetComponent<XRGrabInteractable>();
        }

        static Material LoadMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/{name}.mat");
    }
}
