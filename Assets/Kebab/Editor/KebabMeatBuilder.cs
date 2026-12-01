using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    // Assembles the vertical kebab meat roll modelled in Blender (Tools/Blender/build_kebab_meat.py).
    // KebabMeat.fbx: KebabMeat_Meat (3 meat submeshes), KebabMeat_Skewer (rod + drip plate), KebabMeat_Collision (convex).
    // All pivots on the spit axis at the bottom tip of the rod. Running the menu again updates the same assets in place;
    // nothing outside Assets/Models/Ingredients/KebabMeat (and the two preview PNGs) is touched.
    //
    // Prefab:  KebabMeat            KebabMeatSpit + static convex MeshCollider (knife target, does not turn)
    //            └ Rotor            turns around local Y
    //                ├ Meat         MeshRenderer: Meat_Dark, Meat_Red, Meat_Roasted (readable mesh, replaceable when cut)
    //                └ Skewer       MeshRenderer: Spit_Metal
    public static class KebabMeatBuilder
    {
        public const string Folder = "Assets/Models/Ingredients/KebabMeat";
        public const string ModelPath = Folder + "/KebabMeat.fbx";
        public const string LayoutPath = Folder + "/KebabMeat_Layout.json";
        public const string TexturePath = Folder + "/Textures/KebabMeatPalette.png";
        public const string MaterialFolder = Folder + "/Materials";
        public const string PrefabPath = Folder + "/KebabMeat.prefab";
        public const string RotisseriePath = Root + "/Prefabs/DonerRotisserie.prefab";
        public const string PreviewPath = "Documentation/Previews/08_RotlloCarn_Unity.png";
        public const string ScalePreviewPath = "Documentation/Previews/08_RotlloCarn_Escala.png";
        static readonly string[] MeatMaterials = { "Meat_Dark", "Meat_Red", "Meat_Roasted" };
        const string MetalMaterial = "Spit_Metal";

        [MenuItem("BRASA/09 · Muntar prefab del rotllo de carn (Blender)")]
        public static void Build()
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            var layoutAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            if (model == null || layoutAsset == null) { Debug.LogError("BRASA_KEBABMEAT_MISSING: export it with Tools/Blender/build_kebab_meat.py"); return; }
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");

            var texImporter = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            texImporter.filterMode = FilterMode.Point; texImporter.wrapMode = TextureWrapMode.Clamp; texImporter.anisoLevel = 0;
            texImporter.maxTextureSize = 32; texImporter.mipmapEnabled = false; // one flat colour per facet: no mip bleeding
            texImporter.textureCompression = TextureImporterCompression.Uncompressed;
            texImporter.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            var materials = MeatMaterials.Select(n => FlatMaterial(n, texture, .12f))
                .Append(FlatMaterial(MetalMaterial, texture, .3f)).ToArray();

            model.globalScale = 1; model.useFileScale = true; model.bakeAxisConversion = false;
            model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.None;
            model.meshCompression = ModelImporterMeshCompression.Off;
            model.isReadable = true; // the cutting system will read and rebuild the meat mesh at runtime
            model.optimizeMeshPolygons = false; model.optimizeMeshVertices = false; model.weldVertices = false; // keep Blender order, flat facets
            model.importBlendShapes = false; model.importCameras = false; model.importLights = false; model.importVisibility = false;
            model.animationType = ModelImporterAnimationType.None; model.importAnimation = false;
            model.addCollider = false; model.generateSecondaryUV = false;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            model.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var m in materials) model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), m);
            model.SaveAndReimport();

            var meshes = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().ToArray();
            Mesh meat = meshes.First(m => m.name == "KebabMeat_Meat"), skewer = meshes.First(m => m.name == "KebabMeat_Skewer");
            Mesh collision = meshes.First(m => m.name == "KebabMeat_Collision");
            var renderers = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).GetComponentsInChildren<MeshRenderer>(true);
            var meatSlots = renderers.First(r => r.name == "KebabMeat_Meat").sharedMaterials;
            var skewerSlots = renderers.First(r => r.name == "KebabMeat_Skewer").sharedMaterials;
            // FBX submesh order follows first use in the face list; the slots are remapped by name, so compare as a set.
            if (!meatSlots.Select(s => s ? s.name : "").OrderBy(n => n).SequenceEqual(MeatMaterials.OrderBy(n => n)) ||skewerSlots.Length != 1 || skewerSlots[0] != materials[3])
            { Debug.LogError("BRASA_KEBABMEAT_MATERIALS: unexpected slots " + string.Join(",", meatSlots.Concat(skewerSlots).Select(s => s ? s.name : "null"))); return; }

            var prefab = BuildPrefab(meat, skewer, collision, meatSlots, skewerSlots, layoutAsset);
            AssetDatabase.SaveAssets();

            string checks = Validate(prefab, meat, layoutAsset);
            Capture(prefab);
            CaptureScale(prefab);
            var b = meat.bounds; var sb = skewer.bounds;
            var subTris = string.Join("/", Enumerable.Range(0, meat.subMeshCount).Select(i => meat.GetTriangles(i).Length / 3));
            Debug.Log(System.FormattableString.Invariant($"BRASA_KEBABMEAT_OK: prefab={PrefabPath} meatTris={meat.triangles.Length / 3} (dark/red/roasted {subTris}) ") +
                      System.FormattableString.Invariant($"skewerTris={skewer.triangles.Length / 3} collisionTris={collision.triangles.Length / 3} meatSize={b.size.x:0.###}x{b.size.y:0.###}x{b.size.z:0.###} ") +
                      System.FormattableString.Invariant($"meatY={b.min.y:0.###}-{b.max.y:0.###} rodY={sb.min.y:0.###}-{sb.max.y:0.###} ") + checks);
        }

        // URP Lit, matte: palette texture only, no specular highlights or reflections (cheap on Quest, no realistic gloss).
        static Material FlatMaterial(string name, Texture texture, float smoothness)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", texture); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0); m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        // Built inside a preview scene so the open scene is never modified.
        static GameObject BuildPrefab(Mesh meat, Mesh skewer, Mesh collision, Material[] meatMats, Material[] skewerMats, TextAsset layout)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("KebabMeat");
                SceneManager.MoveGameObjectToScene(root, scene);
                var rotor = new GameObject("Rotor").transform; rotor.SetParent(root.transform, false);
                var meatGo = Part("Meat", rotor, meat, meatMats);
                Part("Skewer", rotor, skewer, skewerMats);
                // The collider stays on the root: the roll is round, so it does not need to turn
                // (no kinematic Rigidbody, no moving collider). The future knife detects this collider.
                var col = root.AddComponent<MeshCollider>();
                col.sharedMesh = collision; col.convex = true;
                var spit = root.AddComponent<KebabMeatSpit>();
                spit.rotor = rotor; spit.meat = meatGo.GetComponent<MeshFilter>(); spit.meatCollider = col; spit.layout = layout;
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static GameObject Part(string name, Transform parent, Mesh mesh, Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        // Layout grid matches the imported mesh; the roll is centred on the axis; Spin() turns it in place.
        static string Validate(GameObject prefab, Mesh meat, TextAsset layoutAsset)
        {
            var layout = JsonUtility.FromJson<KebabMeatLayout>(layoutAsset.text);
            var verts = meat.vertices;
            float worst = 0;
            for (int r = 0; r < layout.rings; r++)
                for (int s = 0; s < layout.sectors; s++)
                {
                    var p = layout.Vertex(r, s);
                    worst = Mathf.Max(worst, verts.Min(v => (v - p).sqrMagnitude));
                }
            worst = Mathf.Sqrt(worst);

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var spit = go.GetComponent<KebabMeatSpit>();
                var meatRenderer = spit.meat.GetComponent<MeshRenderer>();
                Vector3 c0 = meatRenderer.bounds.center;
                spit.Spin(7.5f); // 12 deg/s * 7.5 s = 90 deg
                float angle = spit.Angle;
                Vector3 c1 = meatRenderer.bounds.center;
                float drift = new Vector2(c1.x - c0.x, c1.z - c0.z).magnitude;
                bool ok = worst < 2e-4f && Mathf.Abs(angle - 90f) < .01f && drift < .01f && spit.Layout != null;
                if (!ok) Debug.LogError(System.FormattableString.Invariant($"BRASA_KEBABMEAT_CHECK_FAILED: layoutError={worst:0.#####} angle={angle:0.##} drift={drift:0.####}"));
                return System.FormattableString.Invariant($"layoutGrid={layout.rings}x{layout.sectors} layoutError={worst:0.#####}m spin90={angle:0.##}deg axisDrift={drift:0.####}m checks={(ok ? "PASS" : "FAIL")}");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static PreviewRenderUtility NewPreview(float far = 10)
        {
            var pru = new PreviewRenderUtility();
            var cam = pru.camera;
            cam.fieldOfView = 25; cam.nearClipPlane = .02f; cam.farClipPlane = far;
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

        static void Capture(GameObject prefab)
        {
            var pru = NewPreview();
            try
            {
                pru.InstantiatePrefabInScene(prefab);
                var center = new Vector3(0, .39f, 0);
                Vector2[] views = { new(6, 0), new(25, 45), new(89, 0), new(-70, 20) }; // front, 3/4, top, bottom
                float[] dist = { 2.15f, 2.15f, 1.6f, 1.6f };
                Save(views.Select((v, i) => Shot(pru, center, v, dist[i], 512, 512)).ToArray(), PreviewPath);
            }
            finally { pru.Cleanup(); }
        }

        // Rotisserie of the restaurant, the meat roll, the lettuce and the tomato on the same floor line.
        static void CaptureScale(GameObject prefab)
        {
            var pru = NewPreview();
            try
            {
                var rotisserie = AssetDatabase.LoadAssetAtPath<GameObject>(RotisseriePath);
                var lettuce = AssetDatabase.LoadAssetAtPath<GameObject>(LettuceBuilder.PrefabPath);
                var tomato = AssetDatabase.LoadAssetAtPath<GameObject>(TomatoBuilder.PrefabPath);
                if (rotisserie) pru.InstantiatePrefabInScene(rotisserie).transform.position = new Vector3(-.72f, 0, 0);
                pru.InstantiatePrefabInScene(prefab).transform.position = new Vector3(.2f, 0, 0);
                if (lettuce) pru.InstantiatePrefabInScene(lettuce).transform.position = new Vector3(.58f, 0, 0);
                if (tomato) pru.InstantiatePrefabInScene(tomato).transform.position = new Vector3(.82f, 0, 0);
                Save(new[] { Shot(pru, new Vector3(.02f, .62f, 0), new Vector2(8, 0), 4.2f, 1024, 512) }, ScalePreviewPath);
            }
            finally { pru.Cleanup(); }
        }
    }
}
