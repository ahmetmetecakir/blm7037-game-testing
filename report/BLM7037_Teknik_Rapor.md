# Dijital Oyunların Otomatik İşlevsel ve Performans Testi

Ahmet Mete Çakır, *[Takım Arkadaşı Adı]*  
Marmara Üniversitesi — BLM7037 Yazılım Test Mühendisliği (2026–2027 Güz), Konu 21  
Hedef Oyun: `survivors-roguelike-kit` (MIT, `3f905381`, Unity `6000.6.7f1`) | Depo: https://github.com/ahmetmetecakir/blm7037-game-testing

## Özet

Bu çalışmada açık kaynaklı 2D bir *survivors-like* oyunu için Unity 6.6 üzerinde otomatik işlevsel ve performans test sistemi kurduk. İşlevsel test tarafında (AS1), *[ROL B TARAFINDAN DOLDURULACAK: 1–2 cümlelik özet]*. Performans tarafında (AS2), Unity Test Framework ve Unity Profiler (`ProfilerRecorder`) yardımıyla oyunun üç sürümünü (havuzsuz V0, orijinal V1 ve optimize V2) 300, 1000 ve 2000 düşman yüklerinde üç sabit tohumla karşılaştırdık. 1000 düşmanda V0 ve V1 60 FPS kabul sınırından kalırken V2 geçti; 2000 düşman stres yükünde ise V0 ve V1 36.9–38.7 FPS'e düşerken V2 67.5 FPS'te kaldı (V0'a göre +%82.7), CPU süresini %41.0 ve GC bellek yükünü %94.9 azalttı ($p < 0.001$).

**Anahtar Kelimeler—** oyun testi, Unity Test Framework, işlevsel test, performans testi, nesne havuzlama, uzamsal ızgara.

## I. Problem ve Araştırma Soruları

Oyun projelerinde testler hâlâ çoğunlukla oyunu elle oynayarak yapılıyor [1]. Bu yaklaşım her yeni sürümde ciddi zaman alıyor. Üstelik ekranda yüzlerce veya binlerce düşman varken oluşan FPS düşüşlerini, CPU darboğazlarını ve bellek sıçramalarını gözle sağlıklı biçimde ölçmek zorlaşıyor.

İşlevsel tarafta *[ROL B TARAFINDAN EKLENECEK: oyundaki temel mekanikler ve otomatik işlevsel test ihtiyacının 1–2 cümlelik özeti]*. Performans tarafında ise hedef aldığımız `survivors-roguelike-kit` kodunu incelediğimizde iki darboğaz ve bir gerçek hata fark ettik. En yakın düşmanı bulan `EnemySystem` sınıfı her çağrıda bütün düşmanları tek tek gezip yeni geçici listeler oluşturuyordu. Nesne havuzu (`PoolRuntimeSO`) ise her işlemde bileşen aramasını tekrarlıyor, ayrıca `Return(null)` çağrıldığında koruma olmadığı için boş referans hatası (`NullReferenceException`) veriyordu. Bu tespitlere göre iki araştırma sorusu belirledik:

- **AS1 (İşlevsel Test):** *Unity Test Framework ile yazılan otomatik işlevsel test paketi (hareket, çarpışma, skor/XP, kayıt/yükleme), kontrollü hata enjeksiyonu altında referans yaklaşıma göre hata tespiti, yanlış alarm ve süre açısından nasıl sonuç verir?*
- **AS2 (Performans Testi):** *Artan düşman yüklerinde (300, 1000, 2000) V0, V1 ve V2 sürümleri FPS, %1 low FPS, kare süresi (p50, p95, p99), CPU süresi ve kare başına GC bellek yükünü ne kadar iyileştirir; 60 FPS akıcılık sınırını (p99 ≤ 16.67 ms) karşılar mı?*

## II. İlgili Çalışmalar

Politowski vd. [1], oyunlarda test otomasyonunun önündeki temel engelleri test edilebilir mimari eksikliği, kararsız testler ve sonuçların tekrar üretilememesi olarak özetliyor.

> **[ROL B TARAFINDAN İŞLEVSEL TEST LİTERATÜRÜ EKLENECEK]** İşlevsel oyun testi ve hata enjeksiyonu alanında 2–3 güncel akademik kaynak Rol B tarafından eklenecektir.

Performans tarafında Tufano vd. [2], yalnızca ortalama FPS'e bakmanın yetmediğini, anlık düşüşlerin ve düşük yüzdelik değerlerin de izlenmesi gerektiğini vurguluyor. Nystrom [3], sık üretilip silinen nesnelerde Nesne Havuzlama (*Object Pool*) ve yakınlık sorgularında Uzamsal Bölümleme (*Spatial Partition*) kullanımının bellek ve tarama yükünü düşürdüğünü anlatıyor. Arcuri ve Briand [4] ise normal dağılmayan test ölçümlerinde t-testi yerine parametrik olmayan Mann-Whitney U testini öneriyor.

## III. Yöntem ve Deney Düzeneği

### A. Hedef Oyun ve İş Bölümü

Sonuçların tekrarlanabilmesi için MIT lisanslı `survivors-roguelike-kit` oyununun belirli bir sürümünü (`3f905381`) sabitleyip Unity `6000.6.7f1` üzerinde çalıştırdık. Oyunun kendi sahnelerine dokunmadan iki araştırma sorusunu ekip içinde paylaştırdık: işlevsel testler (AS1) ve performans ölçümleri (AS2) ayrı Git dallarında, ayrı test klasörlerinde ve her rolün kendi bilgisayarında bağımsız olarak yürütüldü.

### B. İşlevsel Test Düzeneği (AS1)

> **[ROL B TARAFINDAN DOLDURULACAK]** Test ortamı/bilgisayarı, EditMode/PlayMode işlevsel test sınıfları, kontrollü hata enjeksiyonu kurgusu, baseline karşılaştırması ve tekrar sayıları.

### C. Performans Test Düzeneği ve Optimizasyon (AS2)

Sürümleri adil biçimde kıyaslayabilmek için aynı oyun kodu üzerinde üç mod tanımladık:

- **V0 (Havuzsuz Alt Referans):** Nesne havuzu kapalıdır; her istekte yeni nesne yaratılır ve silinir.
- **V1 (Orijinal Oyun — Mevcut Baseline):** Oyunun kendi havuzu ve tüm düşmanları gezen hedefleme kodu çalışır.
- **V2 (Önbellekli Havuz + Uzamsal Izgara):** Havuzda her işlemde bileşeni tekrar aramak yerine bir kez bulup bellekte tuttuk. Haritayı 3.0 birimlik karelere böldük (`SpatialHashGrid`) ve yeni liste üretmeden yalnızca yakın kareleri taradık. Ayrıca `Return(null)` hatasını düzelttik.

Oyunu normal oynayarak ölçüm almak her denemede farklı sonuç vereceği için izole bir test arenası kurduk. Test kuluçkası (*test harness*) görevindeki `ArenaContext` sahneyi kodla hazırlayıp temizliyor, sade taklit düşman nesneleri (*stub*) ise animasyon ve yapay zekâ gürültüsünü dışarıda bırakıyor. 300 düşmanı normal, 1000'i yüksek (kabul sınırı), 2000'i ise ağır stres yükü seçtik. Toplam 12 PlayMode testi yazdık: 9'u doğrulama (1 duman, 6 eşdeğerlik/onay, 2 otomatik kabul kriteri), 3'ü ise CSV kaydı alan performans testidir (Tablo I).

| Parametre | Değer |
| :--- | :--- |
| Donanım ve Yazılım | Intel Core i7-11800H, 32 GB RAM, RTX 3070 Laptop; Windows 11, Unity `6000.6.7f1` |
| Sabit Koşullar | Performans bilgisayarı (AS2), prize takılı, VSync kapalı, FPS sınırı yok; her test arasında `GC.Collect` bellek temizliği |
| Yük ve Tekrar | 3 sürüm (V0, V1, V2) × 3 yük (300 normal, 1000 yüksek, 2000 stres) × 3 tohum (42, 101, 202) = 27 koşum |
| Ölçüm ve Otomasyon | Her koşum 2 sn ısınma + 10 sn ölçüm (25.652 kare); `run_perf_benchmarks.ps1` ve `analyze_performance.py` |

*TABLO I: Performans Deney Ortamı ve Tekrarlanabilirlik Parametreleri (AS2)*

## IV. Veriler ve Metrikler

İşlevsel test tarafında (AS1), *[ROL B TARAFINDAN DOLDURULACAK: hata tespit oranı, yanlış alarm ve çalışma süresi metrikleri]*.

Performans tarafında (AS2), her karede zaman davranışını (ortalama FPS, %1 low FPS ve p50/p95/p99 kare süreleri) ve kaynak kullanımını (`ProfilerRecorder` üzerinden ana iş parçacığı CPU süresi, kare başına oluşan geçici GC belleği ve toplam RAM) kaydettik. Kabul kriteri olarak standart 60 FPS akıcılık sınırını (p99 ≤ 16.67 ms) aldık; CPU, GC ve RAM ölçümlerini ise FPS düşüşünün kök nedenini belirlemek için izledik. Normal dağılmayan verileri Mann-Whitney U testiyle doğruladık.

## V. Bulgular

### A. İşlevsel Test Bulguları (AS1)

> **[ROL B TARAFINDAN DOLDURULACAK]** Temiz sürüm (baseline) sonuçları, yanlış alarm analizi, enjekte edilen hatalarda tespit oranı ve çalışma süresi karşılaştırması.

### B. Performans Testi ve Optimizasyon Bulguları (AS2)

9 doğrulama testi (6 eşdeğerlik/onay, 1 duman, 2 kabul kriteri) ve 2 mikro ölçüm testi toplam 15.9 saniyede hatasız geçti. Bu testler V2'nin eski V1 ile aynı en yakın 10 düşmanı bulduğunu, `Return(null)` hatasının kapandığını ve 1000 düşmanda V2'nin 60 FPS sınırını geçerken V0'ın kaldığını doğruladı. Hedefleme ve havuz kodlarını ayrı ayrı test ettiğimizde ise 2000 düşmanda tek bir hedefleme sorgusu (ızgara güncellemesi dahil, V1 → V2) 0.60 ms'den 0.15 ms'ye (-%74), 25 nesnelik havuz alma-iade döngüsü (V0 → V2) 0.81 ms'den 0.23 ms'ye (-%71) indi.

| Sürüm | Düşman | Ort. FPS | %1 Low | CPU (ms) | p99 (ms) | GC (KB) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| V0 (Havuzsuz) | 300 | 139.3 | 60.7 | 7.56 | 14.48 | 50.8 |
| V1 (Orijinal) | 300 | 150.2 | 54.6 | 7.08 | 15.47 | 40.6 |
| V2 (Havuz + Izgara) | 300 | **181.2** | **67.9** | **5.95** | **12.22** | **10.7** |
| V0 (Havuzsuz) | 1000 | 86.8 | 41.2 | 12.09 | 22.64 | 123.6 |
| V1 (Orijinal) | 1000 | 79.2 | 38.7 | 13.29 | 24.47 | 113.6 |
| V2 (Havuz + Izgara) | 1000 | **130.6** | **61.4** | **8.28** | **15.38** | **11.0** |
| V0 (Havuzsuz) | 2000 | 36.9 | 20.2 | 27.77 | 44.79 | 221.2 |
| V1 (Orijinal) | 2000 | 38.7 | 22.8 | 26.34 | 39.49 | 210.9 |
| V2 (Havuz + Izgara) | 2000 | **67.5** | **28.9** | **16.39** | **25.64** | **11.3** |

*TABLO II: Makro Oyun Döngüsü Yük (300–1000) ve Stres (2000) Testi Sonuçları (3 Tohum Birleşik)*

![Kare Süresi Yüzdelikleri](../results/figures/fig_macro_frametime_percentiles.png)
*Şekil 1. Düşman yüküne göre p50, p95 ve p99 kare süreleri (kesikli çizgi: 60 FPS = 16.67 ms sınırı).*

Tablo II ve Şekil 1 darboğazın yüksek yükte nasıl büyüdüğünü açıkça gösteriyor. 1000 düşmanda hem V0 (p99 = 22.64 ms) hem de orijinal V1 (p99 = 24.47 ms) 60 FPS kare süresi sınırından (16.67 ms) kalırken, V2 (130.6 FPS, p99 = 15.38 ms) sınırı rahatça geçti ve GC yükünü 113.6–123.6 KB'den 11.0 KB'ye çekti. 2000 düşman stres yükünde ise V0 (36.9 FPS) ve orijinal V1 (38.7 FPS) 40 FPS'in altına çökerken, V2 ortalama 67.5 FPS ile 60 FPS üstünde kaldı (V0'a göre +%82.7, V1'e göre +%74.5); V0'a göre CPU süresini 27.77 ms'den 16.39 ms'ye (-%41.0), Editör yüküyle 16.67 ms'yi aşan p99'u ise 44.79 ms'den 25.64 ms'ye (-%42.8) indirdi.

![Kare Başına GC Bellek Yükü](../results/figures/fig_macro_gc_allocation.png)
*Şekil 2. Kare başına çöp toplayıcı (GC) bellek yükü karşılaştırması.*

Şekil 2 iki iyileştirmenin etkisini ayrı ayrı gösteriyor: 2000 düşmanda sadece havuzlama (V0 → V1) GC yükünü %4.6 düşürürken (221.2 → 210.9 KB), uzamsal ızgara ile (V1 → V2) %94.7 daha azalarak 11.3 KB/kareye indi (V0'a göre -%94.9). Ölçümler darboğazın GPU veya RAM değil doğrudan CPU ve GC olduğunu gösteriyor: 2000 düşmanda hedefleme 8.35 ms'den 1.65 ms'ye (-%80) iniyor ve RAM 841–889 MB aralığında sabit kalıyor (V2, V0'dan 3.9 MB az). Mann-Whitney U testine göre 1000 ve 2000 düşmandaki tüm V2 karşılaştırmalarında FPS, kare süresi, sorgu süresi ve GC farkları anlamlı çıktı ($p < 0.001$; `results/perf_stats_tests.csv`).

## VI. Sınırlılıklar ve Etik

Performans ölçümlerini (AS2) tek bir dizüstü bilgisayarda Unity Editörü içinde aldık. Ölçüm aracının kendi ek yükü (prob etkisi) ve Editör çalışma ortamı mutlak FPS değerlerini derlenmiş oyuna göre bir miktar düşürebiliyor; ancak tüm sürümleri aynı ortamda ölçtüğümüz için aralarındaki karşılaştırma adil kalıyor. Ayrıca test arenasında animasyon ve yapay zekâ kapalı olduğu için gerçek oyunda V0 ve V1'in tıkanması daha düşük düşman sayılarında başlayacaktır. İşlevsel test tarafında (AS1), *[ROL B TARAFINDAN EKLENECEK: işlevsel test sınırlılıkları]*. Çalışmada insan katılımcı ya da kişisel veri kullanmadık; tüm testleri MIT lisanslı açık kaynak kod üzerinde kendi yerel ortamlarımızda yürüttük.

## VII. Sonuç ve Gelecek Çalışmalar

AS1 tarafında *[ROL B TARAFINDAN DOLDURULACAK: 1–2 cümlelik sonuç]*. AS2 tarafında kurduğumuz otomatik performans test sistemi, havuz önbellekleme ve uzamsal ızgara iyileştirmelerinin 1000 düşmanda 60 FPS kabul sınırını sağladığını, 2000 düşman stres yükünde ise V0 ve orijinal V1'in 36.9–38.7 FPS'e düştüğü yerde V2'nin 67.5 FPS ve V1'e göre %94.7 (V0'a göre %94.9) daha az GC yüküyle oyunu ayakta tuttuğunu gösterdi. İleride ölçümleri derlenmiş oyun (`.exe` / *standalone build*) üzerinde tekrarlamayı ve testleri GitHub Actions'a eklemeyi planlıyoruz.

## Kaynakça

[1] C. Politowski, Y.-G. Guéhéneuc, and F. Petrillo, "Towards automated video game testing: Still a long way to go," in *Proc. IEEE/ACM 6th Int. Workshop on Games and Software Engineering (GAS)*, 2022, pp. 37–43. doi: 10.1145/3524494.3527627.

[2] R. Tufano, S. Scalabrino, L. Pascarella, E. Aghajani, R. Oliveto, and G. Bavota, "Using reinforcement learning for load testing of video games," in *Proc. 44th Int. Conf. on Software Engineering (ICSE)*, 2022. doi: 10.1145/3510003.3510625.

[3] R. Nystrom, *Game Programming Patterns*. Genever Benning, 2014, ISBN: 978-0-9905829-0-8.

[4] A. Arcuri and L. Briand, "A hitchhiker's guide to statistical tests for assessing randomized algorithms in software engineering," *Software Testing, Verification and Reliability*, vol. 24, no. 3, pp. 219–250, 2014. doi: 10.1002/stvr.1486.

[5] *[ROL B TARAFINDAN İŞLEVSEL TEST KAYNAKLARI EKLENECEK — toplam ≥5 kaynak ve ≥3 son 5 yıl şartı için 1–2 güncel makale yeterlidir.]*

## Ek A: Yapay Zekâ Kullanım Beyanı

- **Modeller ve İstemler:** Google Antigravity IDE üzerinde Gemini modelleri ve `MCP for Unity`; kod inceleme, test/ızgara taslağı, analiz betiği ve rapor sadeleştirme istemleriyle kullanıldı.
- **İnsan Düzeltmeleri ve Sınırlılıklar:** Üretilen ağır teknik ifadeler ve ilk yük seviyeleri (100–600 düşman) ekipçe düzeltilerek 300–2000 düşmana çıkarıldı ve 1000 düşman kabul sınırı belirlendi.
- **Bağımsız Doğrulama:** Performans testleri (AS2) kendi bilgisayarımızda koşuldu; AS2 sayıları doğrudan `results/` CSV dosyalarından doğrulandı (*[ROL B: AS1 doğrulama notu]*).
