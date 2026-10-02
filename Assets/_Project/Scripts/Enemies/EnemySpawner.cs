using UnityEngine;

/// <summary>
/// 鏁屼汉鍑虹敓鍣細姣?spawnInterval 绉掑湪 point 澶勭敓鎴愪竴娆?enemy 棰勫埗浣撱€?
///
/// 鍚屼竴 GameObject 涓婂彲鎸傚浠姐€佸悇鑷嫭绔嬭鏃讹紙褰撳墠 enemymanager 涓婃寕 3 浠斤細
/// 鍏?Zombunny 2s / 鐔?ZomBear 5s / 璞?Hellephant 10s锛夈€?
/// 瀹為檯闂撮殧浼氳鍔ㄦ€佸钩琛＄郴缁熺殑 spawnMul 缂╂斁锛屼笅闄?0.2s銆?
///
/// 鍚堝苟鑷?P1 鍓嶇殑 man.cs / man1.cs / man2.cs锛堜笁浠介櫎绫诲悕鍜岄粯璁ら棿闅斿瀹屽叏鐩稿悓锛夈€?
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [Tooltip("瑕佺敓鎴愮殑鏁屼汉棰勫埗浣?)]
    public GameObject enemy;

    [Tooltip("鍑虹敓浣嶇疆鐨勫弬鑰冪墿浣?)]
    public GameObject point;

    [Tooltip("鍩虹鍑虹敓闂撮殧锛堢锛夛紱瀹為檯闂撮殧 = 鏈€?/ spawnMul")]
    public float spawnInterval = 2f;

    private float elapsed = 0f;
    private EnemyKind kind;

    private void Start()
    {
        kind = BuffRuntime.DetectKind(enemy);
        Spawn();
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float interval = spawnInterval / Mathf.Max(0.2f, BuffRuntime.Get(kind).spawnMul);
        if (elapsed >= interval)
            Spawn();
    }

    private void Spawn()
    {
        elapsed = 0f;
        var go = Instantiate(enemy, point.transform.position, point.transform.rotation);
        // R4锛氭妸鏁欑▼绱犳潗澶栬鎹㈡垚鑷埗鐨勬ⅵ榄囪眴瀛愶紙鍙崲瑙嗚锛屼笉鍔ㄤ换浣曠帺娉曠粍浠讹級
        // 【已暂时停用】ArtSwap.ApplyEnemy(go);   // 程序化外观观感不达标，改用合法专业资产包后再开
    }
}
