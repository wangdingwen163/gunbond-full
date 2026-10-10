using UnityEngine;

/// <summary>【P2.5-43】点光强度包络：0 → 峰值 → 0（sin 半波）。</summary>
public class LightRampFx : MonoBehaviour
{
    Light lt;
    float dur = 1.1f;
    float peak = 2.2f;
    float t;

    public void Setup(float duration, float peakIntensity)
    {
        dur = Mathf.Max(0.05f, duration);
        peak = peakIntensity;
        lt = GetComponent<Light>();
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / dur);
        if (lt != null) lt.intensity = Mathf.Sin(k * Mathf.PI) * peak;
    }
}
