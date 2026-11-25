# Rol B — İşlevsel Testler & Manuel Baseline Başlangıç Rehberi (AS1 — Esnek Taslak)

> **Not:** Bu doküman kesin bir reçete değil, projeye hızlı başlayabilmen için hazırlanmış bir **öneri taslağıdır**. Yönergedeki çekirdek gereksinimleri *(hareket, çarpışma, skor, kayıt/yükleme + baseline karşılaştırması + hata tespiti/yanlış alarm)* koruduğun sürece test senaryolarını, kusur fikirlerini ve manuel test yöntemini kendi yaklaşımına göre rahatça değiştirebilir veya genişletebilirsin.
>
> **Bir AI/LLM aracıyla çalışacaksan örnek başlangıç istemi:**  
> *"Read `AGENTS.md` and `docs/FUNCTIONAL_TEST_PLAN.md` as a starting guide. Let's review the suggested scenarios and plan our work on branch `feat/functional-tests`."*

---

## 0. Başlamadan Önce (2 Komut)

```bash
git checkout main
git pull origin main
git checkout -b feat/functional-tests
```

**Zaten hazır olanlar (`main`'de 0 hata ile doğrulandı — bunlara dokunmana gerek yok):**
- Unity sürümü: **`6000.6.7f1`**
- Test assembly'leri hazır:
  - `survivors-roguelike-kit/Assets/Tests/EditMode/GameTests.EditMode.asmdef` (`RGame.Runtime` bağlı)
  - `survivors-roguelike-kit/Assets/Tests/PlayMode/GameTests.PlayMode.asmdef` (`RGame.Runtime` + `Unity.InputSystem.TestFramework` bağlı)
- **Dokunulmayacak dosyalar (`AGENTS.md` kuralı):** `PoolRuntimeSO.cs`, `EnemySystem.cs`, `Assets/Tests/Performance/*`, `manifest.json`, `.asmdef` dosyaları ve orijinal `.unity` sahneleri (`Initialization.unity`, `Game.unity`, `MainMenu.unity`, `GamePlay.unity`).

---

## Adım 1: Otomatik İşlevsel Test Paketi — Önerilen Senaryolar

Aşağıdaki liste başlangıç için örnek bir kurgudur; kendi aklındaki ek mekanik veya sınır durumlarını rahatça ekleyip çıkarabilirsin. Çakışma olmaması için testlerin yeni `.unity` sahne dosyası üretmeden, C# içinden geçici `GameObject` / `ScriptableObject` ile çalışması önerilir.

### 1.1. Örnek EditMode Testleri (`Assets/Tests/EditMode/`)
1. **`ScoreAndLevelTests.cs` (4 test):**
   - `GlobalConfigSO.OnGameStart()` → `CurrentGetKill` ve `CurrentGetGold` sıfırlanıyor mu?
   - `ExpConfig.GetExperienceForLevel(level)` → artan seviyeler için pozitif ve tutarlı eşik dönüyor mu?
   - `CommonStatRuntimeSO` + `Exp` → `Growth` çarpanı ile XP artışı doğru hesaplanıyor mu?
   - `LevelManager` seviye atlama mantığı → `Exp >= threshold` olduğunda `Level + 1`, `Exp -= threshold` ve `_levelUpgradeChannel` tetikleniyor mu? (Eşik altı, tam eşik ve eşik üstü sınır durumları.)
2. **`SaveLoadTests.cs` (4 test):**
   - `SaveGame.ToJson()` / `LoadFromJson()` round-trip → `GoldCount`, statlar (`Might`, `HPMax`, `MoveSpeed`), karakter kilitleri (`CharacterTwo`, `CharacterThree`) ve ses ayarları kayıpsız geri dönüyor mu?
   - `FileManager.WriteToFile()` + `LoadFromFile()` → izole geçici dosya adıyla (`test_save_tmp.json`, `[TearDown]` içinde silinir!) disk yazma/okuma çalışıyor mu?
   - `FileManager.MoveFile()` → yedek (`.bak`) oluşturma davranışı doğru mu?
   - Bozuk/boş JSON girişinde güvenli davranış / hata yakalama.
3. **`NaturalDefectTests.cs` (3 test — açık kaynak hedef oyundaki gerçek kusurları kanıtlar!):**
   - **Doğal Bug #1 (`SaveSystemSO.cs:51` + `FileManager.cs:55`):** Diskte henüz kayıt dosyası yokken `SaveSystemSO.SaveDataToDisk()` çağrıldığında `FileManager.MoveFile` `false` döndüğü için `WriteToFile` hiç çağrılmıyor (ilk kayıt başarısız oluyor).
   - **Doğal Bug #2 (`PoolRuntimeSO.cs:106`):** `PoolRuntimeSO.Return(null)` çağrıldığında `obj == null` kontrolünden önce `obj.GetComponent<IPoolR>().Key` çalıştığı için `NullReferenceException` fırlatıyor.
   - **Doğal Bug #3 (`Coin.cs:9`):** Havuzdan çekilen `Coin.Do()` metodu havuza dönmek yerine `Destroy(gameObject)` çağırıyor.
   > *(Not: Bu 3 testi `[Category("NaturalDefects")]` etiketiyle ayrı tut; açık kaynak kodun mevcut davranışını belgelediği için raporda çok değerli bir kanıt olur.)*

### 1.2. Örnek PlayMode Testleri (`Assets/Tests/PlayMode/`)
4. **`MovementTests.cs` (4 test — `PlayerMovement.cs`):**
   - *Kurulum ipucu:* `PlayerMovement` hareket girdisini `InputReader.MoveEvent` veya `joystickInputWrapperSo` (`Vector2WrapperSO`) üzerinden alır; `SerializeField` alanları testte `Reflection` veya `SerializedObject` ile bağlanır.
   - Sağa hareket `(1, 0)` → `FixedUpdate` sonrası `Rigidbody2D.linearVelocity.x > 0` ve X pozisyonu artıyor mu?
   - Çapraz hareket `(1, 1)` → `move.Normalize()` sayesinde hız büyüklüğü eksenel hareketle aynı mı? (`‖v_diag‖ ≈ ‖v_right‖`)
   - Yön çevirme → sola hareket `(-1, 0)` sonrası `transform.localScale.x == -1`, sağa harekette `+1` oluyor mu?
   - Ölüm sonrası hareket kilidi → `_playerHit.OnDie` tetiklenince hareket duruyor mu?
5. **`CollisionAndDamageTests.cs` (4 test — `PlayerHit.cs`, `EnemyHit.cs`, `BaseEnemy.cs`):**
   - `PlayerHit.OnHit(damage)` → normal hasarda `HP` doğru azalıyor mu?
   - `PlayerHit.OnHit(damage)` Armor sınırı → hesaplanan hasar `0` çıktığında minimum `1` hasar kuralı (`if (damage == 0) damage = 1`) çalışıyor mu?
   - `PlayerHit.OnHit(fatalDamage)` → `HP <= 0` olduğunda `OnDie` ve `_playerDieEventChannel` tetikleniyor mu; ölüm sonrası ikinci `OnHit` yok sayılıyor mu?
   - `EnemyHit.Hit(damage)` → düşman HP azalması ve `HP <= 0` olduğunda `OnDeath` tetiklenmesi.

**Doğrulama Kriteri (Adım 1 Bitişi):**
- Unity Console'da **0 hata**
- `GameTests.EditMode` + `GameTests.PlayMode` içindeki tüm standart işlevsel testler **%100 Passed**

---

## Adım 2: Kontrollü Kusur Enjeksiyonu (Seeded Bugs) & Flakiness — Öneri Listesi

Yönerge gereği *"doğru hata tespiti (TP) ve yanlış alarm (FP) analizi"* için örnek olarak 4 mekanikten 2'şer adet kusur fikri aşağıdadır; farklı bug senaryoları veya farklı enjeksiyon yöntemleri (ör. ayrı branch/patch veya flag) tercih edebilirsin:

| Bug ID | Mekanik | Hedef Dosya | Enjekte Edilen Kusur |
| :--- | :--- | :--- | :--- |
| `BUG-01` | Hareket | `PlayerMovement.cs` | `move.Normalize()` devre dışı (çapraz hareket √2 kat hızlı) |
| `BUG-02` | Hareket | `PlayerMovement.cs` | `if (_isDie) return;` devre dışı (ölünce de hareket devam ediyor) |
| `BUG-03` | Çarpışma/Hasar | `PlayerHit.cs` | `if (damage == 0) damage = 1;` devre dışı (yüksek zırhta 0 hasar) |
| `BUG-04` | Çarpışma/Hasar | `PlayerHit.cs` | `if (_isDie) return;` devre dışı (ölü oyuncu tekrar hasar/ölüm tetikliyor) |
| `BUG-05` | Skor/XP | `LevelManager.cs` | Eşik kontrolü `>=` yerine `>` (tam eşik XP'de seviye atlamıyor — off-by-one) |
| `BUG-06` | Skor/XP | `LevelManager.cs` | `Start()` içinde `_globalConfig.OnGameStart()` çağrılmıyor (kill/gold sıfırlanmıyor) |
| `BUG-07` | Kayıt/Yükleme | `SaveGame.cs` | `SaveAttributes()` içinde `GoldCount` kopyalanmıyor |
| `BUG-08` | Kayıt/Yükleme | `SaveGame.cs` | `SaveCharacter()` içinde `CharacterTwo` kaydedilmiyor |

**Önerilen Uygulama Yöntemi (Alternatifler de Mümkün):**
- `RGame.RoguelikeKit` içine küçük bir `public static class FaultInjection { public static string ActiveBugId = null; }` eklenir.
- Varsayılan olarak `ActiveBugId == null` (oyun **%100 normal** çalışır!).
- Yukarıdaki 4 dosyada yalnızca ilgili satıra `if (FaultInjection.ActiveBugId != "BUG-01")` gibi tek satırlık koruma eklenir.
- Böylece otomatik deney döngüsü tek seferde:
  1. **Temiz sürümde (`ActiveBugId = null`)** tüm testleri **5 kez arka arkaya** koşturur → **Yanlış Alarm / Flakiness (FP %)** ve ortalama yürütme süresi ölçülür.
  2. **`BUG-01`..`BUG-08`** tek tek aktif edilip tüm işlevsel test paketi koşturulur → hangi bug'ı hangi testin kaç saniyede yakaladığı `results/functional_seeded_bugs.csv` dosyasına yazılır (**True Positive / Recall %**).

---

## Adım 3: Manuel Test Baseline — Önerilen Akış (~15 Dakika)

Adil bir baseline karşılaştırması için örnek akış (kendi kontrol listeni ve ölçüm biçimini uyarlayabilirsin):
1. Oyun **`Initialization.unity`** sahnesinden açılıp normal oyuncu gibi oynanır *(sahne değiştirilip kaydedilmez!)*.
2. **8 maddelik kısa kontrol listesi** (hareket normal/çapraz, ölüm sonrası kilit, hasar/zırh, ölüm ekranı, XP/seviye, kill sıfırlama, altın kaydı, karakter kilidi kaydı) kronometre ile elle test edilir.
3. Sonuçlar şu formatta `results/manual_baseline.csv` dosyasına kaydedilir:
   ```csv
   bug_id,mechanic,detected_manual,manual_time_sec,detected_auto,auto_time_sec,notes
   BUG-01,Movement,0,95,1,0.42,Diagonal speed difference hard to spot manually
   ...
   ```
*(İpucu: Birimiz `ActiveBugId`'yi rastgele seçip gizlerken diğeri oyunu oynarsa "kör manuel test" olur ve akademik geçerlilik çok güçlenir.)*

---

## Adım 4: Teslim / PR Kontrol Listesi

`feat/functional-tests` dalını push edip `main`'e PR açmadan önce:
- [ ] `FaultInjection.ActiveBugId` varsayılan değeri `null`
- [ ] `PoolRuntimeSO.cs`, `EnemySystem.cs`, `manifest.json`, `.asmdef` ve orijinal `.unity` sahnelerinde değişiklik **yok** (`git status` ile doğrula)
- [ ] Unity Console: **0 error**
- [ ] `GameTests.EditMode` + `GameTests.PlayMode`: tüm standart testler **Passed**
- [ ] `results/functional_seeded_bugs.csv`, `results/functional_flakiness.csv`, `results/manual_baseline.csv` hazır
