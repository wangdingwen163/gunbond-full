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
        // 【D5】原来只设 healAmount，vacuumSpeed/attractDistance 吃类默认值（8/4），
        //   比材料的 9/4.5 慢一档 -> 红心更容易被“拎着走”。这里与材料对齐。
        drop.attractDistance = 4.5f;
        drop.vacuumSpeed = 9f;
        drop.heightFloat = 0.3f;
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
