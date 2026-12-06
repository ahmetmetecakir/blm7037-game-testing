// Konum: Assets/Tests/EditMode/SaveAttributesTests.cs
// Asmdef: GameTests.EditMode
//
// SaveLoadTests sadece SaveGame'in JSON gidis-donusunu kapsiyordu. Oyun, power-up degerlerini
// AttributeSO -> SaveGame.SaveAttributes -> JSON -> LoadSavedAttributes yolundan kaydediyor.
// Bu testler o yolu kapsar (ornek hata: SaveAttributes'ta bir alanin kopyalanmamasi).
using System.Reflection;
using NUnit.Framework;
using RGame.RoguelikeKit;
using UnityEngine;

namespace GameTests.EditMode
{
    [Category("Kayit")]
    public class SaveAttributesTests
    {
        // ScriptableObject.CreateInstance ile olusturulan AttributeSO'da ic config nesnesi null gelir
        // (oyunda .asset dosyasindan yuklenirken Unity bunu kendisi olusturur). Testte elle ataniyor.
        private static AttributeSO Olustur()
        {
            var so = ScriptableObject.CreateInstance<AttributeSO>();
            FieldInfo alan = typeof(AttributeSO).GetField("mAttributeConfig",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(alan, "AttributeSO.mAttributeConfig alani bulunamadi");
            alan.SetValue(so, new AttributeConfig());
            return so;
        }

        private static AttributeSO OrnekOzellikler()
        {
            AttributeSO so = Olustur();
            // Her alana farkli deger: yer degistirme ve eksik alan hatalari yakalansin.
            so.SaveAttributes(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 1500);
            return so;
        }

        private static void Karsilastir(AttributeSO beklenen, AttributeSO gercek)
        {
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
        }

        [Test]
        public void Ozellikler_SaveGame_Ve_Json_Uzerinden_Gidis_Donus_Korunur()
        {
            AttributeSO kaynak = OrnekOzellikler();
            AttributeSO hedef = Olustur();
            try
            {
                var kayit = new SaveGame();
                kayit.SaveAttributes(kaynak);

                var yuklenenKayit = new SaveGame();
                yuklenenKayit.LoadFromJson(kayit.ToJson());

                hedef.LoadSavedAttributes(yuklenenKayit);

                Karsilastir(kaynak, hedef);
            }
            finally
            {
                Object.DestroyImmediate(kaynak);
                Object.DestroyImmediate(hedef);
            }
        }

        [Test]
        public void Ozellik_Ad_Ile_Yazilip_Okunabilir_Ve_Ozellikle_Tutarlidir()
        {
            AttributeSO so = Olustur();
            try
            {
                so.SetAttribute("Might", 42);

                Assert.AreEqual(42, so.GetAttribute("Might"));
                Assert.AreEqual(42, so.Might);
            }
            finally
            {
                Object.DestroyImmediate(so);
            }
        }
    }
}