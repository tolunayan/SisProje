using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Sis.Cameras;
using Sis.Core;
using Sis.Ground;
using Sis.Player;
using Sis.Vehicles;
using Sis.World;

namespace Sis.EditorTools
{
    /// <summary>
    /// Menü: Sis → Araç test sahnesini oluştur.
    /// Düz asfalt zemin, çamur / kar / kum / orman yamaları, rampalar, tümsekler,
    /// test kamyoneti (kutu gövde) ve takip kamerasıyla yeni bir sahne kurar ve kaydeder.
    /// Tekrar çalıştırılırsa sahneyi baştan kurar (araç ayarı dosyasına dokunmaz).
    /// </summary>
    public static class TestSceneBuilder
    {
        const string Root = "Assets/_Sis";
        const string ScenePath = Root + "/Scenes/AracTest.unity";
        const string ConfigPath = Root + "/Configs/Kamyonet.asset";
        const string Demo = "Assets/TerrainDemoScene_URP/";
        const string Det = Demo + "Prefabs/Details/";

        [MenuItem("Sis/Araç test sahnesini oluştur", priority = 0)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            foreach (var f in new[] { "Scenes", "Configs", "Materials", "Prefabs" }) EnsureFolder(Root, f);

            var cfg = AssetDatabase.LoadAssetAtPath<VehicleConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<VehicleConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Malzemeler
            var mAsphalt = Mat("Zemin_Asfalt", new Color(0.29f, 0.31f, 0.33f));
            var mRamp = Mat("Rampa", new Color(0.55f, 0.55f, 0.52f));
            var mBody = Mat("Arac_Govde", new Color(0.72f, 0.33f, 0.14f), 0.45f, 0.2f);
            var mDark = Mat("Arac_Koyu", new Color(0.08f, 0.08f, 0.09f), 0.25f);
            var mGlass = GlassMat("Arac_Cam_Seffaf");
            var mRim = Mat("Arac_Jant", new Color(0.45f, 0.45f, 0.47f), 0.5f, 0.8f);
            var mLamp = Mat("Arac_Far", new Color(1f, 0.9f, 0.65f), 0.9f);
            mLamp.EnableKeyword("_EMISSION");
            mLamp.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.55f) * 2f);
            var mGround = GroundMat();
            SetupGroundTextures(mGround);
            mAsphalt.SetTexture("_BaseMap", TextureGen.Get(TextureGen.Pattern.Asfalt));
            mAsphalt.SetTextureScale("_BaseMap", new Vector2(40f, 40f));
            mAsphalt.SetColor("_BaseColor", new Color(0.36f, 0.38f, 0.4f));

            // Deforme olan arazi: 128 × 128 m, ortada artı şeklinde asfalt yol,
            // köşelerde çamur (+X +Z), kar (−X +Z), kum (−X −Z), orman toprağı (+X −Z)
            var groundGo = new GameObject("Deforme zemin");
            var dg = groundGo.AddComponent<DeformableGround>();
            dg.material = mGround;
            float half = dg.cells * dg.cellSize * 0.5f;

            // Çamur bölgesinde su: derin izler ve çukurlar suyla dolar
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Çamur suyu";
            Object.DestroyImmediate(water.GetComponent<Collider>());
            float mudStart = dg.roadHalfWidth, mudSize = half - mudStart;
            const float waterLevel = -0.34f; // sadece derin izlerde ve çukurlarda görünür
            water.transform.position = new Vector3(mudStart + mudSize * 0.5f, waterLevel, mudStart + mudSize * 0.5f);
            water.transform.localScale = new Vector3(mudSize / 10f, 1f, mudSize / 10f);
            var wr = water.GetComponent<Renderer>();
            wr.sharedMaterial = WaterMat();
            wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Otlar (oyun başında dağıtılır)
            var grass = new GameObject("Otlar").AddComponent<GrassField>();
            grass.greenMat = GrassMat("Ot", new Color(0.36f, 0.46f, 0.25f));
            grass.dryMat = GrassMat("Kuru_Ot", new Color(0.66f, 0.58f, 0.38f));
            grass.waterLevel = waterLevel;
            grass.greenPrefabs = Prefabs(Det + "Grass_A", Det + "Grass_B", Det + "Grass_C", Det + "Grass_D",
                                         Det + "Grass_A", Det + "Grass_B", Det + "Grass_C", Det + "Grass_D",
                                         Det + "Fern_A", Det + "Fern_B", Det + "Fern_C", Det + "Bush_A", Det + "Heather_A");
            grass.dryPrefabs = Prefabs(Det + "GrassDry_A", Det + "GrassDry_B", Det + "GrassDry_C", Det + "GrassDry_D", Det + "BushDry_A");

            // Arazinin dışı: düz asfalt (dört kutu, üstleri y = 0)
            var outer = new GameObject("Dış zemin (asfalt)").transform;
            float far = 200f;
            Box(outer, "Kuzey", mAsphalt, new Vector3(0f, -0.5f, half + far * 0.5f), new Vector3(2f * (half + far), 1f, far), keepCollider: true);
            Box(outer, "Güney", mAsphalt, new Vector3(0f, -0.5f, -half - far * 0.5f), new Vector3(2f * (half + far), 1f, far), keepCollider: true);
            Box(outer, "Doğu", mAsphalt, new Vector3(half + far * 0.5f, -0.5f, 0f), new Vector3(far, 1f, 2f * half), keepCollider: true);
            Box(outer, "Batı", mAsphalt, new Vector3(-half - far * 0.5f, -0.5f, 0f), new Vector3(far, 1f, 2f * half), keepCollider: true);

            // Rampalar (arazinin dışında, doğu tarafında) ve tümsekler (güneye giden yolda)
            var obst = new GameObject("Rampalar ve tümsekler").transform;
            Ramp(obst, "Rampa 10°", mRamp, new Vector3(half + 12f, 0f, -20f), 10f, 14f);
            Ramp(obst, "Rampa 20°", mRamp, new Vector3(half + 22f, 0f, -20f), 20f, 10f);
            Ramp(obst, "Yan eğim 18°", mRamp, new Vector3(half + 12f, 0f, 15f), 18f, 12f, sideways: true);
            for (int i = 0; i < 8; i++)
            {
                var b = Box(obst, $"Tümsek {i + 1}", mRamp, new Vector3(0f, -0.12f, -18f - i * 3.2f), Vector3.one, keepCollider: true);
                b.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
                b.transform.localScale = new Vector3(8f, 0.35f, 0.35f);
            }

            // Araç: kavşakta, doğuya (+X) bakıyor; sağında çamur, solunda orman toprağı
            var car = BuildModelVehicle(PackPickup, cfg);
            if (car == null) car = BuildPickup(cfg, mBody, mDark, mGlass, mRim, mLamp);
            car.transform.position = new Vector3(0f, 1.5f, 0f);
            car.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            // park edilmiş diğer kamyonetler (yolun kuzey kolunda, yan yana); E ile hangisine yakınsan ona binersin
            int[] variants = { 1, 3, 5 };
            for (int i = 0; i < variants.Length; i++)
            {
                var other = BuildModelVehicle(MiniPickup(variants[i]), cfg);
                if (other == null) break;
                other.transform.position = new Vector3(-2.3f, 1.2f, 10f + i * 5.5f);
                other.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            }

            // Ağaçlar ve kayalar (oyun başında araziye dağıtılır)
            var scatterGo = new GameObject("Ağaçlar ve kayalar");
            var sc = scatterGo.AddComponent<ResourceScatter>();
            sc.trunkMat = Tex(Mat("Agac_Govde", new Color(0.42f, 0.32f, 0.24f)), TextureGen.Pattern.Kabuk, new Vector2(1f, 3f));
            sc.crownMat = Tex(Mat("Agac_Tac", new Color(0.2f, 0.3f, 0.19f)), TextureGen.Pattern.Yaprak, new Vector2(2f, 2f));
            sc.snowCrownMat = Tex(Mat("Agac_Tac_Karli", new Color(0.72f, 0.78f, 0.8f)), TextureGen.Pattern.Yaprak, new Vector2(2f, 2f));
            sc.rockMat = Tex(Mat("Kaya", new Color(0.55f, 0.52f, 0.48f)), TextureGen.Pattern.Kaya, new Vector2(1.5f, 1.5f));
            sc.logMat = Tex(Mat("Kutuk", new Color(0.55f, 0.42f, 0.28f)), TextureGen.Pattern.Kabuk, new Vector2(1f, 1f));
            sc.stoneMat = sc.rockMat;
            sc.chipWoodMat = Mat("Yonga", new Color(0.78f, 0.64f, 0.44f));
            sc.chipStoneMat = Mat("Kirinti", new Color(0.6f, 0.58f, 0.55f));
            sc.maxTrees = 170;
            sc.fireMat = ParticleMat("Ates_Parcacik", true);
            sc.smokeMat = ParticleMat("Duman_Parcacik", false);
            sc.plankMat = Tex(Mat("Tahta", new Color(0.6f, 0.45f, 0.3f)), TextureGen.Pattern.Kabuk, new Vector2(2f, 1f));
            sc.ghostMat = GhostMat("Onizleme_Iyi", new Color(0.45f, 0.9f, 0.6f, 0.38f));
            sc.ghostBadMat = GhostMat("Onizleme_Kotu", new Color(1f, 0.35f, 0.3f, 0.38f));
            sc.leafMat = Mat("Yaprak_Parca", new Color(0.24f, 0.34f, 0.2f));
            const string T = Demo + "Prefabs/Trees/";
            sc.treePrefabs = Prefabs(T + "Pines/Pine_A/Pine_A", T + "Pines/Pine_B/Pine_B", T + "Pines/Pine_C/Pine_C", T + "Pines/Pine_D/Pine_D",
                                     T + "Conifer/Conifer", T + "Cypress/Cypress_Forest_Desktop");
            sc.snowTreePrefabs = Prefabs(T + "Conifer/Conifer", T + "Pines/Pine_A/Pine_A", T + "Pines/Pine_C/Pine_C");
            const string R = Demo + "Prefabs/Rocks/";
            sc.rockPrefabs = Prefabs(R + "Rock_A_01", R + "Rock_A_02", R + "Rock_B_01", R + "Rock_B_02", R + "Rock_C_01", R + "Rock_C_02",
                                     R + "Rock_D", R + "Rock_Overgrown_A", R + "Rock_Overgrown_B", R + "Rock_Overgrown_C", R + "Rock_Overgrown_D");

            // Kamera
            var camComp = Object.FindAnyObjectByType<Camera>();
            var cam = camComp != null ? camComp.gameObject : new GameObject("Main Camera", typeof(Camera));
            cam.transform.position = new Vector3(0f, 4f, -8f);
            if (!cam.TryGetComponent(out FollowCamera follow)) follow = cam.AddComponent<FollowCamera>();
            follow.target = car.transform;
            cam.GetComponent<Camera>().farClipPlane = 600f;
            cam.GetComponent<Camera>().nearClipPlane = 0.05f;

            // Oyuncu: kamyonetin sol arkasında, yaya başlar
            var player = BuildPlayer(Mat("Oyuncu_Parka", new Color(0.33f, 0.42f, 0.44f), 0.2f),
                                     Mat("Oyuncu_Atki", new Color(0.78f, 0.38f, 0.12f), 0.2f),
                                     Mat("Oyuncu_Ten", new Color(0.78f, 0.6f, 0.48f), 0.3f), mDark);
            player.transform.position = new Vector3(-2.2f, 0.3f, 2.6f);
            player.transform.rotation = Quaternion.Euler(0f, 120f, 0f);
            var pc = player.GetComponent<PlayerController>();
            var tools = player.GetComponent<PlayerTools>();
            tools.handleMat = Mat("Alet_Sap", new Color(0.45f, 0.32f, 0.2f));
            tools.axeHeadMat = Mat("Alet_Balta", new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.8f);
            tools.pickHeadMat = Mat("Alet_Kazma", new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.8f);
            pc.cam = cam.GetComponent<Camera>();
            pc.vehicleCamera = follow;
            car.GetComponent<VehicleInput>().hasDriver = false;

            // Işık, gökyüzü, sis ve renk düzeltme
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            SetupAtmosphere(cam.GetComponent<Camera>(), sun);

            // Gece / gündüz (N)
            var dn = new GameObject("Gece-gündüz").AddComponent<DayNight>();
            dn.sun = sun;

            // araç ayar referanslarını tazele (kopmuş olabilir)
            foreach (var v in Object.FindObjectsByType<RaycastVehicle>(FindObjectsSortMode.None))
                if (v.config == null)
                    v.config = AssetDatabase.LoadAssetAtPath<VehicleConfig>(Root + "/Configs/" + (v.name.StartsWith("Mini") ? "MiniKamyonet" : "Kamyonet") + ".asset");

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = car;
            EditorUtility.DisplayDialog("Sis",
                "Araç test sahnesi hazır: " + ScenePath + "\n\nPlay'e bas. W/S gaz-fren, A/D direksiyon, Space el freni, F 4×4, R doğrult.\n" +
                "Yaya başlıyorsun: E ile kamyonete bin, E ile in, V kamera.\n" +
                "Ağaç: 2 balta + sol tık (basılı tut) · Kaya: 3 kazma · E topla · Tab envanter · C üretim.\n" +
                "Kamp ateşi: 4 taş + 2 odun (1 kütükten 3 odun). Yerleştir, E ile yak, E ile odun at.\n" +
                "Kavşağın kuzeyinde 3 mini kamyonet park halinde; E ile hangisine yakınsan ona binersin.\n" +
                "Araç kavşakta doğuya bakıyor. Sol önde çamur, sağ önde orman toprağı, arkada kar ve kum.\n" +
                "Güneye giden yolda tümsekler, arazinin doğusunda rampalar var. F2: izleri temizle. N: gece/gündüz.",
                "Tamam");
        }

        // ---------- Araç ----------

        static GameObject BuildPickup(VehicleConfig cfg, Material body, Material dark, Material glass, Material rim, Material lamp)
        {
            var root = new GameObject("Kamyonet");
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = cfg.mass;

            // Çarpışma kutuları (tekerlekler hariç; tekerlekler ışınla çalışır)
            var colChassis = root.AddComponent<BoxCollider>();
            colChassis.center = new Vector3(0f, -0.1f, 0.05f);
            colChassis.size = new Vector3(1.9f, 0.5f, 4.7f);
            var colCab = root.AddComponent<BoxCollider>();
            colCab.center = new Vector3(0f, 0.575f, 0.35f);
            colCab.size = new Vector3(1.75f, 0.85f, 1.7f);

            // Görsel (kutu gövde — gerçek modeller sonra gelecek)
            var vis = new GameObject("Görsel").transform;
            vis.SetParent(root.transform, false);
            Box(vis, "Şasi ve kaporta", body, new Vector3(0f, -0.1f, 0.05f), new Vector3(1.9f, 0.5f, 4.7f));
            Box(vis, "Kabin", body, new Vector3(0f, 0.575f, 0.35f), new Vector3(1.75f, 0.85f, 1.7f));
            Box(vis, "Ön cam", glass, new Vector3(0f, 0.62f, 1.205f), new Vector3(1.6f, 0.62f, 0.02f));
            Box(vis, "Arka cam", glass, new Vector3(0f, 0.68f, -0.505f), new Vector3(1.5f, 0.45f, 0.02f));
            Box(vis, "Yan cam sol", glass, new Vector3(-0.877f, 0.66f, 0.4f), new Vector3(0.02f, 0.45f, 1.3f));
            Box(vis, "Yan cam sağ", glass, new Vector3(0.877f, 0.66f, 0.4f), new Vector3(0.02f, 0.45f, 1.3f));
            Box(vis, "Kasa tabanı", dark, new Vector3(0f, 0.152f, -1.4f), new Vector3(1.7f, 0.01f, 1.75f));
            Box(vis, "Kasa yanı sol", body, new Vector3(-0.9f, 0.35f, -1.4f), new Vector3(0.1f, 0.4f, 1.8f));
            Box(vis, "Kasa yanı sağ", body, new Vector3(0.9f, 0.35f, -1.4f), new Vector3(0.1f, 0.4f, 1.8f));
            Box(vis, "Arka kapak", body, new Vector3(0f, 0.35f, -2.3f), new Vector3(1.9f, 0.4f, 0.1f));
            Box(vis, "Ön tampon", dark, new Vector3(0f, -0.3f, 2.45f), new Vector3(2.0f, 0.22f, 0.15f));
            Box(vis, "Panjur", dark, new Vector3(0f, 0.0f, 2.405f), new Vector3(1.1f, 0.3f, 0.02f));
            Box(vis, "Far sol", lamp, new Vector3(-0.68f, 0.02f, 2.405f), new Vector3(0.3f, 0.18f, 0.02f));
            Box(vis, "Far sağ", lamp, new Vector3(0.68f, 0.02f, 2.405f), new Vector3(0.3f, 0.18f, 0.02f));

            // Farlar (gece yanar)
            for (int side = -1; side <= 1; side += 2)
            {
                var lg = new GameObject(side < 0 ? "Far ışığı sol" : "Far ışığı sağ");
                lg.transform.SetParent(root.transform, false);
                lg.transform.localPosition = new Vector3(side * 0.68f, 0.02f, 2.5f);
                lg.transform.localRotation = Quaternion.Euler(7f, side * 3f, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot;
                l.range = 50f;
                l.spotAngle = 64f;
                l.innerSpotAngle = 28f;
                l.intensity = 5f;
                l.color = new Color(1f, 0.92f, 0.76f);
                l.shadows = side < 0 ? LightShadows.Soft : LightShadows.None;
                l.enabled = false;
            }

            // Kabin içi (kokpit kamerası için): torpido, gösterge, direksiyon, koltuklar
            var gauge = Mat("Arac_Gosterge", new Color(0.18f, 0.2f, 0.2f), 0.6f);
            gauge.EnableKeyword("_EMISSION");
            gauge.SetColor("_EmissionColor", new Color(0.9f, 0.55f, 0.2f) * 0.25f);
            Box(vis, "Torpido", dark, new Vector3(0f, 0.36f, 1.0f), new Vector3(1.68f, 0.2f, 0.36f));
            Box(vis, "Torpido üstü", dark, new Vector3(0f, 0.47f, 1.1f), new Vector3(1.68f, 0.03f, 0.2f));
            Box(vis, "Gösterge", gauge, new Vector3(-0.42f, 0.5f, 0.92f), new Vector3(0.36f, 0.12f, 0.03f)).transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            var colm = Box(vis, "Direksiyon mili", dark, new Vector3(-0.42f, 0.46f, 0.86f), new Vector3(0.05f, 0.05f, 0.3f));
            colm.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wheel.name = "Direksiyon";
            Object.DestroyImmediate(wheel.GetComponent<Collider>());
            wheel.transform.SetParent(vis, false);
            wheel.transform.localPosition = new Vector3(-0.42f, 0.55f, 0.72f);
            wheel.transform.localRotation = Quaternion.Euler(65f, 0f, 0f);
            wheel.transform.localScale = new Vector3(0.36f, 0.012f, 0.36f);
            wheel.GetComponent<Renderer>().sharedMaterial = dark;
            Box(vis, "Koltuk sol", dark, new Vector3(-0.42f, 0.42f, -0.05f), new Vector3(0.5f, 0.55f, 0.12f));
            Box(vis, "Koltuk sağ", dark, new Vector3(0.42f, 0.42f, -0.05f), new Vector3(0.5f, 0.55f, 0.12f));

            // Tekerlekler: pivot (dönme ekseni yerel X) + lastik + jant
            var wheels = new Transform[cfg.wheels.Length];
            for (int i = 0; i < cfg.wheels.Length; i++)
            {
                var spec = cfg.wheels[i];
                var pivot = new GameObject("Teker " + spec.name).transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = spec.mount - Vector3.up * (cfg.restLength * 0.85f);

                Cyl(pivot, "Lastik", dark, cfg.wheelRadius, cfg.tireWidth);
                Cyl(pivot, "Jant", rim, cfg.wheelRadius * 0.55f, cfg.tireWidth + 0.02f);
                Box(pivot, "Jant işareti", rim,
                    new Vector3(Mathf.Sign(spec.mount.x) * (cfg.tireWidth * 0.5f + 0.015f), cfg.wheelRadius * 0.38f, 0f),
                    new Vector3(0.02f, 0.12f, 0.06f));
                wheels[i] = pivot;
            }

            var veh = root.AddComponent<RaycastVehicle>();
            veh.config = cfg;
            veh.wheelVisuals = wheels;
            root.AddComponent<VehicleInput>();
            root.AddComponent<VehicleHud>();
            return root;
        }


        // ---------- Üretim malzemeleri ----------

        /// <summary>Parçacık malzemesi: alev için toplamalı (parlayan), duman için normal saydam.</summary>
        static Material ParticleMat(string name, bool additive)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            if (sh != null) m.shader = sh;
            m.SetTexture("_BaseMap", TextureGen.Soft());
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD"); else m.DisableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GhostMat(string name, Color c)
        {
            var m = Mat(name, c, 0.6f);
            MakeTransparent(m, c);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * 0.35f);
            return m;
        }

        // ---------- Hazır paketler ----------

        /// <summary>Var olan prefab'ları yükler (".prefab" eklenir); bulunamayanları atlar.</summary>
        static GameObject[] Prefabs(params string[] paths)
        {
            var list = new System.Collections.Generic.List<GameObject>();
            foreach (var p in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p + ".prefab");
                if (go != null) list.Add(go);
                else Debug.LogWarning("Sis: prefab bulunamadı: " + p);
            }
            return list.ToArray();
        }

        /// <summary>Demo arazi dokusu: klasördeki adı "tür" ile biten doku (BaseColor/Albedo, Normal).</summary>
        static Texture2D DemoTex(string layer, params string[] kinds)
        {
            string folder = Demo + "Terrain/Textures/" + layer;
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            foreach (var kind in kinds)
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (System.IO.Path.GetFileNameWithoutExtension(path).EndsWith("_" + kind))
                        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
            return null;
        }

        static void SetLayer(Material m, string prop, string layer)
        {
            var c = DemoTex(layer, "BaseColor", "Albedo");
            var n = DemoTex(layer, "Normal");
            if (c != null) m.SetTexture(prop + "Tex", c);
            if (n != null) m.SetTexture(prop + "Nrm", n);
        }

        /// <summary>Zemin türlerine gerçek dokular: yol çakıl, çamur gelgit çamuru, kum çakıllı kum, orman toprak + yosun.</summary>
        static void SetupGroundTextures(Material m)
        {
            SetLayer(m, "_Road", "Black_Sand_A");
            SetLayer(m, "_Mud", "Tidal_Pools_B");
            SetLayer(m, "_Snow", "Pebbles_B");
            SetLayer(m, "_Sand", "Pebbles_B");
            SetLayer(m, "_Forest", "Grass_Soil_A");
            var moss = DemoTex("Grass_Moss_A", "BaseColor");
            m.SetTexture("_ForestTex2", moss != null ? moss : m.GetTexture("_ForestTex"));
            m.SetColor("_RoadTint", new Color(0.95f, 0.95f, 0.95f));
            m.SetColor("_MudTint", new Color(1.05f, 0.95f, 0.85f));
            m.SetColor("_SnowTint", new Color(0.88f, 0.91f, 0.96f));
            m.SetColor("_SandTint", new Color(1.45f, 1.18f, 0.84f));
            m.SetColor("_ForestTint", new Color(1f, 1f, 1f));
            m.SetFloat("_Tiling", 1.25f);
            EditorUtility.SetDirty(m);
        }

        static Bounds RendBounds(System.Collections.Generic.IEnumerable<Renderer> rs)
        {
            bool first = true; var b = new Bounds();
            foreach (var r in rs) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            return b;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }

        /// <summary>Hazır araç modeli tarifi: hangi prefab, tekerlek ve direksiyon parçalarının adları, hedef iz genişliği.</summary>
        class ModelSpec
        {
            public string prefabPath, configName, displayName, objectName;
            public string[] wheels;     // ön sol, ön sağ, arka sol, arka sağ
            public string steering;     // direksiyon simidi parçası (yoksa null)
            public float track;         // hedef iz genişliği (m)
            public float mass = 1750f;
            public float peakTorque = 400f;
        }

        static readonly ModelSpec PackPickup = new ModelSpec
        {
            prefabPath = "Assets/Pack_Pickup/Prefabs/Pickup.prefab", configName = "Kamyonet", displayName = "Arazi kamyoneti",
            objectName = "Kamyonet", wheels = new[] { "FL_Mesh", "FR_Mesh", "BL_Mesh", "BR_Mesh" }, steering = "SteeringWheel",
            track = 1.8f, mass = 1850f, peakTorque = 420f,
        };

        static ModelSpec MiniPickup(int variant) => new ModelSpec
        {
            prefabPath = $"Assets/Premisul/Low Poly Vehicles/Mini Pickup Truck 2/Prefabs/Mini_Pickup_truck_2_{variant}.prefab",
            configName = "MiniKamyonet", displayName = "Mini kamyonet", objectName = $"Mini kamyonet {variant}",
            wheels = new[] { "Pickup_Truck_02_Wheel_FL", "Pickup_Truck_02_Wheel_FR", "Pickup_Truck_02_Wheel_RL", "Pickup_Truck_02_Wheel_RR" },
            steering = "Pickup_Truck_02_Steering", track = 1.55f, mass = 1250f, peakTorque = 300f,
        };

        /// <summary>Araç başına ayrı ayar dosyası (yoksa temel ayardan kopyalanır).</summary>
        static VehicleConfig ConfigFor(string name, VehicleConfig template)
        {
            string path = Root + "/Configs/" + name + ".asset";
            var c = AssetDatabase.LoadAssetAtPath<VehicleConfig>(path);
            if (c == null)
            {
                c = template != null ? Object.Instantiate(template) : ScriptableObject.CreateInstance<VehicleConfig>();
                AssetDatabase.CreateAsset(c, path);
            }
            return c;
        }

        /// <summary>Eski (Built-in) shader'lı malzemeleri URP Lit kopyalarıyla değiştirir; yoksa pembe görünür.</summary>
        static void FixMaterials(GameObject go)
        {
            var urp = Shader.Find("Universal Render Pipeline/Lit");
            if (urp == null) return;
            EnsureFolder(Root + "/Materials", "Modeller");
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader == null) continue;
                    string sn = m.shader.name;
                    if (sn.StartsWith("Universal Render Pipeline") || sn.StartsWith("Shader Graphs") || sn.StartsWith("Sis/")) continue;
                    string path = Root + "/Materials/Modeller/" + m.name + "_URP.mat";
                    var nm = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (nm == null)
                    {
                        nm = new Material(urp);
                        var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                        Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                        if (tex != null) nm.SetTexture("_BaseMap", tex);
                        nm.SetColor("_BaseColor", col);
                        nm.SetFloat("_Smoothness", m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") * 0.6f : 0.3f);
                        nm.SetFloat("_Metallic", m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f);
                        bool glass = m.name.ToLower().Contains("glass") || col.a < 0.95f;
                        if (glass) MakeTransparent(nm, new Color(col.r, col.g, col.b, Mathf.Min(col.a, 0.45f)));
                        if (m.name.ToLower().Contains("light") && m.HasProperty("_EmissionColor"))
                        {
                            nm.EnableKeyword("_EMISSION");
                            nm.SetColor("_EmissionColor", m.GetColor("_EmissionColor"));
                        }
                        AssetDatabase.CreateAsset(nm, path);
                    }
                    mats[i] = nm; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Hazır araç modeli + bizim ışın tekerlekli fiziğimiz.
        /// Modelin kendi script/çarpıştırıcı/rigidbody'si silinir; tekerlek ölçüleri modelden okunup aracın ayar dosyasına yazılır.
        /// </summary>
        static GameObject BuildModelVehicle(ModelSpec spec, VehicleConfig template)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.prefabPath);
            if (prefab == null) return null;

            var root = new GameObject(spec.objectName);
            var rb = root.AddComponent<Rigidbody>();

            var vis = new GameObject("Görsel").transform;
            vis.SetParent(root.transform, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(r);
            FixMaterials(inst);
            // paket açma sırasında ayar dosyaları yeniden yüklenmiş olabilir → taze referans al (sonra)
            inst.transform.SetParent(vis, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            var wt = new Transform[4];
            for (int i = 0; i < 4; i++) wt[i] = FindDeep(inst.transform, spec.wheels[i]);
            if (System.Array.Exists(wt, w => w == null || w.GetComponent<Renderer>() == null))
            {
                Debug.LogWarning("Sis: " + spec.objectName + " modelinde tekerlek bulunamadı.");
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(inst);
                return null;
            }

            if (template == null) template = AssetDatabase.LoadAssetAtPath<VehicleConfig>(ConfigPath);
            // değerleri önce bellekteki bir kopyada hesapla; dosyaya en sonda yaz
            // (paket açma / malzeme oluşturma sırasında ayar dosyaları yeniden yüklenip referans kopabiliyor)
            var cfg = template != null ? Object.Instantiate(template) : ScriptableObject.CreateInstance<VehicleConfig>();
            cfg.displayName = spec.displayName;
            cfg.mass = spec.mass;
            cfg.peakTorque = spec.peakTorque;
            rb.mass = cfg.mass;

            // ölçek: iz genişliği hedefe otursun
            var wb = new Bounds[4];
            for (int i = 0; i < 4; i++) wb[i] = wt[i].GetComponent<Renderer>().bounds;
            float rawTrack = Mathf.Abs(wb[1].center.x - wb[0].center.x);
            float s = spec.track / Mathf.Max(0.01f, rawTrack);
            vis.localScale = Vector3.one * s;

            // tekerlek merkezleri: XZ ortada, Y = bağlantı − (yay boyu − durağan sıkışma)
            const float mountY = -0.22f;
            for (int i = 0; i < 4; i++) wb[i] = wt[i].GetComponent<Renderer>().bounds;
            Vector3 mid = (wb[0].center + wb[1].center + wb[2].center + wb[3].center) * 0.25f;
            float staticComp = cfg.mass * 9.81f * 0.25f / Mathf.Max(1f, cfg.springK);
            float wheelY = mountY - (cfg.restLength - staticComp);
            vis.localPosition = new Vector3(-mid.x, wheelY - mid.y, -mid.z);

            cfg.wheelRadius = wb[0].extents.y;
            cfg.tireWidth = Mathf.Max(0.15f, wb[0].size.x);
            var pivots = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = wt[i].GetComponent<Renderer>().bounds.center; // kök orijinde → dünya = yerel
                cfg.wheels[i].mount = new Vector3(c.x, mountY, c.z);
                var pivot = new GameObject("Teker " + cfg.wheels[i].name).transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = c;
                wt[i].SetParent(pivot, true);
                pivots[i] = pivot;
            }

            // gövde çarpışması: tekerlekler hariç bütün parçalar
            var bb = RendBounds(inst.GetComponentsInChildren<Renderer>());
            float h = bb.size.y;
            cfg.centerOfMass = new Vector3(0f, mountY - 0.05f, bb.center.z * 0.3f);
            var colLow = root.AddComponent<BoxCollider>();
            colLow.center = new Vector3(bb.center.x, bb.min.y + h * 0.36f, bb.center.z);
            colLow.size = new Vector3(bb.size.x * 0.92f, h * 0.5f, bb.size.z * 0.96f);

            // direksiyon: kendi ekseni etrafında döner; sürücü gözü onun arkası ve üstü
            var steer = spec.steering != null ? FindDeep(inst.transform, spec.steering) : null;
            var steerR = steer != null ? steer.GetComponent<Renderer>() : null;
            Vector3 sw = steerR != null ? steerR.bounds.center
                : new Vector3(-bb.size.x * 0.22f, bb.min.y + h * 0.6f, bb.center.z + bb.size.z * 0.1f);
            cfg.seat = sw + new Vector3(0f, 0.3f, -0.42f);
            var colCab = root.AddComponent<BoxCollider>();
            float cabTop = bb.max.y, cabBottom = bb.min.y + h * 0.55f;
            colCab.center = new Vector3(bb.center.x, (cabTop + cabBottom) * 0.5f, sw.z - 0.35f);
            colCab.size = new Vector3(bb.size.x * 0.85f, cabTop - cabBottom, 1.5f);

            if (steerR != null)
            {
                // simidin düzlem normali = mesh'in en ince ekseni
                var mfS = steer.GetComponent<MeshFilter>();
                var mesh = mfS != null ? mfS.sharedMesh : null;
                Vector3 axisLocal = Vector3.forward;
                if (mesh != null)
                {
                    var e = mesh.bounds.size;
                    axisLocal = e.x <= e.y && e.x <= e.z ? Vector3.right : e.y <= e.z ? Vector3.up : Vector3.forward;
                }
                Vector3 axis = root.transform.InverseTransformDirection(steer.TransformDirection(axisLocal)).normalized;
                if (Vector3.Dot(axis, Vector3.forward) < 0f) axis = -axis;
                var sp = new GameObject("Direksiyon ekseni").transform;
                sp.SetParent(root.transform, false);
                sp.localPosition = sw;
                steer.SetParent(sp, true);
                var swv = root.AddComponent<SteeringWheelVisual>();
                swv.pivot = sp;
                swv.axis = axis;
            }

            // farlar (gece yanar)
            for (int side = -1; side <= 1; side += 2)
            {
                var lg = new GameObject(side < 0 ? "Far ışığı sol" : "Far ışığı sağ");
                lg.transform.SetParent(root.transform, false);
                lg.transform.localPosition = new Vector3(side * bb.size.x * 0.32f, bb.min.y + h * 0.42f, bb.max.z + 0.08f);
                lg.transform.localRotation = Quaternion.Euler(7f, side * 3f, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot;
                l.range = 50f;
                l.spotAngle = 64f;
                l.innerSpotAngle = 28f;
                l.intensity = 5f;
                l.color = new Color(1f, 0.92f, 0.76f);
                l.shadows = side < 0 ? LightShadows.Soft : LightShadows.None;
                l.enabled = false;
            }

            var asset = ConfigFor(spec.configName, null);
            EditorUtility.CopySerialized(cfg, asset);
            asset.name = spec.configName;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Object.DestroyImmediate(cfg);

            var veh = root.AddComponent<RaycastVehicle>();
            veh.config = asset;
            veh.wheelVisuals = pivots;
            root.AddComponent<VehicleInput>().hasDriver = false;
            root.AddComponent<VehicleHud>();
            root.AddComponent<VehicleDirt>();
            return root;
        }

        // ---------- Oyuncu ----------

        static GameObject BuildPlayer(Material parka, Material scarf, Material skin, Material dark)
        {
            var root = new GameObject("Oyuncu");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.35f;

            // basit gövde: bacaklar, parka, atkı, baş, sırt çantası
            var vis = new GameObject("Görsel").transform;
            vis.SetParent(root.transform, false);
            var parts = new System.Collections.Generic.List<Renderer>
            {
                Box(vis, "Bacak sol", dark, new Vector3(-0.11f, 0.42f, 0f), new Vector3(0.17f, 0.84f, 0.2f)).GetComponent<Renderer>(),
                Box(vis, "Bacak sağ", dark, new Vector3(0.11f, 0.42f, 0f), new Vector3(0.17f, 0.84f, 0.2f)).GetComponent<Renderer>(),
                Box(vis, "Parka", parka, new Vector3(0f, 1.15f, 0f), new Vector3(0.52f, 0.72f, 0.3f)).GetComponent<Renderer>(),
                Box(vis, "Kol sol", parka, new Vector3(-0.33f, 1.12f, 0f), new Vector3(0.14f, 0.62f, 0.16f)).GetComponent<Renderer>(),
                Box(vis, "Kol sağ", parka, new Vector3(0.33f, 1.12f, 0f), new Vector3(0.14f, 0.62f, 0.16f)).GetComponent<Renderer>(),
                Box(vis, "Atkı", scarf, new Vector3(0f, 1.5f, 0f), new Vector3(0.36f, 0.1f, 0.3f)).GetComponent<Renderer>(),
                Box(vis, "Baş", skin, new Vector3(0f, 1.66f, 0f), new Vector3(0.24f, 0.26f, 0.25f)).GetComponent<Renderer>(),
                Box(vis, "Bere", parka, new Vector3(0f, 1.8f, 0f), new Vector3(0.26f, 0.08f, 0.27f)).GetComponent<Renderer>(),
                Box(vis, "Sırt çantası", dark, new Vector3(0f, 1.18f, -0.24f), new Vector3(0.4f, 0.5f, 0.2f)).GetComponent<Renderer>(),
            };

            root.AddComponent<Inventory>();
            var pc = root.AddComponent<PlayerController>();
            root.AddComponent<PlayerTools>();
            root.AddComponent<Crafting>();
            root.AddComponent<InventoryScreen>();
            pc.bodyRenderers = parts.ToArray();
            return root;
        }

        // ---------- Yardımcılar ----------

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent))
            {
                var p = parent.Substring(0, parent.LastIndexOf('/'));
                AssetDatabase.CreateFolder(p, parent.Substring(parent.LastIndexOf('/') + 1));
            }
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        static Material Mat(string name, Color color, float smooth = 0.15f, float metal = 0f)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.color = color;
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Arazi malzemesi: köşe renklerini (vertex color) kullanan URP parçacık Lit shader'ı.</summary>
        static Material GroundMat()
        {
            string path = Root + "/Materials/Zemin_Deforme.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            // kendi zemin shader'ımız (ıslaklık); bulunamazsa köşe rengini kullanan parçacık shader'ı
            var zs = Shader.Find("Sis/Zemin");
            if (zs == null) zs = Shader.Find("Universal Render Pipeline/Particles/Lit");
            if (zs != null && m.shader != zs) m.shader = zs;
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_ReceiveShadows", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material WaterMat()
        {
            var m = Mat("Camur_Suyu", new Color(0.1f, 0.08f, 0.055f, 0.9f), 0.93f, 0.1f);
            MakeTransparent(m, new Color(0.1f, 0.08f, 0.055f, 0.9f));
            return m;
        }

        static Material GrassMat(string name, Color c)
        {
            var m = Mat(name, c, 0.1f);
            m.SetTexture("_BaseMap", TextureGen.Grass());
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.45f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f); // iki yüz
            m.doubleSidedGI = true;
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(m);
            return m;
        }

        static void MakeTransparent(Material m, Color c)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(m);
        }

        /// <summary>Gökyüzü, ortam ışığı, sis, güneş, renk düzeltme (post-process) ve gölge mesafesi.</summary>
        static void SetupAtmosphere(Camera cam, Light sun)
        {
            // gökyüzü
            string skyPath = Root + "/Materials/Gokyuzu.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetFloat("_SunDisk", 2f);
            sky.SetFloat("_SunSize", 0.03f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 1.35f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.56f, 0.64f));
            sky.SetColor("_GroundColor", new Color(0.27f, 0.28f, 0.29f));
            sky.SetFloat("_Exposure", 1.05f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;

            // ortam ışığı (üç renk): soğuk gök, gri ufuk, toprak
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.62f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.53f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.27f, 0.25f, 0.21f);

            // sis: mavi-gri, uzaklar silinir
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0105f;
            RenderSettings.fogColor = new Color(0.6f, 0.65f, 0.7f);

            // güneş: alçak ve hafif sıcak, yumuşak gölge
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(42f, -40f, 0f);
                sun.intensity = 1.7f;
                sun.color = new Color(1f, 0.92f, 0.8f);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.72f;
                RenderSettings.sun = sun;
            }

            // renk düzeltme
            string profPath = Root + "/Configs/Atmosfer.asset";
            var prof = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(profPath);
            if (prof == null)
            {
                prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                AssetDatabase.CreateAsset(prof, profPath);
            }
            var tm = Comp<UnityEngine.Rendering.Universal.Tonemapping>(prof);
            tm.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);
            var ca = Comp<UnityEngine.Rendering.Universal.ColorAdjustments>(prof);
            ca.postExposure.Override(0.35f);
            ca.contrast.Override(14f);
            ca.saturation.Override(-14f);
            var wb = Comp<UnityEngine.Rendering.Universal.WhiteBalance>(prof);
            wb.temperature.Override(-6f);
            var bl = Comp<UnityEngine.Rendering.Universal.Bloom>(prof);
            bl.intensity.Override(0.45f);
            bl.threshold.Override(1.05f);
            bl.scatter.Override(0.65f);
            var vg = Comp<UnityEngine.Rendering.Universal.Vignette>(prof);
            vg.intensity.Override(0.28f);
            vg.smoothness.Override(0.45f);
            EditorUtility.SetDirty(prof);

            var volGo = new GameObject("Atmosfer (renk düzeltme)");
            var vol = volGo.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = prof;

            // kamera: post-process ve kenar yumuşatma açık
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            data.renderPostProcessing = true;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            // gölgeler daha uzağa
            var rp = (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline)
                     as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (rp != null)
            {
                rp.shadowDistance = 110f;
                EditorUtility.SetDirty(rp);
            }
        }

        static T Comp<T>(UnityEngine.Rendering.VolumeProfile prof) where T : UnityEngine.Rendering.VolumeComponent
        {
            if (!prof.TryGet(out T c))
            {
                c = prof.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, prof);
            }
            return c;
        }

        static Material Tex(Material m, TextureGen.Pattern p, Vector2 tiling)
        {
            m.SetTexture("_BaseMap", TextureGen.Get(p));
            m.SetTextureScale("_BaseMap", tiling);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Şeffaf cam (URP Lit, Transparent).</summary>
        static Material GlassMat(string name)
        {
            var m = Mat(name, new Color(0.55f, 0.65f, 0.72f, 0.18f), 0.95f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.55f, 0.65f, 0.72f, 0.18f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Tag(GameObject go, SurfaceKind kind)
        {
            var t = go.AddComponent<SurfaceTag>();
            t.kind = kind;
            t.ApplyPreset();
        }

        static void Patch(Transform parent, string name, SurfaceKind kind, Material m, Vector3 center, Vector2 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center + new Vector3(0f, -0.04f, 0f);
            go.transform.localScale = new Vector3(size.x, 0.1f, size.y);
            go.GetComponent<Renderer>().sharedMaterial = m;
            Tag(go, kind);
        }

        static void Ramp(Transform parent, string name, Material m, Vector3 start, float angleDeg, float length, bool sideways = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            float a = angleDeg * Mathf.Deg2Rad;
            float h = Mathf.Sin(a) * length * 0.5f;
            if (!sideways)
            {
                go.transform.localScale = new Vector3(6f, 0.3f, length);
                go.transform.localRotation = Quaternion.Euler(-angleDeg, 0f, 0f);
                go.transform.localPosition = start + new Vector3(0f, h - 0.1f, Mathf.Cos(a) * length * 0.5f);
            }
            else
            {
                go.transform.localScale = new Vector3(length, 0.3f, 16f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
                go.transform.localPosition = start + new Vector3(Mathf.Cos(a) * length * 0.5f, h - 0.1f, 6f);
            }
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        static GameObject Box(Transform parent, string name, Material m, Vector3 pos, Vector3 size, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Cyl(Transform parent, string name, Material m, float radius, float width)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            // Unity silindiri Y ekseninde, yüksekliği 2; dönme ekseni X olsun diye Z etrafında 90° çevrilir
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            go.transform.localScale = new Vector3(radius * 2f, width * 0.5f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
