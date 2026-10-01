using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponSniperAssault : MonoBehaviour
{
    public int dam = 10;
    float time = 0f;
    public float timebetween = 0.15f;
    private AudioSource audioSource;
    private Light muzzleLight;
    private float eff = 0.2f;
    private LineRenderer line;
    private ParticleSystem particle;
    private int mask;
 

    [Header("Crosshair Settings")]
    public Transform crosshair;          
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
        CombatUtil.SpendAmmo(0.3m);

        if (particle != null)
            particle.Play();
        if (muzzleLight != null)
            muzzleLight.enabled = true;
        CombatUtil.PlayGunShot(audioSource);

        Vector3 origin = transform.position;
        Vector3 aim = CombatUtil.MouseAim(origin + transform.forward * 20f);
        Vector3 dir = (aim - origin);
        float maxDist = dir.magnitude;
        if (maxDist < 0.2f)
            maxDist = 0.2f;
        dir /= maxDist;

        RaycastHit[] hits = CombatUtil.HitscanAll(origin, dir, maxDist, mask);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
            CombatUtil.HurtEnemy(hit.collider, dam, hit.point);

        GunMuzzle.FlashOn(this, origin, aim);
    }
}


