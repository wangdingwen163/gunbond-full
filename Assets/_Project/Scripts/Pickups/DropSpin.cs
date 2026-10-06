using UnityEngine;

/// <summary>
/// 【P2.5-16】掉落物表现：自转 + 上下浮动。
/// 挂在掉落物 prefab 的 **Visual 子物体** 上（不是根）。
/// 根物体由 DropItem 负责吸附位移，两者互不打架。
/// </summary>
public class DropSpin : MonoBehaviour
{
    public float spinSpeed = 160f;   // 度/秒
    public float bobHeight = 0.16f;  // 上下浮动幅度（米）
    public float bobSpeed = 1.7f;    // 浮动频率

    Vector3 baseLocal;
    float phase;

    void Start()
    {
        baseLocal = transform.localPosition;
        phase = Random.value * 6.2831853f;
    }

    void Update()
    {
        transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
        Vector3 p = baseLocal;
        p.y += Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight;
        transform.localPosition = p;
    }
}