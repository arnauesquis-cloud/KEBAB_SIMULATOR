using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    // Assembles the ingredient containers modelled in Blender (Tools/Blender/build_ingredient_containers.py).
    // One FBX per size (Small GN 1/9, Medium GN 1/3, Large GN 1/2), one shared matte steel material, and
    // IngredientContainers_Layout.json with the interior dimensions and reference points.
    // BRASA/11 builds the material and the prefabs in place; nothing outside Folder (and the preview PNGs) is touched.
    // BRASA/12 places the counter station in the open Restaurant scene (replacing a previous copy of it) and saves it.
    public static class IngredientContainerBuilder
    {
        public const string Folder = "Assets/Models/Environment/IngredientContainers";
        public const string LayoutPath = Folder + "/IngredientContainers_Layout.json";
        public const string TexturePath = Folder + "/Textures/ContainerSteelPalette.png";
        public const string MaterialFolder = Folder + "/Materials";
        public const string MaterialPath = MaterialFolder + "/Container_SteelMatte.mat";
        public const string StationPrefabPath = Folder + "/IngredientStation_Counter.prefab";
        public const string ScenePath = "Assets/Kebab/Scenes/Restaurant.unity";
        public const string CounterName = "Taulell · comanda i recollida";
        public const string CounterTopName = "Sobre pedra";
        public const string StationName = "Estacio ingredients · cubetes";
        public const string PreviewPath = "Documentation/Previews/11_Cubetes_Unity.png";
        public const string CounterPreviewPath = "Documentation/Previews/11_Cubetes_Taulell.png";
        const float Gap = 0.012f;                                   // between rims in the row
        static readonly Vector3 StationOnCounter = new(-0.25f, 0f, 0.20f); // counter local space, staff side, free area
        static string ModelPath(ContainerSize s) => $"{Folder}/IngredientContainer_{s}.fbx";
        public static string PrefabPath(ContainerSize s) => $"{Folder}/IngredientContainer_{s}.prefab";

        // Planned distribution: lettuce, tomato, onion, then a free slot for a future ingredient.
        static readonly (string name, ContainerSize size, IngredientKind kind)[] Slots =
        {
            ("Cubeta_01_Enciam", ContainerSize.Large, IngredientKind.Lettuce),
            ("Cubeta_02_Tomaquet", ContainerSize.Medium, IngredientKind.Tomato),
            ("Cubeta_03_Ceba", ContainerSize.Medium, IngredientKind.Onion),
            ("Slot_04_Reserva", ContainerSize.Medium, IngredientKind.None),
        };

        [MenuItem("BRASA/11 · Muntar cubetes d'ingredients (Blender)")]
        public static void Build()
        {
            var layoutAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            if (!layoutAsset) { Debug.LogError("BRASA_CONTAINERS_MISSING: " + LayoutPath + " (export it with Tools/Blender/build_ingredient_containers.py)"); return; }
            var layout = JsonUtility.FromJson<ContainerLayout>(layoutAsset.text);
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");

            var texImporter = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            texImporter.filterMode = FilterMode.Point; texImporter.wrapMode = TextureWrapMode.Clamp; texImporter.anisoLevel = 0;
            texImporter.maxTextureSize = 32; texImporter.mipmapEnabled = false; // one flat colour per facet: no mip bleeding
            texImporter.textureCompression = TextureImporterCompression.Uncompressed;
            texImporter.SaveAndReimport();
            var material = SteelMaterial(AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));

            var prefabs = new Dictionary<ContainerSize, GameObject>();
            var log = new List<string>();
            foreach (ContainerSize size in System.Enum.GetValues(typeof(ContainerSize)))
            {
                var data = layout.sizes.FirstOrDefault(s => s.name == size.ToString());
                if (data == null) { Debug.LogError("BRASA_CONTAINERS_LAYOUT: no entry for " + size); return; }
                var mesh = ImportMesh(ModelPath(size), "IngredientContainer_" + size);
                if (!mesh) return;
                prefabs[size] = BuildContainerPrefab(size, mesh, material, data, layout);
                var b = mesh.bounds;
                log.Add(System.FormattableString.Invariant($"{size}={b.size.x:0.###}x{b.size.y:0.###}x{b.size.z:0.###}/{mesh.triangles.Length / 3}tris"));
            }
            var station = BuildStationPrefab(prefabs, layout);
            AssetDatabase.SaveAssets();

            string checks = Validate(prefabs, layout, station);
            Capture(prefabs, station);
            Debug.Log($"BRASA_CONTAINERS_OK: {string.Join(" ", log)} material={material.name} station={StationPrefabPath} checks={checks}");
        }

        // ---------------------------------------------------------------- assets

        // URP Lit, matte brushed steel: palette texture for the facet shading, soft highlights, little gloss.
        static Material SteelMaterial(Texture texture)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Container_SteelMatte" }; AssetDatabase.CreateAsset(m, MaterialPath); }
            m.SetTexture("_BaseMap", texture); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", .18f); m.SetFloat("_Smoothness", .28f);
            m.SetFloat("_SpecularHighlights", 1); m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 1); m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh ImportMesh(string path, string meshName)
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(path);
            if (model == null) { Debug.LogError("BRASA_CONTAINERS_MISSING: " + path); return null; }
            model.globalScale = 1; model.useFileScale = true; model.bakeAxisConversion = false;
            model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.None;
            model.meshCompression = ModelImporterMeshCompression.Off; model.isReadable = false;
            model.optimizeMeshPolygons = true; model.optimizeMeshVertices = true; model.weldVertices = false; // keep flat facets
            model.importBlendShapes = false; model.importCameras = false; model.importLights = false; model.importVisibility = false;
            model.animationType = ModelImporterAnimationType.None; model.importAnimation = false;
            model.materialImportMode = ModelImporterMaterialImportMode.None; model.addCollider = false; model.generateSecondaryUV = false;
            model.SaveAndReimport();
            var mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m.name == meshName);
            if (!mesh) Debug.LogError("BRASA_CONTAINERS_MESH: " + meshName + " not found in " + path);
            return mesh;
        }

        // Built inside a preview scene so the open scene is never modified.
        static GameObject BuildContainerPrefab(ContainerSize size, Mesh mesh, Material material, ContainerSizeLayout d, ContainerLayout l)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = new GameObject("IngredientContainer_" + size);
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
                // Movable prop: no static flags, lit by light probes, so it can be placed anywhere without a re-bake.

                var anchor = Child("IngredientAnchor", go.transform, d.anchor);
                var fill = Child("FillTop", go.transform, d.fillTop);

                float h = l.height, rim = l.rimWidth, floorY = l.floorY;
                var grab = Child("GrabZone", go.transform, Vector3.zero);
                grab.gameObject.layer = 2; // Ignore Raycast: teleport and UI rays pass through; triggers still fire
                var zone = grab.gameObject.AddComponent<BoxCollider>();
                zone.isTrigger = true;
                zone.center = new Vector3(0, (floorY + h) * .5f, 0);
                zone.size = new Vector3(d.innerTop.x, h - floorY, d.innerTop.z);

                // Hollow shell as five boxes: ingredients and hands can go inside, the rim and walls stay solid.
                var colliders = Child("Colliders", go.transform, Vector3.zero).gameObject;
                Box(colliders, new Vector3(0, floorY * .5f, 0), new Vector3(d.innerTop.x, floorY, d.innerTop.z));
                foreach (float s in new[] { -1f, 1f })
                {
                    Box(colliders, new Vector3(s * (d.width - rim) * .5f, h * .5f, 0), new Vector3(rim, h, d.length));
                    Box(colliders, new Vector3(0, h * .5f, s * (d.length - rim) * .5f), new Vector3(d.width - 2 * rim, h, rim));
                }

                var c = go.AddComponent<IngredientContainer>();
                c.size = size; c.ingredient = IngredientKind.None;
                c.ingredientAnchor = anchor; c.fillTop = fill; c.grabZone = zone;
                c.innerTopSize = new Vector3(d.innerTop.x, h - floorY, d.innerTop.z);
                c.innerFloorSize = new Vector3(d.innerFloor.x, 0, d.innerFloor.z);
                return PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(size));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static Transform Child(string name, Transform parent, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = local;
            return t;
        }

        static void Box(GameObject go, Vector3 center, Vector3 size)
        {
            var b = go.AddComponent<BoxCollider>(); b.center = center; b.size = size;
        }

        // Row of independent nested container prefabs along +X, pivot on the counter surface at the row centre.
        static GameObject BuildStationPrefab(Dictionary<ContainerSize, GameObject> prefabs, ContainerLayout l)
        {
            var widths = Slots.Select(s => l.sizes.First(z => z.name == s.size.ToString()).width).ToArray();
            float total = widths.Sum() + Gap * (widths.Length - 1), x = -total * .5f;
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("IngredientStation_Counter");
                SceneManager.MoveGameObjectToScene(root, scene);
                var station = root.AddComponent<IngredientStation>();
                var containers = new List<IngredientContainer>();
                var reserved = new List<Transform>();
                for (int i = 0; i < Slots.Length; i++)
                {
                    var (name, size, kind) = Slots[i];
                    var pos = new Vector3(x + widths[i] * .5f, 0, 0);
                    x += widths[i] + Gap;
                    if (kind == IngredientKind.None)
                    {
                        reserved.Add(Child(name, root.transform, pos));
                        continue;
                    }
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[size], root.transform);
                    inst.name = name; inst.transform.localPosition = pos;
                    var c = inst.GetComponent<IngredientContainer>(); c.ingredient = kind;
                    containers.Add(c);
                }
                station.containers = containers.ToArray();
                station.reservedSlots = reserved.ToArray();
                var md = l.sizes.First(z => z.name == nameof(ContainerSize.Medium));
                station.reservedSlotSize = new Vector3(md.width, l.height, md.length);
                return PrefabUtility.SaveAsPrefabAsset(root, StationPrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static string Validate(Dictionary<ContainerSize, GameObject> prefabs, ContainerLayout l, GameObject station)
        {
            var errors = new List<string>();
            foreach (var kv in prefabs)
            {
                ContainerSize size = kv.Key; GameObject prefab = kv.Value;
                var d = l.sizes.First(z => z.name == size.ToString());
                var b = prefab.GetComponent<MeshFilter>().sharedMesh.bounds;
                if (Mathf.Abs(b.size.x - d.width) > .001f || Mathf.Abs(b.size.z - d.length) > .001f || Mathf.Abs(b.size.y - l.height) > .001f)
                    errors.Add($"{size} size {b.size} != {d.width}x{l.height}x{d.length}");
                if (Mathf.Abs(b.min.y) > .0005f || Mathf.Abs(b.center.x) > .0005f || Mathf.Abs(b.center.z) > .0005f) errors.Add($"{size} pivot not at base centre");
                var c = prefab.GetComponent<IngredientContainer>();
                if (!c.ingredientAnchor || !c.fillTop || !c.grabZone || !c.grabZone.isTrigger) errors.Add($"{size} reference points");
                if (prefab.GetComponentsInChildren<BoxCollider>().Count(x => !x.isTrigger) != 5) errors.Add($"{size} colliders");
                if (!c.ContainsPoint(prefab.transform.TransformPoint(new Vector3(0, l.fillTopY, 0)))) errors.Add($"{size} grab zone misses the fill point");
            }
            var st = station.GetComponent<IngredientStation>();
            if (st.containers.Length != 3 || st.reservedSlots.Length != 1) errors.Add("station slots");
            if (st.Find(IngredientKind.Lettuce) == null || st.Find(IngredientKind.Tomato) == null || st.Find(IngredientKind.Onion) == null) errors.Add("station ingredients");
            if (errors.Count > 0) Debug.LogError("BRASA_CONTAINERS_CHECKS: " + string.Join("; ", errors));
            return errors.Count == 0 ? "PASS" : "FAIL";
        }

        // ---------------------------------------------------------------- counter placement

        [MenuItem("BRASA/12 · Col·locar cubetes al taulell")]
        public static void PlaceOnCounter()
        {
            var stationPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StationPrefabPath);
            if (!stationPrefab) { Debug.LogError("BRASA_CONTAINERS_PLACE: run BRASA/11 first"); return; }
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath);
            }
            bool wasDirty = scene.isDirty;
            var counter = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == CounterName);
            var top = counter ? counter.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == CounterTopName) : null;
            if (!top) { Debug.LogError("BRASA_CONTAINERS_PLACE: counter '" + CounterName + "' not found in " + ScenePath); return; }

            var old = counter.Find(StationName);
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            var station = (GameObject)PrefabUtility.InstantiatePrefab(stationPrefab, counter);
            Undo.RegisterCreatedObjectUndo(station, "Place ingredient station");
            station.name = StationName;
            float topY = counter.InverseTransformPoint(top.bounds.max).y;
            station.transform.localPosition = new Vector3(StationOnCounter.x, topY, StationOnCounter.z);
            // Turned to face the staff side (+Z): reading from the cook's left, lettuce, tomato, onion, free slot.
            station.transform.localRotation = Quaternion.Euler(0, 180, 0);

            string fit = CheckFit(station, counter, top);
            EditorSceneManager.MarkSceneDirty(scene);
            // Save only when the scene had no other pending edits: never write someone else's unsaved work.
            bool saved = !wasDirty && EditorSceneManager.SaveScene(scene);
            CaptureCounter(station);
            Debug.Log($"BRASA_CONTAINERS_PLACED: {StationName} under '{CounterName}' at local {station.transform.localPosition} counterTopY={top.bounds.max.y:0.###} fit={fit} " +
                      (saved ? "scene=SAVED" : "scene=UNSAVED (it had other pending changes: review them and save with Ctrl+S)"));
        }

        // The station must rest on the counter top, stay inside it and not overlap anything else standing on it.
        static string CheckFit(GameObject station, Transform counter, Renderer top)
        {
            var problems = new List<string>();
            var own = new HashSet<Renderer>(station.GetComponentsInChildren<Renderer>(true));
            var bounds = own.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            var tb = top.bounds;
            if (Mathf.Abs(bounds.min.y - tb.max.y) > .002f) problems.Add($"not resting on the top ({bounds.min.y:0.###} vs {tb.max.y:0.###})");
            if (bounds.min.x < tb.min.x || bounds.max.x > tb.max.x || bounds.min.z < tb.min.z || bounds.max.z > tb.max.z) problems.Add("overhangs the counter top");
            var probe = bounds; probe.Expand(new Vector3(.01f, -.004f, .01f));
            foreach (var r in counter.GetComponentsInChildren<Renderer>(true))
                if (!own.Contains(r) && r.bounds.max.y > tb.max.y + .002f && r.bounds.Intersects(probe)) problems.Add("overlaps " + r.name);
            if (problems.Count > 0) Debug.LogWarning("BRASA_CONTAINERS_FIT: " + string.Join("; ", problems));
            return problems.Count == 0 ? "PASS" : "WARN";
        }

        // Two views of the real counter in the restaurant scene (baked lighting): from the cook's side and from the customers.
        static void CaptureCounter(GameObject station)
        {
            var go = new GameObject("BRASA_TempCapture") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 50; cam.nearClipPlane = .05f; cam.farClipPlane = 40;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#A8B9BC");
            var center = station.transform.position + Vector3.up * .05f;
            var views = new[]
            {
                center + new Vector3(-.15f, .62f, .95f),   // cook standing behind the counter (eye height ~1.7 m)
                center + new Vector3(.55f, .45f, -1.45f),  // customer in front of the counter
            };
            var shots = new List<Texture2D>();
            try
            {
                foreach (var eye in views)
                {
                    go.transform.position = eye; go.transform.LookAt(center);
                    var rt = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                    cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(960, 720, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 960, 720), 0, 0); tex.Apply();
                    shots.Add(tex);
                    cam.targetTexture = null; RenderTexture.active = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
                }
                Save(shots.ToArray(), CounterPreviewPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ---------------------------------------------------------------- previews

        static PreviewRenderUtility NewPreview()
        {
            var pru = new PreviewRenderUtility();
            var cam = pru.camera;
            cam.fieldOfView = 25; cam.nearClipPlane = .01f; cam.farClipPlane = 10;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#34322F");
            pru.lights[0].intensity = 1.2f; pru.lights[0].transform.rotation = Quaternion.Euler(50, 30, 0);
            pru.lights[1].intensity = .5f; pru.lights[1].transform.rotation = Quaternion.Euler(-20, -150, 0);
            pru.ambientColor = new Color(.42f, .42f, .42f);
            return pru;
        }

        static Texture2D Shot(PreviewRenderUtility pru, Vector3 center, Vector2 view, float distance, int w, int h)
        {
            var rot = Quaternion.Euler(view.x, view.y, 0);
            pru.camera.transform.SetPositionAndRotation(center - rot * Vector3.forward * distance, rot);
            pru.BeginStaticPreview(new Rect(0, 0, w, h));
            pru.Render(true);
            return pru.EndStaticPreview();
        }

        static void Save(Texture2D[] shots, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            int w = shots[0].width, h = shots[0].height;
            var sheet = new Texture2D(w * shots.Length, h, TextureFormat.RGB24, false);
            for (int i = 0; i < shots.Length; i++) { sheet.SetPixels(i * w, 0, w, h, shots[i].GetPixels()); UnityEngine.Object.DestroyImmediate(shots[i]); }
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
        }

        // Left: the three sizes side by side. Right: the station row seen from the cook's side and from above.
        static void Capture(Dictionary<ContainerSize, GameObject> prefabs, GameObject station)
        {
            var pru = NewPreview();
            try
            {
                float x = -.32f;
                foreach (var size in new[] { ContainerSize.Small, ContainerSize.Medium, ContainerSize.Large })
                {
                    float w = prefabs[size].GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
                    pru.InstantiatePrefabInScene(prefabs[size]).transform.position = new Vector3(x + w * .5f, 0, 0);
                    x += w + .06f;
                }
                pru.InstantiatePrefabInScene(station).transform.position = new Vector3(0, 0, 1.2f);
                var shots = new[]
                {
                    Shot(pru, new Vector3(-.02f, .05f, 0), new Vector2(32, -30), 1.5f, 640, 512),
                    Shot(pru, new Vector3(0, .05f, 1.2f), new Vector2(38, 180), 1.9f, 640, 512),
                    Shot(pru, new Vector3(0, .05f, 1.2f), new Vector2(89, 0), 1.9f, 640, 512),
                };
                Save(shots, PreviewPath);
            }
            finally { pru.Cleanup(); }
        }
    }

    // Mirrors IngredientContainers_Layout.json (written by Tools/Blender/build_ingredient_containers.py).
    [System.Serializable]
    public sealed class ContainerLayout
    {
        public int version;
        public string space, material;
        public float height, rimWidth, flange, wall, floorY, fillTopY;
        public ContainerSizeLayout[] sizes;
    }

    [System.Serializable]
    public sealed class ContainerSizeLayout
    {
        public string name, gastronorm;
        public float width, length;
        public int tris, verts;
        public Vector3 anchor, fillTop, innerTop, innerFloor;
    }
}
