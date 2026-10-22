using UnityEngine;

/// <summary>
/// 【P2.5-43】登场镜头震动（trauma 模型）。
///
/// 设计约束：`CameraFollow` 在 Update 里直接写 `transform.position`，
/// 所以这里用 **LateUpdate + 先撤销上一帧偏移** 的方式叠加震动 ——
/// 不改动 CameraFollow 一行代码（相机是红线区），且震动结束后位置精确归位。
/// 旋转同理：以"局部 Z 轴滚转"叠加，先撤销再叠加，不需要记录基准姿态。
/// </summary>
[DisallowMultipleComponent]
public class EntranceShake : MonoBehaviour
{
    static EntranceShake inst;

    float trauma;
    float dur = 0.22f;
    float ampPos = 0.09f;
    float ampRot = 0.45f;

    Vector3 appliedPos;
    float appliedRoll;

    /// <summary>供无头验收读数用。</summary>
    public static float PeakRollDeg;
    public static float PeakPosM;

    public static void Shake(float strength, float duration, float posAmp, float rotAmp)
    {
        if (Camera.main == null) return;
        var cam = Camera.main;
        if (inst == null)
        {
            inst = cam.GetComponent<EntranceShake>();
            if (inst == null) inst = cam.gameObject.AddComponent<EntranceShake>();
        }
        if (inst.trauma <= 0f) { PeakRollDeg = 0f; PeakPosM = 0f; }
        inst.trauma = Mathf.Max(inst.trauma, Mathf.Clamp01(strength));
        inst.dur = Mathf.Max(0.02f, duration);
        inst.ampPos = posAmp;
        inst.ampRot = rotAmp;
    }

    void LateUpdate()
    {
        var tr = transform;

        // 撤销上一帧的偏移（无论 CameraFollow 这帧把它挪到哪，先把我们的分量摘掉）
        if (appliedRoll != 0f) tr.rotation = tr.rotation * Quaternion.Euler(0f, 0f, -appliedRoll);
        if (appliedPos != Vector3.zero) tr.position -= appliedPos;
        appliedRoll = 0f;
        appliedPos = Vector3.zero;

        if (trauma <= 0f) return;

        // 【R12 2026-10-23】选增益时画面抖 —— 根因就在这里：
        //   trauma 用 Time.deltaTime 衰减，而噪点用 Time.unscaledTime 采样。
        //   面板一开 timeScale=0 → deltaTime=0 → trauma 永远衰减不完，
        //   但 Perlin 噪声仍在按 unscaledTime 疯狂换点 → 静止画面上相机持续抖。
        //   （只在「刚才有怪刷出来触发过震动 / 震还没走完」时才复现 = 偶尔）
        //   修法：时停期间先撤掉偏移并直接不做震动，恢复后再继续衰减。
        if (Time.timeScale <= 0f)
        {
            // 时停（选增益 / 暂停）：撤掉偏移后彻底收工，别留半截等到恢复时再抖一下
            trauma = 0f;
            return;
        }

        trauma = Mathf.Max(0f, trauma - Time.deltaTime / dur);
        float k = trauma * trauma;                 // trauma² → 收尾更自然
        float tt = Time.unscaledTime * 37f;

        float nx = (Mathf.PerlinNoise(tt, 0.31f) - 0.5f) * 2f;
        float ny = (Mathf.PerlinNoise(0.73f, tt) - 0.5f) * 2f;
        float nr = (Mathf.PerlinNoise(tt, 9.17f) - 0.5f) * 2f;

        appliedPos = new Vector3(nx * ampPos * k, ny * ampPos * k, 0f);
        appliedRoll = nr * ampRot * k;

        tr.position += appliedPos;
        if (ampRot > 0f) tr.rotation = tr.rotation * Quaternion.Euler(0f, 0f, appliedRoll);

        float pr = Mathf.Abs(appliedRoll);
        float pp = appliedPos.magnitude;
        if (pr > PeakRollDeg) PeakRollDeg = pr;
        if (pp > PeakPosM) PeakPosM = pp;
    }
}
