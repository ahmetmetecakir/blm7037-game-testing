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
   Aynı sabit donanımda, artan düşman yükleri (**100, 300, 600 düşman**) ve sabit tohumlu tekrarlı koşumlar ($N = 3$, seed: `42, 101, 202`) altında üç mimari konfigürasyonun **ortalama FPS, %1 low FPS, frame-time (p50, p95, p99), Main Thread CPU süresi ve kare başına GC Allocation (KB/frame)** farkları:
   - **V0 (Baseline):** Pooling kapalı (`Instantiate`/`Destroy`), Spatial Grid yok
   - **V1 (Orijinal Kit):** Mevcut `PoolRuntimeSO` açık, `EnemySystem` lineer + `Sort()` ($O(N \log N)$)
   - **V2 (Optimize):** İyileştirilmiş Pooling (`IPoolR` önbellekleme) + **Spatial Hash Grid** + Zero-Alloc en yakın düşman sorgusu
3. **AS3 *(Opsiyonel)* — İşlevsel Eşdeğerlik:**  
   V0 → V1 → V2 optimizasyonları sırasında otomatik işlevsel test paketi sıfır davranış regresyonunu (%100 pass) doğrulayabilir mi?

---

## 3. Klasör Yapısı

```text
blm7037-game-testing/
├── survivors-roguelike-kit/   # Unity 6.6 (6000.6.7f1) oyun & UTF test projesi
├── scripts/                   # Tek komutluk test ve benchmark çalıştırma betikleri
├── analysis/                  # Python veri işleme, Mann-Whitney U / Cliff's Delta ve grafikler
├── results/                   # Ham NUnit XML, per-frame CSV ölçümleri ve üretilen grafikler
├── report/                    # Teknik rapor (5-10 sayfa) ve sunum dosyaları
├── TEAM_GUIDE.md              # Takım içi kurulum, MCP, branch ve iş bölümü rehberi
├── LICENSE                    # MIT Lisansı (orijinal atıf korunur)
└── README.md
```

---

## 4. Hızlı Başlangıç

1. **Unity 6.6 (`6000.6.7f1`)** sürümünü Unity Hub üzerinden kurun.
2. Repoyu klonlayın:
   ```bash
   git clone https://github.com/ahmetmetecakir/blm7037-game-testing.git
   ```
3. Unity Hub'da **Add → Add project from disk** ile `survivors-roguelike-kit` klasörünü açın.
4. Oyunu denemek için `Assets/RGame/RoguelikeKit/Scenes/Initialization.unity` sahnesini açıp **Play**'e basın.
5. Otomatik testleri çalıştırmak için Unity'de **Window → General → Test Runner** penceresini kullanın (veya `scripts/` altındaki CLI betiklerini çalıştırın).
