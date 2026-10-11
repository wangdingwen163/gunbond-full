// P2.5-74 S4-1：自制爆炸 / 击杀碎片特效（贴图 + 材质 + prefab），零外部素材
//  贴图衰减按工程既定规范 (1-d)^3；材质走 Built-in 的 Legacy Particles 系列（加法 / Alpha 混合）
using System.IO; using System.Text;
using UnityEditor; using UnityEngine;
using UnityEngine.Rendering;

public static class P2_5_S4_FxBuild
{
    const string TexDir = "Assets/_Project/FX/Textures";
    const string MatDir = "Assets/_Project/FX/Materials";
    const string PrefabDir = "Assets/_Project/Resources/GUNBOND/FX";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\fx";

    [MenuItem("Tools/GUNBOND/P2.5-74 建自制爆炸/碎片特效", false, 87)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-74 自制特效构建 ==");

        foreach (var d in new string[] { TexDir, MatDir, PrefabDir }) Directory.CreateDirectory(d);

        // ---------- 1) 贴图 ----------
        GenSoft(TexDir + "/fx_soft.png", 128);
        GenRing(TexDir + "/fx_ring.png", 256);
        GenSpark(TexDir + "/fx_spark.png", 64);
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        foreach (var p in new string[] { TexDir + "/fx_soft.png", TexDir + "/fx_ring.png", TexDir + "/fx_spark.png" })
            SetTex(p, sb);

        // ---------- 2) 材质 ----------
        Material mSoft = Mat("M_Fx_SoftAdd", "Legacy Shaders/Particles/Additive", TexDir + "/fx_soft.png", sb);
        Material mRing = Mat("M_Fx_RingAdd", "Legacy Shaders/Particles/Additive", TexDir + "/fx_ring.png", sb);
        Material mSpark = Mat("M_Fx_SparkAdd", "Legacy Shaders/Particles/Additive", TexDir + "/fx_spark.png", sb);
        Material mSmoke = Mat("M_Fx_Smoke", "Legacy Shaders/Particles/Alpha Blended", TexDir + "/fx_soft.png", sb);
        Material mBone = new Material(Shader.Find("Standard"));
        mBone.name = "M_Fx_Bone";
        mBone.color = new Color(0.855f, 0.835f, 0.760f);
        mBone.SetFloat("_Metallic", 0.05f);
        mBone.SetFloat("_Glossiness", 0.25f);
        string bonePath = MatDir + "/M_Fx_Bone.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(bonePath) == null) AssetDatabase.CreateAsset(mBone, bonePath);
        else { var ex = AssetDatabase.LoadAssetAtPath<Material>(bonePath); ex.color = mBone.color; ex.SetFloat("_Metallic", 0.05f); ex.SetFloat("_Glossiness", 0.25f); EditorUtility.SetDirty(ex); mBone = ex; }
        sb.AppendLine("  材质 M_Fx_Bone -> " + bonePath);

        // ---------- 3) 爆炸 prefab ----------
        BuildExplosion(mSoft, mRing, mSpark, mSmoke, sb);
        // ---------- 4) 击杀碎片 prefab ----------
        BuildDebris(mSoft, mSmoke, mBone, sb);

        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        File.WriteAllText(Path.Combine(OutDir, "fxbuild.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[S4-1] DONE");
    }

    // ================= 贴图 =================
    static void WritePng(string path, Texture2D t)
    {
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    static void GenSoft(string path, int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        float h = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - h) / h, dy = (y - h) / h;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1f - d, 3f);          // 工程规范：(1-d)^3
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply(); WritePng(path, t);
    }

    static void GenRing(string path, int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        float h = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - h) / h, dy = (y - h) / h;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float band = Mathf.Exp(-Mathf.Pow((d - 0.80f) / 0.13f, 2f));
                float edge = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Clamp01(d), 4f));
                float a = band * edge;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        t.Apply(); WritePng(path, t);
    }

    static void GenSpark(string path, int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        float h = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - h) / h, dy = (y - h) / h;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1f - d, 5f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply(); WritePng(path, t);
    }

    static void SetTex(string p, StringBuilder sb)
    {
        var imp = AssetImporter.GetAtPath(p) as TextureImporter;
        if (imp == null) { sb.AppendLine("  !! 无 importer " + p); return; }
        imp.textureType = TextureImporterType.Default;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;                 // 粒子贴图关 mipmap，避免远景发灰
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.filterMode = FilterMode.Bilinear;
        imp.sRGBTexture = true;
        imp.maxTextureSize = 512;
        imp.SaveAndReimport();
        sb.AppendLine("  贴图 " + Path.GetFileName(p) + " ok");
    }

    static Material Mat(string name, string shader, string tex, StringBuilder sb)
    {
        string p = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        var sh = Shader.Find(shader);
        if (sh == null) { sb.AppendLine("  !! 找不到 shader " + shader); sh = Shader.Find("Sprites/Default"); }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        else m.shader = sh;
        m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(1f, 1f, 1f, 1f));
        m.renderQueue = 3000;
        EditorUtility.SetDirty(m);
        sb.AppendLine("  材质 " + name + " -> " + shader);
        return m;
    }

    // ================= 粒子 =================
    static ParticleSystem NewPs(Transform parent, string name, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingFudge = 0f;
        return ps;
    }

    static void Burst(ParticleSystem ps, float at, int count)
    {
        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(at, (short)count) });
    }

    static void SizeOverLife(ParticleSystem ps, float from, float to)
    {
        var s = ps.sizeOverLifetime;
        s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, to)));
    }

    static void AlphaOverLife(ParticleSystem ps, float from, float to)
    {
        var c = ps.colorOverLifetime;
        c.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(from, 0f), new GradientAlphaKey(from, 0.35f), new GradientAlphaKey(to, 1f) });
        c.color = new ParticleSystem.MinMaxGradient(g);
    }

    static void ColorOverLife(ParticleSystem ps, Color a, Color b)
    {
        var c = ps.colorOverLifetime;
        c.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(a.a, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(b.a, 1f) });
        c.color = new ParticleSystem.MinMaxGradient(g);
    }

    // ================= 爆炸 =================
    static void BuildExplosion(Material mSoft, Material mRing, Material mSpark, Material mSmoke, StringBuilder sb)
    {
        var root = new GameObject("FX_Explosion");

        var lg = new GameObject("FlashLight");
        lg.transform.SetParent(root.transform, false);
        lg.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        var lt = lg.AddComponent<Light>();
        lt.type = LightType.Point; lt.range = 9f; lt.intensity = 3.2f;
        lt.color = new Color(1f, 0.82f, 0.45f);
        lt.shadows = LightShadows.None;
        lg.AddComponent<FxLightPulse>();

        // ① 闪光核心
        var flash = NewPs(root.transform, "Flash", mSoft);
        var f = flash.main;
        f.startLifetime = 0.14f; f.startSpeed = 0f; f.startSize = 2.6f;
        f.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.98f, 0.85f), new Color(1f, 0.90f, 0.55f));
        Burst(flash, 0f, 1);
        SizeOverLife(flash, 1f, 0.18f);
        ColorOverLife(flash, new Color(1f, 0.97f, 0.8f, 1f), new Color(1f, 0.65f, 0.2f, 0f));

        // ② 火球
        var fire = NewPs(root.transform, "Fireball", mSoft);
        var fm = fire.main;
        fm.startLifetime = 0.42f; fm.startSpeed = 0.6f; fm.startSize = 1.5f;
        fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.80f, 0.35f), new Color(1f, 0.55f, 0.15f));
        Burst(fire, 0f, 3);
        SizeOverLife(fire, 0.45f, 1.05f);
        ColorOverLife(fire, new Color(1f, 0.88f, 0.45f, 1f), new Color(0.75f, 0.18f, 0.05f, 0f));
        var fs = fire.shape; fs.enabled = true; fs.shapeType = ParticleSystemShapeType.Sphere; fs.radius = 0.25f;

        // ③ 烟
        var smoke = NewPs(root.transform, "Smoke", mSmoke);
        var sm = smoke.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
        sm.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
        sm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.15f, 0.15f, 0.75f), new Color(0.26f, 0.25f, 0.24f, 0.6f));
        Burst(smoke, 0.02f, 9);
        SizeOverLife(smoke, 0.6f, 1.8f);
        AlphaOverLife(smoke, 0.75f, 0f);
        var sms = smoke.shape; sms.enabled = true; sms.shapeType = ParticleSystemShapeType.Sphere; sms.radius = 0.4f;

        // ④ 火花
        var spark = NewPs(root.transform, "Sparks", mSpark);
        var km = spark.main;
        km.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        km.startSpeed = new ParticleSystem.MinMaxCurve(6f, 14f);
        km.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        km.gravityModifier = 0.9f;
        km.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.62f, 0.18f));
        Burst(spark, 0f, 28);
        SizeOverLife(spark, 1f, 0.15f);
        AlphaOverLife(spark, 1f, 0f);
        var ks = spark.shape; ks.enabled = true; ks.shapeType = ParticleSystemShapeType.Sphere; ks.radius = 0.08f;

        // ⑤ 冲击环（平铺，俯视相机下最清楚）
        var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(ring.GetComponent<Collider>());
        ring.name = "ShockRing";
        ring.transform.SetParent(root.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var rr = ring.GetComponent<MeshRenderer>();
        rr.sharedMaterial = mRing;
        rr.shadowCastingMode = ShadowCastingMode.Off; rr.receiveShadows = false;
        var pulse = ring.AddComponent<FxPulse>();
        pulse.life = 0.34f;
        pulse.fromScale = new Vector3(0.7f, 0.7f, 0.7f);
        pulse.toScale = new Vector3(4.2f, 4.2f, 4.2f);
        pulse.fromColor = new Color(1f, 0.90f, 0.55f, 0.95f);
        pulse.toColor = new Color(1f, 0.32f, 0.06f, 0f);

        Save(root, "FX_Explosion", sb);
    }

    // ================= 击杀碎片（骷髅 = 骨屑） =================
    static void BuildDebris(Material mSoft, Material mSmoke, Material mBone, StringBuilder sb)
    {
        var root = new GameObject("FX_KillDebris");

        // 骨屑：Mesh 渲染模式，用小方块当骨片
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh cube = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(tmp);

        var shards = NewPs(root.transform, "Shards", mBone);
        var sm = shards.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
        // ★ startSize3D=true 时 Unity 直接用 X/Y/Z（不再乘 startSize）—— 必须写真实米数
        sm.startSize3D = true;
        sm.startSizeX = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
        sm.startSizeY = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
        sm.startSizeZ = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
        sm.gravityModifier = 1.15f;
        sm.startRotation3D = true;
        sm.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        sm.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        sm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        Burst(shards, 0f, 12);
        var shShape = shards.shape; shShape.enabled = true;
        shShape.shapeType = ParticleSystemShapeType.Sphere; shShape.radius = 0.28f;
        var rot = shards.rotationOverLifetime;
        rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        var sr = shards.GetComponent<ParticleSystemRenderer>();
        sr.renderMode = ParticleSystemRenderMode.Mesh;
        sr.mesh = cube;
        sr.sharedMaterial = mBone;
        sr.shadowCastingMode = ShadowCastingMode.Off;

        // 骨粉
        var dust = NewPs(root.transform, "Dust", mSmoke);   // 用 Alpha 混合（加法会把粉尘糊成一片亮）
        var dm = dust.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        dm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.74f, 0.72f, 0.64f, 0.55f), new Color(0.60f, 0.58f, 0.52f, 0.40f));
        Burst(dust, 0f, 8);
        SizeOverLife(dust, 0.7f, 1.2f);
        AlphaOverLife(dust, 0.55f, 0f);
        var ds = dust.shape; ds.enabled = true; ds.shapeType = ParticleSystemShapeType.Sphere; ds.radius = 0.25f;

        Save(root, "FX_KillDebris", sb);
    }

    static void Save(GameObject root, string name, StringBuilder sb)
    {
        string path = PrefabDir + "/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) AssetDatabase.DeleteAsset(path);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        sb.AppendLine("  prefab " + (prefab != null ? "OK" : "失败") + " -> " + path);
    }
}
