using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    // Assembles the whole-tomato ingredient modelled in Blender (Tools/Blender/build_tomato.py).
    // Tomato.fbx holds two meshes: Tomato (render, faceted low-poly, submeshes Tomato_Skin + Tomato_Leaf)
    // and Tomato_Collision (convex hull). Pivot at the base. Running the menu again updates the same assets
    // in place; nothing outside Assets/Models/Ingredients/Tomato (and the two preview PNGs) is touched.
    public static class TomatoBuilder
    {
        public const string Folder = "Assets/Models/Ingredients/Tomato";
        public const string ModelPath = Folder + "/Tomato.fbx";
        public const string TexturePath = Folder + "/Textures/TomatoPalette.png";
        public const string MaterialFolder = Folder + "/Materials";
        public const string PrefabPath = Folder + "/Tomato.prefab";
        public const string PreviewPath = "Documentation/Previews/07_Tomaquet_Unity.png";
        public const string ScalePreviewPath = "Documentation/Previews/07_Tomaquet_Escala.png";
        static readonly string[] MaterialNames = { "Tomato_Skin", "Tomato_Leaf" };

        [MenuItem("BRASA/08 · Muntar prefab del tomàquet (Blender)")]
        public static void Build()
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (model == null) { Debug.LogError("BRASA_TOMATO_MISSING: " + ModelPath + " (export it with Tools/Blender/build_tomato.py)"); return; }
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");

            var texImporter = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            texImporter.filterMode = FilterMode.Point; texImporter.wrapMode = TextureWrapMode.Clamp; texImporter.anisoLevel = 0;
            texImporter.maxTextureSize = 32; texImporter.mipmapEnabled = false; // one flat colour per facet: no mip bleeding
            texImporter.textureCompression = TextureImporterCompression.Uncompressed;
            texImporter.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            var materials = MaterialNames.Select(n => FlatMaterial(n, texture)).ToArray();

            model.globalScale = 1; model.useFileScale = true; model.bakeAxisConversion = false;
            model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.None;
            model.meshCompression = ModelImporterMeshCompression.Off; model.isReadable = true; // convex collider cooking
            model.optimizeMeshPolygons = true; model.optimizeMeshVertices = true; model.weldVertices = false; // keep flat facets
            model.importBlendShapes = false; model.importCameras = false; model.importLights = false; model.importVisibility = false;
            model.animationType = ModelImporterAnimationType.None; model.importAnimation = false;
            model.addCollider = false; model.generateSecondaryUV = false;
            // Keep the FBX material slots and remap them by name to the project materials.
            model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            model.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var m in materials) model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), m);
            model.SaveAndReimport();

            var meshes = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().ToArray();
            var mesh = meshes.First(m => m.name == "Tomato");
            var collision = meshes.First(m => m.name == "Tomato_Collision");
            var modelRoot = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var slots = modelRoot.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Tomato").sharedMaterials;
            if (slots.Length != mesh.subMeshCount || slots.Any(s => !materials.Contains(s)))
            { Debug.LogError("BRASA_TOMATO_MATERIALS: unexpected slots " + string.Join(",", slots.Select(s => s ? s.name : "null"))); return; }

            var prefab = BuildPrefab(mesh, collision, slots);
            AssetDatabase.SaveAssets();

            Capture(prefab);
            CaptureScale(prefab);
            var b = mesh.bounds;
            var lettuce = AssetDatabase.LoadAssetAtPath<GameObject>(LettuceBuilder.PrefabPath);
            var lb = lettuce ? lettuce.GetComponent<MeshFilter>().sharedMesh.bounds.size : Vector3.zero;
            Debug.Log(
                System.FormattableString.Invariant($"BRASA_TOMATO_OK: prefab={PrefabPath} tris={mesh.triangles.Length / 3} verts={mesh.vertexCount} submeshes={mesh.subMeshCount} ") +
                System.FormattableString.Invariant($"materials={string.Join("+", slots.Select(s => s.name))} size={b.size.x:0.###}x{b.size.y:0.###}x{b.size.z:0.###} minY={b.min.y:0.####} ") +
                System.FormattableString.Invariant($"collisionTris={collision.triangles.Length / 3} lettuce={lb.x:0.###}x{lb.y:0.###}x{lb.z:0.###}"));
        }

        // URP Lit, matte: palette texture only, no specular highlights or reflections (cheap on Quest, no realistic gloss).
        static Material FlatMaterial(string name, Texture texture)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", texture); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0); m.SetFloat("_Smoothness", .15f);
            m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        // Built inside a preview scene so the open scene is never modified.
        static GameObject BuildPrefab(Mesh mesh, Mesh collision, Material[] materials)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = new GameObject("Tomato");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = materials;
                var col = go.AddComponent<MeshCollider>();
                col.sharedMesh = collision; col.convex = true;
                // Dynamic, grabbable prop like the lettuce: no static flags, lit by light probes instead of lightmaps.
                var body = go.AddComponent<Rigidbody>();
                body.mass = .15f; body.linearDamping = .05f; body.angularDamping = 1.2f; // rolls a little, then settles
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                return PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static PreviewRenderUtility NewPreview()
        {
            var pru = new PreviewRenderUtility();
            var cam = pru.camera;
            cam.fieldOfView = 25; cam.nearClipPlane = .01f; cam.farClipPlane = 5;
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
                var center = new Vector3(0, .034f, 0);
                Vector2[] views = { new(8, 0), new(30, 45), new(89, 0), new(-70, 20) }; // side, 3/4, top, bottom
                Save(views.Select(v => Shot(pru, center, v, .3f, 512, 512)).ToArray(), PreviewPath);
            }
            finally { pru.Cleanup(); }
        }

        // Tomato next to the lettuce, same camera: checks the relative scale of the two ingredients.
        static void CaptureScale(GameObject prefab)
        {
            var lettuce = AssetDatabase.LoadAssetAtPath<GameObject>(LettuceBuilder.PrefabPath);
            if (!lettuce) return;
            var pru = NewPreview();
            try
            {
                pru.InstantiatePrefabInScene(lettuce).transform.position = new Vector3(-.075f, 0, 0);
                pru.InstantiatePrefabInScene(prefab).transform.position = new Vector3(.09f, 0, 0);
                Save(new[] { Shot(pru, new Vector3(.01f, .06f, 0), new Vector2(14, 0), .75f, 1024, 512) }, ScalePreviewPath);
            }
            finally { pru.Cleanup(); }
        }
    }
}
