# BLM7037 — Dijital Oyunların Otomatik İşlevsel ve Performans Testi

Marmara Üniversitesi BLM7037 Yazılım Test Mühendisliği Yüksek Lisans Dönem Projesi (Konu 21).

**Ekip:** Ahmet Mete Çakır (performans testi, AS2) · Ali Umur Kucur (işlevsel test, AS1)

> Takım içi kurulum, MCP bağlantısı, branch kuralları ve görev dağılımı için: [TEAM_GUIDE.md](TEAM_GUIDE.md)

## 1. Proje Özeti ve Hedef Oyun

Bu çalışmada açık kaynaklı bir Unity 2D survivors-like oyunu üzerinde iki otomatik test sistemi kuruldu:

- **İşlevsel test (AS1):** Unity Test Framework ile EditMode ve PlayMode senaryo testleri, rastgele oynayan bir bot ve kontrollü hata enjeksiyonu.
- **Performans testi (AS2):** Unity Performance Testing, `ProfilerRecorder` ile kare bazlı CSV kaydı ve Python ile istatistiksel analiz.

| | |
|---|---|
| Temel alınan oyun | [Roo-Roo-Roo/survivors-roguelike-kit](https://github.com/Roo-Roo-Roo/survivors-roguelike-kit) (MIT Lisansı) |
| Sabitlenen orijinal commit | `3f905381d73a34b516030528b8ef6743868b9e52` (orijinal motor: `6000.0.23f1`) |
| Test ve geliştirme ortamı | Unity 6.6 (`6000.6.7f1`), Built-in Render Pipeline |

**Unity 6.6 uyumluluk notu:** Sürüm geçişinde oyunun çalışma zamanı koduna dokunulmadı. Yalnızca 6 Editor UI Toolkit dosyasında, Unity 6.6'da kaldırılan `UxmlFactory`/`UxmlTraits` tanımları `[UxmlElement]` + `partial` sözdizimine güncellendi.

## 2. Araştırma Soruları

**AS1 (İşlevsel test):** Otomatik işlevsel test paketi (hareket, çarpışma/hasar, skor/XP, kayıt/yükleme), kontrollü hata enjeksiyonu altında referans yönteme (rastgele oynayan bot) göre hata tespiti, yanlış alarm ve süre açısından nasıl sonuç verir?

**AS2 (Performans testi):** Artan düşman yüklerinde (300, 1000, 2000) ve üç sabit tohumda (42, 101, 202) aşağıdaki üç sürüm FPS, %1 low FPS, kare süresi (p50, p95, p99), CPU süresi ve kare başına GC yükü açısından nasıl farklılaşır; 60 FPS sınırını (p99 ≤ 16.67 ms) karşılar mı?

- **V0:** Nesne havuzu kapalı (`Instantiate`/`Destroy`), uzamsal ızgara yok
- **V1 (orijinal oyun):** Mevcut `PoolRuntimeSO` açık, `EnemySystem` tüm düşmanları gezip sıralıyor
- **V2 (optimize):** Önbellekli havuz + uzamsal ızgara (Spatial Hash Grid) + yeni liste üretmeyen en yakın düşman sorgusu

## 3. Sonuç Özeti

**AS1: bilerek eklenen 8 hatanın tespiti**

| Yöntem | Yakalanan hata | Hatasız sürümde yanlış alarm |
|---|---|---|
| Senaryo testleri (11 PlayMode + 9 EditMode) | **5/8** | 0 (PlayMode, 10 koşu) |
| Rastgele bot (genel kural ihlali) | **1/8** | 0 (20 koşu) |

Hız, saldırı sıklığı ve mıknatıs menzilini bozan üç hatayı (H02, H05, H09) iki yöntem de kaçırdı.

**AS2: p99 kare süresi ve ortalama FPS**

| Düşman | V0 | V1 | V2 |
|---|---|---|---|
| 1000 | 22.64 ms / 86.8 FPS | 24.47 ms / 79.2 FPS | **15.38 ms / 130.6 FPS** |
| 2000 | 44.79 ms / 36.9 FPS | 39.49 ms / 38.7 FPS | **25.64 ms / 67.5 FPS** |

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

| | AS1 | AS2 |
|---|---|---|
| İşlemci | AMD FX-8320 | Intel Core i7-11800H |
| Bellek | 16 GB | 32 GB |
| Ekran kartı | Radeon HD 7800 serisi | RTX 3070 Laptop |
| İşletim sistemi | Windows 10 | Windows 11 |

## 7. Branch ve Etiketler

| Ad | İçerik |
|---|---|
| `main` | Teslim edilen son hal |
| `feat/functional-tests` | AS1 geliştirme dalı |
| `feat/perf-pooling-grid` | AS2 geliştirme dalı |
| `bug/h02-…` – `bug/h11-…` | Her birinde tek satırlık hata bulunan 8 dal. **Bilerek `main`'e birleştirilmemiştir.** |
| `baseline-v1` (etiket) | Hatasız oyun + kayıt testleri |
| `tests-v1` (etiket) | İşlevsel PlayMode testleri eklendi |
| `tests-frozen` (etiket) | Testler ve bot donduruldu; hata dallarının çıkış noktası |
| `deney1-sonuclar` (etiket) | AS1 sonuçları ve analizi |

## 8. Lisans, Atıflar ve Yapay Zekâ Kullanımı

- Oyun: Survivors Roguelike Kit, MIT Lisansı. Özgün telif notu `LICENSE` dosyasında korunur.
- DOTween (Demigiant) oyunla birlikte gelir ve kendi lisansına tabidir.
- Geliştirme, analiz ve rapor yazımında yapay zekâ araçları kullanıldı (AS1: Claude; AS2: Google Antigravity üzerinde Gemini, MCP for Unity). Ayrıntılı beyan raporun Ek A bölümündedir.
- Çalışmada insan katılımcı veya kişisel veri kullanılmadı.
