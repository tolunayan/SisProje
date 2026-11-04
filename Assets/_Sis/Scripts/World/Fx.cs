using UnityEngine;

namespace Sis.World
{
    /// <summary>Kodla kurulan parçacık efektleri: alev, duman, kıvılcım.</summary>
    public static class Fx
    {
        static ParticleSystem Make(Transform parent, string name, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // koni yukarı baksın
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static ParticleSystem.MinMaxGradient Grad(Color a, Color b, float a0, float a1, float a2)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(a1, 0.25f), new GradientAlphaKey(a2, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>Alev: kısa ömürlü, yukarı süzülen, küçülen turuncu-sarı parçacıklar.</summary>
        public static ParticleSystem Flames(Transform parent, Vector3 pos, Material fireMat, float scale = 1f)
        {
            var ps = Make(parent, "Alev", pos, fireMat);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * scale, 1.1f * scale);
            m.startSize = new ParticleSystem.MinMaxCurve(0.22f * scale, 0.48f * scale);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.22f), new Color(1f, 0.82f, 0.4f));
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 90;
            m.gravityModifier = -0.08f;
            var e = ps.emission; e.rateOverTime = 38f * Mathf.Max(0.4f, scale);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.16f * scale;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.05f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Grad(new Color(1f, 0.9f, 0.55f), new Color(0.9f, 0.25f, 0.05f), 0f, 1f, 0f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var n = ps.noise; n.enabled = true; n.strength = 0.25f * scale; n.frequency = 1.6f; n.scrollSpeed = 1.2f;
            return ps;
        }

        public static ParticleSystem Smoke(Transform parent, Vector3 pos, Material smokeMat, float scale = 1f)
        {
            var ps = Make(parent, "Duman", pos, smokeMat);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.35f * scale, 0.6f * scale);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(0.32f, 0.31f, 0.3f, 1f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 50;
            var e = ps.emission; e.rateOverTime = 7f * scale;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6f; sh.radius = 0.12f;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 3f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Grad(new Color(0.35f, 0.34f, 0.33f), new Color(0.6f, 0.6f, 0.62f), 0f, 0.32f, 0f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var n = ps.noise; n.enabled = true; n.strength = 0.4f; n.frequency = 0.4f; n.scrollSpeed = 0.3f;
            // rüzgâr: hafif yana kayma
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0.15f, 0.3f); v.y = new ParticleSystem.MinMaxCurve(0f, 0f); v.z = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            return ps;
        }

        public static ParticleSystem Sparks(Transform parent, Vector3 pos, Material fireMat)
        {
            var ps = Make(parent, "Kıvılcım", pos, fireMat);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
            m.startColor = new Color(1f, 0.6f, 0.2f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 30;
            m.gravityModifier = -0.02f;
            var e = ps.emission; e.rateOverTime = 5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 20f; sh.radius = 0.12f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Grad(new Color(1f, 0.8f, 0.4f), new Color(1f, 0.3f, 0.05f), 1f, 1f, 0f);
            var n = ps.noise; n.enabled = true; n.strength = 0.8f; n.frequency = 2f;
            return ps;
        }
    }
}
