// Konum: Assets/Tests/PlayMode/OyunTestOrtami.cs
// Asmdef: GameTests.PlayMode
//
// Her test icin temiz bir ortam kurar: oyuncu prefabini olusturur, testten sonra her seyi temizler.
// Ileride rastgele bot da ayni sinifi kullanabilir.
//
// Derleme hatasi (CS0012 / CS0246) alirsan GameTests.PlayMode.asmdef "references" listesine su
// assembly'leri ekle: Unity.InputSystem, Unity.Localization, DOTween (veya projedeki DOTween asmdef'i).
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RGame.CommonStat;
using RGame.Framework;
using RGame.RoguelikeKit;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

namespace GameTests.PlayMode
{
    public class OyunTestOrtami
    {
        public const string OyuncuYolu = "Assets/RGame/RoguelikeKit/Prefabs/Player/Fighter.prefab";
        public const string DusmanYolu = "Assets/RGame/RoguelikeKit/Prefabs/Enemy/CherryMonster.prefab";

        private readonly List<GameObject> _olusanlar = new List<GameObject>();
        private readonly HashSet<GlobalConfigSO> _atananKonfigler = new HashSet<GlobalConfigSO>();

        public GameObject Oyuncu { get; private set; }
        public PlayerMovement Hareket { get; private set; }
        public InputReader Girdi { get; private set; }
        public CommonStatRuntimeSO OyuncuStat { get; private set; }
        public GlobalConfigSO Konfig { get; private set; }
        public PlayerHit OyuncuHit { get; private set; }
        public CommonStatRuntimeSO CanStat { get; private set; } // PlayerHit'in kendi stat'i (can burada)

        // ---------------------------------------------------------------- kurulum / temizlik

        public IEnumerator Baslat()
        {
            UnityEngine.Random.InitState(12345); // sabit seed: tekrar uretilebilirlik

            Oyuncu = Olustur(OyuncuYolu, Vector3.zero);
            Hareket = Oyuncu.GetComponent<PlayerMovement>();
            Assert.IsNotNull(Hareket, "Oyuncu prefabinda PlayerMovement yok");

            Girdi = AlanOku<InputReader>(Hareket, typeof(PlayerMovement), "inputReader");
            OyuncuStat = AlanOku<CommonStatRuntimeSO>(Hareket, typeof(PlayerMovement), "stat");
            Konfig = AlanOku<GlobalConfigSO>(Hareket, typeof(PlayerMovement), "globalConfigSO");

            OyuncuHit = Oyuncu.GetComponentInChildren<PlayerHit>();
            Assert.IsNotNull(OyuncuHit, "Oyuncu prefabinda PlayerHit yok");
            CanStat = AlanOku<CommonStatRuntimeSO>(OyuncuHit, typeof(PlayerHit), "mStat");

            // Oyun da bunu yapiyor (LevelManager.Start): onceki testten kalan degerler temizlensin.
            OyuncuStat.ResetAllValues();
            if (CanStat != OyuncuStat) CanStat.ResetAllValues();

            Konfig.OnGameStart(); // oldurme ve altin sayaclarini sifirlar
            Konfig.GlobalPlayer = Oyuncu.GetComponentInChildren<Player>();

            yield return null; // Awake/Start calissin
            yield return new WaitForFixedUpdate();
        }

        public IEnumerator Temizle()
        {
            foreach (GameObject go in _olusanlar)
                if (go != null) UnityEngine.Object.Destroy(go);
            _olusanlar.Clear();

            foreach (PoolRuntimeSO havuz in Resources.FindObjectsOfTypeAll<PoolRuntimeSO>())
                havuz.RecycleAll();

            foreach (GlobalConfigSO cfg in _atananKonfigler)
                if (cfg != null) cfg.GlobalPlayer = null;
            _atananKonfigler.Clear();
            if (Konfig != null) Konfig.GlobalPlayer = null;

            yield return null;
        }

        // ---------------------------------------------------------------- nesne olusturma

        private GameObject Olustur(string yol, Vector3 konum)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
            Assert.IsNotNull(prefab, "Prefab bulunamadi: " + yol);
            GameObject go = UnityEngine.Object.Instantiate(prefab, konum, Quaternion.identity);
            _olusanlar.Add(go);
            return go;
        }

        public BaseEnemy DusmanOlustur(Vector2 konum)
        {
            GameObject go = Olustur(DusmanYolu, konum);
            var dusman = go.GetComponent<BaseEnemy>();
            Assert.IsNotNull(dusman, "Dusman prefabinda BaseEnemy turevi yok");

            // Oyunda GlobalPlayer'i oyuncu dogunca bir sistem atiyor; burada biz atiyoruz.
            // Dusman govdesi ve silahi ayri config referansi tutabildigi icin ikisine de ataniyor.
            OyuncuyuAta(DusmanKonfig(dusman));
            if (dusman.MyWeapon != null)
                OyuncuyuAta(AlanOku<GlobalConfigSO>(dusman.MyWeapon, typeof(BaseEnemyWeapon), "_globalConfig"));
            return dusman;
        }

        public GlobalConfigSO DusmanKonfig(BaseEnemy dusman)
        {
            return AlanOku<GlobalConfigSO>(dusman, typeof(BaseEnemy), "_globalConfig");
        }

        private void OyuncuyuAta(GlobalConfigSO cfg)
        {
            if (cfg == null) return;
            cfg.GlobalPlayer = Konfig.GlobalPlayer;
            _atananKonfigler.Add(cfg);
        }

        // XP kristalini oyunun kendi havuzundan alir (oyundaki gercek yol).
        public Exp KristalOlustur(Vector3 konum)
        {
            foreach (PoolRuntimeSO havuz in Resources.FindObjectsOfTypeAll<PoolRuntimeSO>())
            {
                var tanimlar = AlanOku<List<PoolDefinition>>(havuz, typeof(PoolRuntimeSO), "_poolDefinitions");
                PoolDefinition tanim = tanimlar.FirstOrDefault(t =>
                    t != null && t.Pool != null && t.Pool.Prefab != null &&
                    t.Pool.Prefab.GetComponent<Exp>() != null);
                if (tanim == null) continue;

                GameObject go = havuz.Request(tanim.Key);
                go.transform.position = konum;
                return go.GetComponent<Exp>();
            }
            return null;
        }

        public static CommonStatRuntimeSO KristalStat(Exp kristal)
        {
            return AlanOku<CommonStatRuntimeSO>(kristal, typeof(IDropOut), "_stat");
        }

        public static int KristalDegeri(Exp kristal)
        {
            return AlanOku<int>(kristal, typeof(Exp), "_exp");
        }

        // ---------------------------------------------------------------- girdi

        // InputReader.MoveEvent'i tetikler; oyundaki gercek girdi yolu (InputReader -> PlayerMovement.Move).
        public void GirdiGonder(Vector2 yon)
        {
            FieldInfo alan = typeof(InputReader).GetField("MoveEvent", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(alan, "InputReader.MoveEvent bulunamadi");
            var olay = (UnityAction<Vector2>)alan.GetValue(Girdi);
            olay?.Invoke(yon);
        }

        // ---------------------------------------------------------------- bekleme

        // Sabit sure beklemek yerine kosul saglanana kadar bekler (ust sinir ile). Yanlis alarmi azaltir.
        public static IEnumerator BekleKosul(Func<bool> kosul, float ustSinirSn)
        {
            float bitis = Time.realtimeSinceStartup + ustSinirSn;
            while (!kosul() && Time.realtimeSinceStartup < bitis)
                yield return null;
        }

        public static IEnumerator BekleFizik(int adim)
        {
            for (int i = 0; i < adim; i++)
                yield return new WaitForFixedUpdate();
        }

        // ---------------------------------------------------------------- yansima yardimcisi

        private static T AlanOku<T>(object nesne, Type tip, string ad)
        {
            FieldInfo alan = tip.GetField(ad, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (alan == null) throw new MissingFieldException(tip.Name, ad);
            return (T)alan.GetValue(nesne);
        }
    }
}
#endif