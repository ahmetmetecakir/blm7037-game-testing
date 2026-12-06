// Konum: Assets/Tests/PlayMode/RastgeleBotTestleri.cs  (OyunTestOrtami.cs ile ayni klasor)
// Asmdef: GameTests.PlayMode
//
// BASELINE BOT: Rastgele yon tuslarina basar, oynarken GENEL kurallari kontrol eder.
// Kurallar oyunun mekanigini bilmez (senaryo testlerinden bilerek farkli):
//   1. hata_logu        : Error / Exception / Assert logu olustu mu
//   2. konum_gecersiz   : oyuncu konumu NaN/Infinity ya da HaritaYaricapi disinda mi
//   3. can_sinir_disi   : oyuncu cani < 0 ya da maksimumun ustunde mi
//   4. sayac_azaldi     : olduruldu sayaci geri gitti mi
//
// Sonuclar: <proje koku>/SonucDosyalari/bot_sonuclari.csv (her kosuda satir eklenir)
// Surum etiketi: <proje koku>/surum.txt icindeki metin (yoksa "baseline"). Her hata branch'inde
// bu dosyaya hatanin adini yaz (ornek: hata01) ki CSV'de hangi surum oldugu gorunsun.
#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using RGame.RoguelikeKit;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameTests.PlayMode
{
    [Category("Bot")]
    [Explicit("Bot kosusu: Test Runner'da bu sinifi secip Run Selected ile calistir")]
    public class RastgeleBotTestleri
    {
        // ---- ayarlar (rapora yaz) ----
        private const float SureSn = 20f;            // her kosunun oyun suresi
        private const int MaksDusman = 6;            // ayni anda canli dusman
        private const float HaritaYaricapi = 300f;   // izole ortamda harita siniri yok, bu bir vekil sinir
        private const float OtoSilahAraligi = 0.5f;  // otomatik silah simulasyonu
        private const float OtoSilahMenzil = 7f;
        private const int OtoSilahHasar = 6;

        private OyunTestOrtami _o;

        [UnitySetUp]
        public IEnumerator Hazirla()
        {
            _o = new OyunTestOrtami();
            yield return _o.Baslat();
        }

        [UnityTearDown]
        public IEnumerator Temizle()
        {
            yield return _o.Temizle();
        }

        [UnityTest]
        public IEnumerator Bot_Rastgele_Oynar_Ihlal_Bulmaz([NUnit.Framework.Range(1, 20)] int seed)
        {
            UnityEngine.Random.InitState(seed);
            var rng = new System.Random(seed);

            var canli = new List<BaseEnemy>();
            var silinecek = new List<BaseEnemy>();

            string ihlalKural = null;
            string ihlalAciklama = "";
            float ihlalZamani = -1f;
            string ilkLog = null;
            bool oyuncuOldu = false;

            int minHp = _o.CanStat.GetValue("HP");
            int oncekiOldurme = _o.Konfig.CurrentGetKill;

            Application.LogCallback dinleyici = (mesaj, iz, tur) =>
            {
                if (ilkLog == null && (tur == LogType.Error || tur == LogType.Exception || tur == LogType.Assert))
                    ilkLog = tur + ": " + mesaj;
            };

            // Hata loglarini testi aninda dusurmesin diye kendimiz yakaliyoruz (kural 1).
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += dinleyici;

            float dt = Time.fixedDeltaTime;
            int toplamAdim = Mathf.RoundToInt(SureSn / dt);
            float sonrakiYon = 0f, sonrakiSpawn = 0f, sonrakiSilah = 0f;
            float gecenSure = 0f;

            try
            {
                for (int adim = 0; adim < toplamAdim; adim++)
                {
                    float t = adim * dt;
                    gecenSure = t;
                    Vector3 oyuncuKonum = _o.Oyuncu.transform.position;

                    // ---- bot eylemi 1: rastgele yon tusu ----
                    if (t >= sonrakiYon)
                    {
                        _o.GirdiGonder(RastgeleYon(rng));
                        sonrakiYon = t + 0.2f + (float)rng.NextDouble() * 0.6f;
                    }

                    // ---- ortam: dusman dogur (spawner yerine) ----
                    if (canli.Count < MaksDusman && t >= sonrakiSpawn)
                    {
                        float aci = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float yaricap = 8f + (float)rng.NextDouble() * 4f;
                        var konum = new Vector2(oyuncuKonum.x + Mathf.Cos(aci) * yaricap,
                                                oyuncuKonum.y + Mathf.Sin(aci) * yaricap);
                        BaseEnemy dusman = _o.DusmanOlustur(konum);
                        dusman.OnDeath += d => silinecek.Add(d);
                        canli.Add(dusman);
                        sonrakiSpawn = t + 0.5f;
                    }

                    // ---- ortam: otomatik silah simulasyonu (izole ortamda oyuncu silahi yok) ----
                    if (t >= sonrakiSilah)
                    {
                        BaseEnemy hedef = null;
                        float enYakin = OtoSilahMenzil;
                        foreach (BaseEnemy d in canli)
                        {
                            if (d == null || d.StatRuntime == null) continue;
                            float uzaklik = Vector2.Distance(d.transform.position, oyuncuKonum);
                            if (uzaklik < enYakin) { enYakin = uzaklik; hedef = d; }
                        }
                        if (hedef != null) hedef.MyHit.Hit(OtoSilahHasar);
                        sonrakiSilah = t + OtoSilahAraligi;
                    }

                    // olen dusmanlari temizle (oyunda StageManager bunu yapar)
                    foreach (BaseEnemy d in silinecek)
                    {
                        canli.Remove(d);
                        if (d != null) UnityEngine.Object.Destroy(d.gameObject);
                    }
                    silinecek.Clear();

                    yield return new WaitForFixedUpdate();

                    // ---- kurallar ----
                    Vector3 p = _o.Oyuncu.transform.position;
                    int hp = _o.CanStat.GetValue("HP");
                    int hpMax = _o.CanStat.GetMaxValue("HP");
                    int kill = _o.Konfig.CurrentGetKill;
                    if (hp < minHp) minHp = hp;

                    string kural = null, aciklama = null;
                    if (ilkLog != null)
                    {
                        kural = "hata_logu"; aciklama = ilkLog;
                    }
                    else if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.x) || float.IsInfinity(p.y)
                             || Mathf.Abs(p.x) > HaritaYaricapi || Mathf.Abs(p.y) > HaritaYaricapi)
                    {
                        kural = "konum_gecersiz"; aciklama = "konum=" + p;
                    }
                    else if (hp < 0 || (hpMax > 0 && hp > hpMax))
                    {
                        kural = "can_sinir_disi"; aciklama = "HP=" + hp + " max=" + hpMax;
                    }
                    else if (kill < oncekiOldurme)
                    {
                        kural = "sayac_azaldi"; aciklama = "onceki=" + oncekiOldurme + " simdi=" + kill;
                    }
                    oncekiOldurme = kill;

                    if (kural != null)
                    {
                        ihlalKural = kural;
                        ihlalAciklama = aciklama;
                        ihlalZamani = t;
                        break;
                    }

                    if (hp <= 0) // oyuncu oldu: normal oyun sonu, ihlal degil
                    {
                        oyuncuOldu = true;
                        break;
                    }
                }
            }
            finally
            {
                Application.logMessageReceived -= dinleyici;
                LogAssert.ignoreFailingMessages = false;
            }

            _o.GirdiGonder(Vector2.zero);

            int oldurme = _o.Konfig.CurrentGetKill;
            SonucYaz(SurumEtiketi(), seed, gecenSure, ihlalKural == null ? "temiz" : "ihlal",
                     ihlalKural ?? "", ihlalZamani, oldurme, oyuncuOldu, minHp, ihlalAciklama);

            Debug.Log("[BOT] seed=" + seed + " sonuc=" + (ihlalKural ?? "temiz") + " oldurme=" + oldurme +
                      " oyuncuOldu=" + oyuncuOldu + " minHP=" + minHp);

            Assert.IsNull(ihlalKural,
                "Bot ihlal buldu: kural=" + ihlalKural + " zaman=" + ihlalZamani.ToString("F2", CultureInfo.InvariantCulture) +
                "s aciklama=" + ihlalAciklama);
        }

        // ------------------------------------------------------------------ yardimcilar

        private static Vector2 RastgeleYon(System.Random rng)
        {
            int secim = rng.Next(0, 9); // 0 = tusa basma
            if (secim == 0) return Vector2.zero;
            float aci = (secim - 1) * Mathf.PI / 4f; // 8 yon
            return new Vector2(Mathf.Cos(aci), Mathf.Sin(aci));
        }

        private static string ProjeKoku()
        {
            return Directory.GetParent(Application.dataPath).FullName;
        }

        private static string SurumEtiketi()
        {
            string yol = Path.Combine(ProjeKoku(), "surum.txt");
            if (!File.Exists(yol)) return "baseline";
            string metin = File.ReadAllText(yol).Trim();
            return metin.Length == 0 ? "baseline" : metin.Replace(',', ';');
        }

        private static void SonucYaz(string surum, int seed, float sure, string sonuc, string kural,
                                     float ihlalZamani, int oldurme, bool oyuncuOldu, int minHp, string aciklama)
        {
            string klasor = Path.Combine(ProjeKoku(), "SonucDosyalari");
            Directory.CreateDirectory(klasor);
            string yol = Path.Combine(klasor, "bot_sonuclari.csv");

            var sb = new StringBuilder();
            if (!File.Exists(yol))
                sb.AppendLine("surum,seed,sure_sn,sonuc,kural,ihlal_zamani_sn,oldurme,oyuncu_oldu,min_hp,aciklama");

            string temiz = (aciklama ?? "").Replace(',', ';').Replace('\n', ' ').Replace('\r', ' ');
            if (temiz.Length > 120) temiz = temiz.Substring(0, 120);

            var inv = CultureInfo.InvariantCulture;
            sb.AppendLine(string.Join(",", new[]
            {
                surum,
                seed.ToString(inv),
                sure.ToString("F2", inv),
                sonuc,
                kural,
                ihlalZamani < 0f ? "" : ihlalZamani.ToString("F2", inv),
                oldurme.ToString(inv),
                oyuncuOldu ? "1" : "0",
                minHp.ToString(inv),
                temiz
            }));

            File.AppendAllText(yol, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
#endif