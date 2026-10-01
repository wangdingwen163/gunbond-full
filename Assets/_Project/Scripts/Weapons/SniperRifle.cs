using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SniperRifle : MonoBehaviour
{
    public int dam = 10;
    float time = 0f;
    public float timebetween = 0.15f;

    private AudioSource audioSource;
    private Light muzzleLight;
    private LineRenderer line;
    private ParticleSystem particle;
    private int mask;

    [Header("Light Settings")]
    public float lightDuration = 0.1f;
    private float lightTimer = 0f;

    [Header("Crosshair Settings")]
    public Transform crosshair;         // ⭐ 保留准心
    public float crosshairHeight = 0.1f;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        muzzleLight = GetComponent<Light>();
        line = GetComponent<LineRenderer>();
        particle = GetComponent<ParticleSystem>();

        mask = LayerMask.GetMask("shootable");

        if (line != null)
            line.enabled = false;
        if (muzzleLight != null)
            muzzleLight.enabled = false;
    }

    void OnDisable()
    {
        if (line != null)
            line.enabled = false;
        if (muzzleLight != null)
            muzzleLight.enabled = false;
    }

    void Update()
    {
        time += Time.deltaTime;

        if (muzzleLight != null && muzzleLight.enabled)
        {
            lightTimer += Time.deltaTime;
            if (lightTimer >= lightDuration)
                muzzleLight.enabled = false;
        }

        if (line != null && line.enabled)
        {
            if (time >= CombatUtil.FireInterval(timebetween) * 0.2f)
                line.enabled = false;
        }

        if (!CombatUtil.CanFire())
            return;

        if (Input.GetButton("Fire1") && time >= CombatUtil.FireInterval(timebetween) && MaterialWallet.mat > 0)
            Shoot();
    }

    // ---------------------------------------
    // ⭐ 准心：依然跟随鼠标
    // ---------------------------------------
    void UpdateCrosshair()
    {
        if (crosshair == null)
            return;

        Ray camRay = Camera.main.ScreenPointToRay(Input.mousePosition);
        Plane ground = new Plane(Vector3.up, Vector3.zero);
        float distance;

        if (ground.Raycast(camRay, out distance))
        {
            Vector3 hitPoint = camRay.GetPoint(distance);
            hitPoint.y = crosshairHeight;
            crosshair.position = hitPoint;
        }
    }

    void Shoot()
    {
        CombatUtil.SpendAmmo(0.4m);
        time = 0;

        if (particle != null)
            particle.Play();
        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            lightTimer = 0f;
        }
        CombatUtil.PlayGunShot(audioSource);

        Vector3 origin = transform.position;
        Vector3 dir = transform.forward;
        float maxDist = 100f;

        RaycastHit[] hits = CombatUtil.HitscanAll(origin, dir, maxDist, mask);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
            CombatUtil.HurtEnemy(hit.collider, dam, hit.point);

        GunMuzzle.FlashOn(this, origin, origin + dir * maxDist);
    }
}
