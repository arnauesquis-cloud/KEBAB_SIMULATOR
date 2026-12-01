using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    // Assembles the whole-lettuce ingredient modelled in Blender (Tools/Blender/build_lettuce.py).
    // Lettuce.fbx holds two meshes: LettuceHead (render, faceted low-poly) and LettuceHead_Collision (convex hull).
    // Pivot at the base of the stalk. Running the menu again updates the same assets in place; nothing else is touched.
    public static class LettuceBuilder
    {
        public const string ModelPath = Root + "/Art/Meshes/Lettuce.fbx";
        public const string TexturePath = Root + "/Art/Textures/LettuceHead.png";
        public const string MaterialName = "Lettuce head";
        public const string PrefabFolder = Root + "/Prefabs/Ingredients";
        public const string PrefabPath = PrefabFolder + "/Lettuce.prefab";
        public const string PreviewPath = "Documentation/Previews/06_Enciam_Unity.png";

        [MenuItem("BRASA/07 · Muntar prefab de l'enciam (Blender)")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder(Root + "/Prefabs", "Ingredients");

            var model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (model == null) { Debug.LogError("BRASA_LETTUCE_MISSING: " + ModelPath + " (export it with Tools/Blender/build_lettuce.py)"); return; }
            model.globalScale = 1; model.useFileScale = true; model.bakeAxisConversion = false;
            model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.None;
            model.meshCompression = ModelImporterMeshCompression.Off; model.isReadable = true; // convex collider cooking
            model.optimizeMeshPolygons = true; model.optimizeMeshVertices = true; model.weldVertices = false; // keep flat facets
            model.importBlendShapes = false; model.importCameras = false; model.importLights = false; model.importVisibility = false;
            model.animationType = ModelImporterAnimationType.None; model.importAnimation = false;
            model.materialImportMode = ModelImporterMaterialImportMode.None; model.addCollider = false; model.generateSecondaryUV = false;
            model.SaveAndReimport();

            var texImporter = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            texImporter.filterMode = FilterMode.Point; texImporter.wrapMode = TextureWrapMode.Clamp; texImporter.anisoLevel = 1;
            texImporter.maxTextureSize = 64; texImporter.mipmapEnabled = true; texImporter.textureCompression = TextureImporterCompression.Uncompressed;
            texImporter.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);

            var meshes = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().ToArray();
            var mesh = meshes.First(m => m.name == "LettuceHead");
            var collision = meshes.First(m => m.name == "LettuceHead_Collision");
            var material = Mat(MaterialName, "#FFFFFF", 0, .2f, texture);
            var prefab = BuildPrefab(mesh, collision, material);
            AssetDatabase.SaveAssets();

            Capture(prefab);
            var b = mesh.bounds;
            Debug.Log(System.FormattableString.Invariant($"BRASA_LETTUCE_OK: prefab={PrefabPath} tris={mesh.triangles.Length / 3} verts={mesh.vertexCount} size={b.size.x:0.###}x{b.size.y:0.###}x{b.size.z:0.###} minY={b.min.y:0.####} center={b.center.x:0.###},{b.center.z:0.###} collisionTris={collision.triangles.Length / 3}"));
        }

        // Built inside a preview scene so the open scene is never modified.
        static GameObject BuildPrefab(Mesh mesh, Mesh collision, Material material)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = new GameObject("Lettuce");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                var col = go.AddComponent<MeshCollider>();
                col.sharedMesh = collision; col.convex = true;
                // Dynamic, grabbable prop: no static flags, lit by light probes instead of lightmaps.
                var body = go.AddComponent<Rigidbody>();
                body.mass = .45f; body.linearDamping = .05f; body.angularDamping = .6f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                return PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static void Capture(GameObject prefab)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreviewPath));
            var pru = new PreviewRenderUtility();
            try
            {
                var cam = pru.camera;
                cam.fieldOfView = 25; cam.nearClipPlane = .01f; cam.farClipPlane = 5;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#34322F");
                pru.lights[0].intensity = 1.2f; pru.lights[0].transform.rotation = Quaternion.Euler(50, 30, 0);
                pru.lights[1].intensity = .5f; pru.lights[1].transform.rotation = Quaternion.Euler(-20, -150, 0);
                pru.ambientColor = new Color(.42f, .42f, .42f);
                pru.InstantiatePrefabInScene(prefab);
                var center = new Vector3(0, .065f, 0);
                Vector2[] views = { new(8, 0), new(30, 45), new(89, 0), new(-70, 20) }; // side, 3/4, top, bottom
                var shots = new System.Collections.Generic.List<Texture2D>();
                foreach (var view in views)
                {
                    var rot = Quaternion.Euler(view.x, view.y, 0);
                    cam.transform.SetPositionAndRotation(center - rot * Vector3.forward * .62f, rot);
                    pru.BeginStaticPreview(new Rect(0, 0, 512, 512));
                    pru.Render(true);
                    shots.Add(pru.EndStaticPreview());
                }
                int w = shots[0].width, h = shots[0].height;
                var sheet = new Texture2D(w * shots.Count, h, TextureFormat.RGB24, false);
                for (int i = 0; i < shots.Count; i++) { sheet.SetPixels(i * w, 0, w, h, shots[i].GetPixels()); UnityEngine.Object.DestroyImmediate(shots[i]); }
                sheet.Apply();
                File.WriteAllBytes(PreviewPath, sheet.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(sheet);
            }
            finally { pru.Cleanup(); }
        }
    }
}
