using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 存档数据。字段只加不改（改名=丢档），版本号用于将来迁移。
/// </summary>
[Serializable]
public class SaveData
{
    public int version = SaveSystem.CurrentVersion;

    // ---- 设置 ----
    public float masterVolume = 1f;
    public float musicVolume  = 0.55f;
    public float sfxVolume    = 1f;
    public int   screenWidth = 1920;
    public int   screenHeight = 1080;
    public bool  fullscreen = true;
    public int   language = 0;          // 0=中文 1=English
    // 【S3 · 语言 A+B】玩家是否**亲手**选过语言。0 = 没选过 → 首次启动按系统语言自动判断。
    //   只加不改名：旧档读不到这个字段就是 0，行为 = 「按系统语言」一次（中文系统仍是中文，不受影响）。
    public int   langChosen = 0;

    // ---- 元进度（P4 用，先占位并真实累计）----
    public int bestScore;
    public int totalRuns;
    public int totalKills;
    public int unlockedGunMask;

    // ---- 元进度 v2（P4-5a · 2026-11-01）----
    // 铁律：字段只加不改名（改名=丢档）
    public int echo;              // 残响：局外唯一货币，结算时一次性入账
    public int unlockMask;        // 【P4-5b】解锁树位掩码（第 n 个节点 = 1 << (n-1)）
    public int preferredTier;     // 【P4-5b】玩家选的难度（会被 MaxTier 夹住）
    public int seenTutorial;      // 【A 包】看过教程了（「开始」第一次点开教程，之后直接开局）
    public int newGunMask;        // 【F】解锁后还没被选过的枪：1=GL 2=SR 4=FT
    public int seenEnemyMask;     // 【P4-5c】图鉴：见过的敌人（1<<EnemyKind）
    public int seenMaterialMask;  // 【P4-5c】图鉴：触发过的材料位掩码（按 WeaponDatabase.materials 顺序）
    public int totalWins;         // 通关次数（用于通关率）
    public int bestLevel;         // 最高到达层（1~5）

    // ---- 【M4 · 成就】2026-11-20（只加不改名，旧档读不到就是 0）----
    public int echoTotalLifetime;   // 累计残响（ach: ACH_ECHO_5000）
    public int consecutiveLosses;   // 连续未通关局数（ach: ACH_LOSE_10）
    public int achMask;             // 已解锁成就位掩码（第 n 条 = 1 << n，见 Achievements.Api）

    public int[] runsAtLevel = new int[5];   // 每层到达次数（统计页 5 根横条）
    public int[] gunUseCount = new int[5];   // 每把枪使用局数（武器使用率 Top3）
    public RecentRun[] recentRuns = new RecentRun[0];

    // ---- 按键绑定（v0.2dg）----
    // 只加不改名：旧档没有这两个字段 → 长度为 0 → Bindings 回退默认值
    public int[] bindKeys = new int[0];   // Bindings 顺序的 KeyCode 数值
    public int[] bindPads = new int[0];   // 对应手柄按钮索引，-1 = 无

    [Serializable]
    public class RecentRun
    {
        public int level;
        public int kills;
        public float seconds;
        public bool win;
        public int echo;
    }
}

/// <summary>
/// JSON 存档。放在 <c>Application.persistentDataPath/gunbond_save.json</c>。
/// 懒加载：第一次访问 <see cref="Data"/> 时读盘，读不到/读坏了就用默认值并立刻落盘。
/// 写盘用「临时文件 + 替换」，避免写一半崩了留下坏档。
/// </summary>
public static class SaveSystem
{
    public const int CurrentVersion = 3;   // 【P4-5b】v2 -> v3：解锁树位掩码
    const string FileName = "gunbond_save.json";

    // 【gh27 · 2026-11-28】存档槽后缀：设 GB_SAVE=fresh 就读/写 gunbond_save_fresh.json，
    //   完全不碰玩家原档。用干「新玩家第一眼」验收：双击包里的「纯净体验.bat」即可。
    //   白名单化文件名，避免环境变量被当成路径。
    static readonly string ProfileSuffix = BuildProfileSuffix();

    static string BuildProfileSuffix()
    {
        string p = null;
        try { p = Environment.GetEnvironmentVariable("GB_SAVE"); } catch { }
        if (string.IsNullOrEmpty(p)) return "";
        var sb = new StringBuilder("_");
        for (int i = 0; i < p.Length && sb.Length <= 24; i++)
        {
            char c = p[i];
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_')
                sb.Append(char.ToLowerInvariant(c));
        }
        return sb.Length > 1 ? sb.ToString() : "_fresh";
    }

    static SaveData data;
    static bool   dirty;

    public static string FilePath
    {
        get { return Path.Combine(Application.persistentDataPath, FileName.Replace(".json", ProfileSuffix + ".json")); }
    }

    public static SaveData Data
    {
        get
        {
            if (data == null)
                Load();
            return data;
        }
    }

    public static bool HasSave
    {
        get { return File.Exists(FilePath); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        data = null;
        dirty = false;
    }

    public static void Load()
    {
        data = null;
        if (File.Exists(FilePath))
        {
            try
            {
                string json = File.ReadAllText(FilePath);
                data = JsonUtility.FromJson<SaveData>(json);
                if (data != null)
                    Migrate(data);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveSystem] 读档失败，用默认值重建: " + e.Message);
                data = null;
            }
        }

        if (data == null)
        {
            data = new SaveData();
            dirty = true;
            Debug.Log("[SaveSystem] 新建存档 -> " + FilePath);
        }
        else
        {
            Debug.Log("[SaveSystem] 已读档 v" + data.version + " -> " + FilePath);
        }
    }

    /// <summary>版本迁移：v1 -> v2 只补新字段默认值，不动任何旧字段（不丢档）</summary>
    static void Migrate(SaveData d)
    {
        if (d.version < 1)
        {
            d.version = 1;
            dirty = true;
        }
        if (d.version < 2)
        {
            // v1 没有这些字段；FromJson 会给 null/空，统一补齐
            EnsureMetaDefaults(d);
            d.version = 2;
            dirty = true;
            Debug.Log("[SaveSystem] 迁移 v1 -> v2（补残响/统计字段）");
        }
        if (d.version < 3)
        {
            d.version = 3;       // v3 只多了 unlockMask（默认 0 = 全锁，符合设计）
            dirty = true;
            Debug.Log("[SaveSystem] 迁移 v2 -> v3（解锁树位掩码）");
        }
        EnsureMetaDefaults(d);   // 防止 json 里字段缺失导致 null
        if (d.version > CurrentVersion)
            Debug.LogWarning("[SaveSystem] 存档版本 " + d.version + " 比程序 " + CurrentVersion + " 还新，可能有字段读不到");
    }

    /// <summary>把 v2 新增的数组补成合法长度（json 缺字段时会是 null）</summary>
    public static void EnsureMetaDefaults(SaveData d)
    {
        if (d == null) return;
        if (d.runsAtLevel == null || d.runsAtLevel.Length != 5) d.runsAtLevel = new int[5];
        if (d.gunUseCount == null || d.gunUseCount.Length != 5) d.gunUseCount = new int[5];
        if (d.recentRuns == null) d.recentRuns = new SaveData.RecentRun[0];
        if (d.unlockedGunMask == 0) d.unlockedGunMask = 1 | 2;   // 默认 AR | SG
    }

    public static void Save()
    {
        if (data == null)
            return;
        try
        {
            data.version = CurrentVersion;
            string json = JsonUtility.ToJson(data, true);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, json);

            if (File.Exists(FilePath))
                File.Delete(FilePath);
            File.Move(tmp, FilePath);

            dirty = false;
        }
        catch (Exception e)
        {
            Debug.LogError("[SaveSystem] 写档失败: " + e.Message);
        }
    }

    /// <summary>标记有改动（不立刻写盘，收尾时统一 Save）</summary>
    public static void MarkDirty() { dirty = true; }
    public static bool IsDirty { get { return dirty; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoSaveHook()
    {
        Application.quitting += OnQuit;
    }

    static void OnQuit()
    {
        if (dirty)
            Save();
    }
}
