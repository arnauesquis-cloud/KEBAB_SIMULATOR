using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Brasa.Online;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    /// <summary>
    /// Crea Testing_Online.unity a partir de Testing.unity (que NO es modifica) i hi afegeix el multijugador.
    /// Si l'Arnau regenera Testing amb BRASA/07, nomes cal tornar a executar BRASA/14.
    /// Atencio: cada execucio canvia els identificadors de xarxa, aixi que host i client han de tenir el mateix commit.
    /// </summary>
    public static class TestingOnlineSceneBuilder
    {
        public const string ScenePath = "Assets/Kebab/Scenes/Testing_Online.unity";
        const string PrefabDir = Root + "/Prefabs/Network";
        const string AvatarPrefabPath = PrefabDir + "/NetworkPlayerAvatar.prefab";
        const string ManagerPrefabPath = PrefabDir + "/NetworkManager.prefab";
        const string PanelPrefabPath = PrefabDir + "/NetworkMenuPanel.prefab";
        const string PrefabListPath = PrefabDir + "/DefaultNetworkPrefabs.asset";
        const string SimulatorPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.3.2/XR Interaction Simulator/XR Interaction Simulator.prefab";
        const string ApkPath = "Builds/Quest3/BrasaOnline.apk";
        const string ExePath = "Builds/Windows/BrasaOnline.exe";

        // S'ha d'incrementar quan canvii el que viatja per la xarxa: NGO rebutja versions diferents en lloc de fallar de manera estranya.
        const ushort ProtocolVersion = 1;

        // 30 enviaments per segon: suficient amb interpolacio i molt menys cost que els 72-90 Hz del visor.
        const uint TickRate = 30;

        [MenuItem("BRASA/14 · Crear escena Testing_Online (multijugador)")]
        public static void BuildScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var managerPrefab = BuildManagerPrefab(BuildAvatarPrefab());
            var panelPrefab = BuildPanelPrefab();

            // Obrim Testing i la desem amb un altre nom abans de tocar res: l'original no canvia.
            // Desar a sobre (i no copiar l'asset) conserva el GUID de Testing_Online si ja existia.
            var scene = EditorSceneManager.OpenScene(TestingSceneBuilder.TestingScenePath, OpenSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("No s'ha pogut desar " + ScenePath);
            // NGO nomes reconeix com a "objecte de l'escena" el que hi ha en escenes de Build Settings: s'hi ha d'afegir abans.
            EnsureInBuildSettings();

            var root = Group("07 · Multijugador (Netcode for GameObjects)");
            AddManager(managerPrefab);
            AddPanel(panelPrefab, root);
            AddSpawnPoints(root);
            AddPcTest(root);

            int networked = AddNetworkObjects();
            EditorSceneManager.SaveScene(scene);
            SaveSceneHashes(networked);

            // UnityTransport fa servir sockets natius i Unity no ho detecta: sense aixo l'APK no tindria permis de xarxa.
            PlayerSettings.Android.forceInternetPermission = true;
            AssetDatabase.SaveAssets();
            Debug.Log($"BRASA_TESTING_ONLINE_OK: {ScenePath} objectesEnXarxa={networked}");
        }

        // ---------------------------------------------------------------- prefabs

        // Avatar lleuger: un sol NetworkObject i tres NetworkTransform (cap i mans). L'arrel no es mou mai.
        static GameObject BuildAvatarPrefab()
        {
            var go = new GameObject("NetworkPlayerAvatar");
            try
            {
                go.AddComponent<NetworkObject>();
                var avatar = go.AddComponent<NetworkAvatar>();
                avatar.head = AvatarPart("Cap", go.transform);
                avatar.leftHand = AvatarPart("Ma esquerra", go.transform);
                avatar.rightHand = AvatarPart("Ma dreta", go.transform);

                var skin = AvatarMaterial("Avatar online", "#DDA83F");
                var dark = AvatarMaterial("Avatar online visor", "#263333");
                var tinted = new List<Renderer>();
                tinted.Add(AvatarShape(PrimitiveType.Sphere, avatar.head.transform, new Vector3(0f, -.02f, -.07f), new Vector3(.19f, .25f, .22f), skin));
                AvatarShape(PrimitiveType.Cube, avatar.head.transform, new Vector3(0f, 0f, .03f), new Vector3(.18f, .09f, .07f), dark); // visor: marca cap on mira
                foreach (var (hand, side) in new[] { (avatar.leftHand, 1f), (avatar.rightHand, -1f) })
                {
                    tinted.Add(AvatarShape(PrimitiveType.Cube, hand.transform, Vector3.zero, new Vector3(.08f, .03f, .09f), skin));
                    tinted.Add(AvatarShape(PrimitiveType.Cube, hand.transform, new Vector3(0f, 0f, .075f), new Vector3(.07f, .022f, .06f), skin));
                    tinted.Add(AvatarShape(PrimitiveType.Cube, hand.transform, new Vector3(side * .05f, 0f, .02f), new Vector3(.025f, .022f, .06f), skin)); // polze
                }
                avatar.tinted = tinted.ToArray();
                PrefabUtility.SaveAsPrefabAsset(go, AvatarPrefabPath);
                return SaveNetworkHash(AvatarPrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // NGO identifica cada prefab amb un hash del seu GUID, que calcula a NetworkObject.OnValidate. En crear el prefab per codi
        // encara no te GUID i el hash es desa com a 0: cal tornar-lo a carregar, recalcular-lo i desar-lo.
        static GameObject SaveNetworkHash(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var networkObject = prefab.GetComponent<NetworkObject>();
            RecalculateHash(networkObject);
            PrefabUtility.SavePrefabAsset(prefab);
            if (NetworkHash(networkObject) == 0) throw new Exception("GlobalObjectIdHash = 0 a " + path);
            return prefab;
        }

        // OnValidate es intern d'NGO, per aixo s'hi arriba per reflexio. Si una versio futura el treu, fallara aqui i no en plena partida.
        static void RecalculateHash(NetworkObject networkObject)
        {
            typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(networkObject, null);
            EditorUtility.SetDirty(networkObject);
        }

        static uint NetworkHash(NetworkObject networkObject) =>
            new SerializedObject(networkObject).FindProperty("GlobalObjectIdHash").uintValue;

        static NetworkTransform AvatarPart(string name, Transform parent)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            var sync = part.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner; // cadascu mana sobre el seu avatar
            sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
            sync.Interpolate = true;
            // Menys dades: posicio en 16 bits i rotacio comprimida. L'error (mil·limetres) no es nota en un avatar.
            sync.UseHalfFloatPrecision = true;
            sync.UseQuaternionSynchronization = true;
            sync.UseQuaternionCompression = true;
            sync.PositionThreshold = .002f;
            sync.RotAngleThreshold = .5f;
            return sync;
        }

        static Renderer AvatarShape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var shape = GameObject.CreatePrimitive(type);
            // Sense collider: l'avatar d'un altre jugador no ha d'empenyer objectes ni bloquejar el raig.
            UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            var renderer = shape.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static Material AvatarMaterial(string name, string color)
        {
            string path = Root + "/Art/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { name = name, enableInstancing = true };
            material.SetColor("_BaseColor", Hex(color));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static GameObject BuildManagerPrefab(GameObject avatarPrefab)
        {
            var go = new GameObject("NetworkManager");
            try
            {
                var transport = go.AddComponent<UnityTransport>();
                var manager = go.AddComponent<NetworkManager>();
                manager.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = transport,
                    PlayerPrefab = avatarPrefab, // NGO en crea un per a cada jugador que entra
                    ProtocolVersion = ProtocolVersion,
                    TickRate = TickRate,
                    ConnectionApproval = true,   // limit de jugadors, a NetworkSession.Approve
                    EnableSceneManagement = true // sincronitza els objectes col·locats a l'escena
                };
                var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
                if (list) manager.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { list };
                go.AddComponent<NetworkSession>();
                return PrefabUtility.SaveAsPrefabAsset(go, ManagerPrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static GameObject BuildPanelPrefab()
        {
            var go = new GameObject("Panell Multijugador");
            try
            {
                // Peu i marc fisics darrere del Canvas
                Block("Peu Panell", go.transform, new Vector3(0f, .46f, .06f), new Vector3(.16f, .92f, .12f));
                Block("Marc Panell", go.transform, new Vector3(0f, 1.28f, .04f), new Vector3(1.06f, .72f, .04f));

                var canvasGo = new GameObject("Canvas Multijugador", typeof(RectTransform));
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
                canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>().checkFor3DOcclusion = false; // raig i poke d'XRI
                canvasGo.AddComponent<GraphicRaycaster>();                                          // ratoli, per provar al PC
                var rect = (RectTransform)canvasGo.transform;
                rect.SetParent(go.transform, false);
                rect.localPosition = new Vector3(0f, 1.28f, -.005f);
                rect.localScale = Vector3.one * .001f;
                rect.sizeDelta = new Vector2(1000f, 660f);

                var background = UiImage("Fons", rect, Vector2.zero, new Vector2(1000f, 660f), new Color(.12f, .16f, .18f, .97f));
                UiText("Titol", background, new Vector2(0f, 285f), new Vector2(940f, 60f), 40, "BRASA · MULTIJUGADOR", new Color(.95f, .78f, .32f));

                var menu = canvasGo.AddComponent<NetworkMenuUI>();
                menu.statusText = UiText("Estat", background, new Vector2(-245f, 150f), new Vector2(450f, 190f), 32, "DESCONNECTAT", new Color(.95f, .92f, .84f));
                menu.hostButton = UiButton("Boto Host", background, new Vector2(-245f, 5f), new Vector2(450f, 80f), "HOST (obrir partida)", new Color(.20f, .52f, .34f));
                menu.joinButton = UiButton("Boto Unir-se", background, new Vector2(-245f, -87f), new Vector2(450f, 80f), "UNIR-SE a la IP", new Color(.18f, .43f, .58f));
                menu.leaveButton = UiButton("Boto Desconnectar", background, new Vector2(-245f, -179f), new Vector2(450f, 80f), "DESCONNECTAR", new Color(.60f, .24f, .26f));

                // Testing.unity no te cap boto per passar a Mode Ma (nomes B/Y), i sense Mode Ma no es pot agafar el Cub 01 ni la peca.
                // Reaprofitem el script de l'Arnau, que busca el HandControllerModeSwitcher de l'escena.
                var mode = UiButton("Boto Mando-Ma", background, new Vector2(-245f, -271f), new Vector2(450f, 80f), "CANVIAR MANDO / MÀ", new Color(.62f, .45f, .16f));
                mode.gameObject.AddComponent<ModeSwitchInGameButton>().uiButton = mode;

                var field = UiImage("Camp IP", background, new Vector2(245f, 200f), new Vector2(450f, 80f), new Color(.95f, .92f, .84f, 1f));
                menu.addressText = UiText("Text IP", field, Vector2.zero, new Vector2(430f, 70f), 42, "IP del host", new Color(.12f, .16f, .18f));

                string[] values = { "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "0", "DEL" };
                menu.keyValues = values;
                menu.keyButtons = new Button[values.Length];
                for (int i = 0; i < values.Length; i++)
                {
                    var position = new Vector2(245f + (i % 3 - 1) * 154f, 95f - i / 3 * 118f);
                    menu.keyButtons[i] = UiButton("Tecla " + values[i], background, position, new Vector2(142f, 106f), values[i], new Color(.30f, .36f, .38f));
                }
                return PrefabUtility.SaveAsPrefabAsset(go, PanelPrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ---------------------------------------------------------------- escena

        static void AddManager(GameObject prefab)
        {
            // A l'arrel de l'escena: NetworkManager es passa a DontDestroyOnLoad i no pot tenir pare.
            PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
        }

        static void AddPanel(GameObject prefab, Transform root)
        {
            var panel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            panel.transform.SetPositionAndRotation(new Vector3(-2f, 0f, -5.9f), Quaternion.Euler(0f, -114f, 0f)); // mirant a l'entrada
        }

        static void AddSpawnPoints(Transform root)
        {
            var holder = Group("Punts d'aparicio", root);
            var spawn = holder.gameObject.AddComponent<LocalSpawnPoint>();
            var positions = new[] { new Vector3(-.6f, 0f, -5.3f), new Vector3(.6f, 0f, -5.3f), new Vector3(-.6f, 0f, -6.4f), new Vector3(.6f, 0f, -6.4f) };
            spawn.points = positions.Select((p, i) => Group("Punt " + i, holder, p)).ToArray();
        }

        static void AddPcTest(Transform root)
        {
            var test = Group("Proves PC (s'elimina a l'APK)", root).gameObject.AddComponent<PcTestBootstrap>();
            test.simulatorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefabPath);
            if (!test.simulatorPrefab) Debug.LogWarning("BRASA_TESTING_ONLINE: falta la mostra XR Interaction Simulator");
        }

        // ---------------------------------------------------------------- objectes en xarxa

        static int AddNetworkObjects()
        {
            var pins = new[] { "Bitlla Fisica 01", "Bitlla Fisica 02", "Bitlla Fisica 03" }
                .Select(name => MakeNetworked<NetworkPhysicsBody>(name).GetComponent<NetworkObject>()).ToArray();
            MakeNetworked<NetworkGrabbable>("Cub 01");
            MakeNetworked<NetworkGrabbable>("Cub 02");
            MakeNetworked<NetworkGrabbable>("Cub 03").linkedBodies = pins;
            MakeNetworked<NetworkGrabbable>("Peca Encaix");
            return pins.Length + 4;
        }

        static T MakeNetworked<T>(string namePrefix) where T : NetworkPhysicsBody
        {
            // Els noms els posa TestingSceneBuilder. Si l'Arnau en canvia un, val mes fallar aqui que tenir un objecte sense xarxa.
            var matches = UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)
                .Where(b => b.name.StartsWith(namePrefix, StringComparison.Ordinal)).ToArray();
            if (matches.Length != 1) throw new Exception($"Testing.unity: esperava 1 objecte '{namePrefix}…' i n'hi ha {matches.Length}");
            var go = matches[0].gameObject;
            if (go.transform.parent && (go.transform.parent.lossyScale - Vector3.one).sqrMagnitude > 1e-6f)
                throw new Exception(go.name + ": el pare te escala; XRI el treu del pare en agafar-lo i canviaria de mida");

            var networkObject = go.AddComponent<NetworkObject>();
            networkObject.DontDestroyWithOwner = true;  // si el propietari es desconnecta, torna al servidor en lloc de desapareixer
            networkObject.AutoObjectParentSync = false; // XRI el treu del pare en agafar-lo i NGO ho tractaria com un error

            var sync = go.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            sync.InLocalSpace = false; // el pare pot ser diferent a cada visor mentre esta agafat
            sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
            sync.Interpolate = true;
            sync.UseQuaternionSynchronization = true; // amb angles d'Euler un objecte que gira fa salts
            sync.PositionThreshold = .001f;
            sync.RotAngleThreshold = .2f;

            var body = go.AddComponent<NetworkRigidbody>();
            body.UseRigidBodyForMotion = false;
            body.AutoUpdateKinematicState = false; // ho decideix NetworkPhysicsBody

            // L'ultim, perque en canviar de propietari NetworkRigidbody s'actualitzi abans.
            return go.AddComponent<T>();
        }

        // Com amb els prefabs: l'identificador de xarxa d'un objecte d'escena nomes existeix quan l'escena ja s'ha desat.
        static void SaveSceneHashes(int expected)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var all = UnityEngine.Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None);
            foreach (var networkObject in all) RecalculateHash(networkObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            int unique = all.Select(NetworkHash).Where(h => h != 0).Distinct().Count();
            if (all.Length != expected || unique != expected)
                throw new Exception($"Objectes en xarxa: esperats {expected}, trobats {all.Length}, amb hash unic {unique}");
            if (all.Any(o => !o.InScenePlaced)) throw new Exception("Hi ha objectes que NGO no reconeix com a propis de l'escena");
        }

        static void EnsureInBuildSettings()
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == ScenePath)) return;
            list.Add(new EditorBuildSettingsScene(ScenePath, true)); // al final: Restaurant.unity continua sent la primera
            EditorBuildSettings.scenes = list.ToArray();
        }

        // Cub primitiu amb un material que ja existeix. No fem servir RestaurantGeometry.Box/Mat perque reescriuen malles i
        // materials compartits, i aquest menu no ha de tocar res de les altres escenes.
        static GameObject Block(string name, Transform parent, Vector3 position, Vector3 size)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            block.GetComponent<MeshRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Powder coated charcoal.mat");
            return block;
        }

        // ---------------------------------------------------------------- UI

        static RectTransform UiRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        static RectTransform UiImage(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var rect = UiRect(name, parent, position, size);
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        static Text UiText(string name, Transform parent, Vector2 position, Vector2 size, int fontSize, string content, Color color)
        {
            var text = UiRect(name, parent, position, size).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.text = content;
            text.raycastTarget = false; // nomes els botons han de rebre el raig
            return text;
        }

        static Button UiButton(string name, Transform parent, Vector2 position, Vector2 size, string label, Color color)
        {
            var rect = UiImage(name, parent, position, size, color);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None; // sense saltar de boto amb el joystick
            button.navigation = navigation;
            UiText("Text", rect, Vector2.zero, size, 34, label, Color.white);
            return button;
        }

        // ---------------------------------------------------------------- builds

        // BRASA/05 nomes empaqueta Restaurant.unity; aquest APK arrenca directament a Testing_Online.
        // Te el mateix identificador de paquet, aixi que al visor substitueix el joc instal·lat.
        [MenuItem("BRASA/15 · Crear APK multijugador (Testing_Online)")]
        public static void BuildApk()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Falta Android Build Support a Unity Hub > Installs > 6000.3.24f1 > Add modules.");
            PlayerSettings.Android.forceInternetPermission = true;
            Build(BuildTarget.Android, ApkPath, "BRASA_APK_ONLINE_OK");
        }

        [MenuItem("BRASA/16 · Crear build Windows multijugador (Testing_Online)")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, ExePath, "BRASA_WINDOWS_ONLINE_OK");

        static void Build(BuildTarget target, string path, string okMessage)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = target,
                locationPathName = path,
                options = BuildOptions.None
            });
            if (result.summary.result != BuildResult.Succeeded) throw new BuildFailedException(result.summary.result.ToString());
            Debug.Log(okMessage + ": " + path);
        }
    }

    /// <summary>Treu de l'APK les eines de prova del PC (i, amb elles, el simulador).</summary>
    sealed class StripPcTestFromQuest : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.Android) return; // report es null en prémer Play
            foreach (var root in scene.GetRootGameObjects())
                foreach (var test in root.GetComponentsInChildren<PcTestBootstrap>(true))
                    UnityEngine.Object.DestroyImmediate(test.gameObject);
        }
    }
}
