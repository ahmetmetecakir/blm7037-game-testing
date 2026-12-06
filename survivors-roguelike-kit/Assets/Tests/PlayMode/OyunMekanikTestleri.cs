// Konum: Assets/Tests/PlayMode/OyunMekanikTestleri.cs
// Asmdef: GameTests.PlayMode  (OyunTestOrtami.cs ile ayni klasore koy)
//
// Bu testler HATASIZ oyuna gore yazildi. Hata eklemeye baslayinca degistirilmez (donduruldu).
#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using RGame.CommonStat;
using RGame.RoguelikeKit;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameTests.PlayMode
{
    [Category("Islevsel")]
    public class OyunMekanikTestleri
    {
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

        // ================================================================ HAREKET

        private IEnumerator YonTesti(Vector2 yon)
        {
            Vector3 baslangic = _o.Oyuncu.transform.position;
            Vector3 y3 = new Vector3(yon.x, yon.y, 0f);

            _o.GirdiGonder(yon);
            yield return OyunTestOrtami.BekleKosul(
                () => Vector3.Dot(_o.Oyuncu.transform.position - baslangic, y3) > 0.5f, 3f);
            _o.GirdiGonder(Vector2.zero);

            Vector3 fark = _o.Oyuncu.transform.position - baslangic;
            Assert.Greater(Vector3.Dot(fark, y3), 0.5f, "Oyuncu istenen yonde yeterince ilerlemedi");
            Vector3 yanal = fark - y3 * Vector3.Dot(fark, y3);
            Assert.Less(yanal.magnitude, 0.2f, "Oyuncu yan yone kaydi");
        }

        [UnityTest]
        public IEnumerator Oyuncu_Saga_Basinca_Saga_Gider()
        {
            yield return YonTesti(Vector2.right);
        }

        [UnityTest]
        public IEnumerator Oyuncu_Sola_Basinca_Sola_Gider()
        {
            yield return YonTesti(Vector2.left);
        }

        [UnityTest]
        public IEnumerator Oyuncu_Yukari_Basinca_Yukari_Gider()
        {
            yield return YonTesti(Vector2.up);
        }

        [UnityTest]
        public IEnumerator Oyuncu_Asagi_Basinca_Asagi_Gider()
        {
            yield return YonTesti(Vector2.down);
        }

        [UnityTest]
        public IEnumerator Oyuncu_Girdi_Birakilinca_Durur()
        {
            Vector3 baslangic = _o.Oyuncu.transform.position;
            _o.GirdiGonder(Vector2.right);
            yield return OyunTestOrtami.BekleKosul(
                () => _o.Oyuncu.transform.position.x - baslangic.x > 0.5f, 3f);
            Assume.That(_o.Oyuncu.transform.position.x - baslangic.x, Is.GreaterThan(0.5f));

            _o.GirdiGonder(Vector2.zero);
            yield return OyunTestOrtami.BekleFizik(5);
            Vector3 durduktanSonra = _o.Oyuncu.transform.position;
            yield return new WaitForSeconds(0.3f);

            Assert.AreEqual(durduktanSonra.x, _o.Oyuncu.transform.position.x, 0.01f,
                "Girdi birakildiktan sonra oyuncu hareket etmeye devam etti");
        }

        [UnityTest]
        public IEnumerator Oyuncu_Yon_Degistirince_Sprite_Yatay_Cevrilir()
        {
            Vector3 baslangic = _o.Oyuncu.transform.position;

            _o.GirdiGonder(Vector2.left);
            yield return OyunTestOrtami.BekleKosul(
                () => _o.Oyuncu.transform.position.x < baslangic.x - 0.3f, 3f);
            Assert.AreEqual(-1f, _o.Oyuncu.transform.localScale.x, 0.001f, "Sola giderken sprite cevrilmedi");

            _o.GirdiGonder(Vector2.right);
            yield return OyunTestOrtami.BekleKosul(() => _o.Oyuncu.transform.localScale.x > 0f, 1f);
            _o.GirdiGonder(Vector2.zero);
            Assert.AreEqual(1f, _o.Oyuncu.transform.localScale.x, 0.001f, "Saga giderken sprite eski haline donmedi");
        }

        // ================================================================ HASAR / OLDURME / SKOR

        [UnityTest]
        public IEnumerator Dusman_Hasar_Alinca_Cani_Azalir()
        {
            BaseEnemy dusman = _o.DusmanOlustur(new Vector2(30f, 0f)); // oyuncudan uzak
            yield return null; // Start calissin (stat burada olusuyor)

            int once = dusman.StatRuntime.GetValue("HP");
            Assume.That(once, Is.GreaterThan(1));

            dusman.MyHit.Hit(1);

            Assert.AreEqual(once - 1, dusman.StatRuntime.GetValue("HP"));
        }

        [UnityTest]
        public IEnumerator Dusman_Oldurulunce_Oldurme_Sayaci_Bir_Artar()
        {
            BaseEnemy dusman = _o.DusmanOlustur(new Vector2(30f, 0f));
            yield return null;
            GlobalConfigSO cfg = _o.DusmanKonfig(dusman);
            int oncekiOldurme = cfg.CurrentGetKill;

            dusman.MyHit.Hit(dusman.StatRuntime.GetValue("HP")); // oldurucu vurus

            yield return OyunTestOrtami.BekleKosul(() => cfg.CurrentGetKill > oncekiOldurme, 5f);
            yield return new WaitForSeconds(0.5f); // cift sayim olmasin

            Assert.AreEqual(oncekiOldurme + 1, cfg.CurrentGetKill);
        }

        // ================================================================ XP

        [UnityTest]
        public IEnumerator Kristal_Toplaninca_XP_Beklenen_Kadar_Artar_Ve_Kristal_Kaybolur()
        {
            Exp kristal = _o.KristalOlustur(new Vector3(2f, 0f, 0f));
            Assert.IsNotNull(kristal, "Havuzda Exp kristali tanimi bulunamadi");

            CommonStatRuntimeSO stat = OyunTestOrtami.KristalStat(kristal);
            int kristalDegeri = OyunTestOrtami.KristalDegeri(kristal);
            int buyume = stat.GetValue("Growth"); // yuzde carpan (100 = %100)
            Assume.That(buyume, Is.GreaterThan(0));

            int once = stat.GetValue("Exp");
            int beklenen = Mathf.RoundToInt(kristalDegeri * buyume * 0.01f);
            int ustSinir = stat.GetMaxValue("Exp"); // stat'in ust siniri varsa kirpilma olabilir
            Assume.That(ustSinir <= 0 || once + beklenen <= ustSinir,
                "Exp ust siniri asilacagi icin bu kristal degeriyle test anlamsiz");

            kristal.IsMove = true; // mýknatýs menzilinden bagimsiz: kristal oyuncuya dogru ucar
            yield return OyunTestOrtami.BekleKosul(() => !kristal.gameObject.activeSelf, 5f);

            Assert.IsFalse(kristal.gameObject.activeSelf, "Kristal toplanmadi (ekranda kaldi)");
            Assert.AreEqual(once + beklenen, stat.GetValue("Exp"));
        }

        // ================================================================ CARPISMA

        [UnityTest]
        public IEnumerator Oyuncu_Hasar_Alinca_Cani_Azalir()
        {
            int once = _o.CanStat.GetValue("HP");
            Assume.That(once, Is.GreaterThan(5));

            _o.OyuncuHit.OnHit(5);

            Assert.Less(_o.CanStat.GetValue("HP"), once);
            yield break;
        }

        [UnityTest]
        public IEnumerator Dusman_Oyuncuya_Degince_Oyuncu_Can_Kaybeder()
        {
            int once = _o.CanStat.GetValue("HP");
            Assume.That(once, Is.GreaterThan(0));

            _o.DusmanOlustur(new Vector2(0.3f, 0f)); // oyuncunun ustune

            yield return OyunTestOrtami.BekleKosul(() => _o.CanStat.GetValue("HP") < once, 5f);

            Assert.Less(_o.CanStat.GetValue("HP"), once, "Dusman temas etti ama oyuncunun cani azalmadi");
        }
    }
}
#endif