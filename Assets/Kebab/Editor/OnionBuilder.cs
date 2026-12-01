using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    // Assembles the whole red-onion ingredient modelled in Blender (Tools/Blender/build_onion.py).
    // Onion.fbx holds two meshes: Onion (render, faceted low-poly, submeshes Onion_Skin + Onion_Root)
    // and Onion_Collision (convex hull). Pivot at the base. Running the menu again updates the same assets
    // in place; nothing outside Assets/Models/Ingredients/Onion (and the two preview PNGs) is touched.
    //
    // Future slicing: the render mesh is kept readable and made of closed shells, its long axis is local Y,
    // and Onion_Flesh (OnionCrossSection.png) is created here for the cut faces. No slices are pre-made.
    public static class OnionBuilder
    {
        public const string Folder = "Assets/Models/Ingredients/Onion";
        public const string ModelPath = Folder + "/Onion.fbx";
        public const string PalettePath = Folder + "/Textures/OnionPalette.png";
        public const string CrossSectionPath = Folder + "/Textures/OnionCrossSection.png";
        public const string MaterialFolder = Folder + "/Materials";
        public const string PrefabPath = Folder + "/Onion.prefab";
        public const string FleshMaterialPath = MaterialFolder + "/Onion_Flesh.mat";
        public const string PreviewPath = "Documentation/Previews/09_Ceba_Unity.png";
        public const string ScalePreviewPath = "Documentation/Previews/09_Ceba_Escala.png";
        static readonly string[] MaterialNames = { "Onion_Skin", "Onion_Root" };

        [MenuItem("BRASA/10 · Muntar prefab de la ceba (Blender)")]
        public static void Build()
        {
            var model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (model == null) { Debug.LogError("BRASA_ONION_MISSING: " + ModelPath + " (export it with Tools/Blender/build_onion.py)"); return; }
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");

            var palette = ImportTexture(PalettePath, FilterMode.Point, 32, false); // one flat colour per facet: no mip bleeding
            var crossSection = ImportTexture(CrossSectionPath, FilterMode.Bilinear, 128, true);
            var materials = MaterialNames.Select(n => FlatMaterial(MaterialFolder + "/" + n + ".mat", n, palette)).ToArray();
            var flesh = FlatMaterial(FleshMaterialPath, "Onion_Flesh", crossSection);

            model.globalScale = 1; model.useFileScale = true; model.bakeAxisConversion = false;
            model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.None;
            model.meshCompression = ModelImporterMeshCompression.Off;
            model.isReadable = true; // convex collider cooking + runtime mesh slicing later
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
            var mesh = meshes.First(m => m.name == "Onion");
            var collision = meshes.First(m => m.name == "Onion_Collision");
            var modelRoot = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var slots = modelRoot.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Onion").sharedMaterials;
            if (slots.Length != mesh.subMeshCount || slots.Any(s => !materials.Contains(s)))
            { Debug.LogError("BRASA_ONION_MATERIALS: unexpected slots " + string.Join(",", slots.Select(s => s ? s.name : "null"))); return; }

            var prefab = BuildPrefab(mesh, collision, slots);
            AssetDatabase.SaveAssets();

            Capture(prefab);
            CaptureScale(prefab);
            Report(prefab, mesh, collision, slots, flesh);
        }

        static Texture2D ImportTexture(string path, FilterMode filter, int maxSize, bool mipmaps)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = filter; importer.wrapMode = TextureWrapMode.Clamp; importer.anisoLevel = 0;
            importer.maxTextureSize = maxSize; importer.mipmapEnabled = mipmaps;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // URP Lit, matte, opaque: one texture only, no specular highlights or reflections (cheap on Quest, no realistic gloss).
        static Material FlatMaterial(string path, string name, Texture texture)
        {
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
                var go = new GameObject("Onion");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = materials;
                var col = go.AddComponent<MeshCollider>();
                col.sharedMesh = collision; col.convex = true;
                // Dynamic, grabbable prop like the lettuce and the tomato: no static flags, lit by light probes.
                var body = go.AddComponent<Rigidbody>();
                body.mass = .2f; body.linearDamping = .05f; body.angularDamping = 1.2f; // rolls a little, then settles
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                return PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static void Report(GameObject prefab, Mesh mesh, Mesh collision, Material[] slots, Material flesh)
        {
            var b = mesh.bounds; var cb = collision.bounds;
            var tomato = AssetDatabase.LoadAssetAtPath<GameObject>(TomatoBuilder.PrefabPath);
            var tb = tomato ? tomato.GetComponent<MeshFilter>().sharedMesh.bounds.size : Vector3.zero;
            var col = prefab.GetComponent<MeshCollider>(); var rb = prefab.GetComponent<Rigidbody>();
            bool shadersOk = slots.Append(flesh).All(m => m.shader.name == "Universal Render Pipeline/Lit" && m.GetTexture("_BaseMap") && m.renderQueue < 2500);
            bool checks = Mathf.Abs(b.min.y) < 1e-4f && Mathf.Abs(cb.min.y) < 1e-4f && col.convex && col.sharedMesh == collision
                && rb && !rb.isKinematic && rb.useGravity && mesh.isReadable && shadersOk
                && prefab.transform.childCount == 0 && b.size.x > .06f && b.size.x < .11f;
            Debug.Log(
                System.FormattableString.Invariant($"BRASA_ONION_OK: prefab={PrefabPath} tris={mesh.triangles.Length / 3} verts={mesh.vertexCount} submeshes={mesh.subMeshCount} ") +
                System.FormattableString.Invariant($"materials={string.Join("+", slots.Select(s => s.name))} cutMaterial={flesh.name} size={b.size.x:0.###}x{b.size.y:0.###}x{b.size.z:0.###} minY={b.min.y:0.####} ") +
                System.FormattableString.Invariant($"collisionTris={collision.triangles.Length / 3} collisionSize={cb.size.x:0.###}x{cb.size.y:0.###}x{cb.size.z:0.###} convex={col.convex} mass={rb.mass} ") +
                System.FormattableString.Invariant($"tomato={tb.x:0.###}x{tb.y:0.###}x{tb.z:0.###} checks={(checks ? "PASS" : "FAIL")}"));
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
                var center = new Vector3(0, .052f, 0);
                Vector2[] views = { new(8, 0), new(30, 45), new(89, 0), new(-70, 20) }; // side, 3/4, top, bottom
                Save(views.Select(v => Shot(pru, center, v, .36f, 512, 512)).ToArray(), PreviewPath);
            }
            finally { pru.Cleanup(); }
        }

        // Lettuce, tomato and onion side by side, same camera: checks the relative scale of the ingredients.
        static void CaptureScale(GameObject prefab)
        {
            var lettuce = AssetDatabase.LoadAssetAtPath<GameObject>(LettuceBuilder.PrefabPath);
            var tomato = AssetDatabase.LoadAssetAtPath<GameObject>(TomatoBuilder.PrefabPath);
            var pru = NewPreview();
            try
            {
                if (lettuce) pru.InstantiatePrefabInScene(lettuce).transform.position = new Vector3(-.13f, 0, 0);
                if (tomato) pru.InstantiatePrefabInScene(tomato).transform.position = new Vector3(.03f, 0, 0);
                pru.InstantiatePrefabInScene(prefab).transform.position = new Vector3(.15f, 0, 0);
                Save(new[] { Shot(pru, new Vector3(.01f, .065f, 0), new Vector2(14, 0), .8f, 1024, 512) }, ScalePreviewPath);
            }
            finally { pru.Cleanup(); }
        }
    }
}
