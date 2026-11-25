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
| **Rol A — Performans & Optimizasyon (AS2)** | `feat/perf-pooling-grid` | Esnek başlangıç rehberi: **[`docs/PERFORMANCE_PLAN.md`](docs/PERFORMANCE_PLAN.md)** (`PoolRuntimeSO.cs`, `EnemySystem.cs`, `SpatialHashGrid.cs`, `Assets/Tests/Performance/*`) |
| **Rol B — İşlevsel Testler & Manuel Baseline (AS1)** | `feat/functional-tests` | Esnek başlangıç rehberi: **[`docs/FUNCTIONAL_TEST_PLAN.md`](docs/FUNCTIONAL_TEST_PLAN.md)** (`Assets/Tests/EditMode/*` & `PlayMode/*`, seeded bugs, manuel baseline) |
| **Ortak** | `main` | Python analiz scripti (`analysis/`), literatür taraması (≥6 kaynak, ≥3'ü son 5 yıldan), 6–7 sayfa Türkçe teknik rapor (`report/`), 10 dk sunum |

---

## 5. Git Branch ve Çakışma Önleme — 5 Altın Kural

Unity projelerinde *merge conflict* ve bozulma yaşamamak için (insan ve AI/MCP dahil) şu **5 altın kurala** uyalım:

1. **Aynı Unity sürümü:** İkimiz de tam olarak **Unity 6.6 (`6000.6.7f1`)** kullanalım.
2. **Kendi branch'inde çalış (`main`'e doğrudan yazma):** Her iki rolün branch'i GitHub'da **zaten hazır açılmıştır**. Yeni branch açmak yerine seçtiğin role göre doğrudan mevcut branch'e geç, işin bitince GitHub üzerinden `main`'e Pull Request (PR) aç:
   ```bash
   git fetch origin
   git checkout feat/functional-tests   # veya feat/perf-pooling-grid
   git pull
   ```
   ```bash
   git add .
   git commit -m "feat(tests): add movement and collision PlayMode tests"
   git push
   ```
3. **Orijinal oyun sahnelerini kaydetme (`Ctrl+S` yok!):** `Initialization.unity`, `MainMenu.unity`, `Game.unity` ve `GamePlay.unity` sahnelerini oynayıp inceleyebilirsin; ancak Unity kapatırken/sahne değiştirirken *"Save?"* diye sorarsa **Don't Save** de.
   - Otomatik işlevsel testler (`EditMode` / `PlayMode`) yeni `.unity` sahnesi gerektirmez; C# kodundan geçici test nesneleri/sahnesi kurar.
   - Performans testleri ayrı izole `BenchmarkArena.unity` sahnesini veya kodla oluşturulan sahneyi kullanır.
4. **Ortak yapılandırma dosyalarına ve diğer rolün dosyalarına dokunma:**
   - `Packages/manifest.json`, `ProjectSettings/*` ve tüm `.asmdef`/`.asmref` dosyaları **`main`'de sabitlenmiştir** (haberleşmeden değiştirme). *(Unity açılışta `ProjectSettings/` altında kendisi değişiklik yaparsa commit öncesi `git checkout -- survivors-roguelike-kit/ProjectSettings/` ile temizleyebilirsin.)*
   - **Rol A (Performans)** dosya sınırı: `PoolRuntimeSO.cs`, `EnemySystem.cs`, yeni `SpatialHashGrid.cs`, `Assets/Tests/Performance/*`, `scripts/*`, `analysis/*`.
   - **Rol B (İşlevsel Test)** dosya sınırı: `Assets/Tests/EditMode/*`, `Assets/Tests/PlayMode/*` *(ve kontrollü kusur bayrakları için gerekirse `PlayerMovement.cs`, `PlayerHit.cs`, `LevelManager.cs`, `SaveGame.cs` — `PoolRuntimeSO.cs` ve `EnemySystem.cs` dosyalarına dokunulmaz)*.
5. **Final performans CSV'leri tek sabit PC'de alınır:** Kodları her iki bilgisayar da geliştirip deneyebilir; rapora girecek final FPS / frame-time / GC CSV ölçümleri (V0 vs. V1 vs. V2) adil karşılaştırma için yalnızca **tek bir sabit bilgisayarda**, prize takılı, Yüksek Performans modunda ve arka plan uygulamaları kapalıyken alınıp `results/` klasörüne eklenir.

> **Rapor İçin Kısa Hatırlatma (Yapay Zekâ Beyanı):** Yönerge gereği proje raporunda kullanılan AI araçları/modeller, temel istemler ve yapılan insan düzeltmeleri beyan edilmelidir. Geliştirme sırasında hangi aracı/modeli ne için kullandığını kısaca not alman rapor yazarken işimizi çok kolaylaştırır.

*(Not: `.gitignore` sayesinde `Library/`, `Temp/`, `Logs/`, `.vscode/` klasörleri otomatik olarak hariç tutulur; hiçbir zaman push edilmez. AI/MCP ajanları için kurallar ayrıca repo kökündeki [`AGENTS.md`](AGENTS.md) dosyasında yer alır.)*
