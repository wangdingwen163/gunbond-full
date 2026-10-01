using UnityEngine;

public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager instance;

    void Awake()
    {
        if (instance == null)
            instance = this;
        else
            Destroy(gameObject);
    }

    [Header("First Select UI")]
    public GameObject chooseGunPanel;

    [Header("Second Select UI")]
    public GameObject secondSelectPanel;

    public GameObject btn_LS;
    public GameObject btn_LA;
    public GameObject btn_AS;
    public GameObject btn_SL;
    public GameObject btn_AL;
    public GameObject btn_SA;

    public int selectedGun = -1;

    private bool secondSelectDone = false;

    public int material = 25;

    void Start()
    {
        if (chooseGunPanel != null)
            chooseGunPanel.SetActive(false);
        if (secondSelectPanel != null)
            secondSelectPanel.SetActive(false);

        GunSelectUI.EnsureExists();
        if (!CoverUI.isOpen && !CoverUI.IsShowing)
            GunSelectUI.instance?.ShowFirst();
    }

    void Update()
    {
        if (BuffRuntime.uiOpen || PauseMenu.isOpen || GunSelectUI.IsShowing)
            return;

        if (!secondSelectDone && material >= 50)
        {
            secondSelectDone = true;
            ShowSecondSelect();
        }
    }

    public void ChooseGun(int id)
    {
        selectedGun = id;
        switch (id)
        {
            case 0:
                GunManager.instance?.Equip<GrenadeLauncher>();
                break;
            case 1:
                GunManager.instance?.Equip<SniperRifle>();
                break;
            case 2:
                GunManager.instance?.Equip<AssaultRifle>();
                break;
            case 3:
                GunManager.instance?.EquipNamed("WeaponFlamethrower");
                break;
        }

        if (chooseGunPanel != null)
            chooseGunPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    void ShowSecondSelect()
    {
        MaterialWallet.mat = material - 35;
        Time.timeScale = 0f;
        if (secondSelectPanel != null)
            secondSelectPanel.SetActive(false);
        GunSelectUI.EnsureExists();
        GunSelectUI.instance?.ShowFusion();
    }

    public void SecondSelect(string upgradeID)
    {
        GunManager.instance?.EquipCombo(upgradeID);
        if (secondSelectPanel != null)
            secondSelectPanel.SetActive(false);
        Time.timeScale = 1f;
    }
}
