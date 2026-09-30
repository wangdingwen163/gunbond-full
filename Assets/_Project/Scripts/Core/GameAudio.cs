using UnityEngine;

public static class GameAudio
{
    const string PrefKey = "gunbond_master_volume";

    public static float Volume { get; private set; } = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey, 1f));
        AudioListener.volume = Volume;
    }

    public static void SetVolume(float value)
    {
        Volume = Mathf.Clamp01(value);
        AudioListener.volume = Volume;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat(PrefKey, Volume);
        PlayerPrefs.Save();
    }
}
