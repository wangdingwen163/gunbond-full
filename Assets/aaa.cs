using UnityEngine;

public class CrosshairFollow : MonoBehaviour
{
    public Camera cam;                 // 主相机
    public LayerMask groundMask;       // 射线检测的地面 Layer

    void Update()
    {
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, 100f, groundMask))
        {
            // 让准心到落点
            transform.position = hit.point + Vector3.up * 0.01f;

            // 让准心永远面对相机（解决 Quad 旋转导致中心不对齐）
            transform.LookAt(cam.transform);
        }
    }
}
