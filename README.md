# BLM7037 — Dijital Oyunların Otomatik İşlevsel ve Performans Testi

Marmara Üniversitesi BLM7037 Yazılım Test Mühendisliği Yüksek Lisans Dönem Projesi (Konu 21).

**Ekip:** Ahmet Mete Çakır (performans testi, AS2) · Ali Umur Kucur (işlevsel test, AS1)

> Takım içi kurulum, MCP bağlantısı, branch kuralları ve görev dağılımı için: [TEAM_GUIDE.md](TEAM_GUIDE.md)

## 1. Proje Özeti ve Hedef Oyun

Bu çalışmada açık kaynaklı bir Unity 2D survivors-like oyunu üzerinde iki otomatik test sistemi kuruldu:

- **İşlevsel test (AS1):** Unity Test Framework ile EditMode ve PlayMode senaryo testleri, rastgele oynayan bir bot ve kontrollü hata enjeksiyonu.
- **Performans testi (AS2):** Unity Performance Testing, `ProfilerRecorder` ile kare bazlı CSV kaydı ve Python ile istatistiksel analiz.

|                            |                                                                                                             |
| -------------------------- | ----------------------------------------------------------------------------------------------------------- |
| Temel alınan oyun          | [Roo-Roo-Roo/survivors-roguelike-kit](https://github.com/Roo-Roo-Roo/survivors-roguelike-kit) (MIT Lisansı) |
| Sabitlenen orijinal commit | `3f905381d73a34b516030528b8ef6743868b9e52` (orijinal motor: `6000.0.23f1`)                                  |
| Test ve geliştirme ortamı  | Unity 6.6 (`6000.6.7f1`), Built-in Render Pipeline                                                          |

**Unity 6.6 uyumluluk notu:** Sürüm geçişinde oyunun çalışma zamanı koduna dokunulmadı. Yalnızca 6 Editor UI Toolkit dosyasında, Unity 6.6'da kaldırılan `UxmlFactory`/`UxmlTraits` tanımları `[UxmlElement]` + `partial` sözdizimine güncellendi.

## 2. Araştırma Soruları

1. **AS1 — İşlevsel Otomasyon vs. Manuel Baseline:**  
   Unity Test Framework (EditMode & PlayMode) ile geliştirilen otomatik işlevsel test paketi (hareket, çarpışma/hasar, skor/XP, kayıt/yükleme), 8 kontrollü kusur (_seeded bugs_) ve hedef koddaki doğal kusurlar üzerinde manuel test baseline'ına kıyasla **doğru hata tespit oranı (TP/Recall)**, **yanlış alarm/kararsızlık (FP/Flakiness)** ve **yürütme süresi** açısından nasıl performans gösterir?
2. **AS2 — Performans Optimizasyonu (V0 vs. V1 vs. V2):**  
    Aynı sabit donanımda, artan düşman yükleri (**300, 1000, 2000 düşman**) ve sabit tohumlu tekrarlı koşumlar ($N = 3$, seed: `42, 101, 202`) altında üç mimari konfigürasyonun **ortalama FPS, %1 low FPS, frame-time (p50, p95, p99), Main Thread CPU süresi ve kare başına GC Allocation (KB/frame)** farkları:
   - **V0 (Baseline):** Pooling kapalı (`Instantiate`/`Destroy`), Spatial Grid yok
   - **V1 (Orijinal Kit):** Mevcut `PoolRuntimeSO` açık, `EnemySystem` lineer + `Sort()` ($O(N \log N)$)
   - **V2 (Optimize):** İyileştirilmiş Pooling (`IPoolR` önbellekleme) + **Spatial Hash Grid** + Zero-Alloc en yakın düşman sorgusu
     > > > > > > > origin/feat/perf-pooling-grid

**AS1 (İşlevsel test):** Otomatik işlevsel test paketi (hareket, çarpışma/hasar, skor/XP, kayıt/yükleme), kontrollü hata enjeksiyonu altında referans yönteme (rastgele oynayan bot) göre hata tespiti, yanlış alarm ve süre açısından nasıl sonuç verir?

**AS2 (Performans testi):** Artan düşman yüklerinde (300, 1000, 2000) ve üç sabit tohumda (42, 101, 202) aşağıdaki üç sürüm FPS, %1 low FPS, kare süresi (p50, p95, p99), CPU süresi ve kare başına GC yükü açısından nasıl farklılaşır; 60 FPS sınırını (p99 ≤ 16.67 ms) karşılar mı?

- **V0:** Nesne havuzu kapalı (`Instantiate`/`Destroy`), uzamsal ızgara yok
- **V1 (orijinal oyun):** Mevcut `PoolRuntimeSO` açık, `EnemySystem` tüm düşmanları gezip sıralıyor
- **V2 (optimize):** Önbellekli havuz + uzamsal ızgara (Spatial Hash Grid) + yeni liste üretmeyen en yakın düşman sorgusu

## 3. Sonuç Özeti

**AS1: bilerek eklenen 8 hatanın tespiti**

| Yöntem                                      | Yakalanan hata | Hatasız sürümde yanlış alarm |
| ------------------------------------------- | -------------- | ---------------------------- |
| Senaryo testleri (11 PlayMode + 9 EditMode) | **5/8**        | 0 (PlayMode, 10 koşu)        |
| Rastgele bot (genel kural ihlali)           | **1/8**        | 0 (20 koşu)                  |

Hız, saldırı sıklığı ve mıknatıs menzilini bozan üç hatayı (H02, H05, H09) iki yöntem de kaçırdı.

**AS2: p99 kare süresi ve ortalama FPS**

| Düşman | V0                  | V1                  | V2                       |
| ------ | ------------------- | ------------------- | ------------------------ |
| 1000   | 22.64 ms / 86.8 FPS | 24.47 ms / 79.2 FPS | **15.38 ms / 130.6 FPS** |
| 2000   | 44.79 ms / 36.9 FPS | 39.49 ms / 38.7 FPS | **25.64 ms / 67.5 FPS**  |

1000 düşmanda p99 ≤ 16.67 ms sınırını yalnızca V2 karşıladı. 2000 düşmanda hiçbir sürüm karşılamadı. Ayrıntılar ve sınırlılıklar teknik rapordadır (`report/`).

## 4. Klasör Yapısı

```
blm7037-game-testing/
├── survivors-roguelike-kit/   # Unity 6.6 (6000.6.7f1) oyun ve test projesi
│   ├── Assets/Tests/          # EditMode, PlayMode ve Performance testleri
│   ├── Sonuclar/              # AS1 verileri: bot ve test sonuçları, analiz/, hata_yamalari/
│   ├── analiz.py              # AS1 analiz betiği
│   └── surum.txt              # Botun CSV'ye yazdığı sürüm etiketi
├── scripts/                   # Tek komutluk test ve ölçüm betikleri
├── analysis/                  # AS2 veri işleme, istatistik ve grafikler
├── results/                   # AS2 ham NUnit XML, kare bazlı CSV ve grafikler
├── report/                    # Teknik rapor ve sunum dosyaları
├── TEAM_GUIDE.md              # Takım içi rehber
├── LICENSE                    # MIT Lisansı (orijinal atıf korunur)
└── README.md
```

## 5. Hızlı Başlangıç

1. Unity 6.6 (`6000.6.7f1`) sürümünü Unity Hub üzerinden kurun.
2. Depoyu klonlayın:

   ```
   git clone https://github.com/ahmetmetecakir/blm7037-game-testing.git
   ```

3. Unity Hub'da **Add → Add project from disk** ile `survivors-roguelike-kit` klasörünü açın.
4. Oyunu denemek için `Assets/RGame/RoguelikeKit/Scenes/Initialization.unity` sahnesini açıp Play'e basın.

## 6. Deneyleri Tekrar Üretme

### AS1: işlevsel testler ve bot

1. **Senaryo testleri:** Unity'de **Window → General → Test Runner** penceresini açın. `EditMode` ve `PlayMode` sekmelerinde **Run All**'a basın. Hatasız sürümde hepsi yeşil olmalıdır.
2. **Rastgele bot:** `PlayMode` sekmesinde `RastgeleBotTestleri` sınıfını seçip **Run Selected**'a basın. Sınıf `[Explicit]` olduğu için Run All ile çalışmaz. 20 tohum yaklaşık 6 dakika sürer. Sonuçlar `SonucDosyalari/bot_sonuclari.csv` dosyasına eklenir; koşu sırasında bu dosyayı Excel'de açık tutmayın.
3. **Hatalı sürümler:** İlgili hata dalına geçip 1. ve 2. adımları yineleyin. Örnek:

   ```
   git checkout bug/h04-olum-siniri
   ```

4. **Analiz:** Tablolar ve şekiller `Sonuclar/analiz/` altına yazılır.

   ```
   cd survivors-roguelike-kit
   pip install pandas numpy matplotlib
   python analiz.py
   ```

Aday hata listesi ve seçim yöntemi `hata_adaylari.md`, donanım ve paket sürümleri `deney_duzenegi.md` dosyasındadır. Bot aynı tohumla birebir aynı sonucu vermeyebilir; küçük farklar beklenir.

### AS2: performans testleri

1. Ölçümler `scripts/run_perf_benchmarks.ps1` ile çalıştırılır (PowerShell).
2. CSV dosyaları `analysis/analyze_performance.py` ile işlenir.
3. Koşul: VSync kapalı, FPS sınırı yok, bilgisayar prize takılı. Her koşum 2 sn ısınma + 10 sn ölçümdür.

### Donanım

|                 | AS1                   | AS2                  |
| --------------- | --------------------- | -------------------- |
| İşlemci         | AMD FX-8320           | Intel Core i7-11800H |
| Bellek          | 16 GB                 | 32 GB                |
| Ekran kartı     | Radeon HD 7800 serisi | RTX 3070 Laptop      |
| İşletim sistemi | Windows 10            | Windows 11           |

## 7. Branch ve Etiketler

| Ad                         | İçerik                                                                                 |
| -------------------------- | -------------------------------------------------------------------------------------- |
| `main`                     | Teslim edilen son hal                                                                  |
| `feat/functional-tests`    | AS1 geliştirme dalı                                                                    |
| `feat/perf-pooling-grid`   | AS2 geliştirme dalı                                                                    |
| `bug/h02-…` – `bug/h11-…`  | Her birinde tek satırlık hata bulunan 8 dal. **Bilerek `main`'e birleştirilmemiştir.** |
| `baseline-v1` (etiket)     | Hatasız oyun + kayıt testleri                                                          |
| `tests-v1` (etiket)        | İşlevsel PlayMode testleri eklendi                                                     |
| `tests-frozen` (etiket)    | Testler ve bot donduruldu; hata dallarının çıkış noktası                               |
| `deney1-sonuclar` (etiket) | AS1 sonuçları ve analizi                                                               |

## 8. Lisans, Atıflar ve Yapay Zekâ Kullanımı

- Oyun: Survivors Roguelike Kit, MIT Lisansı. Özgün telif notu `LICENSE` dosyasında korunur.
- DOTween (Demigiant) oyunla birlikte gelir ve kendi lisansına tabidir.
- Geliştirme, analiz ve rapor yazımında yapay zekâ araçları kullanıldı (AS1: Claude; AS2: Google Antigravity üzerinde Gemini, MCP for Unity). Ayrıntılı beyan raporun Ek A bölümündedir.
- Çalışmada insan katılımcı veya kişisel veri kullanılmadı.

4. Oyunu denemek için `Assets/RGame/RoguelikeKit/Scenes/Initialization.unity` sahnesini açıp **Play**'e basın.
5. Otomatik testleri çalıştırmak için Unity'de **Window → General → Test Runner** penceresini kullanın.

### 4.2. Performans Test Otomasyonu ve Tek Komutla Tekrar Çalıştırma (Rol A)

`GameTests.Performance` derlemesi toplam **12 otomatik PlayMode testi** içerir: `BenchmarkSmoke` (1), `Equivalence` (6 — diferansiyel eşdeğerlik + `Return(null)`), `RegressionGate` (2 — canlı NUnit `60 FPS / p99 ≤ 16.67 ms` kapısı), `BenchmarkMicro` (2) ve `BenchmarkMacro` (1 — 27 koşum).

1. Bu proje (`survivors-roguelike-kit`) açık bir Unity Editor penceresindeyse kapatın _(batchmode proje kilidi gerektirir)_ veya Unity Test Runner içinden çalıştırın.
2. Yalnızca hızlı doğrulama kapısını (**9 test**, ~12 sn, mevcut CSV'lere dokunmaz) çalıştırmak için:
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts/run_perf_benchmarks.ps1 -Category "Equivalence;BenchmarkSmoke;RegressionGate" -SkipAnalysis
   ```
3. Tüm 12 testi (eşdeğerlik, duman, regresyon kapısı, mikro ve 27 makro benchmark) + Python istatistiksel analiz ve 6 grafiği tek komutta çalıştırmak için:
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts/run_perf_benchmarks.ps1
   ```
4. Yalnızca mevcut ham CSV'lerden özet tabloları, Mann-Whitney U / Cliff's Delta testlerini ve grafikleri yeniden üretmek için:
   ```bash
   python analysis/analyze_performance.py
   ```

### 4.3. Sabit Deney Ortamı ve Parametreler

- **Donanım Profili (`results/hardware_info.json`):** Windows 11 (`10.0.26300`), Intel Core i7-11800H @ 2.30 GHz (16 iş parçacığı), 32 GB RAM (`32509 MB`), NVIDIA GeForce RTX 3070 Laptop GPU (`8018 MB`), Direct3D11, Unity `6000.6.7f1` (`WindowsEditor`, Mono), `vSyncCount = 0`, `targetFrameRate = -1`.
- **Deney Konfigürasyonu (`results/experiment_config.json`):**
  - Konfigürasyonlar: `V0_NoPool`, `V1_Original`, `V2_PoolAndGrid`
  - Yük Profilleri: `300`, `1000`, `2000` aktif düşman | Sabit Tohumlar: `42, 101, 202` ($N = 3$)
  - Süre: `2.0 sn` warm-up + `10.0 sn` ölçüm | `queriesPerFrame = 12`, `poolBurstPerFrame = 40`, `spatialGridCellSize = 3.0`

---

## 5. Özet Performans Sonuçları (1000 & 2000 Düşman — Makro Oyun Döngüsü)

| Konfigürasyon                             | Düşman |       Ort. FPS       |      %1 Low FPS      |       CPU (ms)       |       p99 (ms)        |     GC (KB/kare)     | 60 FPS Eşiği (p99 ≤ 16.67 ms) |
| :---------------------------------------- | :----: | :------------------: | :------------------: | :------------------: | :-------------------: | :------------------: | :---------------------------: |
| **`V0_NoPool`** _(Havuzsuz Alt Referans)_ |  1000  |        86.78         |        41.16         |        12.09         |        22.641         |        123.62        |            ❌ FAIL            |
| **`V1_Original`** _(Orijinal — Baseline)_ |  1000  |        79.21         |        38.65         |        13.29         |        24.474         |        113.64        |            ❌ FAIL            |
| **`V2_PoolAndGrid`** _(Optimize)_         |  1000  |      **130.60**      |      **61.36**       |       **8.28**       |      **15.383**       |      **10.96**       |            ✅ PASS            |
| **`V0_NoPool`** _(Havuzsuz Alt Referans)_ |  2000  |        36.93         |        20.23         |        27.77         |        44.786         |        221.15        |            ❌ FAIL            |
| **`V1_Original`** _(Orijinal — Baseline)_ |  2000  |        38.67         |        22.79         |        26.34         |        39.494         |        210.90        |            ❌ FAIL            |
| **`V2_PoolAndGrid`** _(Optimize)_         |  2000  | **67.48** _(+%82.7)_ | **28.86** _(+%42.7)_ | **16.39** _(-%41.0)_ | **25.636** _(-%42.8)_ | **11.26** _(-%94.9)_ |           ⚡ Stres            |

Tüm ham veriler (`results/perf_raw_frames.csv`, `perf_micro_*.csv`), istatistiksel test sonuçları (`results/perf_stats_tests.csv`) ve 6 PNG grafik (`results/figures/`) repo içinde yer almaktadır.
