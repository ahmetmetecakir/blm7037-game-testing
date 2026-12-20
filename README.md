# BLM7037 — Dijital Oyunların Otomatik İşlevsel ve Performans Testi

Marmara Üniversitesi **BLM7037 Yazılım Test Mühendisliği** Yüksek Lisans Dönem Projesi (Konu 21).

> **Takım arkadaşı mısın?** Kurulum, MCP bağlantısı, branch kuralları ve görev dağılımı için doğrudan **[TEAM_GUIDE.md](TEAM_GUIDE.md)** dosyasına geç.

---

## 1. Proje Özeti ve Hedef Oyun

Bu çalışmada açık kaynak bir Unity 2D *survivors-like* oyunu üzerinde uçtan uca **otomatik işlevsel test** (Unity Test Framework — EditMode & PlayMode) ve **otomatik performans/optimizasyon ölçüm sistemi** (Unity Performance Testing + `ProfilerRecorder` kare bazlı CSV telemetri + Python istatistiksel analiz) geliştirilmektedir.

- **Temel Alınan Açık Kaynak Oyun:** [`Roo-Roo-Roo/survivors-roguelike-kit`](https://github.com/Roo-Roo-Roo/survivors-roguelike-kit) (MIT Lisansı)
- **Sabitlenen Orijinal Commit:** `3f905381d73a34b516030528b8ef6743868b9e52` (orijinal motor: `6000.0.23f1`)
- **Test & Geliştirme Ortamı:** **Unity 6.6 (`6000.6.7f1`)** — Built-in Render Pipeline
- **Unity 6.6 Uyumluluk Notu:** Oyun runtime koduna dokunulmadan, yalnızca 6 Editor UI Toolkit dosyasında Unity 6.6'da kaldırılan `UxmlFactory`/`UxmlTraits` tanımları `[UxmlElement]` + `partial` sözdizimine güncellenmiştir.

---

## 2. Araştırma Soruları ve Deney Kurgusu

1. **AS1 — İşlevsel Otomasyon vs. Manuel Baseline:**  
   Unity Test Framework (EditMode & PlayMode) ile geliştirilen otomatik işlevsel test paketi (hareket, çarpışma/hasar, skor/XP, kayıt/yükleme), 8 kontrollü kusur (*seeded bugs*) ve hedef koddaki doğal kusurlar üzerinde manuel test baseline'ına kıyasla **doğru hata tespit oranı (TP/Recall)**, **yanlış alarm/kararsızlık (FP/Flakiness)** ve **yürütme süresi** açısından nasıl performans gösterir?
2. **AS2 — Performans Optimizasyonu (V0 vs. V1 vs. V2):**  
   Aynı sabit donanımda, artan düşman yükleri (**300, 1000, 2000 düşman**) ve sabit tohumlu tekrarlı koşumlar ($N = 3$, seed: `42, 101, 202`) altında üç mimari konfigürasyonun **ortalama FPS, %1 low FPS, frame-time (p50, p95, p99), Main Thread CPU süresi ve kare başına GC Allocation (KB/frame)** farkları:
   - **V0 (Baseline):** Pooling kapalı (`Instantiate`/`Destroy`), Spatial Grid yok
   - **V1 (Orijinal Kit):** Mevcut `PoolRuntimeSO` açık, `EnemySystem` lineer + `Sort()` ($O(N \log N)$)
   - **V2 (Optimize):** İyileştirilmiş Pooling (`IPoolR` önbellekleme) + **Spatial Hash Grid** + Zero-Alloc en yakın düşman sorgusu

---

## 3. Klasör Yapısı

```text
blm7037-game-testing/
├── survivors-roguelike-kit/   # Unity 6.6 (6000.6.7f1) oyun & UTF test projesi
├── scripts/                   # Tek komutluk test ve benchmark çalıştırma betikleri
├── analysis/                  # Python veri işleme, Mann-Whitney U / Cliff's Delta ve grafikler
├── results/                   # Per-frame CSV ölçümleri, istatistik çıktıları ve 6 PNG grafik
├── TEAM_GUIDE.md              # Takım içi kurulum, MCP, branch ve iş bölümü rehberi
├── LICENSE                    # MIT Lisansı (orijinal atıf korunur)
└── README.md
```

---

## 4. Hızlı Başlangıç ve Tekrarlanabilirlik

### 4.1. Kurulum
1. **Unity 6.6 (`6000.6.7f1`)** sürümünü Unity Hub üzerinden kurun.
2. Repoyu klonlayın:
   ```bash
   git clone https://github.com/ahmetmetecakir/blm7037-game-testing.git
   ```
3. Unity Hub'da **Add → Add project from disk** ile `survivors-roguelike-kit` klasörünü açın.
4. Oyunu denemek için `Assets/RGame/RoguelikeKit/Scenes/Initialization.unity` sahnesini açıp **Play**'e basın.
5. Otomatik testleri çalıştırmak için Unity'de **Window → General → Test Runner** penceresini kullanın.

### 4.2. Performans Test Otomasyonu ve Tek Komutla Tekrar Çalıştırma (Rol A)
`GameTests.Performance` derlemesi toplam **12 otomatik PlayMode testi** içerir: `BenchmarkSmoke` (1), `Equivalence` (6 — diferansiyel eşdeğerlik + `Return(null)`), `RegressionGate` (2 — canlı NUnit `60 FPS / p99 ≤ 16.67 ms` kapısı), `BenchmarkMicro` (2) ve `BenchmarkMacro` (1 — 27 koşum).

1. Bu proje (`survivors-roguelike-kit`) açık bir Unity Editor penceresindeyse kapatın *(batchmode proje kilidi gerektirir)* veya Unity Test Runner içinden çalıştırın.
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

| Konfigürasyon | Düşman | Ort. FPS | %1 Low FPS | CPU (ms) | p99 (ms) | GC (KB/kare) | 60 FPS Eşiği (p99 ≤ 16.67 ms) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **`V0_NoPool`** *(Havuzsuz Alt Referans)* | 1000 | 86.78 | 41.16 | 12.09 | 22.641 | 123.62 | ❌ FAIL |
| **`V1_Original`** *(Orijinal — Baseline)* | 1000 | 79.21 | 38.65 | 13.29 | 24.474 | 113.64 | ❌ FAIL |
| **`V2_PoolAndGrid`** *(Optimize)* | 1000 | **130.60** | **61.36** | **8.28** | **15.383** | **10.96** | ✅ PASS |
| **`V0_NoPool`** *(Havuzsuz Alt Referans)* | 2000 | 36.93 | 20.23 | 27.77 | 44.786 | 221.15 | ❌ FAIL |
| **`V1_Original`** *(Orijinal — Baseline)* | 2000 | 38.67 | 22.79 | 26.34 | 39.494 | 210.90 | ❌ FAIL |
| **`V2_PoolAndGrid`** *(Optimize)* | 2000 | **67.48** *(+%82.7)* | **28.86** *(+%42.7)* | **16.39** *(-%41.0)* | **25.636** *(-%42.8)* | **11.26** *(-%94.9)* | ⚡ Stres |

Tüm ham veriler (`results/perf_raw_frames.csv`, `perf_micro_*.csv`), istatistiksel test sonuçları (`results/perf_stats_tests.csv`) ve 6 PNG grafik (`results/figures/`) repo içinde yer almaktadır.
