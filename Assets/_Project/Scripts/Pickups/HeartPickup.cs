using UnityEngine;

public static class HeartPickup
{
    static Material heartMat;

    public static void Spawn(Vector3 position)
    {
        var go = new GameObject("HeartDrop");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * 0.72f;
        go.transform.rotation = Quaternion.Euler(-15f, 0f, 0f);

        var filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = HeartMesh.Get();

        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = GetMaterial();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        var col = go.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.center = Vector3.zero;
        col.radius = 0.55f;

        var rb = go.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;

        var drop = go.AddComponent<DropItem>();
        drop.healAmount = 5;
        go.AddComponent<HeartSpin>();
    }

    static Material GetMaterial()
    {
        if (heartMat != null)
            return heartMat;

        heartMat = Resources.Load<Material>("HeartDropMat");
        if (heartMat != null)
            return heartMat;

        Color red = new Color(0.92f, 0.08f, 0.16f, 1f);
        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Hidden/InternalErrorShader");

        heartMat = new Material(shader);
        heartMat.name = "HeartDropMatRuntime";
        if (heartMat.HasProperty("_Color"))
            heartMat.SetColor("_Color", red);
        if (heartMat.HasProperty("_BaseColor"))
            heartMat.SetColor("_BaseColor", red);
        return heartMat;
    }
}

public class HeartSpin : MonoBehaviour
{
    void Update()
    {
        transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
    }
}
