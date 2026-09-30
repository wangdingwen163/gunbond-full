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
                gunmanager.instance?.Equip<shootboom>();
                break;
            case 1:
                gunmanager.instance?.Equip<myshootPierce>();
                break;
            case 2:
                gunmanager.instance?.Equip<myshoot>();
                break;
            case 3:
                gunmanager.instance?.EquipNamed("gun\u706b\u7130\u55b7\u5c04\u5668");
                break;
        }

        if (chooseGunPanel != null)
            chooseGunPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    void ShowSecondSelect()
    {
        myMaterial.mat = material - 35;
        Time.timeScale = 0f;
        if (secondSelectPanel != null)
            secondSelectPanel.SetActive(false);
        GunSelectUI.EnsureExists();
        GunSelectUI.instance?.ShowFusion();
    }

    public void SecondSelect(string upgradeID)
    {
        gunmanager.instance?.EquipCombo(upgradeID);
        if (secondSelectPanel != null)
            secondSelectPanel.SetActive(false);
        Time.timeScale = 1f;
    }
}
