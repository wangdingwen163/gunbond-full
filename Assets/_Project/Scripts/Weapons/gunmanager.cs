using System;
using System.Collections.Generic;
using UnityEngine;

public class gunmanager : MonoBehaviour
{
    public static gunmanager instance;

    public MonoBehaviour[] allWeapons;
    public MonoBehaviour currentWeapon;

    // Unicode escapes keep this file ASCII-safe on Windows.
    const string FlameThrower = "gun\u706b\u7130\u55b7\u5c04\u5668";
    const string FlameMG = "gun\u706b\u7130\u673a\u67aa";
    const string FlameSniper = "gun\u706b\u7130\u72d9\u51fb";
    const string FlameNade = "gun\u55b7\u706b\u69b4\u5f39";
    const string SniperNade = "gun\u72d9\u69b4\u5f39";
    const string AssaultNade = "gun\u7a81\u51fb\u69b4\u5f39";
    const string SniperAssault = "gun\u72d9\u7a81\u51fb";

    readonly List<MonoBehaviour> weapons = new List<MonoBehaviour>();

    void Awake()
    {
        instance = this;
        enabled = true;
        if (allWeapons != null)
        {
            for (int i = 0; i < allWeapons.Length; i++)
            {
                if (allWeapons[i] != null && !weapons.Contains(allWeapons[i]))
                    weapons.Add(allWeapons[i]);
            }
        }
        GunMuzzle.Ensure(Host());
        var legacy = GetComponentInChildren<PlayerShooting>(true);
        if (legacy != null)
            legacy.enabled = false;
    }

    void Start()
    {
        EnsureExtra();
        HideOrphanFlameJets(true);
        DisableAll();
    }

    GameObject Host()
    {
        var shoot = GetComponentInChildren<myshoot>(true);
        if (shoot != null)
            return shoot.gameObject;
        return gameObject;
    }

    void EnsureExtra()
    {
        var host = Host();
        RegisterNamed(host, FlameThrower);
        RegisterNamed(host, FlameMG);
        RegisterNamed(host, FlameSniper);
        RegisterNamed(host, FlameNade);
    }

    void RegisterNamed(GameObject host, string typeName)
    {
        Type t = FindType(typeName);
        if (t == null)
            return;

        var c = host.GetComponent(t) as MonoBehaviour;
        if (c == null)
            c = host.AddComponent(t) as MonoBehaviour;
        if (c == null)
            return;

        c.enabled = false;
        if (!weapons.Contains(c))
            weapons.Add(c);
    }

    public void DisableAll()
    {
        for (int i = 0; i < weapons.Count; i++)
        {
            if (weapons[i] != null)
                weapons[i].enabled = false;
        }
        currentWeapon = null;
        HideOrphanFlameJets(false);

        var host = Host();
        if (host != null)
        {
            GunMuzzle fx = host.GetComponent<GunMuzzle>();
            if (fx != null)
                fx.HideNow();
            else
            {
                var lr = host.GetComponent<LineRenderer>();
                if (lr != null)
                    lr.enabled = false;
            }
        }
    }

    void HideOrphanFlameJets(bool destroy)
    {
        var host = Host();
        if (host == null)
            return;

        Transform t = host.transform;
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            Transform child = t.GetChild(i);
            if (child == null || child.name != "FlameJet")
                continue;

            if (destroy)
                Destroy(child.gameObject);
            else
                child.gameObject.SetActive(false);
        }
    }

    public void EquipWeapon(MonoBehaviour weapon)
    {
        if (weapon == null)
            return;
        DisableAll();
        currentWeapon = weapon;
        currentWeapon.enabled = true;
    }

    public void Equip<T>() where T : MonoBehaviour
    {
        EnsureExtra();
        T w = Host().GetComponent<T>();
        if (w == null)
            w = GetComponentInChildren<T>(true);
        EquipWeapon(w);
    }

    public void EquipNamed(string typeName)
    {
        EnsureExtra();
        Type t = FindType(typeName);
        if (t == null)
            return;

        var w = Host().GetComponent(t) as MonoBehaviour;
        if (w == null)
            w = GetComponentInChildren(t, true) as MonoBehaviour;
        EquipWeapon(w);
    }

    public void EquipCombo(string id)
    {
        switch (id)
        {
            case "LS":
            case "SL":
                EquipNamed(SniperNade);
                break;
            case "LA":
            case "AL":
                EquipNamed(AssaultNade);
                break;
            case "AS":
            case "SA":
                EquipNamed(SniperAssault);
                break;
            case "AF":
            case "FA":
                EquipNamed(FlameMG);
                break;
            case "SF":
            case "FS":
                EquipNamed(FlameSniper);
                break;
            case "LF":
            case "FL":
                EquipNamed(FlameNade);
                break;
        }
    }

    static Type FindType(string name)
    {
        Type t = Type.GetType(name + ", Assembly-CSharp");
        if (t != null)
            return t;

        var asms = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < asms.Length; i++)
        {
            t = asms[i].GetType(name);
            if (t != null)
                return t;
        }
        return null;
    }
}
