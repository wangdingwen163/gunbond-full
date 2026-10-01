using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponSniperNade : MonoBehaviour
{
    float time = 0f;
    public float timebetween = 0.15f;
    private AudioSource audioSource;
    private Light muzzleLight;
    private LineRenderer line;
    private ParticleSystem particle;
    private int mask;
    private float eff = 0.2f;

    [Header("Crosshair Settings")]
    public Transform crosshair;
    public float crosshairHeight = 0.1f;

    [Header("Explosion Settings")]
    public GameObject explosionPrefab;
    public float explosionRadius = 3f;
    public int explosionDamage = 30;
    public float explosionYOffset = 0f;
    public float explosionDestroyTime = 0f;

    [Header("Laser Damage")]
    public int laserDamage = 20;     
    public float laserThickness = 0.3f;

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

        if (!CombatUtil.CanFire())
            return;

        if (Input.GetButton("Fire1") && time >= CombatUtil.FireInterval(timebetween) && MaterialWallet.mat > 0)
            Shoot();

        if (time >= CombatUtil.FireInterval(timebetween) * eff)
        {
            if (muzzleLight != null)
                muzzleLight.enabled = false;
            if (line != null)
                line.enabled = false;
        }
    }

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
        time = 0;

        CombatUtil.SpendAmmo(1.2m);

        if (particle != null)
            particle.Play();
        if (muzzleLight != null)
            muzzleLight.enabled = true;
        CombatUtil.PlayGunShot(audioSource);

        Vector3 origin = transform.position;
        Vector3 aim = CombatUtil.MouseAim(origin + transform.forward * 20f);
        Vector3 delta = aim - origin;
        float distance = delta.magnitude;
        if (distance < 0.2f)
            distance = 0.2f;
        Vector3 dir = delta / distance;

        GunMuzzle.FlashOn(this, origin, aim, 0.1f);

        RaycastHit[] hits = Physics.SphereCastAll(
            origin,
            CombatUtil.ScaleRadius(laserThickness),
            dir,
            distance,
            mask
        );
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
            CombatUtil.HurtEnemy(hit.collider, laserDamage, hit.point);

        Vector3 explosionPoint = aim + Vector3.up * 0.4f;

        if (explosionPrefab != null)
        {
            GameObject expObj = Instantiate(explosionPrefab, explosionPoint, Quaternion.identity);
            ParticleSystem expPS = expObj.GetComponent<ParticleSystem>();
            if (expPS == null)
                expPS = expObj.GetComponentInChildren<ParticleSystem>();
            if (expPS != null)
                expPS.Play();

            float destroyTime = explosionDestroyTime;
            if (destroyTime <= 0f && expPS != null)
                destroyTime = expPS.main.duration + expPS.main.startLifetime.constantMax;
            if (destroyTime <= 0f)
                destroyTime = 1f;
            Destroy(expObj, destroyTime);
        }
        else
            FlameFx.PlayExplosion(aim);

        CombatUtil.HurtEnemiesInSphere(aim, explosionRadius, explosionDamage);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;

        Vector3 pos = crosshair != null ? crosshair.position : transform.position;
        pos.y += explosionYOffset;

        Gizmos.DrawWireSphere(pos, explosionRadius);
    }
}
