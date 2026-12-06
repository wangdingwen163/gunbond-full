using UnityEngine;

/// <summary>
/// 【S4-1】特效库：**自制特效优先，找不到才回退** 旧素材。
///
/// 背景：原来爆炸特效走 `WeaponDefinition.explosionFx`（来自 `_Imported/VFX/ExplosionEffect`，
/// 授权未知 —— `ASSETS_CREDITS` 里的 R6）。这里改成：
///   ① 先试自制 `Resources/GUNBOND/FX/FX_Explosion`
///   ② 没有再回退 `def.explosionFx`（保持零回归）
///   ③ 都没有再回退 `FlameFx` 的程序化兜底
/// 与音效的 `SoundLibrary` 同一套原则：**换素材只改资源，不改调用点**。
/// </summary>
public static class FxLibrary
{
    static GameObject explosion;
    static GameObject killDebris;
    static bool triedExplosion, triedDebris;

    public static GameObject Explosion
    {
        get
        {
            if (!triedExplosion) { triedExplosion = true; explosion = Resources.Load<GameObject>("GUNBOND/FX/FX_Explosion"); }
            return explosion;
        }
    }

    public static GameObject KillDebris
    {
        get
        {
            if (!triedDebris) { triedDebris = true; killDebris = Resources.Load<GameObject>("GUNBOND/FX/FX_KillDebris"); }
            return killDebris;
        }
    }

    /// <summary>爆炸：自制优先 → def.explosionFx → 交给调用点自己兜底。返回 true = 已经放了</summary>
    public static bool PlayExplosion(Vector3 pos, ParticleSystem fallbackFx, float fallbackLife)
    {
        GameObject prefab = Explosion;
        if (prefab != null)
        {
            GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
            KillRing(go);
            FxScale.ApplyExplosion(go);
            PlayAll(go);
            Object.Destroy(go, 1.8f);
            return true;
        }

        if (fallbackFx != null)
        {
            ParticleSystem exp = Object.Instantiate(fallbackFx, pos, Quaternion.identity);
            KillRing(exp.gameObject);
            FxScale.ApplyExplosion(exp.gameObject);
            exp.Play();
            float life = fallbackLife;
            if (life <= 0f) life = exp.main.duration + exp.main.startLifetime.constantMax;
            Object.Destroy(exp.gameObject, life);
            return true;
        }
        return false;
    }

    /// <summary>击杀碎片（骷髅 = 骨屑）：自建优先。返回 true = 已经放了</summary>
    public static bool PlayKillDebris(Vector3 pos)
    {
        GameObject prefab = KillDebris;
        if (prefab == null) return false;
        GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
        FxScale.ApplyExplosion(go);
        PlayAll(go);
        Object.Destroy(go, 1.4f);
        return true;
    }

    /// <summary>
    /// 【2026-11-18 鼎文拍板】爆炸冲击波环（ShockRing）永久关闭。
    /// 俯视镜头下水平环看起来像「飘在空中的圈」，拍照无法接受；prefab 里已 m_IsActive=0，
    /// 这里再做一道运行时保险：即使以后重新生成 prefab 也不会漏回来。
    /// </summary>
    static void KillRing(GameObject go)
    {
        if (go == null) return;
        Transform[] all = go.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            if (all[i].name == "ShockRing" && all[i].gameObject.activeSelf)
                all[i].gameObject.SetActive(false);
        }
    }

    /// <summary>prefab 里的粒子系统通常 playOnAwake=false，实例化后要主动 Play</summary>
    static void PlayAll(GameObject go)
    {
        ParticleSystem[] ps = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < ps.Length; i++)
        {
            ps[i].Clear(true);
            ps[i].Play(true);
        }
    }
}
