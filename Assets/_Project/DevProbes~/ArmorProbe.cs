// 【2026-11-14 · 4a 自证】GB_ARMORTEST=1：把「骨甲比例 / SR 破甲 / SG 近距 / FT tick」四项改动
//   跑成一张可读的数字表，不需要鼎文手动打。
//   做法：直接从第 3 关开局（那关 big=2，必定有巨像），等巨像刷出来后对它施加**已知数值**的伤害，
//   把「改前血量 → 改后血量 → 实际扣除」打进日志，和公式预期逐条比对。
//   只在 GB_ARMORTEST=1 时挂载，正常游戏零影响。
using System.Collections;
using UnityEngine;

public class ArmorProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_ARMORTEST") != "1") return;
        var go = new GameObject("ArmorProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<ArmorProbe>();
    }

    static void L(string s) { Debug.Log("[ARMOR] " + s); }

    IEnumerator Start()
    {
        // 1) 先按代码重建波表 + 从第 3 关开局（该关 big=2）
        System.Environment.SetEnvironmentVariable("GB_STARTLAYER", "3");
        yield return new WaitForSecondsRealtime(2.0f);

        CoverUI.EnsureExists();
        if (CoverUI.instance != null) CoverUI.instance.StartGameSkipTutorial();
        yield return new WaitForSecondsRealtime(1.0f);

        var gs = Object.FindObjectOfType<GunSelectUI>(true);
        if (gs != null) gs.Hide();
        if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
        else L("警告：UpgradeManager.instance 为空，武器可能未初始化");

        // 2) 等巨像出场（最多 25s）
        EnemyHealth golem = null, golem2 = null;
        float t0 = Time.unscaledTime;
        float nextLog = 0f;
        while (Time.unscaledTime - t0 < 75f)
        {
            var all = Object.FindObjectsOfType<EnemyHealth>();
            int alive = 0, eleph = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].isdead) continue;
                alive++;
                if (all[i].kind != EnemyKind.Elephant) continue;
                eleph++;
                if (golem == null) golem = all[i];
                else if (all[i] != golem) golem2 = all[i];
            }
            // 存活数会被「同屏上限」卡住 → 清场才能让刷怪队列推进到巨像那几只
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].isdead) continue;
                if (all[i].kind == EnemyKind.Elephant) continue;
                all[i].takedamage(999, all[i].transform.position, 0f, false, true);
            }
            if (Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + 5f;
                L("等待中 t=" + (Time.unscaledTime - t0).ToString("F0") + "s 存活=" + alive + " 其中巨像=" + eleph);
            }
            if (golem != null) break;
            yield return new WaitForSecondsRealtime(0.5f);
        }
        if (golem == null) { L("失败：25s 内没有巨像出场"); Application.Quit(); yield break; }

        L("巨像就位：" + golem.name + " maxHp=" + golem.maxHp + " starth=" + golem.starth
          + " 骨甲=" + golem.BoneArmor + "（预期 -35%）");

        // 3) 骨甲比例：对同一只巨像施加 10 / 5 / 3 / 14，逐条比对
        yield return Hit(golem, 10, false, "骨甲 10");
        yield return Hit(golem, 5, false, "骨甲 5");
        yield return Hit(golem, 3, false, "骨甲 3");
        yield return Hit(golem, 14, false, "骨甲 14");

        // 4) 破甲（SR 的那条通道）：另找一只巨像，用 ignoreBoneArmor=true
        float t1 = Time.unscaledTime;
        while (golem2 == null && Time.unscaledTime - t1 < 6f)
        {
            var all = Object.FindObjectsOfType<EnemyHealth>();
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && !all[i].isdead && all[i].kind == EnemyKind.Elephant && all[i] != golem)
                { golem2 = all[i]; break; }
            yield return new WaitForSecondsRealtime(0.3f);
        }
        if (golem2 != null)
        {
            L("第二只巨像：" + golem2.name + " starth=" + golem2.starth);
            yield return Hit(golem2, 10, true, "破甲 10");
            yield return Hit(golem2, 14, true, "破甲 14");
        }
        else
        {
            L("没有第二只巨像 → 用同一只补测破甲（剩下 " + golem.starth + " 血）");
            yield return Hit(golem, 10, true, "破甲 10");
        }

        // 5) SG 近距 / FT tick / SR 数值：纯字段验（不依赖战斗）
        var db = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        if (db != null)
        {
            db.Rebuild();
            foreach (var id in new[] { "AR", "SG", "SR", "FT", "GL" })
            {
                WeaponDefinition d = db.Find(id);
                if (d == null) { L("武器缺失：" + id); continue; }
                float dps = (d.fireMode == WeaponFireMode.Explosion
                    ? (d.explosionDamage > 0 ? d.explosionDamage : d.damage)
                    : d.damage + (d.explosionDamage > 0 ? d.explosionDamage : 0f)) / Mathf.Max(0.01f, d.fireInterval);
                L("字段 " + id + "：单发=" + d.damage + " 间隔=" + d.fireInterval.ToString("0.###")
                  + " 料=" + d.ammoCost + " DPS≈" + dps.ToString("0.#")
                  + " 破甲=" + d.ignoreBoneArmor
                  + " 近距=" + d.closeBonusRange + "m×" + d.closeBonusMul);
            }

            WeaponDefinition sg = db.Find("SG");
            if (sg != null)
            {
                L("SG 近距倍率：3m → ×" + WeaponRuntime.CloseBonusMul(sg, 3f)
                  + " ｜ 6m → ×" + WeaponRuntime.CloseBonusMul(sg, 6f)
                  + " ｜ 10m → ×" + WeaponRuntime.CloseBonusMul(sg, 10f));
            }
            WeaponDefinition sr = db.Find("SR");
            if (sr != null)
                L("SR 破甲标记=" + sr.ignoreBoneArmor + "（预期 true）");
        }
        else L("失败：Resources.Load 不到 WeaponDatabase");

        yield return new WaitForSecondsRealtime(0.5f);
        L("测试结束");
        if (System.Environment.GetEnvironmentVariable("GUNBOND_NO_QUITGUARD") != "1") Application.Quit();
    }

    /// <summary>施加一次伤害并回报「血量变化 vs 预期」。</summary>
    IEnumerator Hit(EnemyHealth eh, int amount, bool ignoreArmor, string tag)
    {
        if (eh == null || eh.isdead) { L(tag + "：目标已死，跳过"); yield break; }
        int before = eh.starth;
        eh.takedamage(amount, eh.transform.position, 0f, false, true, ignoreArmor);
        yield return null;
        int after = eh.starth;
        int drop = before - after;
        int expect = ignoreArmor ? amount : Mathf.Max(1, Mathf.RoundToInt(amount * (1f - EnemyHealth.BoneArmorReduction)));
        L(tag + "：血量 " + before + " → " + after + " ｜ 实扣 " + drop
          + " ｜ 预期 " + expect + " ｜ " + (drop == expect ? "PASS" : "FAIL"));
    }
}
