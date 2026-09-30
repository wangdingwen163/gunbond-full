using UnityEngine;
using UnityEngine.Rendering;

public class GunMuzzle : MonoBehaviour
{
    LineRenderer builtIn;

    void Awake()
    {
        builtIn = GetComponent<LineRenderer>();
        SuppressBuiltIn();
    }

    void OnEnable()
    {
        if (builtIn == null)
            builtIn = GetComponent<LineRenderer>();
        SuppressBuiltIn();
    }

    void LateUpdate()
    {
        SuppressBuiltIn();
    }

    void SuppressBuiltIn()
    {
        LineRenderer[] lines = GetComponentsInChildren<LineRenderer>(true);
        for (int i = 0; i < lines.Length; i++)
        {
            LineRenderer lr = lines[i];
            if (lr == null || lr.gameObject.name == "ShotTracer")
                continue;
            lr.enabled = false;
            if (lr.positionCount != 0)
                lr.positionCount = 0;
        }
    }


    public void HideNow()
    {
        SuppressBuiltIn();
    }

    public static void FlashOn(Component host, Vector3 from, Vector3 to, float duration = 0.08f)
    {
        Ensure(host);
        SpawnTracer(host, from, to, duration);
    }

    static void SpawnTracer(Component host, Vector3 from, Vector3 to, float duration)
    {
        var go = new GameObject("ShotTracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startWidth = 0.045f;
        lr.endWidth = 0.045f;
        lr.numCapVertices = 2;
        lr.startColor = new Color(1f, 0.92f, 0.25f, 1f);
        lr.endColor = new Color(1f, 0.75f, 0.1f, 1f);

        LineRenderer src = host != null ? host.GetComponent<LineRenderer>() : null;
        if (src != null && src.sharedMaterial != null)
            lr.sharedMaterial = src.sharedMaterial;
        else
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null)
                sh = Shader.Find("Unlit/Color");
            if (sh != null)
            {
                var mat = new Material(sh);
                mat.color = new Color(1f, 0.9f, 0.2f, 1f);
                lr.material = mat;
            }
        }

        var life = go.AddComponent<TracerLife>();
        life.seconds = Mathf.Max(0.05f, duration);
    }

    public static GunMuzzle Ensure(Component host)
    {
        if (host == null)
            return null;
        return Ensure(host.gameObject);
    }

    public static GunMuzzle Ensure(GameObject host)
    {
        if (host == null)
            return null;
        GunMuzzle fx = host.GetComponent<GunMuzzle>();
        if (fx == null)
            fx = host.AddComponent<GunMuzzle>();
        return fx;
    }
}


// 用真实时间回收弹道线：Time.timeScale = 0（面板弹出）时 Destroy(go, t) 永不触发，
// 会导致 ShotTracer 无限堆积。
public class TracerLife : MonoBehaviour
{
    public float seconds = 0.08f;
    float t;

    void Update()
    {
        t += Time.unscaledDeltaTime;
        if (t >= seconds)
            Destroy(gameObject);
    }
}
