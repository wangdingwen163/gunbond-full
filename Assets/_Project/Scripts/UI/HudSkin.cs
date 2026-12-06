using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【P4-13 · A1】战斗内 HUD 皮肤（运行期套用，不改场景文件）。
///
/// 背景：玩家血量在场景里**只是一个 Text（playh）**，没有血条。本脚本新建一条：
///   几何：长 200 / 厚 12 / 左端 111（与下方「黑框+三数字+材料」整行 53~369 居中）/ 底 104（距数字 12px）
///   配色：血红乙 (240,32,28)；上半段微亮 + 上沿 1px 高光棱
///   扫光：金色 (255,225,140) α0.30，旋转 45°，从左往右；满血 2.4s / 常态 2.0s / 低血 1.2s
///   低血：< 30% 转暗红 (190,40,38)
///   受伤：整槽白闪 α0.22，1.8/s 衰减
///   超血：超过 maxHealth 的部分用暖金段画在右侧
///   图标：30×30 空黑框 → 暗红圆角底 + ♥
///   文字：回复 / 护甲为 0 时隐藏
/// </summary>
public class HudSkin : MonoBehaviour
{
    // ---- 定稿几何 ----
    const float BarW = 200f;
    const float BarH = 12f;
    const float BarX = 111f;
    const float BarY = 104f;
    const float Pad = 2f;          // 填充内缩 → 实心厚 8

    static readonly Color RedBright = new Color(0.941f, 0.125f, 0.110f, 1f);   // (240,32,28)
    static readonly Color RedLow = new Color(0.745f, 0.157f, 0.149f, 1f);      // (190,40,38)
    static readonly Color SlotCol = new Color(0.06f, 0.03f, 0.03f, 0.72f);
    static readonly Color OverCol = new Color(0.980f, 0.780f, 0.360f, 0.95f);
    static readonly Color GoldSweep = new Color(1f, 0.882f, 0.549f, 0.30f);    // (255,225,140)

    Image hpFill, hpOver, hpGloss, hpFlashImg;
    RectTransform hpClip, hpSweep, hpFlash;
    Text hpRegenText, hpArmorText;
    PlayerHealth hpSrc;
    float sweepT, flashA = 0f;
    int lastHp = -9999;
    float innerW;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("HudSkin");
        DontDestroyOnLoad(go);
        go.AddComponent<HudSkin>();
    }

    void Start() { StartCoroutine(ApplyLater()); }

    IEnumerator ApplyLater()
    {
        yield return new WaitForSecondsRealtime(1.5f);
        Apply();
    }

    void Apply()
    {
        try
        {
            int txtN = 0;
            var texts = Object.FindObjectsOfType<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                string n = t.gameObject.name.ToLowerInvariant();
                if (n.Contains("material"))
                {
                    t.fontSize = 18;
                    t.color = new Color(0.525f, 0.851f, 0.643f, 1f);
                    txtN++;
                }
                else if (n.Contains("ammo"))
                {
                    t.fontSize = 18;
                    t.color = new Color(0.945f, 0.950f, 0.960f, 1f);
                    txtN++;
                }
            }
            Dbg.Log("[HUDSKIN] 文字套皮 " + txtN + " 个");

            BuildHpBar();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[HUDSKIN] 套皮失败（不影响战斗）: " + e.Message);
        }
    }

    void BuildHpBar()
    {
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) { Debug.LogWarning("[HPBAR] 没找到 Canvas"); return; }
        var hudGo = GameObject.Find("healthUI");

        float fillH = BarH - Pad * 2f;
        innerW = BarW - Pad * 2f;

        var rootRt = NewRect("HpHud", canvas.transform, new Vector2(BarX, BarY), new Vector2(BarW, BarH));
        rootRt.SetAsLastSibling();
        NewImg(rootRt, SlotCol, 5f);

        // 裁剪容器：扫光与渐变都裁在填充区内
        var clipRt = NewRect("FillClip", rootRt, new Vector2(Pad, Pad), new Vector2(innerW, fillH));
        hpClip = clipRt;
        clipRt.gameObject.AddComponent<RectMask2D>().padding = Vector4.zero;

        hpFill = NewImg(NewRect("Fill", clipRt, Vector2.zero, new Vector2(innerW, fillH)), RedBright, 4f);

        hpGloss = NewImg(NewRect("Gloss", clipRt, new Vector2(0f, fillH * 0.5f), new Vector2(innerW, fillH * 0.5f)),
            new Color(1f, 0.43f, 0.39f, 0.18f), 4f);

        var hairRt = NewRect("TopHair", clipRt, new Vector2(0f, fillH - 1f), new Vector2(innerW, 1f));
        var hairImg = hairRt.gameObject.AddComponent<Image>();
        hairImg.sprite = UITheme.Rounded(8, 8, 0f);
        hairImg.type = Image.Type.Sliced;
        hairImg.color = new Color(1f, 0.59f, 0.55f, 0.55f);
        hairImg.raycastTarget = false;

        var swRt = NewRect("Sweep", clipRt, new Vector2(-40f, -fillH * 0.8f), new Vector2(22f, fillH * 2.6f));
        swRt.localEulerAngles = new Vector3(0f, 0f, 45f);
        hpSweep = swRt;
        var swImg = swRt.gameObject.AddComponent<Image>();
        swImg.sprite = UITheme.Rounded(16, 16, 6f);
        swImg.type = Image.Type.Sliced;
        swImg.color = GoldSweep;
        swImg.raycastTarget = false;

        hpOver = NewImg(NewRect("Over", rootRt, new Vector2(Pad, Pad), new Vector2(0f, fillH)), OverCol, 4f);
        hpOver.gameObject.SetActive(false);

        hpFlash = NewRect("Flash", rootRt, Vector2.zero, new Vector2(BarW, BarH));
        hpFlashImg = NewImg(hpFlash, new Color(1f, 1f, 1f, 0f), 5f);

        if (hudGo != null)
        {
            var iconTr = hudGo.transform.Find("Image");
            if (iconTr != null)
            {
                var iconImg = iconTr.GetComponent<Image>();
                if (iconImg != null)
                {
                    iconImg.sprite = UITheme.Rounded(32, 32, 6f);
                    iconImg.type = Image.Type.Sliced;
                    iconImg.color = new Color(0.30f, 0.06f, 0.06f, 0.86f);
                }
                if (iconTr.Find("Heart") == null)
                {
                    var hgo = new GameObject("Heart", typeof(RectTransform));
                    var hrt = hgo.GetComponent<RectTransform>();
                    hrt.SetParent(iconTr, false);
                    hrt.anchorMin = Vector2.zero;
                    hrt.anchorMax = Vector2.one;
                    hrt.offsetMin = Vector2.zero;
                    hrt.offsetMax = Vector2.zero;
                    var ht = hgo.AddComponent<Text>();
                    ht.font = CjkFont.Get();
                    ht.text = "♥";
                    ht.fontSize = 15;
                    ht.color = new Color(1f, 0.42f, 0.36f, 1f);
                    ht.alignment = TextAnchor.MiddleCenter;
                    ht.raycastTarget = false;
                }
            }
            var regenTr = hudGo.transform.Find("huixue");
            if (regenTr != null) hpRegenText = regenTr.GetComponent<Text>();
            var armorTr = hudGo.transform.Find("hujia");
            if (armorTr != null) hpArmorText = armorTr.GetComponent<Text>();
        }

        hpSrc = Object.FindObjectOfType<PlayerHealth>();
        Dbg.Log("[HPBAR] 定稿A | " + BarW.ToString("0") + "x" + BarH.ToString("0")
            + " @ " + BarX.ToString("0") + "," + BarY.ToString("0")
            + " | 实心厚 " + fillH.ToString("0")
            + " | PlayerHealth=" + (hpSrc != null ? "已绑定" : "未找到"));
    }

    void LateUpdate()
    {
        if (hpFill == null) return;
        if (hpSrc == null)
        {
            hpSrc = Object.FindObjectOfType<PlayerHealth>();
            if (hpSrc == null) return;
        }

        float full = Mathf.Max(1f, hpSrc.fullMax);
        float hp = Mathf.Max(0f, hpSrc.starthealth);
        float pct = Mathf.Clamp01(hp / full);
        float cap = Mathf.Clamp01(hpSrc.maxHealth / full);
        float dt = Time.unscaledDeltaTime;

        float clipW = Mathf.Max(0f, innerW * pct);
        if (hpClip != null) hpClip.sizeDelta = new Vector2(clipW, hpClip.sizeDelta.y);
        hpFill.rectTransform.sizeDelta = new Vector2(clipW, hpFill.rectTransform.sizeDelta.y);
        if (hpGloss != null) hpGloss.rectTransform.sizeDelta = new Vector2(clipW, hpGloss.rectTransform.sizeDelta.y);

        hpFill.color = pct < 0.30f ? RedLow : RedBright;

        float cycle = pct < 0.30f ? 1.2f : (pct >= 0.999f ? 2.4f : 2.0f);
        sweepT += dt / cycle;
        if (sweepT > 1f) sweepT -= 1f;
        if (hpSweep != null)
        {
            hpSweep.anchoredPosition = new Vector2(-40f + (clipW + 80f) * sweepT, hpSweep.anchoredPosition.y);
            bool on = clipW > 6f;
            if (hpSweep.gameObject.activeSelf != on) hpSweep.gameObject.SetActive(on);
        }

        if (hpRegenText != null)
        {
            bool show = hpSrc.regenCurrent > 0;
            if (hpRegenText.gameObject.activeSelf != show) hpRegenText.gameObject.SetActive(show);
        }
        if (hpArmorText != null)
        {
            bool show = hpSrc.armor > 0;
            if (hpArmorText.gameObject.activeSelf != show) hpArmorText.gameObject.SetActive(show);
        }

        int curHp = Mathf.RoundToInt(hp);
        if (lastHp > -9000 && curHp < lastHp) flashA = 0.22f;
        lastHp = curHp;
        if (flashA > 0f)
        {
            flashA = Mathf.Max(0f, flashA - dt * 1.8f);
            if (hpFlashImg != null) hpFlashImg.color = new Color(1f, 1f, 1f, flashA);
            if (hpFlash != null && !hpFlash.gameObject.activeSelf) hpFlash.gameObject.SetActive(true);
        }
        else if (hpFlash != null && hpFlash.gameObject.activeSelf)
        {
            hpFlash.gameObject.SetActive(false);
        }

        if (hpOver != null)
        {
            float overPct = Mathf.Clamp(pct - cap, 0f, 1f);
            bool show = overPct > 0.002f;
            if (hpOver.gameObject.activeSelf != show) hpOver.gameObject.SetActive(show);
            if (show)
            {
                hpOver.rectTransform.anchoredPosition = new Vector2(Pad + innerW * cap, Pad);
                hpOver.rectTransform.sizeDelta = new Vector2(innerW * overPct, hpOver.rectTransform.sizeDelta.y);
            }
        }
    }

    RectTransform NewRect(string name, Transform parent, Vector2 anchored, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
        return rt;
    }

    Image NewImg(RectTransform rt, Color c, float radius)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UITheme.Rounded(32, 32, radius);
        img.type = Image.Type.Sliced;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }
}
