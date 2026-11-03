using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Sis.Cameras;
using Sis.Core;
using Sis.Ground;
using Sis.Player;
using Sis.Vehicles;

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

            // Atmosfer: hafif mavi-gri sis (oyunun ana havası)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.62f, 0.67f, 0.72f);

            // Malzemeler
            var mAsphalt = Mat("Zemin_Asfalt", new Color(0.29f, 0.31f, 0.33f));
            var mRamp = Mat("Rampa", new Color(0.55f, 0.55f, 0.52f));
            var mBody = Mat("Arac_Govde", new Color(0.72f, 0.33f, 0.14f), 0.45f, 0.2f);
            var mDark = Mat("Arac_Koyu", new Color(0.08f, 0.08f, 0.09f), 0.25f);
            var mGlass = Mat("Arac_Cam", new Color(0.12f, 0.16f, 0.2f), 0.9f);
            var mRim = Mat("Arac_Jant", new Color(0.45f, 0.45f, 0.47f), 0.5f, 0.8f);
            var mLamp = Mat("Arac_Far", new Color(1f, 0.9f, 0.65f), 0.9f);
            mLamp.EnableKeyword("_EMISSION");
            mLamp.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.55f) * 2f);
            var mGround = GroundMat();

            // Deforme olan arazi: 128 × 128 m, ortada artı şeklinde asfalt yol,
            // köşelerde çamur (+X +Z), kar (−X +Z), kum (−X −Z), orman toprağı (+X −Z)
            var groundGo = new GameObject("Deforme zemin");
            var dg = groundGo.AddComponent<DeformableGround>();
            dg.material = mGround;
            float half = dg.cells * dg.cellSize * 0.5f;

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
            var car = BuildPickup(cfg, mBody, mDark, mGlass, mRim, mLamp);
            car.transform.position = new Vector3(0f, 1.5f, 0f);
            car.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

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
            player.transform.position = new Vector3(-3f, 0.3f, 3.5f);
            player.transform.rotation = Quaternion.Euler(0f, 120f, 0f);
            var pc = player.GetComponent<PlayerController>();
            pc.cam = cam.GetComponent<Camera>();
            pc.vehicleCamera = follow;
            car.GetComponent<VehicleInput>().hasDriver = false;

            // Işık: alçak, hafif sıcak güneş
            var sun = Object.FindAnyObjectByType<Light>();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(28f, -35f, 0f);
                sun.intensity = 1.1f;
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = car;
            EditorUtility.DisplayDialog("Sis",
                "Araç test sahnesi hazır: " + ScenePath + "\n\nPlay'e bas. W/S gaz-fren, A/D direksiyon, Space el freni, F 4×4, R doğrult.\n" +
                "Yaya başlıyorsun: E ile kamyonete bin, E ile in, V kamera.\n" +
                "Araç kavşakta doğuya bakıyor. Sol önde çamur, sağ önde orman toprağı, arkada kar ve kum.\n" +
                "Güneye giden yolda tümsekler, arazinin doğusunda rampalar var. F2: izleri temizle.",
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

            var pc = root.AddComponent<PlayerController>();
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
                var shader = Shader.Find("Universal Render Pipeline/Particles/Lit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_ReceiveShadows", 1f);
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
