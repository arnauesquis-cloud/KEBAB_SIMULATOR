using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Brasa.Editor.RestaurantGeometry;

namespace Brasa.Editor
{
    /// <summary>
    /// Generador procedural de models 3D de carn de kebab tallada (Pollo i Carne)
    /// amb l'estetica low-poly/estilitzada URP del projecte BRASA Kebab VR.
    /// </summary>
    public static class SlicedMeatModels
    {
        public const string ObjExportDir = "Assets/Kebab/Art/Meshes/OBJ";
        public const string PreviewsDir = "Documentation/Previews";

        [MenuItem("BRASA/09 · Generar models 3D de carn tallada (Pollo i Carne)")]
        public static void GenerateAllAndRenderPreviews()
        {
            foreach (var dir in new[] { "Art/Materials", "Art/Meshes", "Art/Meshes/OBJ", "Art/Textures", "Prefabs" })
                Directory.CreateDirectory(Root + "/" + dir);
            Directory.CreateDirectory(PreviewsDir);

            // 1. Textures (atles 2x2 de graus de torrat amb fibres longitudinals) i materials URP
            var chickenMat = EnsureSlicedChickenMaterial();
            var beefMat = EnsureSlicedBeefMaterial();
            var steelMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Brushed stainless steel.mat")
                           ?? Mat("Brushed stainless steel", "#AFBABC", 0.7f, 0.36f);
            var darkSteelMat = Mat("Dark tray interior", "#5C6668", 0.65f, 0.28f);

            // 2. Meshes 3D individuals (3 variants de talls/lamines de kebab) i munts (piles)
            var flakeWide = BuildSingleFlakeMesh(
                "SlicedMeatFlake_Wide", seed: 105,
                length: 0.064f, width: 0.035f, thickness: 0.0036f,
                curl: 0.0042f, hook: 0.0025f, cup: 0.0014f,
                quadrant: 1, segL: 14, segW: 7);

            var flakeCurled = BuildSingleFlakeMesh(
                "SlicedMeatFlake_Curled", seed: 208,
                length: 0.072f, width: 0.030f, thickness: 0.0034f,
                curl: 0.0062f, hook: 0.0075f, cup: -0.0012f,
                quadrant: 2, segL: 16, segW: 7);

            var flakeChip = BuildSingleFlakeMesh(
                "SlicedMeatFlake_Chip", seed: 311,
                length: 0.052f, width: 0.036f, thickness: 0.0038f,
                curl: 0.0032f, hook: -0.0022f, cup: 0.0016f,
                quadrant: 0, segL: 12, segW: 7);

            var chickenPileMesh = BuildSlicedMeatPileMesh(
                "SlicedChickenPile", seed: 717,
                radiusX: 0.112f, radiusZ: 0.102f, height: 0.058f, flakeCount: 68);

            var beefPileMesh = BuildSlicedMeatPileMesh(
                "SlicedBeefPile", seed: 929,
                radiusX: 0.112f, radiusZ: 0.102f, height: 0.058f, flakeCount: 68);

            // 3. Exportacio a format estandard 3D (.OBJ + .MTL)
            ExportMeshToObj(chickenPileMesh, Path.Combine(ObjExportDir, "CarnTallada_Pollo_Munt.obj"), "SlicedChicken", "../Textures/SlicedChicken.png");
            ExportMeshToObj(beefPileMesh, Path.Combine(ObjExportDir, "CarnTallada_Carne_Munt.obj"), "SlicedBeef", "../Textures/SlicedBeef.png");

            var trioMesh = BuildFlakeTrioShowcaseMesh("SlicedMeatFlakes_Trio", flakeWide, flakeCurled, flakeChip);
            ExportMeshToObj(trioMesh, Path.Combine(ObjExportDir, "CarnTallada_Pollo_Lamines.obj"), "SlicedChicken", "../Textures/SlicedChicken.png");
            ExportMeshToObj(trioMesh, Path.Combine(ObjExportDir, "CarnTallada_Carne_Lamines.obj"), "SlicedBeef", "../Textures/SlicedBeef.png");

            // 4. Creacio de Prefabs de Unity
            CreatePilePrefab("SlicedChickenPile", "Carn tallada · Pollo (Munt)", chickenPileMesh, chickenMat);
            CreatePilePrefab("SlicedBeefPile", "Carn tallada · Carne (Munt)", beefPileMesh, beefMat);
            CreateFlakesPrefab("SlicedChickenFlakes", "Carn tallada · Pollo (Lamines)", flakeWide, flakeCurled, flakeChip, chickenMat);
            CreateFlakesPrefab("SlicedBeefFlakes", "Carn tallada · Carne (Lamines)", flakeWide, flakeCurled, flakeChip, beefMat);
            CreateTrayPrefab("SlicedChickenTray", "Cubeta carn tallada · Pollo", chickenPileMesh, flakeWide, flakeCurled, chickenMat, steelMat, darkSteelMat);
            CreateTrayPrefab("SlicedBeefTray", "Cubeta carn tallada · Carne", beefPileMesh, flakeWide, flakeChip, beefMat, steelMat, darkSteelMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 5. Integra els models a l'escena Restaurant.unity i Testing.unity
            PlaceSlicedMeatInRestaurantScene();
            PlaceSlicedMeatInTestingScene();

            // 6. Renderitza previsualitzacions 3D d'estudi i de cuina en alta resolucio
            RenderStudioPreviews(chickenPileMesh, beefPileMesh, flakeWide, flakeCurled, flakeChip, chickenMat, beefMat, steelMat);

            Debug.Log("BRASA_SLICED_MEAT_3D_OK: Models 3D de carn tallada de Pollo i Carne generats, integrats i renderitzats.");
        }

        /// <summary>
        /// Textura 512x512 dividida en 4 quadrants UV (2x2), on cada quadrant representa un tall
        /// amb diferent grau de torrat (des de carn interior sucosa fins a capa exterior ben daurada)
        /// i fibres longitudinals coherents amb RoastedChicken.png del joc.
        /// </summary>
        public static Material EnsureSlicedChickenMaterial()
        {
            var tex = Texture("SlicedChicken", 512, (x, y) =>
            {
                int qx = x / 256;
                int qy = y / 256;
                int quad = qy * 2 + qx; // 0..3: grau de torrat de cada lamina

                float u = (x % 256) / 255f;
                float v = (y % 256) / 255f;

                // Distancia a la vora del quadrant (0 a la vora del tall, 1 al centre)
                float dx = Mathf.Min(u, 1f - u) * 2f;
                float dy = Mathf.Min(v, 1f - v) * 2f;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(dx, dy));

                // Fibres longitudinals d'estetica estil RoastedChicken del joc (estirades al llarg de V)
                float seedOffset = quad * 19.7f;
                float n1 = Mathf.PerlinNoise(u * 14f + seedOffset, v * 3.2f + seedOffset);
                float n2 = Mathf.PerlinNoise(u * 32f + seedOffset * 1.3f, v * 6.5f + 7.1f);
                float stripe = Mathf.Sin(u * 26f + n1 * 4.5f) * 0.10f;
                float longitudinalBand = Mathf.PerlinNoise(u * 5.5f + seedOffset, v * 1.8f + 3.4f);
                float fiber = Mathf.Clamp01(n1 * 0.55f + n2 * 0.25f + longitudinalBand * 0.20f + stripe);

                // Paleta de pollastre rostit al doner: 4 variants des de tall tendre daurat fins a tall exterior ben torrat
                Color innerCreamGold = Hex("#F3D59B");
                Color goldenChicken  = Hex("#E3B265");
                Color roastedAmber   = Hex("#B87030");
                Color caramelizedRim = Hex("#783A18");
                Color crispyChar     = Hex("#461D0B");

                float roastBias = quad switch
                {
                    0 => 0.18f, // tall mes tendre i clar
                    1 => 0.40f, // daurat mitja
                    2 => 0.62f, // ben rostit amb bandes ambre
                    _ => 0.50f  // combinat sucós
                };

                Color cLow = Color.Lerp(goldenChicken, roastedAmber, roastBias);
                Color cHigh = Color.Lerp(innerCreamGold, goldenChicken, roastBias * 0.85f);
                Color body = Color.Lerp(cLow, cHigh, Mathf.SmoothStep(0.15f, 0.88f, fiber));

                // Franges longitudinals de brasa (com les capes del con de doner)
                float searBand = Mathf.PerlinNoise(u * 3.8f + seedOffset, v * 1.4f + 11f);
                if (searBand > 0.54f)
                {
                    float s = Mathf.InverseLerp(0.54f, 0.86f, searBand) * (0.35f + roastBias * 0.55f);
                    body = Color.Lerp(body, caramelizedRim, s);
                }

                // Vora torrada i cruixent al voltant de cada lamina
                float borderWave = Mathf.PerlinNoise(u * 9f + seedOffset, v * 9f + 29f);
                float rim = Mathf.Clamp01((1f - Mathf.Pow(edge, 0.46f)) * (0.78f + borderWave * 0.42f));
                Color finalCol = Color.Lerp(body, caramelizedRim, Mathf.SmoothStep(0.18f, 0.82f, rim));

                // Puntes i cantells finament torrats per donar definicio 3D entre tall i tall
                float tipChar = Mathf.Clamp01((1f - Mathf.Pow(edge, 0.28f)) * (0.65f + borderWave * 0.55f) - 0.35f);
                finalCol = Color.Lerp(finalCol, crispyChar, tipChar * 0.85f);

                return finalCol;
            });

            string texPath = Root + "/Art/Textures/SlicedChicken.png";
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }

            return Mat("Sliced chicken", "#FFFFFF", metallic: 0.02f, smooth: 0.28f, texture: tex);
        }

        /// <summary>
        /// Textura 512x512 dividida en 4 quadrants UV (2x2) per a la carn tallada de vedella/carne,
        /// coherent amb RoastedMeat.png del joc (tons marro rostit, caoba i vora caramel·litzada).
        /// </summary>
        public static Material EnsureSlicedBeefMaterial()
        {
            var tex = Texture("SlicedBeef", 512, (x, y) =>
            {
                int qx = x / 256;
                int qy = y / 256;
                int quad = qy * 2 + qx;

                float u = (x % 256) / 255f;
                float v = (y % 256) / 255f;

                float dx = Mathf.Min(u, 1f - u) * 2f;
                float dy = Mathf.Min(v, 1f - v) * 2f;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(dx, dy));

                float seedOffset = quad * 23.3f + 7.5f;
                float n1 = Mathf.PerlinNoise(u * 15f + seedOffset, v * 3.5f + seedOffset);
                float n2 = Mathf.PerlinNoise(u * 34f + seedOffset * 1.2f, v * 7.0f + 13.4f);
                float stripe = Mathf.Sin(u * 28f + n1 * 4.2f) * 0.09f;
                float longitudinalBand = Mathf.PerlinNoise(u * 6.0f + seedOffset, v * 2.0f + 5.1f);
                float grain = Mathf.Clamp01(n1 * 0.55f + n2 * 0.25f + longitudinalBand * 0.20f + stripe);

                // Paleta de carn de vedella/doner rostida (coherent amb RoastedMeat #482519 .. #C78B4E)
                Color juicyTanBeef    = Hex("#CFA06B");
                Color mediumRoastBeef = Hex("#9E5E36");
                Color deepUmberBeef   = Hex("#68341B");
                Color darkCaramelRim  = Hex("#421C0D");
                Color charEdge        = Hex("#240D06");

                float roastBias = quad switch
                {
                    0 => 0.16f, // tall intern mes tendre i marbrejat
                    1 => 0.42f, // rostit mitja classic
                    2 => 0.68f, // tall exterior ben torrat per la brasa
                    _ => 0.52f  // rostit intens
                };

                Color cLow = Color.Lerp(mediumRoastBeef, deepUmberBeef, roastBias);
                Color cHigh = Color.Lerp(juicyTanBeef, mediumRoastBeef, roastBias * 0.80f);
                Color body = Color.Lerp(cLow, cHigh, Mathf.SmoothStep(0.16f, 0.86f, grain));

                float searBand = Mathf.PerlinNoise(u * 4.2f + seedOffset, v * 1.5f + 17f);
                if (searBand > 0.52f)
                {
                    float s = Mathf.InverseLerp(0.52f, 0.85f, searBand) * (0.38f + roastBias * 0.52f);
                    body = Color.Lerp(body, darkCaramelRim, s);
                }

                float borderWave = Mathf.PerlinNoise(u * 9.5f + seedOffset, v * 9.5f + 37f);
                float rim = Mathf.Clamp01((1f - Mathf.Pow(edge, 0.46f)) * (0.80f + borderWave * 0.40f));
                Color finalCol = Color.Lerp(body, darkCaramelRim, Mathf.SmoothStep(0.16f, 0.80f, rim));

                float tipChar = Mathf.Clamp01((1f - Mathf.Pow(edge, 0.28f)) * (0.68f + borderWave * 0.52f) - 0.32f);
                finalCol = Color.Lerp(finalCol, charEdge, tipChar * 0.88f);

                return finalCol;
            });

            string texPath = Root + "/Art/Textures/SlicedBeef.png";
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }

            return Mat("Sliced beef", "#FFFFFF", metallic: 0.03f, smooth: 0.23f, texture: tex);
        }

        public static Mesh BuildSingleFlakeMesh(
            string key, int seed,
            float length, float width, float thickness,
            float curl, float hook, float cup,
            int quadrant = 0, int segL = 12, int segW = 6)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();

            AppendFlakeGeometry(v, n, uv, tri, seed, Vector3.zero, Quaternion.identity,
                length, width, thickness, curl, hook, cup, quadrant, segL, segW, clampFloor: false);

            // Assegura que el punt mes baix de la lamina individual reposi exactament a y = 0 sense travessar la taula
            float minY = float.MaxValue;
            for (int i = 0; i < v.Count; i++)
                if (v[i].y < minY) minY = v[i].y;
            if (minY < 0.0004f)
            {
                float lift = 0.0004f - minY;
                for (int i = 0; i < v.Count; i++)
                    v[i] = new Vector3(v[i].x, v[i].y + lift, v[i].z);
            }

            return SaveOrUpdateMesh(key, v, tri, uv, n);
        }

        public static Mesh BuildSlicedMeatPileMesh(
            string key, int seed,
            float radiusX, float radiusZ, float height,
            int flakeCount = 68)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();

            // 1. Nucli intern suau perque no hi hagi cap buit visual al fons del munt
            AppendInnerCoreDome(v, n, uv, tri, radiusX * 0.70f, radiusZ * 0.70f, height * 0.52f, 20, 5);

            var rng = new System.Random(seed);

            // 2. Superposicio organica de 68 lamines de kebab tallades, reposant de forma natural com a la foto
            for (int i = 0; i < flakeCount; i++)
            {
                float tLayer = i / (float)(flakeCount - 1); // 0 = base, 1 = cim
                float goldenAngle = i * 2.3999632f + (float)(rng.NextDouble() * 0.30 - 0.15);

                float radialFrac;
                float yHeight;
                float slopePitch;

                if (tLayer < 0.35f)
                {
                    // Base exterior: talls amples que descansen gairebe plans a la vora del munt
                    float sub = tLayer / 0.35f;
                    radialFrac = Mathf.Lerp(0.84f, 0.58f, sub) + ((float)rng.NextDouble() - 0.5f) * 0.10f;
                    yHeight = Mathf.Lerp(0.0035f, height * 0.28f, sub);
                    slopePitch = Mathf.Lerp(6f, 16f, sub);
                }
                else if (tLayer < 0.76f)
                {
                    // Cos central: capes imbricades de talls de kebab
                    float sub = (tLayer - 0.35f) / 0.41f;
                    radialFrac = Mathf.Lerp(0.58f, 0.24f, sub) + ((float)rng.NextDouble() - 0.5f) * 0.10f;
                    yHeight = Mathf.Lerp(height * 0.26f, height * 0.74f, sub);
                    slopePitch = Mathf.Lerp(14f, 22f, 1f - Mathf.Abs(sub - 0.5f) * 2f);
                }
                else
                {
                    // Coronament del munt: lamines superiors creuades mostrant la cara ampla i vores torrades
                    float sub = (tLayer - 0.76f) / 0.24f;
                    radialFrac = Mathf.Lerp(0.24f, 0.02f, sub) + ((float)rng.NextDouble() - 0.5f) * 0.07f;
                    yHeight = Mathf.Lerp(height * 0.70f, height * 0.96f, sub);
                    slopePitch = Mathf.Lerp(15f, 4f, sub);
                }

                radialFrac = Mathf.Clamp(radialFrac, 0.01f, 0.90f);

                float px = Mathf.Cos(goldenAngle) * radiusX * radialFrac;
                float pz = Mathf.Sin(goldenAngle) * radiusZ * radialFrac;
                float py = yHeight + ((float)rng.NextDouble() - 0.4f) * 0.0025f;

                // Orientacio natural: inclinada segons el pendent del munt pero girada en angle variat
                // perque es vegin tant les cares amples com els cantells torrats (com a la foto de referencia)
                Vector3 radialOut = new Vector3(px, 0f, pz);
                if (radialOut.sqrMagnitude < 0.0001f) radialOut = Vector3.forward;
                Quaternion slopeRot = Quaternion.LookRotation(radialOut.normalized, Vector3.up) * Quaternion.Euler(slopePitch, 0f, 0f);
                float localSpinYaw = ((float)rng.NextDouble() - 0.5f) * 150f;
                float localRoll = ((float)rng.NextDouble() - 0.5f) * 10f;
                Quaternion rot = slopeRot * Quaternion.Euler(0f, localSpinYaw, localRoll);

                // Proporcions de lamina de kebab (amples, lleugerament corbades, sense efecte tub)
                float flLen = Mathf.Lerp(0.044f, 0.066f, (float)rng.NextDouble());
                float flWid = Mathf.Lerp(0.025f, 0.038f, (float)rng.NextDouble());
                float flThick = Mathf.Lerp(0.0030f, 0.0042f, (float)rng.NextDouble());
                float flCurl = Mathf.Lerp(0.0022f, 0.0052f, (float)rng.NextDouble()) * (rng.Next(2) == 0 ? 1f : -0.8f);
                float flHook = Mathf.Lerp(-0.0025f, 0.0048f, (float)rng.NextDouble());
                float flCup = Mathf.Lerp(0.0008f, 0.0020f, (float)rng.NextDouble()) * (rng.Next(2) == 0 ? 1f : -0.7f);

                // Alterna entre els 4 quadrants de torrat per donar riquesa visual entre talls veins
                int quadrant = (i + rng.Next(4)) % 4;

                AppendFlakeGeometry(
                    v, n, uv, tri,
                    seed: seed + i * 43,
                    centerPos: new Vector3(px, py, pz),
                    rotation: rot,
                    length: flLen,
                    width: flWid,
                    thickness: flThick,
                    curl: flCurl,
                    hook: flHook,
                    cup: flCup,
                    quadrant: quadrant,
                    segL: 8,
                    segW: 4);
            }

            return SaveOrUpdateMesh(key, v, tri, uv, n);
        }

        static void AppendFlakeGeometry(
            List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri,
            int seed, Vector3 centerPos, Quaternion rotation,
            float length, float width, float thickness,
            float curl, float hook, float cup,
            int quadrant, int segL, int segW, bool clampFloor = true)
        {
            var rng = new System.Random(seed);
            float phase1 = (float)(rng.NextDouble() * Mathf.PI * 2f);
            float phase2 = (float)(rng.NextDouble() * Mathf.PI * 2f);
            float asymTap = ((float)rng.NextDouble() - 0.5f) * 0.22f;
            float bendX = ((float)rng.NextDouble() - 0.5f) * 0.14f;
            float waveFreq = 1.05f + (float)rng.NextDouble() * 0.55f;

            // Coordenades UV dins del quadrant assignat (0..3 en graella 2x2)
            float qU0 = (quadrant % 2) * 0.5f;
            float qV0 = (quadrant / 2) * 0.5f;
            float uMin = qU0 + 0.012f;
            float uMax = qU0 + 0.488f;
            float vMin = qV0 + 0.012f;
            float vMax = qV0 + 0.488f;

            int cols = segW + 1;
            int rows = segL + 1;
            int gridCount = cols * rows;

            var topPos = new Vector3[gridCount];
            var botPos = new Vector3[gridCount];
            var gridUv = new Vector2[gridCount];

            for (int r = 0; r < rows; r++)
            {
                float fv = r / (float)segL;       // [0..1] al llarg del tall
                float t = fv * 2f - 1f;           // [-1..1]

                // Silueta organica de tall de doner: contorn irregular amb extrems lleugerament bisellats
                float endShape = Mathf.Sqrt(Mathf.Max(0.26f, 1f - 0.52f * Mathf.Pow(Mathf.Abs(t), 2.8f)));
                float widthProfile = endShape * (1f + asymTap * t + Mathf.Sin(t * 2.9f + phase1) * 0.10f);
                float xCurveShift = bendX * width * (t * t - 0.25f) + Mathf.Sin(t * 3.4f + phase2) * width * 0.045f;

                for (int c = 0; c < cols; c++)
                {
                    float fu = c / (float)segW;   // [0..1] a l'ample del tall
                    float s = fu * 2f - 1f;       // [-1..1]

                    float lengthProfile = 1f - 0.10f * s * s + Mathf.Sin(s * 2.5f + phase2) * 0.04f;

                    float localX = xCurveShift + s * (width * 0.5f) * widthProfile;
                    float localZ = t * (length * 0.5f) * lengthProfile;

                    // Ondulacio suau i natural de la lamina tallada
                    float waveY = Mathf.Sin(t * Mathf.PI * waveFreq + phase1) * curl;
                    float cupY = (1f - s * s) * cup;
                    float hookY = Mathf.Pow(Mathf.Max(0f, t - 0.20f), 2f) * hook
                                - Mathf.Pow(Mathf.Max(0f, -t - 0.35f), 2f) * (hook * 0.4f);
                    float edgeFlutter = (s * s) * Mathf.Sin(t * 5.5f + phase2) * (thickness * 0.28f);
                    float centerY = waveY + cupY + hookY + edgeFlutter;

                    // Gruix carnós al centre i vores fines tallades a ganivet
                    float edgeFactor = Mathf.Clamp01(1f - Mathf.Max(s * s * 0.72f, t * t * 0.75f));
                    float halfThick = Mathf.Lerp(thickness * 0.18f, thickness * 0.5f, Mathf.Sqrt(edgeFactor));
                    float ridge = Mathf.Sin(s * 10f + phase1) * (thickness * 0.06f) * edgeFactor;

                    Vector3 pTop = new Vector3(localX, centerY + halfThick + ridge, localZ);
                    Vector3 pBot = new Vector3(localX, centerY - halfThick, localZ);

                    int idx = r * cols + c;
                    Vector3 wTop = centerPos + rotation * pTop;
                    Vector3 wBot = centerPos + rotation * pBot;
                    if (clampFloor)
                    {
                        float span = Mathf.Max(0.0012f, wTop.y - wBot.y);
                        if (wBot.y < 0.0008f)
                        {
                            wBot.y = 0.0008f;
                            if (wTop.y < wBot.y + span) wTop.y = wBot.y + span;
                        }
                    }
                    topPos[idx] = wTop;
                    botPos[idx] = wBot;
                    gridUv[idx] = new Vector2(Mathf.Lerp(uMin, uMax, fu), Mathf.Lerp(vMin, vMax, fv));
                }
            }

            var topNormals = ComputeGridNormals(topPos, cols, rows, flip: false);
            var botNormals = ComputeGridNormals(botPos, cols, rows, flip: true);

            // Cara superior
            int topStart = v.Count;
            for (int i = 0; i < gridCount; i++)
            {
                v.Add(topPos[i]);
                n.Add(topNormals[i]);
                uv.Add(gridUv[i]);
            }
            for (int r = 0; r < segL; r++)
            {
                for (int c = 0; c < segW; c++)
                {
                    int a = topStart + r * cols + c;
                    int b = a + 1;
                    int d = a + cols;
                    int e = d + 1;
                    tri.Add(a); tri.Add(d); tri.Add(b);
                    tri.Add(b); tri.Add(d); tri.Add(e);
                }
            }

            // Cara inferior
            int botStart = v.Count;
            for (int i = 0; i < gridCount; i++)
            {
                v.Add(botPos[i]);
                n.Add(botNormals[i]);
                uv.Add(gridUv[i]);
            }
            for (int r = 0; r < segL; r++)
            {
                for (int c = 0; c < segW; c++)
                {
                    int a = botStart + r * cols + c;
                    int b = a + 1;
                    int d = a + cols;
                    int e = d + 1;
                    tri.Add(a); tri.Add(b); tri.Add(d);
                    tri.Add(b); tri.Add(e); tri.Add(d);
                }
            }

            // Cantell perimetral tancat
            var perimeter = new List<int>(2 * (segW + segL) + 1);
            for (int c = 0; c < segW; c++) perimeter.Add(c);
            for (int r = 0; r < segL; r++) perimeter.Add(r * cols + segW);
            for (int c = segW; c > 0; c--) perimeter.Add(segL * cols + c);
            for (int r = segL; r > 0; r--) perimeter.Add(r * cols);

            for (int i = 0; i < perimeter.Count; i++)
            {
                int curr = perimeter[i];
                int next = perimeter[(i + 1) % perimeter.Count];

                Vector3 t0 = topPos[curr];
                Vector3 t1 = topPos[next];
                Vector3 b0 = botPos[curr];
                Vector3 b1 = botPos[next];

                Vector3 edgeDir = (t1 - t0).normalized;
                Vector3 upDir = ((t0 - b0) + (t1 - b1)).normalized;
                Vector3 outNormal = Vector3.Cross(upDir, edgeDir).normalized;
                if (outNormal.sqrMagnitude < 0.001f) outNormal = topNormals[curr];

                int sIdx = v.Count;
                v.Add(t0); v.Add(t1); v.Add(b0); v.Add(b1);
                n.Add(outNormal); n.Add(outNormal); n.Add(outNormal); n.Add(outNormal);
                uv.Add(new Vector2(uMin, vMin + 0.2f));
                uv.Add(new Vector2(uMin, vMin + 0.25f));
                uv.Add(new Vector2(uMin, vMin + 0.2f));
                uv.Add(new Vector2(uMin, vMin + 0.25f));

                tri.Add(sIdx); tri.Add(sIdx + 1); tri.Add(sIdx + 2);
                tri.Add(sIdx + 1); tri.Add(sIdx + 3); tri.Add(sIdx + 2);
            }
        }

        static Vector3[] ComputeGridNormals(Vector3[] pos, int cols, int rows, bool flip)
        {
            var norms = new Vector3[pos.Length];
            float sign = flip ? -1f : 1f;
            for (int r = 0; r < rows; r++)
            {
                int rPrev = Mathf.Max(0, r - 1);
                int rNext = Mathf.Min(rows - 1, r + 1);
                for (int c = 0; c < cols; c++)
                {
                    int cPrev = Mathf.Max(0, c - 1);
                    int cNext = Mathf.Min(cols - 1, c + 1);

                    Vector3 dU = pos[r * cols + cNext] - pos[r * cols + cPrev];
                    Vector3 dV = pos[rNext * cols + c] - pos[rPrev * cols + c];
                    Vector3 normal = Vector3.Cross(dV, dU).normalized * sign;
                    if (normal.sqrMagnitude < 0.001f) normal = Vector3.up * sign;
                    norms[r * cols + c] = normal;
                }
            }
            return norms;
        }

        static void AppendInnerCoreDome(
            List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri,
            float rx, float rz, float h, int segAzimuth, int segElevation)
        {
            int start = v.Count;
            for (int j = 0; j <= segElevation; j++)
            {
                float frac = j / (float)segElevation;
                float angleEl = frac * Mathf.PI * 0.5f;
                float ringScale = Mathf.Cos(angleEl);
                float y = Mathf.Sin(angleEl) * h;

                for (int i = 0; i <= segAzimuth; i++)
                {
                    float u = i / (float)segAzimuth;
                    float az = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(az) * rx * ringScale;
                    float z = Mathf.Sin(az) * rz * ringScale;

                    Vector3 pos = new Vector3(x, y, z);
                    Vector3 norm = new Vector3(Mathf.Cos(az) * ringScale, Mathf.Sin(angleEl) + 0.25f, Mathf.Sin(az) * ringScale).normalized;
                    v.Add(pos);
                    n.Add(norm);
                    // Mapeja al centre del quadrant 2 (rostit mitja-fosc per a l'ombra interior del munt)
                    uv.Add(new Vector2(0.12f + u * 0.25f, 0.62f + frac * 0.25f));

                    if (j > 0 && i > 0)
                    {
                        int curr = start + j * (segAzimuth + 1) + i;
                        int prev = curr - 1;
                        int below = curr - (segAzimuth + 1);
                        int belowPrev = below - 1;
                        tri.Add(belowPrev); tri.Add(curr); tri.Add(prev);
                        tri.Add(belowPrev); tri.Add(below); tri.Add(curr);
                    }
                }
            }
        }

        static Mesh BuildFlakeTrioShowcaseMesh(string key, Mesh f1, Mesh f2, Mesh f3)
        {
            var combine = new CombineInstance[3];
            combine[0].mesh = f1;
            combine[0].transform = Matrix4x4.TRS(new Vector3(-0.048f, 0.004f, 0f), Quaternion.Euler(4f, 65f, 3f), Vector3.one);
            combine[1].mesh = f2;
            combine[1].transform = Matrix4x4.TRS(new Vector3(0.0f, 0.005f, 0.005f), Quaternion.Euler(6f, 82f, -4f), Vector3.one);
            combine[2].mesh = f3;
            combine[2].transform = Matrix4x4.TRS(new Vector3(0.048f, 0.004f, -0.004f), Quaternion.Euler(-3f, 102f, 5f), Vector3.one);

            var m = new Mesh { name = key };
            m.CombineMeshes(combine, true, true);
            m.RecalculateBounds();
            return m;
        }

        static Mesh SaveOrUpdateMesh(string key, List<Vector3> v, List<int> tri, List<Vector2> uv, List<Vector3> normals)
        {
            var mesh = new Mesh
            {
                name = key,
                indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.SetUVs(0, uv);
            if (normals != null && normals.Count == v.Count) mesh.SetNormals(normals);
            else mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(mesh);

            string path = Root + "/Art/Meshes/" + key + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old)
            {
                EditorUtility.CopySerialized(mesh, old);
                UnityEngine.Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(old);
                return old;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void ExportMeshToObj(Mesh mesh, string objPath, string matName, string relTexPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(objPath));
            string mtlPath = Path.ChangeExtension(objPath, ".mtl");
            string mtlFileName = Path.GetFileName(mtlPath);

            var mtl = new StringBuilder();
            mtl.AppendLine("# BRASA Kebab VR - Material Export");
            mtl.AppendLine("newmtl " + matName);
            mtl.AppendLine("Ka 0.25 0.22 0.20");
            mtl.AppendLine("Kd 1.00 1.00 1.00");
            mtl.AppendLine("Ks 0.18 0.16 0.14");
            mtl.AppendLine("Ns 32.0");
            mtl.AppendLine("d 1.0");
            mtl.AppendLine("illum 2");
            mtl.AppendLine("map_Kd " + relTexPath);
            File.WriteAllText(mtlPath, mtl.ToString());

            var sb = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            sb.AppendLine("# BRASA Kebab VR - 3D Model: " + mesh.name);
            sb.AppendLine("mtllib " + mtlFileName);
            sb.AppendLine("o " + mesh.name);
            sb.AppendLine("usemtl " + matName);

            var verts = mesh.vertices;
            var norms = mesh.normals;
            var uvs = mesh.uv;
            var tris = mesh.triangles;

            foreach (var v in verts)
                sb.AppendLine(string.Format(inv, "v {0:0.00000} {1:0.00000} {2:0.00000}", -v.x, v.y, v.z));
            foreach (var u in uvs)
                sb.AppendLine(string.Format(inv, "vt {0:0.00000} {1:0.00000}", u.x, u.y));
            foreach (var n in norms)
                sb.AppendLine(string.Format(inv, "vn {0:0.00000} {1:0.00000} {2:0.00000}", -n.x, n.y, n.z));

            for (int i = 0; i < tris.Length; i += 3)
            {
                int i1 = tris[i] + 1;
                int i2 = tris[i + 2] + 1;
                int i3 = tris[i + 1] + 1;
                sb.AppendLine($"f {i1}/{i1}/{i1} {i2}/{i2}/{i2} {i3}/{i3}/{i3}");
            }
            File.WriteAllText(objPath, sb.ToString());
        }

        static GameObject CreatePilePrefab(string prefabName, string displayName, Mesh pileMesh, Material mat)
        {
            var root = Group(displayName);
            Object("Munt carn tallada", root, pileMesh, mat, Vector3.zero);
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = pileMesh.bounds.center;
            col.size = pileMesh.bounds.size;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Root + "/Prefabs/" + prefabName + ".prefab");
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            return prefab;
        }

        static GameObject CreateFlakesPrefab(string prefabName, string displayName, Mesh f1, Mesh f2, Mesh f3, Material mat)
        {
            var root = Group(displayName);
            var a = Object("Lamina ampla", root, f1, mat, new Vector3(-0.048f, 0.003f, 0f));
            a.transform.localEulerAngles = new Vector3(0f, 65f, 0f);
            var b = Object("Lamina cargolada", root, f2, mat, new Vector3(0f, 0.004f, 0.006f));
            b.transform.localEulerAngles = new Vector3(0f, 82f, 0f);
            var c = Object("Lamina curta", root, f3, mat, new Vector3(0.048f, 0.003f, -0.004f));
            c.transform.localEulerAngles = new Vector3(0f, 102f, 0f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Root + "/Prefabs/" + prefabName + ".prefab");
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            return prefab;
        }

        /// <summary>
        /// Cubeta gastronorm buida per dins (amb fons i 4 parets d'acer inoxidable) plena de carn tallada.
        /// </summary>
        static GameObject CreateTrayPrefab(string prefabName, string displayName, Mesh pileMesh, Mesh f1, Mesh f2, Material meatMat, Material steelMat, Material darkSteelMat)
        {
            var root = Group(displayName);

            // Fons i parets de la cubeta gastronorm (0.30 x 0.23 m, 6 cm de fondaria)
            Box("Fons cubeta", root, new Vector3(0f, 0.005f, 0f), new Vector3(0.28f, 0.010f, 0.21f), darkSteelMat, 0.003f);
            Box("Paret frontal", root, new Vector3(0f, 0.032f, -0.105f), new Vector3(0.296f, 0.056f, 0.014f), steelMat, 0.004f);
            Box("Paret posterior", root, new Vector3(0f, 0.032f, 0.105f), new Vector3(0.296f, 0.056f, 0.014f), steelMat, 0.004f);
            Box("Paret esquerra", root, new Vector3(-0.141f, 0.032f, 0f), new Vector3(0.014f, 0.056f, 0.21f), steelMat, 0.004f);
            Box("Paret dreta", root, new Vector3(0.141f, 0.032f, 0f), new Vector3(0.014f, 0.056f, 0.21f), steelMat, 0.004f);

            // Pestanya / vora superior perimetral de la cubeta
            Box("Vora frontal", root, new Vector3(0f, 0.060f, -0.112f), new Vector3(0.32f, 0.008f, 0.022f), steelMat, 0.003f);
            Box("Vora posterior", root, new Vector3(0f, 0.060f, 0.112f), new Vector3(0.32f, 0.008f, 0.022f), steelMat, 0.003f);
            Box("Vora esquerra", root, new Vector3(-0.150f, 0.060f, 0f), new Vector3(0.022f, 0.008f, 0.23f), steelMat, 0.003f);
            Box("Vora dreta", root, new Vector3(0.150f, 0.060f, 0f), new Vector3(0.022f, 0.008f, 0.23f), steelMat, 0.003f);

            // Munt generós de carn tallada que omple l'interior de la cubeta i sobresurt per dalt
            var pile = Object("Munt carn tallada", root, pileMesh, meatMat, new Vector3(0f, 0.018f, 0f));
            pile.transform.localScale = new Vector3(1.18f, 1.22f, 0.96f);

            var extra1 = Object("Lamina extra 1", root, f1, meatMat, new Vector3(-0.088f, 0.038f, 0.045f));
            extra1.transform.localEulerAngles = new Vector3(8f, 45f, 10f);
            var extra2 = Object("Lamina extra 2", root, f2, meatMat, new Vector3(0.092f, 0.038f, -0.042f));
            extra2.transform.localEulerAngles = new Vector3(-6f, 120f, -12f);

            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.048f, 0f);
            col.size = new Vector3(0.32f, 0.096f, 0.24f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Root + "/Prefabs/" + prefabName + ".prefab");
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            return prefab;
        }

        public static void PlaceSlicedMeatInRestaurantScene()
        {
            if (!File.Exists(RestaurantBuilder.ScenePath)) return;
            EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);

            bool usesCuttingStations = UnityEngine.Object.FindFirstObjectByType<Brasa.DonerMeatStation>();

            foreach (var oldName in new[] {
                "Carn tallada al plat · Carne",
                "Carn tallada al plat · Pollo",
                "Cubeta carn tallada · Carne",
                "Cubeta carn tallada · Pollo",
                "Racio carn tallada · Carne",
                "Racio carn tallada · Pollo"
            })
            {
                var existing = GameObject.Find(oldName);
                if (existing) UnityEngine.Object.DestroyImmediate(existing);
            }

            var kitchen = GameObject.Find("03 · Cuina i taulell")?.transform;
            if (!kitchen) return;

            var beefPilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedBeefPile.prefab");
            var chickenPilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedChickenPile.prefab");
            var beefTrayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedBeefTray.prefab");
            var chickenTrayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedChickenTray.prefab");

            // 1. Carn acabada de tallar sobre el plat recollidor (y = 1.078) dels dos rostidors verticals
            if (beefPilePrefab && !usesCuttingStations)
            {
                var spitBeef = (GameObject)PrefabUtility.InstantiatePrefab(beefPilePrefab, kitchen);
                spitBeef.name = "Carn tallada al plat · Carne";
                spitBeef.transform.localPosition = new Vector3(1.18f, 1.078f, 4.25f);
                spitBeef.transform.localScale = new Vector3(1.05f, 0.92f, 0.72f);
            }
            if (chickenPilePrefab && !usesCuttingStations)
            {
                var spitChicken = (GameObject)PrefabUtility.InstantiatePrefab(chickenPilePrefab, kitchen);
                spitChicken.name = "Carn tallada al plat · Pollo";
                spitChicken.transform.localPosition = new Vector3(2.43f, 1.078f, 4.25f);
                spitChicken.transform.localScale = new Vector3(1.05f, 0.92f, 0.72f);
            }

            // 2. Cubetes gastronorm amb carn tallada de Carne i de Pollo a la linia calenta
            if (beefTrayPrefab)
            {
                var trayBeef = (GameObject)PrefabUtility.InstantiatePrefab(beefTrayPrefab, kitchen);
                trayBeef.name = "Cubeta carn tallada · Carne";
                trayBeef.transform.localPosition = new Vector3(1.80f, 0.945f, 4.46f);
                QuestProjectSetup.MakeGrabbable(trayBeef, 0.45f);
            }
            if (chickenTrayPrefab)
            {
                var trayChicken = (GameObject)PrefabUtility.InstantiatePrefab(chickenTrayPrefab, kitchen);
                trayChicken.name = "Cubeta carn tallada · Pollo";
                trayChicken.transform.localPosition = new Vector3(3.12f, 0.945f, 4.46f);
                QuestProjectSetup.MakeGrabbable(trayChicken, 0.45f);
            }

            // 3. Racions de carn tallada a la taula de preparacio lateral
            if (beefPilePrefab)
            {
                var portionBeef = (GameObject)PrefabUtility.InstantiatePrefab(beefPilePrefab, kitchen);
                portionBeef.name = "Racio carn tallada · Carne";
                portionBeef.transform.localPosition = new Vector3(5.16f, 0.990f, 3.86f);
                portionBeef.transform.localScale = Vector3.one * 0.78f;
                QuestProjectSetup.MakeGrabbable(portionBeef, 0.22f);
            }
            if (chickenPilePrefab)
            {
                var portionChicken = (GameObject)PrefabUtility.InstantiatePrefab(chickenPilePrefab, kitchen);
                portionChicken.name = "Racio carn tallada · Pollo";
                portionChicken.transform.localPosition = new Vector3(5.36f, 0.990f, 4.02f);
                portionChicken.transform.localScale = Vector3.one * 0.78f;
                QuestProjectSetup.MakeGrabbable(portionChicken, 0.22f);
            }

            if (usesCuttingStations) RestaurantGameplaySetup.ConfigureKitchen();
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), RestaurantBuilder.ScenePath);
        }

        public static void PlaceSlicedMeatInTestingScene()
        {
            if (!File.Exists(TestingSceneBuilder.TestingScenePath)) return;
            EditorSceneManager.OpenScene(TestingSceneBuilder.TestingScenePath);

            foreach (var oldName in new[] { "Carn tallada Pollo · Grab", "Carn tallada Carne · Grab" })
            {
                var existing = GameObject.Find(oldName);
                if (existing) UnityEngine.Object.DestroyImmediate(existing);
            }

            var grabZone = GameObject.Find("ZONA 01 · Proves Grab (Agafar i Deixar)")?.transform;
            if (!grabZone) return;

            var chickenPilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedChickenPile.prefab");
            var beefPilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/SlicedBeefPile.prefab");

            if (chickenPilePrefab)
            {
                var chickenObj = (GameObject)PrefabUtility.InstantiatePrefab(chickenPilePrefab, grabZone);
                chickenObj.name = "Carn tallada Pollo · Grab";
                chickenObj.transform.localPosition = new Vector3(-0.45f, 0.915f, -0.35f);
                chickenObj.transform.localScale = Vector3.one * 0.85f;
                QuestProjectSetup.MakeGrabbable(chickenObj, 0.25f);
            }
            if (beefPilePrefab)
            {
                var beefObj = (GameObject)PrefabUtility.InstantiatePrefab(beefPilePrefab, grabZone);
                beefObj.name = "Carn tallada Carne · Grab";
                beefObj.transform.localPosition = new Vector3(-0.68f, 0.915f, -0.35f);
                beefObj.transform.localScale = Vector3.one * 0.85f;
                QuestProjectSetup.MakeGrabbable(beefObj, 0.25f);
            }

            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), TestingSceneBuilder.TestingScenePath);
        }

        static void RenderStudioPreviews(
            Mesh chickenPileMesh, Mesh beefPileMesh,
            Mesh flakeWide, Mesh flakeCurled, Mesh flakeChip,
            Material chickenMat, Material beefMat, Material steelMat)
        {
            // 1. Render de la cuina del restaurant mostrant els dos rostidors amb carn tallada als plats i les dues cubetes
            if (File.Exists(RestaurantBuilder.ScenePath))
            {
                EditorSceneManager.OpenScene(RestaurantBuilder.ScenePath);
                var camGo = new GameObject("TempKitchenMeatCam");
                camGo.transform.position = new Vector3(1.98f, 1.55f, 3.02f);
                camGo.transform.LookAt(new Vector3(2.02f, 1.15f, 4.46f));
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 58f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 30f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Hex("#C5B9A5");
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                RenderCameraToPng(cam, Path.Combine(PreviewsDir, "Model3D_Carn_Tallada_Cuina.png"), 1920, 1080);
                UnityEngine.Object.DestroyImmediate(camGo);
            }

            // 2. Escena d'estudi 3D amb il·luminacio equilibrada i ombres projectades sobre fusta de roure i plat ceramic
            var prevScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#A9A092");
            RenderSettings.ambientEquatorColor = Hex("#8E8373");
            RenderSettings.ambientGroundColor = Hex("#5E5447");

            var keyLightGo = new GameObject("KeyLight");
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.transform.eulerAngles = new Vector3(42f, -32f, 0f);
            keyLight.color = Hex("#FFF3DF");
            keyLight.intensity = 1.08f;
            keyLight.shadows = LightShadows.Hard;
            keyLight.shadowBias = 0.003f;
            keyLight.shadowNormalBias = 0.05f;
            RenderSettings.sun = keyLight;

            var studioRoot = Group("Studio Showcase");
            var woodMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/Natural oak.mat") ?? Mat("Natural oak", "#C99A63");
            var ceramicMat = Mat("Studio ceramic plate", "#DFD3BE", 0f, 0.30f);
            var rimMat = Mat("Studio plate rim", "#84383F", 0.05f, 0.32f);

            // Taula de roure del restaurant com a superficie d'exposicio per ressaltar les ombres i els tons de la carn
            Box("Oak Presentation Surface", studioRoot, new Vector3(0f, -0.02f, 0f), new Vector3(1.8f, 0.04f, 1.2f), woodMat, 0.005f);

            // --- ESQUERRA: POLLO (Pollastre rostit) ---
            var polloGroup = Group("Pollo Showcase", studioRoot, new Vector3(-0.22f, 0f, 0f));
            Cylinder("Vora plat Pollo", polloGroup, new Vector3(-0.045f, 0.004f, 0.005f), 0.136f, 0.008f, rimMat, 40);
            Cylinder("Plat Pollo", polloGroup, new Vector3(-0.045f, 0.007f, 0.005f), 0.128f, 0.009f, ceramicMat, 40);
            Object("Munt Pollo", polloGroup, chickenPileMesh, chickenMat, new Vector3(-0.045f, 0.011f, 0.005f));

            // 3 lamines individuals orientades transversalment per mostrar la cara ampla, les fibres i l'ondulacio
            var pf1 = Object("Lamina Pollo 1", polloGroup, flakeWide, chickenMat, new Vector3(0.125f, 0.004f, 0.058f));
            pf1.transform.localEulerAngles = new Vector3(3f, 68f, 4f);
            var pf2 = Object("Lamina Pollo 2", polloGroup, flakeCurled, chickenMat, new Vector3(0.130f, 0.005f, 0.0f));
            pf2.transform.localEulerAngles = new Vector3(5f, 84f, -3f);
            var pf3 = Object("Lamina Pollo 3", polloGroup, flakeChip, chickenMat, new Vector3(0.125f, 0.004f, -0.058f));
            pf3.transform.localEulerAngles = new Vector3(-2f, 102f, 4f);

            // --- DRETA: CARNE (Vedella rostida) ---
            var carneGroup = Group("Carne Showcase", studioRoot, new Vector3(0.22f, 0f, 0f));
            Cylinder("Vora plat Carne", carneGroup, new Vector3(-0.045f, 0.004f, 0.005f), 0.136f, 0.008f, rimMat, 40);
            Cylinder("Plat Carne", carneGroup, new Vector3(-0.045f, 0.007f, 0.005f), 0.128f, 0.009f, ceramicMat, 40);
            Object("Munt Carne", carneGroup, beefPileMesh, beefMat, new Vector3(-0.045f, 0.011f, 0.005f));

            var bf1 = Object("Lamina Carne 1", carneGroup, flakeWide, beefMat, new Vector3(0.125f, 0.004f, 0.058f));
            bf1.transform.localEulerAngles = new Vector3(3f, 72f, 4f);
            var bf2 = Object("Lamina Carne 2", carneGroup, flakeCurled, beefMat, new Vector3(0.130f, 0.005f, 0.0f));
            bf2.transform.localEulerAngles = new Vector3(5f, 88f, -3f);
            var bf3 = Object("Lamina Carne 3", carneGroup, flakeChip, beefMat, new Vector3(0.125f, 0.004f, -0.058f));
            bf3.transform.localEulerAngles = new Vector3(-2f, 98f, 4f);

            var studioCamGo = new GameObject("StudioCam");
            var studioCam = studioCamGo.AddComponent<Camera>();
            studioCam.nearClipPlane = 0.02f;
            studioCam.farClipPlane = 10f;
            studioCam.clearFlags = CameraClearFlags.SolidColor;
            studioCam.backgroundColor = Hex("#D8CBB8");
            studioCam.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            // Camera 1: Vista comparativa conjunta (Pollo a l'esquerra + Carne a la dreta)
            studioCamGo.transform.position = new Vector3(0f, 0.34f, -0.45f);
            studioCamGo.transform.LookAt(new Vector3(0f, 0.024f, 0.005f));
            studioCam.fieldOfView = 42f;
            RenderCameraToPng(studioCam, Path.Combine(PreviewsDir, "Model3D_Carn_Tallada_Pollo_i_Carne.png"), 1920, 1080);

            // Camera 2: Primer pla detall Pollo (munt + 3 lamines)
            studioCamGo.transform.position = new Vector3(-0.205f, 0.21f, -0.245f);
            studioCamGo.transform.LookAt(new Vector3(-0.205f, 0.026f, 0.005f));
            studioCam.fieldOfView = 38f;
            RenderCameraToPng(studioCam, Path.Combine(PreviewsDir, "Model3D_Carn_Tallada_Detall_Pollo.png"), 1600, 1000);

            // Camera 3: Primer pla detall Carne (munt + 3 lamines)
            studioCamGo.transform.position = new Vector3(0.235f, 0.21f, -0.245f);
            studioCamGo.transform.LookAt(new Vector3(0.235f, 0.026f, 0.005f));
            studioCam.fieldOfView = 38f;
            RenderCameraToPng(studioCam, Path.Combine(PreviewsDir, "Model3D_Carn_Tallada_Detall_Carne.png"), 1600, 1000);

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene);
        }

        static void RenderCameraToPng(Camera cam, string outputPath, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
