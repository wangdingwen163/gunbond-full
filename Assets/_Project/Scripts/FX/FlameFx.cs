using UnityEngine;

public static class FlameFx
{
    public static ParticleSystem CreateJet(Transform parent)
    {
        var go = new GameObject("FlameJet");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.forward * 0.15f;
        go.transform.localRotation = Quaternion.identity;
        go.SetActive(false);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
        main.startColor = new Color(1f, 0.62f, 0.18f, 0.95f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 280;
        main.gravityModifier = -0.15f;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var emission = ps.emission;
        emission.rateOverTime = 90f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 11f;
        shape.radius = 0.06f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.45f), 0f),
                new GradientColorKey(new Color(1f, 0.4f, 0.08f), 0.45f),
                new GradientColorKey(new Color(0.25f, 0.05f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.75f, 0.35f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = g;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1.5f));

        ConfigureJet(ps, 8f);
        Tint(ps, new Color(1f, 0.45f, 0.1f, 0.85f));

        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.48f, 0.12f);
        light.range = 7f;
        light.intensity = 2.4f;
        light.enabled = false;
        return ps;
    }

    public static void ConfigureJet(ParticleSystem ps, float range)
    {
        if (ps == null)
            return;

        bool wasPlaying = ps.isPlaying;
        if (wasPlaying)
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(range * 1.1f, range * 1.6f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Max(0.12f, range / 22f), Mathf.Max(0.2f, range / 14f));

        // 【P2-C5】喷火也按总强度缩放（放在这里：上面刚重设过 speed / lifetime）
        FxScale.Apply(ps);

        if (wasPlaying)
            ps.Play();
    }

    public static ParticleSystem CreateHeadFire(Transform enemy)
    {
        var go = new GameObject("BurnFire");
        go.transform.SetParent(enemy, false);

        float y = 1.2f;
        var cap = enemy.GetComponent<CapsuleCollider>();
        if (cap != null)
            y = cap.center.y + cap.height * 0.55f;
        go.transform.localPosition = Vector3.up * y;
        go.SetActive(false);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 0.40f;
        main.startSpeed = 1.10f;
        // 【P4-11 · 2026-11-01】鼎文「火苗太大太夸张」：0.5 → 0.30。
        //   P2-C5f 当初从 0.35 调大到 0.5 是为了「看得见」；在俯视 15m 的近景里反而夸张。
        main.startSize = 0.18f;   // 【P4-11b】鼎文「几乎没变」：0.30 → 0.18，再配合 rate 降密度
        main.startColor = new Color(1f, 0.5f, 0.12f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 16;
        main.gravityModifier = -0.6f;

        var emission = ps.emission;
        emission.rateOverTime = 9f;    // 【P4-11b】14 → 9

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 0.18f;

        Tint(ps, new Color(1f, 0.35f, 0.08f, 0.9f));
        // 【P2-C5f】故意**不**这里缩：燃烧是玩法状态标记，不是花哨特效，
        //   缩了玩家就看不见了（之前就是被 FxScale 缩到 0.35 才“不明显”）
        go.SetActive(true);
        ps.Play();
        return ps;
    }

    public static void Tint(ParticleSystem ps, Color tint)
    {
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        if (rend == null)
            return;

        string[] shaders =
        {
            "Particles/Additive",
            "Legacy Shaders/Particles/Additive",
            "Mobile/Particles/Additive",
            "Unlit/Color",
            "Sprites/Default"
        };

        Shader shader = null;
        for (int i = 0; i < shaders.Length; i++)
        {
            shader = Shader.Find(shaders[i]);
            if (shader != null)
                break;
        }

        if (shader == null)
            return;

        var mat = new Material(shader);
        if (mat.HasProperty("_TintColor"))
            mat.SetColor("_TintColor", tint);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", tint);
        rend.sharedMaterial = mat;
        rend.renderMode = ParticleSystemRenderMode.Billboard;
    }

    public static void PlayExplosion(Vector3 point)
    {
        // 【P2-B · M4】原来靠 Object.FindObjectOfType<GrenadeLauncher>() 借它的爆炸特效，
        // 旧武器类已删 → 改成从武器数据表里取第一个配了爆炸特效的定义。
        ParticleSystem fx = null;
        AudioClip snd = null;
        float life = 0f;

        WeaponDatabase db = GunManager.instance != null ? GunManager.instance.Database : null;
        if (db != null)
        {
            for (int i = 0; i < db.weapons.Count; i++)
            {
                WeaponDefinition d = db.weapons[i];
                if (d == null || d.explosionFx == null)
                    continue;
                fx = d.explosionFx;
                snd = d.explosionSound;
                life = d.explosionFxLifetime;
                break;
            }
        }

        // 【S4-1】特效库优先：自制爆炸 -> 武器表里的 explosionFx -> 程序化 Burst
        Vector3 fxPos = point + Vector3.up * 0.45f;
        if (FxLibrary.PlayExplosion(fxPos, fx, life))
        {
            if (snd != null)
                AudioManager.PlayOneShotAt(snd, fxPos, 1f);
            return;
        }
        Burst(point);
    }

    static void Burst(Vector3 point)
    {
        var go = new GameObject("FlameBurst");
        go.transform.position = point + Vector3.up * 0.4f;
        go.SetActive(false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.4f;
        main.startLifetime = 0.5f;
        main.startSpeed = 6f;
        main.startSize = 0.6f;
        main.startColor = new Color(1f, 0.45f, 0.1f, 1f);
        main.maxParticles = 40;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.4f;
        Tint(ps, new Color(1f, 0.4f, 0.08f, 0.9f));
        go.SetActive(true);
        ps.Play();
        Object.Destroy(go, 1.2f);
    }
}
