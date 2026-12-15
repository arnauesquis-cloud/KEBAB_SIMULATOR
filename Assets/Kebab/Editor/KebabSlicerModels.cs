using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    /// <summary>
    /// Construeix el model 3D complet del tallador elèctric de kebab (KebabSlicer.prefab),
    /// aplica el teletransport d'1 sola mà (LeftHand) a totes dues escenes i renderitza vistes 3D.
    /// </summary>
    public static class KebabSlicerModels
    {
        public const string PrefabPath = "Assets/Kebab/Prefabs/KebabSlicer.prefab";
        public const string ObjPath = "Assets/Kebab/Art/Meshes/OBJ/Tallador_Kebab_3D.obj";
        public const string PreviewsDir = "Documentation/Previews";

        [MenuItem("BRASA/10 · Generar tallador de kebab 3D i aplicar TP 1 mà")]
        public static void BuildSlicerAndApplySingleHandTeleport()
        {
            Reset();
            foreach (var dir in new[] { "Art/Materials", "Art/Meshes", "Art/Meshes/OBJ", "Prefabs" })
                Directory.CreateDirectory(Root + "/" + dir);
            Directory.CreateDirectory(PreviewsDir);

            // 1. Crea les malles 3D procedurals i el prefab KebabSlicer.prefab amb XRGrabInteractable.
            var slicerPrefab = CreateKebabSlicerPrefab();

            // 2. Aplica teletransport d'1 sola mà (LeftHand) i col·loca el tallador a Restaurant.unity i Testing.unity.
            UpdateRestaurantScene(slicerPrefab);
            UpdateTestingScene(slicerPrefab);
            UpdateTrackingRigPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. Renderitza previsualitzacions reals del model 3D a Unity (vistes d'estudi i dins la cuina).
            RenderSlicerPreviews(slicerPrefab);

            // 4. Valida l'escena del restaurant i configuració XR.
            QuestProjectSetup.Validate();

            Debug.Log("BRASA_KEBAB_SLICER_OK: Model 3D KebabSlicer.prefab creat, integrat a les 2 escenes i TP configurat a 1 sola mà (LeftHand).");
        }

        public static GameObject CreateKebabSlicerPrefab()
        {
            Material brushedSteel = LoadOrCreateMat("Brushed stainless steel", "#AFBABC", 0.72f, 0.42f);
            Material polishedSteel = LoadOrCreateMat("Polished steel", "#DEE4E3", 0.88f, 0.68f);
            Material charcoal = LoadOrCreateMat("Powder coated charcoal", "#263333", 0.22f, 0.30f);
            Material darkRecess = LoadOrCreateMat("Slicer dark recess", "#171E1F", 0.15f, 0.20f);
            Material oxblood = LoadOrCreateMat("Enamel oxblood", "#84383F", 0.10f, 0.34f);

            Mesh hoodMesh = BuildHoodMesh();
            Mesh bladeMesh = BuildCircularBladeMesh();
            Mesh wheelMesh = BuildKnurledWheelMesh();
            Mesh collarMesh = BuildCollarMesh();
            Mesh motorMesh = BuildMotorHousingMesh();
            Mesh plateMesh = BuildSidePlateMesh();
            Mesh gripMesh = BuildPistolGripMesh();

            var root = Group("Tallador electric de kebab");

            // 1. Carcassa frontal d'acer amb obertura mitja lluna i faldons laterals
            Object("Carcassa frontal acer", root, hoodMesh, brushedSteel, Vector3.zero);

            // 2. Set nervadures verticals + ranures fosques subtils a la cara frontal
            float[] ribXs = { -0.045f, -0.030f, -0.015f, 0f, 0.015f, 0.030f, 0.045f };
            for (int i = 0; i < ribXs.Length; i++)
            {
                float rx = ribXs[i];
                float yBottom = 0.082f;
                float yTop = 0.173f - 17.5f * rx * rx;
                float h = yTop - yBottom;
                float cy = (yBottom + yTop) * 0.5f;
                Box($"Nervadura {i + 1}", root, new Vector3(rx, cy, 0.0922f), new Vector3(0.0055f, h, 0.0038f), brushedSteel, 0.0016f);
                Box($" Solc nervadura {i + 1}", root, new Vector3(rx, cy, 0.0908f), new Vector3(0.0078f, h + 0.002f, 0.0012f), darkRecess, 0f);
            }

            // Detalls de tancament lateral a la part baixa de la carcassa
            foreach (float sx in new[] { -1f, 1f })
            {
                var latch = Box("Tancament lateral", root, new Vector3(sx * 0.0585f, 0.046f, 0.073f), new Vector3(0.003f, 0.018f, 0.011f), darkRecess, 0.0008f);
                latch.transform.localEulerAngles = new Vector3(0f, 0f, sx * -5f);
                var pin = Cylinder(" passador lateral", root, new Vector3(sx * 0.0595f, 0.051f, 0.075f), 0.0028f, 0.004f, polishedSteel, 10);
                pin.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
            }

            // 3. Rodeta superior dentada d'ajust de gruix + ranura superior
            Box("Ranura ajust superior", root, new Vector3(0f, 0.184f, 0.070f), new Vector3(0.012f, 0.008f, 0.032f), darkRecess, 0.001f);
            Object("Rodeta ajust gruix", root, wheelMesh, polishedSteel, new Vector3(0f, 0.180f, 0.070f));

            // 4. Fulla circular rotativa interior (sub-objecte mobil per girar en VR)
            var bladeGo = Object("Fulla circular", root, bladeMesh, polishedSteel, new Vector3(0f, 0.101f, 0.073f));
            var hubBolt = Cylinder("Cargol central fulla", bladeGo.transform, new Vector3(0f, 0f, 0.002f), 0.009f, 0.004f, brushedSteel, 18);
            hubBolt.transform.localEulerAngles = new Vector3(90f, 0f, 0f);

            // Fons interior fosc darrere la fulla per donar contrast net a l'obertura
            var innerBack = Cylinder("Fons protector interior", root, new Vector3(0f, 0.104f, 0.059f), 0.056f, 0.004f, darkRecess, 28);
            innerBack.transform.localEulerAngles = new Vector3(90f, 0f, 0f);

            // 5. Anell fosc d'unió darrere la carcassa d'acer
            Object("Anell suport negre", root, collarMesh, charcoal, new Vector3(0f, 0.112f, 0.047f));

            // 6. Cos horitzontal del motor + ranures posteriors + plaques metàl·liques laterals
            Object("Cos motor", root, motorMesh, charcoal, new Vector3(0f, 0.128f, 0f));
            Object("Placa lateral dreta", root, plateMesh, brushedSteel, new Vector3(0.0332f, 0.128f, -0.008f));
            var leftPlate = Object("Placa lateral esquerra", root, plateMesh, brushedSteel, new Vector3(-0.0332f, 0.128f, -0.008f));
            leftPlate.transform.localScale = new Vector3(-1f, 1f, 1f);

            for (int i = 0; i < 4; i++)
            {
                float ly = 0.117f + i * 0.0075f;
                float dy = ly - 0.128f;
                float localHalfW = Mathf.Sqrt(Mathf.Max(0.0001f, 0.0315f * 0.0315f - dy * dy));
                Box($"Ranura ventilacio {i + 1}", root, new Vector3(0f, ly, -0.050f), new Vector3(localHalfW * 2.02f, 0.0028f, 0.024f), darkRecess, 0.0005f);
            }

            // 7. Empunyadura ergonòmica tipus pistola + gatell granat + protector de cable
            Object("Empunyadura pistola", root, gripMesh, charcoal, Vector3.zero);

            Box(" allotjament gatell", root, new Vector3(0f, 0.086f, 0.002f), new Vector3(0.018f, 0.032f, 0.018f), darkRecess, 0.002f);
            var triggerGo = Box("Gatell", root, new Vector3(0f, 0.084f, 0.010f), new Vector3(0.013f, 0.026f, 0.014f), oxblood, 0.003f);
            triggerGo.transform.localEulerAngles = new Vector3(16f, 0f, 0f);

            // Protector de cable inferior + anella per penjar
            var bootGroup = Group("Protector cable inferior", root, new Vector3(0f, 0.013f, -0.067f));
            bootGroup.localEulerAngles = new Vector3(-38f, 0f, 0f);
            Cylinder(" Manguito goma", bootGroup, new Vector3(0f, 0f, -0.012f), 0.0075f, 0.024f, charcoal, 12).transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            for (int r = 0; r < 3; r++)
                Cylinder($" Anell goma {r + 1}", bootGroup, new Vector3(0f, 0f, -0.006f - r * 0.006f), 0.0092f, 0.0028f, darkRecess, 12).transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            var loop = Cylinder(" Anella penjar", bootGroup, new Vector3(0f, -0.008f, -0.010f), 0.0065f, 0.003f, charcoal, 14);
            loop.transform.localEulerAngles = new Vector3(0f, 90f, 0f);

            // Cap dels fills ha de ser estàtic perquè el tallador es mou en VR
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            // Exporta el conjunt combinat com a fitxer .OBJ estàndard per documentació/ús extern
            ExportHierarchyToObj(root, ObjPath);

            // 8. Colliders compostos precisos (capçal + empunyadura) perquè s'aguanti dret sobre el taulell
            var headCol = root.gameObject.AddComponent<BoxCollider>();
            headCol.center = new Vector3(0f, 0.098f, 0.022f);
            headCol.size = new Vector3(0.128f, 0.180f, 0.145f);

            var gripColGo = new GameObject("Collider empunyadura");
            gripColGo.transform.SetParent(root, false);
            gripColGo.transform.localPosition = new Vector3(0f, 0.056f, -0.044f);
            gripColGo.transform.localEulerAngles = new Vector3(-28f, 0f, 0f);
            var gripCol = gripColGo.AddComponent<BoxCollider>();
            gripCol.size = new Vector3(0.038f, 0.105f, 0.046f);

            // Punt d'agafada (AttachTransform) a l'empunyadura perquè la mà VR l'agafi com una pistola
            var attachGo = new GameObject("GripAttachPoint");
            attachGo.transform.SetParent(root, false);
            attachGo.transform.localPosition = new Vector3(0f, 0.062f, -0.038f);
            attachGo.transform.localEulerAngles = new Vector3(-18f, 0f, 0f);

            // Rigidbody + XRGrabInteractable oficial de Unity + script TalladorKebabVR
            var rb = root.gameObject.AddComponent<Rigidbody>();
            rb.mass = 0.65f;
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var grab = root.gameObject.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.useDynamicAttach = false;
            grab.matchAttachPosition = true;
            grab.matchAttachRotation = true;
            grab.attachTransform = attachGo.transform;
            grab.throwOnDetach = true;

            var slicerBehaviour = root.gameObject.AddComponent<Brasa.TalladorKebabVR>();
            slicerBehaviour.fullaCircular = bladeGo.transform;
            slicerBehaviour.gatell = triggerGo.transform;

            var savedPrefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            return savedPrefab;
        }

        // Construeix la carcassa frontal d'acer amb l'arc arrodonit, els faldons laterals i l'obertura en mitja lluna.
        static Mesh BuildHoodMesh()
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            var uv = new List<Vector2>();

            float zFront = 0.0905f;
            float zChamfer = 0.0865f;
            float zBack = 0.050f;
            float yBridge = 0.074f;
            float yBottom = 0.008f;
            float xWin = 0.042f;

            // Contorn exterior perimetral (des de baix-esquerra, pujant per l'arc i baixant fins a baix-dreta)
            var outerPts = new List<Vector2>();
            int sideSteps = 6;
            for (int i = 0; i <= sideSteps; i++)
            {
                float t = i / (float)sideSteps;
                outerPts.Add(new Vector2(Mathf.Lerp(-0.054f, -0.065f, t), Mathf.Lerp(yBottom, 0.118f, t)));
            }
            int archSteps = 24;
            for (int i = 1; i < archSteps; i++)
            {
                float a = Mathf.PI * (1f - i / (float)archSteps);
                outerPts.Add(new Vector2(Mathf.Cos(a) * 0.065f, 0.120f + Mathf.Sin(a) * 0.066f));
            }
            for (int i = 0; i <= sideSteps; i++)
            {
                float t = i / (float)sideSteps;
                outerPts.Add(new Vector2(Mathf.Lerp(0.065f, 0.054f, t), Mathf.Lerp(0.118f, yBottom, t)));
            }
            // Tanca per la base recta inferior (dreta -> esquerra)
            outerPts.Add(new Vector2(-0.054f, yBottom));

            // 1. Faldó perimetral exterior + xamfrà frontal
            for (int i = 0; i < outerPts.Count - 1; i++)
            {
                Vector2 a2 = outerPts[i];
                Vector2 b2 = outerPts[i + 1];
                Vector2 mid = (a2 + b2) * 0.5f;
                Vector3 outDir = new Vector3(mid.x, mid.y - 0.09f, 0f).normalized;
                if (i == outerPts.Count - 2) outDir = Vector3.down;

                Vector2 aIn = a2 + new Vector2(-Mathf.Sign(a2.x) * 0.0025f, a2.y > 0.12f ? -0.0025f : 0.001f);
                Vector2 bIn = b2 + new Vector2(-Mathf.Sign(b2.x) * 0.0025f, b2.y > 0.12f ? -0.0025f : 0.001f);
                if (i == outerPts.Count - 2)
                {
                    aIn = new Vector2(a2.x, yBottom + 0.002f);
                    bIn = new Vector2(b2.x, yBottom + 0.002f);
                }

                // Xamfrà entre cara frontal i faldó
                AddQuad(v, tri, uv,
                    new Vector3(aIn.x, aIn.y, zFront),
                    new Vector3(bIn.x, bIn.y, zFront),
                    new Vector3(b2.x, b2.y, zChamfer),
                    new Vector3(a2.x, a2.y, zChamfer),
                    (outDir + Vector3.forward).normalized);

                // Faldó profund fins a zBack
                AddQuad(v, tri, uv,
                    new Vector3(a2.x, a2.y, zChamfer),
                    new Vector3(b2.x, b2.y, zChamfer),
                    new Vector3(b2.x, b2.y, zBack),
                    new Vector3(a2.x, a2.y, zBack),
                    outDir);

                // Cara interior del faldó (perquè sigui sòlid des de qualsevol angle)
                AddQuad(v, tri, uv,
                    new Vector3(a2.x * 0.96f, a2.y, zBack),
                    new Vector3(b2.x * 0.96f, b2.y, zBack),
                    new Vector3(b2.x * 0.96f, b2.y, zChamfer),
                    new Vector3(a2.x * 0.96f, a2.y, zChamfer),
                    -outDir);
            }

            // 2. Cara frontal superior (per sobre de l'obertura yBridge = 0.074 fins a l'arc superior)
            int cols = 28;
            for (int i = 0; i < cols; i++)
            {
                float x0 = Mathf.Lerp(-0.063f, 0.063f, i / (float)cols);
                float x1 = Mathf.Lerp(-0.063f, 0.063f, (i + 1) / (float)cols);
                float yTop0 = TopArchY(x0);
                float yTop1 = TopArchY(x1);

                AddQuad(v, tri, uv,
                    new Vector3(x0, yBridge, zFront),
                    new Vector3(x0, yTop0, zFront),
                    new Vector3(x1, yTop1, zFront),
                    new Vector3(x1, yBridge, zFront),
                    Vector3.forward);

                // Cara posterior de la xapa superior
                AddQuad(v, tri, uv,
                    new Vector3(x0, yBridge, zFront - 0.004f),
                    new Vector3(x1, yBridge, zFront - 0.004f),
                    new Vector3(x1, yTop1, zFront - 0.004f),
                    new Vector3(x0, yTop0, zFront - 0.004f),
                    Vector3.back);
            }

            // 3. Galtes laterals inferiors (esquerra i dreta de l'obertura en mitja lluna)
            int cheekRows = 8;
            for (int r = 0; r < cheekRows; r++)
            {
                float t0 = r / (float)cheekRows;
                float t1 = (r + 1) / (float)cheekRows;
                float y0 = Mathf.Lerp(yBottom + 0.001f, yBridge, t0);
                float y1 = Mathf.Lerp(yBottom + 0.001f, yBridge, t1);
                float xOuter0 = Mathf.Lerp(0.052f, 0.059f, t0);
                float xOuter1 = Mathf.Lerp(0.052f, 0.059f, t1);

                // Esquerra (frontal + posterior sòlida)
                AddQuad(v, tri, uv,
                    new Vector3(-xOuter0, y0, zFront),
                    new Vector3(-xOuter1, y1, zFront),
                    new Vector3(-xWin, y1, zFront),
                    new Vector3(-xWin, y0, zFront),
                    Vector3.forward);
                AddQuad(v, tri, uv,
                    new Vector3(-xOuter0, y0, zBack + 0.002f),
                    new Vector3(-xWin, y0, zBack + 0.002f),
                    new Vector3(-xWin, y1, zBack + 0.002f),
                    new Vector3(-xOuter1, y1, zBack + 0.002f),
                    Vector3.back);

                // Dreta (frontal + posterior sòlida)
                AddQuad(v, tri, uv,
                    new Vector3(xWin, y0, zFront),
                    new Vector3(xWin, y1, zFront),
                    new Vector3(xOuter1, y1, zFront),
                    new Vector3(xOuter0, y0, zFront),
                    Vector3.forward);
                AddQuad(v, tri, uv,
                    new Vector3(xWin, y0, zBack + 0.002f),
                    new Vector3(xOuter0, y0, zBack + 0.002f),
                    new Vector3(xOuter1, y1, zBack + 0.002f),
                    new Vector3(xWin, y1, zBack + 0.002f),
                    Vector3.back);
            }

            // 4. Part inferior frontal sota la corba de mitja lluna + rampa còncava cap a la fulla
            int winCols = 24;
            for (int i = 0; i < winCols; i++)
            {
                float u0 = i / (float)winCols;
                float u1 = (i + 1) / (float)winCols;
                float x0 = Mathf.Lerp(-xWin, xWin, u0);
                float x1 = Mathf.Lerp(-xWin, xWin, u1);

                float yc0 = CrescentY(x0, xWin, 0.025f, yBridge);
                float yc1 = CrescentY(x1, xWin, 0.025f, yBridge);

                // Faldó frontal sota la mitja lluna + tancament posterior sòlid
                AddQuad(v, tri, uv,
                    new Vector3(x0, yBottom + 0.001f, zFront),
                    new Vector3(x0, yc0, zFront),
                    new Vector3(x1, yc1, zFront),
                    new Vector3(x1, yBottom + 0.001f, zFront),
                    Vector3.forward);

                Vector3 inner0 = new Vector3(x0 * 0.92f, yc0 + 0.010f, zBack + 0.002f);
                Vector3 inner1 = new Vector3(x1 * 0.92f, yc1 + 0.010f, zBack + 0.002f);
                AddQuad(v, tri, uv,
                    new Vector3(x0, yBottom + 0.001f, zBack + 0.002f),
                    new Vector3(x1, yBottom + 0.001f, zBack + 0.002f),
                    inner1,
                    inner0,
                    Vector3.back);

                // Rampa còncava interior (boca d'entrada cap a la fulla circular)
                AddQuad(v, tri, uv,
                    new Vector3(x0, yc0, zFront),
                    inner0,
                    inner1,
                    new Vector3(x1, yc1, zFront),
                    (Vector3.up + Vector3.forward * 0.4f).normalized);

                // Sostre horitzontal de la finestra superior (yBridge)
                AddQuad(v, tri, uv,
                    new Vector3(x0, yBridge, zFront),
                    new Vector3(x1, yBridge, zFront),
                    new Vector3(x1 * 0.94f, yBridge, 0.062f),
                    new Vector3(x0 * 0.94f, yBridge, 0.062f),
                    Vector3.down);
            }

            return SaveCustomMesh("KebabSlicer_Hood", v, tri, uv);
        }

        static float TopArchY(float x)
        {
            float clamped = Mathf.Clamp(x / 0.0635f, -1f, 1f);
            return 0.119f + Mathf.Sqrt(Mathf.Max(0f, 1f - clamped * clamped)) * 0.065f;
        }

        static float CrescentY(float x, float halfWidth, float yMin, float yMax)
        {
            float nx = Mathf.Clamp(x / halfWidth, -1f, 1f);
            return yMin + (yMax - yMin) * (nx * nx);
        }

        // Construeix el disc metàl·lic esmolat de la fulla circular interior.
        static Mesh BuildCircularBladeMesh()
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            var uv = new List<Vector2>();

            int segs = 48;
            float rHub = 0.039f;
            float rEdge = 0.052f;
            float halfThick = 0.0018f;

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));

                // Cara frontal plana + bisell esmolat exterior
                AddTri(v, tri, uv,
                    new Vector3(0f, 0f, halfThick),
                    new Vector3(d0.x * rHub, d0.y * rHub, halfThick),
                    new Vector3(d1.x * rHub, d1.y * rHub, halfThick),
                    Vector3.forward);

                AddQuad(v, tri, uv,
                    new Vector3(d0.x * rHub, d0.y * rHub, halfThick),
                    new Vector3(d0.x * rEdge, d0.y * rEdge, 0f),
                    new Vector3(d1.x * rEdge, d1.y * rEdge, 0f),
                    new Vector3(d1.x * rHub, d1.y * rHub, halfThick),
                    Vector3.forward);

                // Cara posterior plana + bisell posterior
                AddTri(v, tri, uv,
                    new Vector3(0f, 0f, -halfThick),
                    new Vector3(d1.x * rHub, d1.y * rHub, -halfThick),
                    new Vector3(d0.x * rHub, d0.y * rHub, -halfThick),
                    Vector3.back);

                AddQuad(v, tri, uv,
                    new Vector3(d0.x * rHub, d0.y * rHub, -halfThick),
                    new Vector3(d1.x * rHub, d1.y * rHub, -halfThick),
                    new Vector3(d1.x * rEdge, d1.y * rEdge, 0f),
                    new Vector3(d0.x * rEdge, d0.y * rEdge, 0f),
                    Vector3.back);
            }

            return SaveCustomMesh("KebabSlicer_Blade", v, tri, uv);
        }

        // Construeix la rodeta superior dentada d'ajust de gruix.
        static Mesh BuildKnurledWheelMesh()
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            var uv = new List<Vector2>();

            int teeth = 32;
            float halfX = 0.0042f;
            for (int i = 0; i < teeth * 2; i++)
            {
                float a0 = (i / (float)(teeth * 2)) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)(teeth * 2)) * Mathf.PI * 2f;
                float r0 = (i % 2 == 0) ? 0.0145f : 0.0130f;
                float r1 = ((i + 1) % 2 == 0) ? 0.0145f : 0.0130f;

                Vector3 p0L = new Vector3(-halfX, Mathf.Sin(a0) * r0, Mathf.Cos(a0) * r0);
                Vector3 p1L = new Vector3(-halfX, Mathf.Sin(a1) * r1, Mathf.Cos(a1) * r1);
                Vector3 p0R = new Vector3(halfX, Mathf.Sin(a0) * r0, Mathf.Cos(a0) * r0);
                Vector3 p1R = new Vector3(halfX, Mathf.Sin(a1) * r1, Mathf.Cos(a1) * r1);

                Vector3 radial = new Vector3(0f, Mathf.Sin((a0 + a1) * 0.5f), Mathf.Cos((a0 + a1) * 0.5f));
                AddQuad(v, tri, uv, p0L, p1L, p1R, p0R, radial);
                AddTri(v, tri, uv, new Vector3(-halfX, 0f, 0f), p0L, p1L, Vector3.left);
                AddTri(v, tri, uv, new Vector3(halfX, 0f, 0f), p1R, p0R, Vector3.right);
            }

            return SaveCustomMesh("KebabSlicer_Thumbwheel", v, tri, uv);
        }

        // Construeix l'anell ovalat fosc d'unió entre la carcassa d'acer i el motor.
        static Mesh BuildCollarMesh()
        {
            return BuildLoftedTubeMesh("KebabSlicer_Collar", 28, new[]
            {
                (new Vector3(0f, 0f, -0.009f), 0.048f, 0.056f),
                (new Vector3(0f, 0f, -0.006f), 0.052f, 0.061f),
                (new Vector3(0f, 0f,  0.006f), 0.052f, 0.061f),
                (new Vector3(0f, 0f,  0.009f), 0.049f, 0.057f),
            });
        }

        // Construeix el cos horitzontal arrodonit del motor elèctric.
        static Mesh BuildMotorHousingMesh()
        {
            return BuildLoftedTubeMesh("KebabSlicer_Motor", 28, new[]
            {
                (new Vector3(0f, 0f, -0.080f), 0.012f, 0.012f),
                (new Vector3(0f, 0f, -0.076f), 0.025f, 0.024f),
                (new Vector3(0f, 0f, -0.066f), 0.032f, 0.031f),
                (new Vector3(0f, 0f, -0.030f), 0.033f, 0.032f),
                (new Vector3(0f, 0f,  0.020f), 0.033f, 0.032f),
                (new Vector3(0f, 0f,  0.044f), 0.034f, 0.034f),
            });
        }

        // Construeix la placa metàl·lica trapezoïdal sense marques comercials del lateral del motor.
        static Mesh BuildSidePlateMesh()
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            var uv = new List<Vector2>();

            Vector3 p0 = new Vector3(0f, -0.011f, -0.028f);
            Vector3 p1 = new Vector3(0f,  0.011f, -0.022f);
            Vector3 p2 = new Vector3(0f,  0.011f,  0.025f);
            Vector3 p3 = new Vector3(0f, -0.011f,  0.019f);
            Vector3 d = new Vector3(0.0012f, 0f, 0f);

            AddQuad(v, tri, uv, p0 + d, p1 + d, p2 + d, p3 + d, Vector3.right);
            AddQuad(v, tri, uv, p0, p3, p2, p1, Vector3.left);
            return SaveCustomMesh("KebabSlicer_SidePlate", v, tri, uv);
        }

        // Construeix l'empunyadura ergonòmica tipus pistola amb 3 solcs per als dits i taló arrodonit.
        static Mesh BuildPistolGripMesh()
        {
            var slices = new List<(Vector3 center, float rx, float rz)>();
            int steps = 18;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps; // 0 = base inferior (taló), 1 = unió amb el cos del motor
                float y = Mathf.Lerp(0.010f, 0.114f, t);
                float zBase = Mathf.Lerp(-0.068f, -0.012f, t);

                // 3 ondulacions ergonòmiques per als dits a la part frontal de l'empunyadura
                float fingerWave = (t > 0.16f && t < 0.84f)
                    ? Mathf.Sin((t - 0.16f) / 0.68f * Mathf.PI * 3f) * 0.0028f
                    : 0f;

                // Taló lleugerament eixamplat a la part baixa per reposar el palmell
                float heelFlare = Mathf.Exp(-Mathf.Pow((t - 0.10f) / 0.10f, 2f)) * 0.0045f;
                float endCapScale = t < 0.05f ? Mathf.Lerp(0.45f, 1f, t / 0.05f) : 1f;

                float rx = (0.0175f + heelFlare * 0.4f) * endCapScale;
                float rz = (0.0225f + fingerWave + heelFlare) * endCapScale;
                Vector3 center = new Vector3(0f, y, zBase + fingerWave * 0.5f);
                slices.Add((center, rx, rz));
            }

            return BuildVerticalLoftedMesh("KebabSlicer_Grip", 24, slices.ToArray());
        }

        static Mesh BuildLoftedTubeMesh(string key, int segs, (Vector3 center, float rx, float ry)[] rings)
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            var uv = new List<Vector2>();

            for (int r = 0; r < rings.Length - 1; r++)
            {
                var r0 = rings[r];
                var r1 = rings[r + 1];
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (i / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;

                    Vector3 p00 = r0.center + new Vector3(Mathf.Cos(a0) * r0.rx, Mathf.Sin(a0) * r0.ry, 0f);
                    Vector3 p01 = r0.center + new Vector3(Mathf.Cos(a1) * r0.rx, Mathf.Sin(a1) * r0.ry, 0f);
                    Vector3 p11 = r1.center + new Vector3(Mathf.Cos(a1) * r1.rx, Mathf.Sin(a1) * r1.ry, 0f);
                    Vector3 p10 = r1.center + new Vector3(Mathf.Cos(a0) * r1.rx, Mathf.Sin(a0) * r1.ry, 0f);

                    Vector3 radial = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), Mathf.Sin((a0 + a1) * 0.5f), 0f);
                    AddQuad(v, tri, uv, p00, p01, p11, p10, radial);
                }
            }

            // Tapes als dos extrems
            var first = rings[0];
            var last = rings[^1];
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                AddTri(v, tri, uv,
                    first.center,
                    first.center + new Vector3(Mathf.Cos(a1) * first.rx, Mathf.Sin(a1) * first.ry, 0f),
                    first.center + new Vector3(Mathf.Cos(a0) * first.rx, Mathf.Sin(a0) * first.ry, 0f),
                    Vector3.back);
                AddTri(v, tri, uv,
                    last.center,
                    last.center + new Vector3(Mathf.Cos(a0) * last.rx, Mathf.Sin(a0) * last.ry, 0f),
                    last.center + new Vector3(Mathf.Cos(a1) * last.rx, Mathf.Sin(a1) * last.ry, 0f),
                    Vector3.forward);
            }

            return SaveCustomMesh(key, v, tri, uv);
        }

        static Mesh BuildVerticalLoftedMesh(string key, int segs, (Vector3 center, float rx, float rz)[] rings)
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            var uv = new List<Vector2>();

            for (int r = 0; r < rings.Length - 1; r++)
            {
                var r0 = rings[r];
                var r1 = rings[r + 1];
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (i / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;

                    Vector3 p00 = r0.center + new Vector3(Mathf.Cos(a0) * r0.rx, 0f, Mathf.Sin(a0) * r0.rz);
                    Vector3 p01 = r0.center + new Vector3(Mathf.Cos(a1) * r0.rx, 0f, Mathf.Sin(a1) * r0.rz);
                    Vector3 p11 = r1.center + new Vector3(Mathf.Cos(a1) * r1.rx, 0f, Mathf.Sin(a1) * r1.rz);
                    Vector3 p10 = r1.center + new Vector3(Mathf.Cos(a0) * r1.rx, 0f, Mathf.Sin(a0) * r1.rz);

                    Vector3 radial = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0f, Mathf.Sin((a0 + a1) * 0.5f));
                    AddQuad(v, tri, uv, p00, p01, p11, p10, radial);
                }
            }

            var first = rings[0];
            var last = rings[^1];
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                AddTri(v, tri, uv,
                    first.center,
                    first.center + new Vector3(Mathf.Cos(a1) * first.rx, 0f, Mathf.Sin(a1) * first.rz),
                    first.center + new Vector3(Mathf.Cos(a0) * first.rx, 0f, Mathf.Sin(a0) * first.rz),
                    Vector3.down);
                AddTri(v, tri, uv,
                    last.center,
                    last.center + new Vector3(Mathf.Cos(a0) * last.rx, 0f, Mathf.Sin(a0) * last.rz),
                    last.center + new Vector3(Mathf.Cos(a1) * last.rx, 0f, Mathf.Sin(a1) * last.rz),
                    Vector3.up);
            }

            return SaveCustomMesh(key, v, tri, uv);
        }

        // Afegeix un quad assegurant que la normal apunta sempre cap a fora (outwardDir).
        static void AddQuad(List<Vector3> v, List<int> tri, List<Vector2> uv, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outwardDir)
        {
            int start = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));

            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(n, outwardDir) >= 0f)
            {
                tri.Add(start); tri.Add(start + 1); tri.Add(start + 2);
                tri.Add(start); tri.Add(start + 2); tri.Add(start + 3);
            }
            else
            {
                tri.Add(start); tri.Add(start + 2); tri.Add(start + 1);
                tri.Add(start); tri.Add(start + 3); tri.Add(start + 2);
            }
        }

        static void AddTri(List<Vector3> v, List<int> tri, List<Vector2> uv, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 outwardDir)
        {
            int start = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2);
            uv.Add(new Vector2(0.5f, 0.5f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f));

            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(n, outwardDir) >= 0f)
            {
                tri.Add(start); tri.Add(start + 1); tri.Add(start + 2);
            }
            else
            {
                tri.Add(start); tri.Add(start + 2); tri.Add(start + 1);
            }
        }

        static Mesh SaveCustomMesh(string key, List<Vector3> v, List<int> tri, List<Vector2> uv)
        {
            var mesh = new Mesh { name = key };
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(mesh);

            string path = Root + "/Art/Meshes/" + key + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(mesh, existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Material LoadOrCreateMat(string name, string hex, float metallic, float smoothness)
        {
            return AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/" + name + ".mat")
                   ?? Mat(name, hex, metallic, smoothness);
        }

        static void ExportHierarchyToObj(Transform root, string objFilePath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# BRASA Kebab Restaurant VR - Tallador electric de kebab 3D");
            int vertexOffset = 1;

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var m = mf.sharedMesh;
                sb.AppendLine("o " + mf.name.Replace(" ", "_"));
                Matrix4x4 localMat = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;

                foreach (var vert in m.vertices)
                {
                    Vector3 p = localMat.MultiplyPoint3x4(vert);
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "v {0:0.00000} {1:0.00000} {2:0.00000}", p.x, p.y, p.z));
                }
                foreach (var norm in m.normals)
                {
                    Vector3 n = localMat.MultiplyVector(norm).normalized;
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "vn {0:0.00000} {1:0.00000} {2:0.00000}", n.x, n.y, n.z));
                }
                var tris = m.triangles;
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int a = tris[i] + vertexOffset;
                    int b = tris[i + 1] + vertexOffset;
                    int c = tris[i + 2] + vertexOffset;
                    sb.AppendLine($"f {a}//{a} {b}//{b} {c}//{c}");
                }
                vertexOffset += m.vertexCount;
            }

            File.WriteAllText(objFilePath, sb.ToString());
        }

        // Actualitza Restaurant.unity: TP d'1 sola mà (LeftHand) + col·loca el tallador a la línia dels rostidors.
        static void UpdateRestaurantScene(GameObject slicerPrefab)
        {
            if (!File.Exists(RestaurantBuilder.ScenePath)) return;
            EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);

            var tp = UnityEngine.Object.FindFirstObjectByType<Brasa.PointTeleportLocomotion>();
            if (tp)
            {
                tp.teleportHand = Brasa.PointTeleportLocomotion.TeleportHand.LeftHand;
                tp.restrictToRestaurantBounds = true;
                EditorUtility.SetDirty(tp);
            }

            var manager = QuestProjectSetup.EnsureInteractionManager();
            var old = GameObject.Find("Tallador electric de kebab");
            if (old) UnityEngine.Object.DestroyImmediate(old);

            var kitchen = GameObject.Find("03 · Cuina i taulell")?.transform;
            if (kitchen && slicerPrefab)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(slicerPrefab, kitchen);
                inst.name = "Tallador electric de kebab";
                // Damunt la línia calenta (y = 0.945), just al mig davant dels dos rostidors Döner i cubetes.
                inst.transform.localPosition = new Vector3(2.24f, 0.945f, 4.18f);
                inst.transform.localEulerAngles = new Vector3(0f, 128f, 0f);

                var grab = inst.GetComponent<XRGrabInteractable>();
                if (grab)
                {
                    grab.interactionManager = manager;
                    EditorUtility.SetDirty(grab);
                }
            }

            RestaurantGameplaySetup.ConfigureKitchen();
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), RestaurantBuilder.ScenePath);
        }

        // Actualitza Testing.unity: TP d'1 sola mà (LeftHand) + col·loca el tallador al banc de proves.
        static void UpdateTestingScene(GameObject slicerPrefab)
        {
            if (!File.Exists(TestingSceneBuilder.TestingScenePath)) return;
            EditorSceneManager.OpenScene(TestingSceneBuilder.TestingScenePath);

            var tp = UnityEngine.Object.FindFirstObjectByType<Brasa.PointTeleportLocomotion>();
            if (tp)
            {
                tp.teleportHand = Brasa.PointTeleportLocomotion.TeleportHand.LeftHand;
                tp.restrictToRestaurantBounds = false;
                EditorUtility.SetDirty(tp);
            }

            var manager = QuestProjectSetup.EnsureInteractionManager();
            var old = GameObject.Find("Tallador electric de kebab · Grab");
            if (old) UnityEngine.Object.DestroyImmediate(old);

            var grabZone = GameObject.Find("ZONA 01 · Proves Grab (Agafar i Deixar)")?.transform;
            if (grabZone && slicerPrefab)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(slicerPrefab, grabZone);
                inst.name = "Tallador electric de kebab · Grab";
                inst.transform.localPosition = new Vector3(-1.16f, 0.910f, -0.52f);
                inst.transform.localEulerAngles = new Vector3(0f, 142f, 0f);

                var grab = inst.GetComponent<XRGrabInteractable>();
                if (grab)
                {
                    grab.interactionManager = manager;
                    EditorUtility.SetDirty(grab);
                }
            }

            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), TestingSceneBuilder.TestingScenePath);
        }

        static void UpdateTrackingRigPrefab()
        {
            string path = Root + "/Prefabs/Quest3TrackingRig.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            var tp = root.GetComponent<Brasa.PointTeleportLocomotion>();
            if (tp)
            {
                tp.teleportHand = Brasa.PointTeleportLocomotion.TeleportHand.LeftHand;
                EditorUtility.SetDirty(tp);
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // Renderitza dues imatges reals del model 3D a Unity: fulla de 2 vistes d'estudi + vista dins la cuina.
        static void RenderSlicerPreviews(GameObject slicerPrefab)
        {
            // 1. Render dins la cuina real de Restaurant.unity davant dels rostidors i les cubetes de carn
            if (File.Exists(RestaurantBuilder.ScenePath))
            {
                EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);
                var camGo = new GameObject("TempKitchenSlicerCam");
                camGo.transform.position = new Vector3(2.04f, 1.25f, 3.68f);
                camGo.transform.LookAt(new Vector3(2.14f, 1.07f, 4.35f));
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 46f;
                cam.nearClipPlane = 0.03f;
                cam.farClipPlane = 25f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Hex("#C5B9A5");
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                RenderToPng(cam, Path.Combine(PreviewsDir, "Model3D_Tallador_Kebab_Cuina.png"), 1920, 1080);
                UnityEngine.Object.DestroyImmediate(camGo);
            }

            // 2. Render d'estudi amb 2 vistes (frontal 3/4 i posterior-lateral 3/4) del model 3D de Unity
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#C8C0B4");
            RenderSettings.ambientEquatorColor = Hex("#9E9588");
            RenderSettings.ambientGroundColor = Hex("#6B6256");

            var keyGo = new GameObject("StudioKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.eulerAngles = new Vector3(38f, -34f, 0f);
            key.color = Hex("#FFF6E8");
            key.intensity = 1.22f;
            key.shadows = LightShadows.Hard;
            RenderSettings.sun = key;

            var studio = Group("Slicer Studio");
            var surfaceMat = LoadOrCreateMat("Plaster warm ivory", "#ECE5D5", 0f, 0.2f);
            Box("Pedestal estudi", studio, new Vector3(0f, -0.02f, 0f), new Vector3(1.4f, 0.04f, 0.9f), surfaceMat, 0.002f);

            var leftModel = (GameObject)PrefabUtility.InstantiatePrefab(slicerPrefab, studio);
            leftModel.transform.localPosition = new Vector3(-0.145f, 0f, 0.01f);
            leftModel.transform.localEulerAngles = new Vector3(0f, 128f, 0f);

            var rightModel = (GameObject)PrefabUtility.InstantiatePrefab(slicerPrefab, studio);
            rightModel.transform.localPosition = new Vector3(0.145f, 0f, 0.02f);
            rightModel.transform.localEulerAngles = new Vector3(0f, 48f, 0f);

            var sCamGo = new GameObject("StudioSlicerCam");
            sCamGo.transform.position = new Vector3(0f, 0.21f, -0.44f);
            sCamGo.transform.LookAt(new Vector3(0f, 0.095f, 0f));
            var sCam = sCamGo.AddComponent<Camera>();
            sCam.fieldOfView = 36f;
            sCam.nearClipPlane = 0.02f;
            sCam.farClipPlane = 10f;
            sCam.clearFlags = CameraClearFlags.SolidColor;
            sCam.backgroundColor = Hex("#E8DFCF");
            sCam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            RenderToPng(sCam, Path.Combine(PreviewsDir, "Model3D_Tallador_Kebab_Vistes.png"), 1920, 1080);

            if (File.Exists(RestaurantBuilder.ScenePath))
                EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);
        }

        static void RenderToPng(Camera cam, string path, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
