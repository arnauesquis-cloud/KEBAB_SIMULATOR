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
    // Assembles the kebab bread modelled in Blender (Tools/Blender/build_kebab_bread.py).
    //   KebabBread_Flat.fbx    KebabBread_Flat (render, KebabBread_Dough) + KebabBread_Flat_Collision (convex prism)
    //   KebabBread_Rolled.fbx  KebabBread_Rolled (render, submeshes KebabBread_Dough + KebabBread_Filling)
    // Both models share KebabBread_Dough.mat (KebabBread_Dough.png).
    //
    // Prefabs (same hierarchy, two states of one kebab driven by KebabBreadController):
    //   KebabBread_Flat.prefab     starts Flat: flat model visible, kinematic body, ingredients go on top
    //   KebabBread_Rolled.prefab   prefab variant of KebabBread_Flat, starts Rolled: finished kebab, dynamic body
    //
    // Running the menu again updates the same assets in place; nothing outside Assets/Models/Ingredients/KebabBread
    // (and the preview PNGs) is touched. The open scene is never modified.
    public static class KebabBreadBuilder
    {
        public const string Folder = "Assets/Models/Ingredients/KebabBread";
        public const string FlatModelPath = Folder + "/KebabBread_Flat.fbx";
        public const string RolledModelPath = Folder + "/KebabBread_Rolled.fbx";
        public const string DoughTexturePath = Folder + "/Textures/KebabBread_Dough.png";
        public const string FillingTexturePath = Folder + "/Textures/KebabBread_FillingPalette.png";
        public const string MaterialFolder = Folder + "/Materials";
        public const string DoughMaterialName = "KebabBread_Dough";
        public const string FillingMaterialName = "KebabBread_Filling";
        public const string FlatPrefabPath = Folder + "/KebabBread_Flat.prefab";
        public const string RolledPrefabPath = Folder + "/KebabBread_Rolled.prefab";
        public const string PreviewPath = "Documentation/Previews/13_PaKebab_Unity.png";
        public const string ScalePreviewPath = "Documentation/Previews/13_PaKebab_Escala.png";

        [MenuItem("BRASA/13 · Muntar pa de kebab pla i enrotllat (Blender)")]
        public static void Build()
        {
            var flatImporter = (ModelImporter)AssetImporter.GetAtPath(FlatModelPath);
            var rolledImporter = (ModelImporter)AssetImporter.GetAtPath(RolledModelPath);
            if (flatImporter == null || rolledImporter == null)
            { Debug.LogError("BRASA_BREAD_MISSING: export the FBX files with Tools/Blender/build_kebab_bread.py"); return; }
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Folder, "Materials");

            // Dough: soft toasted spots, tiled over both models (mipmaps avoid shimmering in VR).
            var dough = ImportTexture(DoughTexturePath, FilterMode.Bilinear, TextureWrapMode.Repeat, 128, true);
            // Filling: one flat colour per facet, like the other ingredients.
            var palette = ImportTexture(FillingTexturePath, FilterMode.Point, TextureWrapMode.Clamp, 32, false);
            var doughMat = FlatMaterial(MaterialFolder + "/" + DoughMaterialName + ".mat", DoughMaterialName, dough);
            var fillingMat = FlatMaterial(MaterialFolder + "/" + FillingMaterialName + ".mat", FillingMaterialName, palette);

            ConfigureModel(flatImporter, doughMat, fillingMat);
            ConfigureModel(rolledImporter, doughMat, fillingMat);

            var flatMeshes = AssetDatabase.LoadAllAssetsAtPath(FlatModelPath).OfType<Mesh>().ToArray();
            var flatMesh = flatMeshes.First(m => m.name == "KebabBread_Flat");
            var flatCollision = flatMeshes.First(m => m.name == "KebabBread_Flat_Collision");
            var rolledMesh = AssetDatabase.LoadAllAssetsAtPath(RolledModelPath).OfType<Mesh>().First(m => m.name == "KebabBread_Rolled");
            var flatSlots = Slots(FlatModelPath, "KebabBread_Flat");
            var rolledSlots = Slots(RolledModelPath, "KebabBread_Rolled");
            if (flatSlots.Length != 1 || flatSlots[0] != doughMat || rolledSlots.Length != 2 || rolledSlots[0] != doughMat || rolledSlots[1] != fillingMat)
            {
                Debug.LogError("BRASA_BREAD_MATERIALS: unexpected slots flat=" + string.Join(",", flatSlots.Select(s => s ? s.name : "null")) +
                               " rolled=" + string.Join(",", rolledSlots.Select(s => s ? s.name : "null")));
                return;
            }

            var flatPrefab = BuildFlatPrefab(flatMesh, flatCollision, rolledMesh, flatSlots, rolledSlots);
            var rolledPrefab = BuildRolledVariant(flatPrefab);
            AssetDatabase.SaveAssets();

            var errors = Validate(flatPrefab, rolledPrefab, flatMesh, rolledMesh, doughMat, fillingMat);
            Capture(flatPrefab, rolledPrefab);
            CaptureScale(flatPrefab, rolledPrefab);
            Report(flatPrefab, rolledPrefab, flatMesh, flatCollision, rolledMesh, errors);
        }

        static Texture2D ImportTexture(string path, FilterMode filter, TextureWrapMode wrap, int maxSize, bool mipmaps)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = filter; importer.wrapMode = wrap; importer.anisoLevel = 0;
            importer.maxTextureSize = maxSize; importer.mipmapEnabled = mipmaps;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // URP Lit, matte, opaque: one texture, no specular highlights or reflections (cheap on Quest, no gloss).
        static Material FlatMaterial(string path, string name, Texture texture)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", texture); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0); m.SetFloat("_Smoothness", .12f);
            m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        static void ConfigureModel(ModelImporter model, params Material[] materials)
        {
            model.globalScale = 1; model.useFileScale = true; model.bakeAxisConversion = false;
            model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.None;
            model.meshCompression = ModelImporterMeshCompression.Off;
            model.isReadable = true; // convex collider cooking
            model.optimizeMeshPolygons = true; model.optimizeMeshVertices = true; model.weldVertices = false; // keep flat facets
            model.importBlendShapes = false; model.importCameras = false; model.importLights = false; model.importVisibility = false;
            model.animationType = ModelImporterAnimationType.None; model.importAnimation = false;
            model.addCollider = false; model.generateSecondaryUV = false;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            model.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var m in materials) model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), m);
            model.SaveAndReimport();
        }

        static Material[] Slots(string modelPath, string rendererName) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(modelPath).GetComponentsInChildren<MeshRenderer>(true)
                .First(r => r.name == rendererName).sharedMaterials;

        // Built inside a preview scene so the open scene is never modified.
        static GameObject BuildFlatPrefab(Mesh flatMesh, Mesh flatCollision, Mesh rolledMesh, Material[] flatSlots, Material[] rolledSlots)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("KebabBread_Flat");
                SceneManager.MoveGameObjectToScene(root, scene);

                var flat = new GameObject("Flat");
                flat.transform.SetParent(root.transform, false);
                flat.AddComponent<MeshFilter>().sharedMesh = flatMesh;
                flat.AddComponent<MeshRenderer>().sharedMaterials = flatSlots;
                var flatCol = flat.AddComponent<MeshCollider>();
                flatCol.sharedMesh = flatCollision; flatCol.convex = true;
                var surface = new GameObject("IngredientSurface").transform;
                surface.SetParent(flat.transform, false);
                surface.localPosition = new Vector3(0, flatCollision.bounds.max.y, 0);

                var rolled = new GameObject("Rolled");
                rolled.transform.SetParent(root.transform, false);
                rolled.AddComponent<MeshFilter>().sharedMesh = rolledMesh;
                rolled.AddComponent<MeshRenderer>().sharedMaterials = rolledSlots;
                var rb = rolledMesh.bounds;
                var capsule = rolled.AddComponent<CapsuleCollider>();
                capsule.direction = 2; // along Z, the long axis of the kebab
                capsule.center = rb.center; capsule.radius = rb.size.y * .5f; capsule.height = rb.size.z;
                var grip = new GameObject("GripPoint").transform;
                grip.SetParent(rolled.transform, false);
                grip.localPosition = new Vector3(rb.center.x, rb.center.y, rb.center.z);

                // One body for both states: kinematic while flat (stays on the counter), dynamic when rolled (grabbable prop).
                var body = root.AddComponent<Rigidbody>();
                body.mass = .35f; body.linearDamping = .05f; body.angularDamping = 1.5f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                var c = root.AddComponent<KebabBreadController>();
                c.initialState = KebabBreadState.Flat;
                c.flatModel = flat; c.flatCollider = flatCol; c.ingredientSurface = surface;
                c.surfaceRadius = Mathf.Min(flatCollision.bounds.size.x, flatCollision.bounds.size.z) * .5f * .85f;
                c.rolledModel = rolled; c.rolledCollider = capsule; c.gripPoint = grip;
                c.rolledRestHeight = -rb.min.y;
                c.body = body;
                c.ApplyInitialState();
                return PrefabUtility.SaveAsPrefabAsset(root, FlatPrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        // Same kebab, other starting state: a prefab variant, so changes to KebabBread_Flat reach it.
        static GameObject BuildRolledVariant(GameObject flatPrefab)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(flatPrefab, scene);
                go.name = "KebabBread_Rolled";
                var c = go.GetComponent<KebabBreadController>();
                c.initialState = KebabBreadState.Rolled;
                c.ApplyInitialState();
                return PrefabUtility.SaveAsPrefabAsset(go, RolledPrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static List<string> Validate(GameObject flatPrefab, GameObject rolledPrefab, Mesh flatMesh, Mesh rolledMesh, Material dough, Material filling)
        {
            var errors = new List<string>();
            void Check(bool ok, string what) { if (!ok) errors.Add(what); }

            // Models and materials
            var fb = flatMesh.bounds; var rb = rolledMesh.bounds;
            Check(Mathf.Abs(fb.min.y) < 1e-4f, "flat pivot not on its underside");
            Check(Mathf.Abs(fb.center.x) < .01f && Mathf.Abs(fb.center.z) < .01f, "flat pivot not centred");
            Check(fb.size.x > .25f && fb.size.z > .25f && fb.size.y < .01f, "flat bread size " + fb.size);
            Check(rb.center.magnitude < 1e-3f, "rolled pivot not centred");
            Check(rb.size.z > .18f && rb.size.z < .26f && rb.size.x < .075f && rb.size.y < .075f, "rolled size " + rb.size);
            Check(rolledMesh.subMeshCount == 2, "rolled submeshes");
            if (rolledMesh.subMeshCount == 2)
                Check(rolledMesh.GetSubMesh(1).bounds.center.z > rb.size.z * .25f, "filling is not at the +Z (open) end");
            foreach (var m in new[] { dough, filling })
                Check(m.shader.name == "Universal Render Pipeline/Lit" && m.GetTexture("_BaseMap") && m.renderQueue < 2500 && m.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF"), "material " + m.name);
            var flatR = flatPrefab.transform.Find("Flat").GetComponent<MeshRenderer>();
            var rolledR = flatPrefab.transform.Find("Rolled").GetComponent<MeshRenderer>();
            Check(flatR.sharedMaterial == dough && rolledR.sharedMaterials[0] == dough, "dough material not shared");

            // Prefabs
            Check(PrefabUtility.GetPrefabAssetType(rolledPrefab) == PrefabAssetType.Variant
                  && PrefabUtility.GetCorrespondingObjectFromSource(rolledPrefab) == flatPrefab, "rolled prefab is not a variant of the flat one");
            CheckState(flatPrefab, KebabBreadState.Flat, errors);
            CheckState(rolledPrefab, KebabBreadState.Rolled, errors);

            // State switch on an instance (preview scene, nothing saved)
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(flatPrefab, scene);
                go.transform.SetPositionAndRotation(new Vector3(1, 1.08f, 2), Quaternion.Euler(0, 30, 0));
                var c = go.GetComponent<KebabBreadController>();
                c.ApplyInitialState();
                int events = 0; bool lastRolled = false;
                c.onRolledChanged.AddListener(r => { events++; lastRolled = r; });
                var y0 = go.transform.position.y;
                c.SetRolledState(true);
                Check(c.IsRolled && c.IsGrabbable && !c.CanReceiveIngredients && events == 1 && lastRolled, "switch to rolled: state/events");
                Check(!c.flatModel.activeSelf && c.rolledModel.activeSelf && c.rolledCollider.enabled && !c.flatCollider.enabled, "switch to rolled: models/colliders");
                Check(!c.body.isKinematic && c.body.useGravity, "switch to rolled: body should be dynamic");
                Check(Mathf.Abs(go.transform.position.y - (y0 + c.rolledRestHeight)) < 1e-4f, "switch to rolled: rest height");
                Check(c.AttachPoint == c.gripPoint, "rolled attach point");
                c.SetRolledState(true);
                Check(events == 1, "setting the same state twice must do nothing");
                c.SetRolledState(false);
                Check(!c.IsRolled && c.CanReceiveIngredients && !c.IsGrabbable && events == 2 && !lastRolled, "switch to flat: state/events");
                Check(c.flatModel.activeSelf && !c.rolledModel.activeSelf && c.flatCollider.enabled && !c.rolledCollider.enabled, "switch to flat: models/colliders");
                Check(c.body.isKinematic, "switch to flat: body should be kinematic");
                Check(Mathf.Abs(go.transform.position.y - y0) < 1e-4f && Vector3.Angle(go.transform.up, Vector3.up) < .01f, "switch to flat: back on the surface");
                Check(c.IsOverSurface(c.SurfacePoint(.5f, -.3f) + Vector3.up * .02f) && !c.IsOverSurface(go.transform.position + go.transform.right * .3f), "ingredient surface helpers");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            return errors;
        }

        static void CheckState(GameObject prefab, KebabBreadState expected, List<string> errors)
        {
            var c = prefab.GetComponent<KebabBreadController>();
            bool rolled = expected == KebabBreadState.Rolled;
            var body = prefab.GetComponent<Rigidbody>();
            bool ok = c && c.initialState == expected && c.flatModel && c.rolledModel && c.flatCollider && c.rolledCollider
                      && c.ingredientSurface && c.gripPoint && c.body == body
                      && c.flatModel.activeSelf == !rolled && c.rolledModel.activeSelf == rolled
                      && c.flatCollider.enabled == !rolled && c.rolledCollider.enabled == rolled
                      && body.isKinematic == !rolled && !c.flatCollider.isTrigger && !c.rolledCollider.isTrigger
                      && ((MeshCollider)c.flatCollider).convex && prefab.GetComponentsInChildren<Rigidbody>(true).Length == 1;
            if (!ok) errors.Add(prefab.name + " not in a valid " + expected + " state");
        }

        // Cada tros es formata per separat: unir cadenes interpolades amb '+' dona un string i Invariant() no l'accepta (CS1503).
        // Invariant fa servir '.' com a separador decimal, sigui quin sigui l'idioma del PC.
        static string Inv(System.FormattableString s) => System.FormattableString.Invariant(s);

        static void Report(GameObject flatPrefab, GameObject rolledPrefab, Mesh flatMesh, Mesh flatCollision, Mesh rolledMesh, List<string> errors)
        {
            var fb = flatMesh.bounds; var rb = rolledMesh.bounds;
            var c = flatPrefab.GetComponent<KebabBreadController>();
            var capsule = (CapsuleCollider)c.rolledCollider;
            var tomato = AssetDatabase.LoadAssetAtPath<GameObject>(TomatoBuilder.PrefabPath);
            var tb = tomato ? tomato.GetComponent<MeshFilter>().sharedMesh.bounds.size : Vector3.zero;
            Debug.Log(
                Inv($"BRASA_BREAD_OK: flat={FlatPrefabPath} rolled={RolledPrefabPath} variant={PrefabUtility.GetPrefabAssetType(rolledPrefab)} ") +
                Inv($"flatTris={flatMesh.triangles.Length / 3} flatSize={fb.size.x:0.###}x{fb.size.y:0.####}x{fb.size.z:0.###} surfaceRadius={c.surfaceRadius:0.###} ") +
                Inv($"flatCollisionTris={flatCollision.triangles.Length / 3} rolledTris={rolledMesh.triangles.Length / 3} ") +
                Inv($"doughTris={rolledMesh.GetSubMesh(0).indexCount / 3} fillingTris={rolledMesh.GetSubMesh(1).indexCount / 3} ") +
                Inv($"rolledSize={rb.size.x:0.###}x{rb.size.y:0.###}x{rb.size.z:0.###} fillingZ={rolledMesh.GetSubMesh(1).bounds.center.z:0.###} ") +
                Inv($"capsule=r{capsule.radius:0.###}/h{capsule.height:0.###} restHeight={c.rolledRestHeight:0.####} mass={c.body.mass} ") +
                Inv($"tomato={tb.x:0.###}x{tb.y:0.###}x{tb.z:0.###} checks={(errors.Count == 0 ? "PASS" : "FAIL: " + string.Join("; ", errors))}"));
        }

        // ---------------------------------------------------------------- previews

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

        // Flat 3/4, rolled from the open end, rolled side, rolled from above: as the prefabs are saved.
        static void Capture(GameObject flatPrefab, GameObject rolledPrefab)
        {
            var shots = new List<Texture2D>();
            var pru = NewPreview();
            try
            {
                pru.InstantiatePrefabInScene(flatPrefab);
                shots.Add(Shot(pru, new Vector3(0, .002f, 0), new Vector2(40, 200), .85f, 512, 512));
            }
            finally { pru.Cleanup(); }
            pru = NewPreview();
            try
            {
                var rolled = pru.InstantiatePrefabInScene(rolledPrefab);
                rolled.transform.position = Vector3.zero;
                shots.Add(Shot(pru, Vector3.zero, new Vector2(22, 215), .5f, 512, 512));  // looking into the open end (+Z)
                shots.Add(Shot(pru, Vector3.zero, new Vector2(10, 270), .58f, 512, 512)); // side
                shots.Add(Shot(pru, Vector3.zero, new Vector2(70, 160), .55f, 512, 512)); // from above
            }
            finally { pru.Cleanup(); }
            Save(shots.ToArray(), PreviewPath);
        }

        // Flat bread with the tomato and the onion on it, the rolled kebab beside it: relative scale.
        static void CaptureScale(GameObject flatPrefab, GameObject rolledPrefab)
        {
            var tomato = AssetDatabase.LoadAssetAtPath<GameObject>(TomatoBuilder.PrefabPath);
            var onion = AssetDatabase.LoadAssetAtPath<GameObject>(OnionBuilder.PrefabPath);
            var pru = NewPreview();
            try
            {
                var flat = pru.InstantiatePrefabInScene(flatPrefab);
                flat.transform.position = new Vector3(-.1f, 0, 0);
                var c = flat.GetComponent<KebabBreadController>();
                var top = c.ingredientSurface.position;
                if (tomato) pru.InstantiatePrefabInScene(tomato).transform.position = top + new Vector3(-.05f, 0, .03f);
                if (onion) pru.InstantiatePrefabInScene(onion).transform.position = top + new Vector3(.05f, 0, -.02f);
                var rolled = pru.InstantiatePrefabInScene(rolledPrefab);
                rolled.transform.SetPositionAndRotation(new Vector3(.2f, c.rolledRestHeight, 0), Quaternion.Euler(0, -25, 0));
                Save(new[] { Shot(pru, new Vector3(.03f, .03f, 0), new Vector2(30, 0), 1.05f, 1024, 512) }, ScalePreviewPath);
            }
            finally { pru.Cleanup(); }
        }
    }
}
