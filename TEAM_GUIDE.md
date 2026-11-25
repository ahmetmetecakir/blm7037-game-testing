# Takım Çalışma, Kurulum ve MCP Rehberi (TEAM_GUIDE)

Bu rehber, projeyi GitHub'dan ilk kez çekip Unity 6.6 ve (isteğe bağlı) **MCP for Unity** ile sorunsuz çalışmaya başlaman için hazırlanmıştır.

---

## 1. Gereksinimler

1. **Git:** Kurulum kontrolü için terminalde `git --version`
2. **Unity Hub + Unity 6.6 (`6000.6.7f1`):**  
   > **Önemli:** Farklı bir Unity sürümüyle açarsan `ProjectVersion.txt` ve sahne/meta dosyalarında gereksiz değişiklikler oluşur. Lütfen tam olarak **`6000.6.7f1`** sürümünü kur.
3. *(İsteğe bağlı — AI/MCP ve veri analizi için)* **Python 3.10+** ve **`uv`** (`pip install uv`).

---

## 2. Projeyi Klonlama ve Unity'de Açma

```bash
git clone https://github.com/ahmetmetecakir/blm7037-game-testing.git
cd blm7037-game-testing
```

1. **Unity Hub → Add → Add project from disk** seçip repo içindeki **`survivors-roguelike-kit`** klasörünü göster.
2. Editör sürümü olarak **`6000.6.7f1`** seç ve aç *(ilk açılışta `Library/` oluşturulacağı için 1–2 dk sürebilir)*.
3. Açıldığında **Unity Version Control** sekmesi çıkarsa **"Create Workspace"e basma**; o sekmeyi sağ tıklayıp kapatabilirsin (Git + GitHub kullanıyoruz).
4. Oyunu test etmek için `Assets/RGame/RoguelikeKit/Scenes/Initialization.unity` sahnesini açıp **Play**'e bas.

---

## 3. (İsteğe Bağlı) AI Aracını Unity'ye MCP ile Bağlama

Projede **`MCP for Unity` (`com.coplaydev.unity-mcp`)** paketi `Packages/manifest.json` içinde **hazır kurulu** gelir; ayrıca paket indirmen gerekmez!

Kendi AI aracını (Antigravity, Cursor, Claude Desktop, VS Code Copilot vb.) açık Unity Editor'e canlı bağlamak istersen:

1. Sisteminde Python 3.10+ ve `uv` kurulu olduğundan emin ol:
   ```bash
   pip install uv
   uvx --version
   ```
2. Unity içinde üst menüden **Window → MCP for Unity → Toggle MCP Window** (`Ctrl+Shift+M`) aç.
   - **Yol A (En Kolay — Otomatik HTTP Local):** İlk açılışta **MCP Setup** penceresi çıkarsa kullandığın AI aracını seçip **Configure Selected** de → MCP penceresinde `Transport: HTTP Local` kalsın → **Start Server**'a bas → AI aracında MCP sunucularını yenile (**Refresh**).
   - **Yol B (Manuel Stdio):** Aracın `Stdio` kullanıyorsa MCP penceresinde `Transport: Stdio` seçip mavi **Start Session** butonuna bas (kırmızı `No Session` yeşile döner) ve AI aracının `mcp_config.json` dosyasında (Antigravity için `~/.gemini/config/mcp_config.json`) şu bloğun bulunduğundan emin ol:

```json
{
  "mcpServers": {
    "UnityMCP": {
      "command": "uvx",
      "args": [
        "--from",
        "mcpforunityserver",
        "mcp-for-unity",
        "--transport",
        "stdio"
      ]
    }
  }
}
```
> **Not:** Windows'ta `uvx` PATH'te görünmezse `"command"` alanına tam yol (`C:\\Users\\<KullaniciAdin>\\.local\\bin\\uvx.exe`) yazılabilir. Ayrıca aynı anda hem HTTP hem Stdio ayarını çakıştırmamak için tek bir transport seçmen yeterlidir.
3. AI aracında MCP sunucularını yenile (**Refresh**). Artık asistanın açık Unity sahnesini, Console'u ve Test Runner'ı doğrudan görebilir.

---

## 4. Önerilen Görev Dağılımı (Taslak — Birlikte Netleştirilebilir)

Proje **2 ana deney** üzerine kurulu olup iş yükü çakışmayacak şekilde iki role bölünebilir. Hangi rolü kimin alacağı ve kapsam detayları birlikte güncellenebilir:

| Rol (Esnek) | Önerilen Branch | Ana Dosyalar & Kapsam |
| :--- | :--- | :--- |
| **Rol A — Performans & Optimizasyon (AS2)** | `feat/perf-pooling-grid` | `PoolRuntimeSO.cs` (V0 pooling kapatma/açma + `IPoolR` cache), `EnemySystem.cs` + yeni `SpatialHashGrid.cs` (V2), `Assets/Tests/Performance/*`, `BenchmarkArena.unity`, tek sabit PC'de 27 performans koşumu (100/300/600 düşman × 3 tekrar) |
| **Rol B — İşlevsel Testler & Manuel Baseline (AS1)** | `feat/functional-tests` | `Assets/Tests/EditMode/*` ve `Assets/Tests/PlayMode/*` altında 16–20 otomatik işlevsel test (hareket, çarpışma/hasar, skor/XP, kayıt/yükleme + doğal bug testleri), ~15 dk kör manuel baseline yürütmesi, flakiness (5 tekrar) kaydı |
| **Ortak** | `main` | Python analiz scripti (`analysis/`), literatür taraması (≥6 kaynak, ≥3'ü son 5 yıldan), 6–7 sayfa Türkçe teknik rapor (`report/`), 10 dk sunum |

---

## 5. Git Branch ve Çakışma Önleme Kuralları

Unity projelerinde gereksiz *merge conflict* yaşamamak için sadece şu 4 kurala uyalım:

1. **`main` branch'ine doğrudan geliştirme yapma.** Seçtiğin role göre kendi branch'ini oluşturup orada çalış:
   ```bash
   git checkout main
   git pull origin main
   git checkout -b feat/functional-tests   # veya feat/perf-pooling-grid
   ```
2. **Orijinal oyun sahnelerine (`Game.unity`, `MainMenu.unity`, `Initialization.unity`) dokunma.**  
   - Performans testleri izole `BenchmarkArena.unity` sahnesinde çalışır.
   - İşlevsel PlayMode testleri kendi test sahnesinde veya kodla oluşturulan sahnede çalışır.
3. **`Packages/manifest.json` ve `.asmdef` dosyalarını** ortak haberleşmeden değiştirme (temel test altyapısı kurulduğunda `main`'de sabitlenecektir).
4. İşin bitince push edip GitHub üzerinden `main`'e Pull Request (PR) aç:
   ```bash
   git add .
   git commit -m "feat(tests): add movement and collision PlayMode tests"
   git push -u origin feat/functional-tests
   ```
   *(Not: `.gitignore` sayesinde `Library/`, `Temp/`, `Logs/`, `.vscode/` klasörleri otomatik olarak hariç tutulur; hiçbir zaman push edilmez.)*

---

## 6. Final Performans Ölçümü Kuralı

Performans scriptlerini her iki bilgisayar da geliştirip deneyebilir; **ancak rapora girecek final CSV ölçümleri** (V0 vs. V1 vs. V2) adil karşılaştırma için **tek bir sabit bilgisayarda**, prize takılı, Yüksek Performans modunda ve arka plan uygulamaları kapalıyken alınır ve `results/` klasörüne commit edilir.
