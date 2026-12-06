// Konum: Assets/Tests/EditMode/SaveLoadTests.cs
// Asmdef: GameTests.EditMode (RGame.Runtime'a zaten bagli)
// Not: CS0012 (Unity.Localization bulunamadi) hatasi alirsan GameTests.EditMode.asmdef
// icindeki "references" listesine "Unity.Localization" ekle.
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RGame.RoguelikeKit;
using UnityEngine;

namespace GameTests.EditMode
{
    [Category("Kayit")]
    public class SaveLoadTests
    {
        private readonly List<string> _olusanDosyalar = new List<string>();

        // FileManager klasoru sabit (persistentDataPath) oldugu icin her test benzersiz dosya adi
        // kullanir ve TearDown'da kendi dosyalarini siler. Gercek kayit dosyasina dokunulmaz.
        private string YeniDosyaAdi()
        {
            string ad = "test_" + Guid.NewGuid().ToString("N") + ".json";
            _olusanDosyalar.Add(ad);
            return ad;
        }

        private static string TamYol(string ad)
        {
            return Path.Combine(Application.persistentDataPath, ad);
        }

        [TearDown]
        public void Temizle()
        {
            foreach (string ad in _olusanDosyalar)
            {
                string yol = TamYol(ad);
                if (File.Exists(yol)) File.Delete(yol);
            }
            _olusanDosyalar.Clear();
        }

        private static SaveGame OrnekKayit()
        {
            // Her alana farkli deger veriyoruz ki yer degistirme/eksik alan hatalari yakalansin.
            return new SaveGame
            {
                MasterVolume = 0.11f,
                MusicVolume = 0.22f,
                SfxVolume = 0.33f,
                ResolutionsIndex = 4,
                IsFullscreen = true,
                IsShowDamage = true,
                Might = 1,
                HPMax = 2,
                Recovery = 3,
                Armor = 4,
                MoveSpeed = 5,
                SkillSpeed = 6,
                Amount = 7,
                Cooldown = 8,
                Area = 9,
                Duration = 10,
                Magnet = 11,
                Curse = 12,
                Growth = 13,
                Greed = 14,
                GoldCount = 1234,
                CharacterTwo = true,
                CharacterThree = false
            };
        }

        private static void AlanlariKarsilastir(SaveGame beklenen, SaveGame gercek)
        {
            Assert.AreEqual(beklenen.MasterVolume, gercek.MasterVolume, 1e-5f, "MasterVolume");
            Assert.AreEqual(beklenen.MusicVolume, gercek.MusicVolume, 1e-5f, "MusicVolume");
            Assert.AreEqual(beklenen.SfxVolume, gercek.SfxVolume, 1e-5f, "SfxVolume");
            Assert.AreEqual(beklenen.ResolutionsIndex, gercek.ResolutionsIndex, "ResolutionsIndex");
            Assert.AreEqual(beklenen.IsFullscreen, gercek.IsFullscreen, "IsFullscreen");
            Assert.AreEqual(beklenen.IsShowDamage, gercek.IsShowDamage, "IsShowDamage");
            Assert.AreEqual(beklenen.Might, gercek.Might, "Might");
            Assert.AreEqual(beklenen.HPMax, gercek.HPMax, "HPMax");
            Assert.AreEqual(beklenen.Recovery, gercek.Recovery, "Recovery");
            Assert.AreEqual(beklenen.Armor, gercek.Armor, "Armor");
            Assert.AreEqual(beklenen.MoveSpeed, gercek.MoveSpeed, "MoveSpeed");
            Assert.AreEqual(beklenen.SkillSpeed, gercek.SkillSpeed, "SkillSpeed");
            Assert.AreEqual(beklenen.Amount, gercek.Amount, "Amount");
            Assert.AreEqual(beklenen.Cooldown, gercek.Cooldown, "Cooldown");
            Assert.AreEqual(beklenen.Area, gercek.Area, "Area");
            Assert.AreEqual(beklenen.Duration, gercek.Duration, "Duration");
            Assert.AreEqual(beklenen.Magnet, gercek.Magnet, "Magnet");
            Assert.AreEqual(beklenen.Curse, gercek.Curse, "Curse");
            Assert.AreEqual(beklenen.Growth, gercek.Growth, "Growth");
            Assert.AreEqual(beklenen.Greed, gercek.Greed, "Greed");
            Assert.AreEqual(beklenen.GoldCount, gercek.GoldCount, "GoldCount");
            Assert.AreEqual(beklenen.CharacterTwo, gercek.CharacterTwo, "CharacterTwo");
            Assert.AreEqual(beklenen.CharacterThree, gercek.CharacterThree, "CharacterThree");
        }

        [Test]
        public void Yeni_Kayit_Varsayilan_Altin_5000_Olur()
        {
            Assert.AreEqual(5000, new SaveGame().GoldCount);
        }

        [Test]
        public void Json_Gidis_Donus_Tum_Alanlari_Korur()
        {
            SaveGame kaynak = OrnekKayit();

            var yuklenen = new SaveGame();
            yuklenen.LoadFromJson(kaynak.ToJson());

            AlanlariKarsilastir(kaynak, yuklenen);
        }

        [Test]
        public void Dosyaya_Yazip_Okuyunca_Ayni_Icerik_Gelir()
        {
            string dosya = YeniDosyaAdi();
            string json = OrnekKayit().ToJson();

            bool yazildi = FileManager.WriteToFile(dosya, json);
            bool okundu = FileManager.LoadFromFile(dosya, out string sonuc);

            Assert.IsTrue(yazildi);
            Assert.IsTrue(okundu);
            Assert.AreEqual(json, sonuc);
        }

        [Test]
        public void Dosya_Uzerinden_Kayit_Gidis_Donus_Tum_Alanlari_Korur()
        {
            string dosya = YeniDosyaAdi();
            SaveGame kaynak = OrnekKayit();

            FileManager.WriteToFile(dosya, kaynak.ToJson());
            FileManager.LoadFromFile(dosya, out string json);
            var yuklenen = new SaveGame();
            yuklenen.LoadFromJson(json);

            AlanlariKarsilastir(kaynak, yuklenen);
        }

        [Test]
        public void Olmayan_Dosya_Okununca_Bos_Metin_Doner()
        {
            string dosya = YeniDosyaAdi();

            bool okundu = FileManager.LoadFromFile(dosya, out string sonuc);

            Assert.IsTrue(okundu);
            Assert.AreEqual("", sonuc);
        }

        [Test]
        public void Dosya_Tasininca_Eski_Yer_Bosalir_Yeni_Yerde_Icerik_Ayni_Olur()
        {
            string eski = YeniDosyaAdi();
            string yeni = YeniDosyaAdi();
            FileManager.WriteToFile(eski, "icerik");

            bool tasindi = FileManager.MoveFile(eski, yeni);

            Assert.IsTrue(tasindi);
            Assert.IsFalse(File.Exists(TamYol(eski)));
            FileManager.LoadFromFile(yeni, out string sonuc);
            Assert.AreEqual("icerik", sonuc);
        }

        [Test]
        public void Olmayan_Dosya_Tasinirsa_False_Doner()
        {
            string eski = YeniDosyaAdi();
            string yeni = YeniDosyaAdi();

            Assert.IsFalse(FileManager.MoveFile(eski, yeni));
        }
    }
}