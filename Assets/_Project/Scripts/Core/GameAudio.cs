using UnityEngine;

public static class GameAudio
{
    const string PrefKey = "gunbond_master_volume";

    // 最小可听音量：滑块就算拖到 0 也不真静音。
    // 否则一旦拖到 0 就会被 PlayerPrefs 记住 —— 下次进来永久静音、界面上还没有任何提示
    // （2026-09-30 实测踩到，排查了很久）。
    public const float MinAudible = 0.1f;

    public static float Volume { get; private set; } = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        // 音量统一存在 SaveSystem 的 JSON 里（不再用 PlayerPrefs）
        // 读进来也要夹一遍：老存档里可能存着 0
        Volume = Mathf.Clamp(SaveSystem.Data.masterVolume, MinAudible, 1f);
        AudioListener.volume = Volume;
    }

    public static void SetVolume(float value)
    {
        Volume = Mathf.Clamp(value, MinAudible, 1f);
        AudioListener.volume = Volume;
    }

    public static void Save()
    {
        SaveSystem.Data.masterVolume = Volume;
        SaveSystem.Save();
    }
}
