# Hata enjeksiyonu: aday liste, seçim, prosedür ve sonuçlar

## 1. Yöntem

- Aday liste (12 hata) yapay zekâ (Claude) yardımıyla, oyunun kaynak kodu okunarak hazırlandı. Her aday **tek satırlık** bir değişikliktir ve gerçekçi bir programcı hatasını (yanlış sabit, sınır hatası, işaret hatası, unutulan satır) temsil eder.
- Testler ve bot yazıldıktan sonra, 12 adaydan **8'i sabit tohumlu rastgele örnekleme ile** seçildi. Hatalar, testler ve bot `tests-frozen` etiketiyle dondurulduktan sonra uygulandı.
- Seçim komutu (tekrar üretilebilir):

```
python3 -c "import random; random.seed(20261206); print(sorted(random.sample(range(1,13),8)))"
```

- Sonuç: **H02, H04, H05, H06, H08, H09, H10, H11** seçildi. Uygulanmayanlar: H01, H03, H07, H12.
- Her hata, `tests-frozen` etiketinden açılan ayrı bir branch'te (`bug/hNN-...`) tek satırlık değişiklik olarak uygulandı. Her branch'te `git diff --stat tests-frozen..<branch>` yalnızca hatalı kaynak dosyasını ve `surum.txt`'yi gösterir. Hata branch'leri main'e birleştirilmez.

## 2. Aday listesi

| ID | Alan | Dosya | Orijinal | Hatalı | Durum |
|---|---|---|---|---|---|
| H01 | hareket | PlayerMovement.cs | `move.Normalize();` | satırı sil | uygulanmadı |
| H02 | hareket | PlayerMovement.cs | `... * globalConfigSO.MoveSpeedBalanceFactor * 0.5f);` | `* 0.25f);` | uygulandı |
| H03 | hasar | PlayerHit.cs | `mStat.ModifyValue("HP",damage * -1);` | `mStat.ModifyValue("HP",damage);` | uygulanmadı |
| H04 | hasar | EnemyHit.cs | `if (_selfStat.GetValue("HP") <= 0)` | `if (_selfStat.GetValue("HP") < 0)` | uygulandı |
| H05 | hasar | BaseEnemyWeapon.cs | `_attackTimer = _stat.GetValue("AttackCD") * 0.01f;` | `* 0.001f;` | uygulandı |
| H06 | skor | BaseEnemy.cs | `_globalConfig.CurrentGetKill++;` | `_globalConfig.CurrentGetKill--;` | uygulandı |
| H07 | skor | BaseEnemy.cs | `_stat.ModifyValue("HP", MaxHP - _stat.GetValue("HP"));` | satırı sil | uygulanmadı |
| H08 | XP | IDropOut.cs | `... transform.position) < 0.1f)` (Do() çağrılan if) | `< 0.01f)` | uygulandı |
| H09 | XP | IDropOut.cs | `... < _stat.GetValue("Magnet") * 0.015f) IsMove = true;` | `* 0.0015f) IsMove = true;` | uygulandı |
| H10 | kayıt | SaveGame.cs (SaveAttributes) | `Curse = attributeSo.Curse;` | satırı sil | uygulandı |
| H11 | kayıt | FileManager.cs (WriteToFile) | `File.WriteAllText(fullPath, fileContents);` | `File.WriteAllText(fullPath + ".tmp", fileContents);` | uygulandı |
| H12 | kapsam dışı | StageManager.cs (HandleEnemyDeath) | `if (_aliveCount <= 0 && ...` | `if (_aliveCount < 0 && ...` | uygulanmadı |

## 3. Her hata için prosedür

1. `tests-frozen` commit'inden branch aç (`bug/h02-hiz` gibi).
2. Tabloda yazan **tek satırı** değiştir, `surum.txt` içeriğini hata ID'si yap (örnek: `h02`).
3. `git status` ile yalnızca beklenen iki dosyanın değiştiğini doğrula.
4. EditMode ve PlayMode **Run All**, kırmızı testlerin adlarını not et.
5. `RastgeleBotTestleri` sınıfını 20 seed ile çalıştır (CSV'yi açmadan önce kopyala: Excel dosyayı kilitler ve bot yazamaz).
6. Commit'le, `git diff --stat tests-frozen..<branch>` ile iki dosya olduğunu doğrula, branch'i yayınla. Main'e birleştirme.

## 4. Sonuçlar

| Hata | Alan | Kırmızı testler | Bot: ihlal bulan seed | Bot: kural | Bot: ilk ihlal zamanı (oyun sn) | Bot davranış farkı (post-hoc) |
|---|---|---|---|---|---|---|
| H02 | hareket | yok | 0/20 | - | - | belirgin (süre −2,85 sn, 20/20 seed kısa) |
| H04 | hasar | `Dusman_Oldurulunce_Oldurme_Sayaci_Bir_Artar` | 0/20 | - | - | belirgin (öldürme −1,80; süre −1,36 sn, sınırda) |
| H05 | hasar | yok | 0/20 | - | - | belirgin (süre −9,27 sn, öldürme −3,35) |
| H06 | skor | `Dusman_Oldurulunce_Oldurme_Sayaci_Bir_Artar` | **20/20** | `sayac_azaldi` | ort. 5,34 (min 3,36, maks 11,02, medyan 5,20) | geçerli değil (koşu erken bitti) |
| H08 | XP | `Kristal_Toplaninca_XP_Beklenen_Kadar_Artar_Ve_Kristal_Kaybolur` | 0/20 | - | - | gürültü içinde |
| H09 | XP | yok | 0/20 | - | - | gürültü içinde |
| H10 | kayıt | `Ozellikler_SaveGame_Ve_Json_Uzerinden_Gidis_Donus_Korunur` (EditMode) | 0/20 | - | - | negatif kontrol |
| H11 | kayıt | 3 EditMode testi (`Dosyaya_Yazip_Okuyunca_Ayni_Icerik_Gelir`, `Dosya_Uzerinden_Kayit_Gidis_Donus_Tum_Alanlari_Korur`, `Dosya_Tasininca_Eski_Yer_Bosalir_Yeni_Yerde_Icerik_Ayni_Olur`) | 0/20 | - | - | negatif kontrol |

**Özet:** Senaryo testleri 8 hatanın **5'ini** (H04, H06, H08, H10, H11), rastgele bot kural ihlali ile **1'ini** (H06) yakaladı. İkisi birlikte 1, yalnızca testler 4, yalnızca bot 0, hiçbiri 3 hatayı (H02, H05, H09) yakaladı.

Ayrıntılı tablolar, istatistikler ve şekiller: `Sonuclar/analiz/` (üreten script: `analiz.py`).

## 5. Geçerliliğe tehditler (rapora)

- **Aday havuzu tek kaynaklı:** Aday liste yapay zekâ yardımıyla üretildi; seçim rastgele ve tekrar üretilebilir olsa da havuzun kendisi tek kaynaklıdır. Testlerin yazımında da yapay zekâ yardımı alındı.
- **Testlerle yakın hatalar:** H10'u yakalayan `SaveAttributesTests`, kayıtta eksik alan türü hatalar düşünülerek dondurmadan önce eklendi. H06, dondurma öncesi ön kontrolde geçici olarak değiştirilen satırı (`CurrentGetKill++`) değiştiriyor.
- **İzole ortam:** Testler ve bot, oyun sahnesi yerine prefab'larla kurulan izole bir ortamda çalışır (spawner, oyuncu silahları ve harita yok). Otomatik silah davranışı bot tarafından simüle edilir. Harita sınırı yerine 300 birimlik vekil bir sınır kullanılır. Seçilen hatalar bu ortamın kapsadığı alanlardadır; kapsam dışı aday (H12) seçilmedi.
- **Bot kuralları bilerek genel tutuldu:** hata logu, geçersiz konum, can sınırı, sayaç azalması. Oyuncu canı sıfıra kırpıldığı için (ölen koşularda `min_hp` = 0) "can < 0" kuralı baseline'da tetiklenemez. Oyuna özel kurallar eklenseydi bot daha çok hata bulurdu.
- **Testlerin toleranslı eşikleri:** Yanlış alarmı azaltmak için eşikler toleranslı tutuldu (ör. hareket testinde 3 sn'de en az 0,5 birim). Bu seçim H02 ve H05 gibi büyüklük ve denge hatalarının kaçırılmasına yol açtı: yanlış alarm ile hata yakalama arasındaki ödünleşim. XP testi `IsMove`'u doğrudan atadığı için H09'daki mıknatıs menzili test edilmiyor.
- **Bot koşuları kısmen tekrarlanabilir:** Bot yolunu etkilemeyen sürümler (baseline, H10, H11) arasında birebir aynı çıkan seed sayısı 10-14/20. Aynı kodla yapılan iki tekrar koşuda (H02 ve H05) öldürme sayısı 20 seed'in sırasıyla 18'inde ve 19'unda aynı, tüm kolonlarda birebir aynı seed sayısı 8/20 ve 16/20, ortalama süreler 15,47 → 15,39 sn ve 9,04 → 9,04 sn. Davranış metrikleri bu gürültü tabanına göre yorumlandı (negatif kontrol: H10, H11; tekrar koşular: H02, H05). Hata sürümlerinin çoğu için tek koşu kullanıldı.
- **Davranış metrikleri post-hoc:** Süre ve öldürme analizi hatalar uygulandıktan sonra eklendi, çoklu karşılaştırma düzeltmesi yapılmadı, keşif amaçlıdır. Ana ölçütler kırmızı test ve bot kural ihlalidir.
- **Zaman ölçümleri karşılaştırılamaz:** PlayMode'daki kırmızı testlerin süresi 5 sn'lik bekleme üst sınırıyla belirlenir; botun ilk ihlal zamanı oyun saniyesidir.
- **Zararsız yan etkiler:** Botun ölen düşmanları yok etmesi sırasında DOTween uyarıları oluşur (hata değil, uyarı seviyesi). Deney sürecinde `StateMachineSO.cs` dosyasında bir null koruması çalışma klasöründe bulundu; test düzeneğinin kullandığı prefab'larda `StateMachine` bileşeni olmadığı için sonuçlara etkisi yoktur.
- **Hata tipleri tek satırlık küçük değişikliklerdir:** Gerçek dünyadaki karmaşık hataları temsil etmeyebilir. Örneklem küçüktür (8 hata).
