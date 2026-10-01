using System;
using System.IO;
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

    // ---- 元进度（P4 用，先占位并真实累计）----
    public int bestScore;
    public int totalRuns;
    public int totalKills;
    public int unlockedGunMask;
}

/// <summary>
/// JSON 存档。放在 <c>Application.persistentDataPath/gunbond_save.json</c>。
/// 懒加载：第一次访问 <see cref="Data"/> 时读盘，读不到/读坏了就用默认值并立刻落盘。
/// 写盘用「临时文件 + 替换」，避免写一半崩了留下坏档。
/// </summary>
public static class SaveSystem
{
    public const int CurrentVersion = 1;
    const string FileName = "gunbond_save.json";

    static SaveData data;
    static bool   dirty;

    public static string FilePath
    {
        get { return Path.Combine(Application.persistentDataPath, FileName); }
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

    /// <summary>版本迁移（目前只有 v1）</summary>
    static void Migrate(SaveData d)
    {
        if (d.version < 1)
        {
            d.version = 1;
            dirty = true;
        }
        if (d.version > CurrentVersion)
            Debug.LogWarning("[SaveSystem] 存档版本 " + d.version + " 比程序 " + CurrentVersion + " 还新，可能有字段读不到");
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
