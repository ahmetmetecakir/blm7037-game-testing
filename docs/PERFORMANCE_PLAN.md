# Rol A — Performans Optimizasyonu & Benchmark Başlangıç Rehberi (AS2 — Esnek Taslak)

> **Not:** Bu doküman başlangıç için hazırlanmış bir **öneri taslağıdır**. Yönergedeki çekirdek gereksinimleri *(aynı sabit donanımda tekrarlı FPS / frame-time yüzdelikleri ve kaynak kullanımı + baseline karşılaştırması)* koruduğun sürece yük profilleri, optimizasyon detayları ve grafik tercihlerini kendi fikirlerine göre güncelleyebilirsin.
>
> **Bir AI/LLM aracıyla çalışacaksan örnek başlangıç istemi:**  
> *"Read `AGENTS.md` and `docs/PERFORMANCE_PLAN.md` as a starting guide. Let's review the suggested design and start Step 1 on branch `feat/perf-pooling-grid`."*

---

## 0. Başlamadan Önce (2 Komut)

```bash
git checkout main
git pull origin main
git checkout -b feat/perf-pooling-grid
```

**Zaten hazır olanlar (`main`'de 0 hata ile doğrulandı — bunlara dokunmana gerek yok):**
- Unity sürümü: **`6000.6.7f1`**
- Performans test assembly'si hazır:
  - `survivors-roguelike-kit/Assets/Tests/Performance/GameTests.Performance.asmdef` (`RGame.Runtime` + `Unity.PerformanceTesting` bağlı)
- **Dokunulmayacak dosyalar (`AGENTS.md` kuralı):** `Assets/Tests/EditMode/*`, `Assets/Tests/PlayMode/*`, `PlayerMovement.cs`, `PlayerHit.cs`, `LevelManager.cs`, `SaveGame.cs`, `manifest.json`, `.asmdef` dosyaları ve orijinal `.unity` sahneleri (`Initialization.unity`, `Game.unity`, `MainMenu.unity`, `GamePlay.unity`).

---

## Adım 1: Üç Mimari Konfigürasyonun (V0 / V1 / V2) Kodlanması

Mevcut kod tabanında iki gerçek performans noktası belirlenmiştir:
1. `Assets/RGame/RSOFramework/Pool/PoolRuntimeSO.cs` — havuz açık geliyor; her `Request()`/`Return()` çağrısında `GetComponent<IPoolR>()` tekrar çağrılıyor ve `Return(null)` null-guard'dan önce patlıyor.
2. `Assets/RGame/RoguelikeKit/Scripts/System/Enemy/EnemySystem.cs` — `GetNearestEnemies()` her çağrıda tüm `_activeEnemies` listesini tarıyor ($O(N)$), kareköklü `Vector3.Distance` hesaplıyor, 2 yeni `List` (GC Allocation) üretiyor ve `Sort()` ($O(N \log N)$) çalıştırıyor; `RemoveEnemy()` da `List.Remove()` ($O(N)$).

### 1.1. `PoolRuntimeSO.cs` Güncellemeleri (V0 Baseline & V2 Cache)
- `public bool UsePooling = true;` (varsayılan `true` — oyun normal davranışını korur):
  - `false` iken (**V0 Baseline**): `Request(key)` doğrudan `Instantiate(prefab)`, `Return(obj)` doğrudan `Destroy(obj)` yapar.
- `public bool UseCachedPoolInterface = false;` (V2 için `true`):
  - `Dictionary<GameObject, IPoolR>` önbelleği ile her `Request`/`Return`'de tekrarlı `GetComponent<IPoolR>()` çağrısını kaldırır.
- Null-guard düzeltmesi (isteğe bağlı bayrakla orijinal davranış korunabilir): `if (obj == null) return;` kontrolünün `GetComponent<IPoolR>()` öncesine alınması.

### 1.2. Yeni Dosya: `SpatialHashGrid.cs` (`Assets/RGame/RoguelikeKit/Scripts/System/Enemy/SpatialHashGrid.cs`)
- Sabit hücre boyutlu (`cellSize = 3f`, ayarlanabilir) 2D **Spatial Hash Grid**:
  - `Clear()`, `Insert(BaseEnemy enemy)`, `Remove(BaseEnemy enemy)`, `Rebuild(IReadOnlyList<BaseEnemy> enemies)`
  - `QueryNearestNonAlloc(Vector3 position, float halfWidth, float halfHeight, int maxResults, List<BaseEnemy> resultBuffer)`
  - Kareköksüz `sqrMagnitude` mesafe hesabı, önceden ayrılmış (pre-allocated) buffer kullanımı (**0 byte GC Allocation**), sadece sorgu dikdörtgeninin kapsadığı hücreleri tarama.

### 1.3. `EnemySystem.cs` Güncellemeleri (V1 vs. V2 Anahtarı)
- `public bool UseSpatialGrid = false;` (varsayılan `false` = V1 orijinal davranış korunur):
  - `UseSpatialGrid == false`: Orijinal lineer tarama + `Sort()` (V1).
  - `UseSpatialGrid == true`: `SpatialHashGrid` + `GetNearestEnemiesNonAlloc(...)` (V2).
- `SyncSpatialGrid()` metodu (hareket eden düşmanların hücre konumlarını kare başına 1 kez güncellemek için).

**Doğrulama Kriteri (Adım 1 Bitişi):**
- Yeni eklenen bir `SpatialGridEquivalenceTests.cs` (`Assets/Tests/Performance/`) testi ile 50, 300 ve 600 rastgele düşman yerleşiminde V1 (`UseSpatialGrid = false`) ve V2 (`UseSpatialGrid = true`) sonuçlarının **birebir aynı en yakın 10 düşmanı** döndürdüğü doğrulanır!

---

## Adım 2: Otomatik Performans Telemetri (CSV Profiler) & Benchmark Paketi

Tüm dosyalar `survivors-roguelike-kit/Assets/Tests/Performance/` altına yazılır (orijinal oyun sahnelerine dokunulmaz; benchmark arenası C# kodundan deterministik kurulur!).

### 2.1. `BenchmarkTelemetry.cs` (Kare Bazlı CSV Logger)
`Unity.Profiling.ProfilerRecorder` kullanarak her karede şu sütunları toplar ve `results/perf_<mode>_<enemies>_seed<seed>.csv` (veya tek birleşik `results/perf_raw_frames.csv`) dosyasına yazar:
```csv
mode,enemy_count,seed,frame_index,frame_time_ms,fps,main_thread_ms,gc_alloc_bytes,used_memory_mb,query_time_ms
```
- **Ortam Sabitleme (Test Başında Zorunlu):**
  - `QualitySettings.vSyncCount = 0;`
  - `Application.targetFrameRate = -1;`
  - `UnityEngine.Random.InitState(seed);`

### 2.2. İki Seviyeli Ölçüm (`PerformanceBenchmarkTests.cs`)
1. **Mikro-Benchmark (İzole Sorgu & Havuz Ölçümü):**
   - `EnemySystem.GetNearestEnemies()` için 100 / 300 / 600 düşman üzerinde 200 tekrar sorgu → V1 vs. V2 saf CPU süresi (`ms`) ve GC Allocation (`bytes`) karşılaştırması → `results/perf_micro_query.csv`.
   - `PoolRuntimeSO` için 500 spawn/despawn döngüsü → V0 (`UsePooling=false`) vs. V1 (`UsePooling=true`) vs. V2 (`UseCachedPoolInterface=true`) → `results/perf_micro_pool.csv`.
2. **Makro-Benchmark (Tam Oyun Döngüsü — 27 Koşum, ~5–6 Dakika):**
   - **3 Konfigürasyon:**
     - `V0_NoPool`: `UsePooling = false`, `UseSpatialGrid = false`
     - `V1_Original`: `UsePooling = true`, `UseSpatialGrid = false`
     - `V2_PoolAndGrid`: `UsePooling = true`, `UseCachedPoolInterface = true`, `UseSpatialGrid = true`
   - **3 Yük Profili:** `100`, `300`, `600` aktif düşman + saniyede sabit otomatik yetenek/mermi + `DamagePopup` + `Exp` spawn/despawn döngüsü + `GetNearestEnemies` sorguları.
   - **3 Sabit Tohum ($N = 3$):** `seed = 42, 101, 202`
   - **Süre:** Her koşumda `2 sn` warm-up (kaydedilmez) + `10 sn` ölçüm.

---

## Adım 3: Tek Komutluk Çalıştırma & Python İstatistiksel Analiz

1. **`scripts/run_perf_benchmarks.ps1`:** Unity 6.6'yı `-runTests -testPlatform PlayMode -testAssembly GameTests.Performance` ile çalıştırıp NUnit XML + CSV verilerini `results/` altına toplar.
2. **`analysis/analyze_performance.py`:** Ham CSV'leri okuyup otomatik olarak şunları üretir:
   - Özet tablo (`results/perf_summary.csv`): her `(mode, enemy_count)` için **ortalama FPS, %1 low FPS, p50 / p95 / p99 frame-time (ms), Main Thread (ms), GC Allocation (KB/frame), Used Memory (MB)**.
   - İstatistiksel anlamlılık (`scipy.stats.mannwhitneyu` + Cliff's Delta etki büyüklüğü): V0 vs. V1 ve V1 vs. V2 karşılaştırmaları.
   - Rapora hazır PNG grafikler (`results/figures/`):
     - Düşman sayısına göre ortalama FPS & %1 low FPS çizgi grafiği
     - Frame-time (p50/p95/p99) boxplot/bar grafiği
     - Kare başına GC Allocation (KB/frame) karşılaştırması
     - Mikro-benchmark: $N = 100/300/600$ için `GetNearestEnemies` ölçekleme eğrisi (V1 vs. V2)

---

## Adım 4: Final Ölçüm & PR Kontrol Listesi

- [ ] Final CSV'ler **tek sabit PC'de** (prize takılı, Yüksek Performans güç modu, arka plan uygulamaları kapalı, `vSyncCount = 0`) alındı
- [ ] Donanım bilgileri (CPU, GPU, RAM, OS, Unity `6000.6.7f1`) `results/hardware_info.json` veya rapora kaydedildi
- [ ] `Assets/Tests/EditMode/*`, `Assets/Tests/PlayMode/*`, `manifest.json`, `.asmdef` ve orijinal `.unity` sahnelerinde değişiklik **yok** (`git status` ile doğrula)
- [ ] Unity Console: **0 error**
- [ ] `GameTests.Performance` (ve mevcut `EditMode`/`PlayMode` smoke testleri): **%100 Passed**
- [ ] `results/` CSV ve grafik dosyaları hazır
