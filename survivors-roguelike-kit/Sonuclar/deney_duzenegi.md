# Deney düzeneği (rapora: "Yöntem ve deney düzeneği")

Deney 1'deki (işlevsel test ve bot) tüm koşular **aynı bilgisayarda** yapılmıştır. Deney 2 (performans) farklı bir bilgisayarda ölçülmüştür (Intel Core i7-11800H, 32 GB RAM, RTX 3070 Laptop, Windows 11); ayrıntılar raporda Tablo I'dedir. Aşağıdaki bilgiler Unity Performance Testing paketinin çıktısından alınmıştır.

## Donanım

| Bileşen         | Değer                           |
| --------------- | ------------------------------- |
| İşlemci         | AMD FX-8320, 8 çekirdek         |
| Ekran kartı     | AMD Radeon HD 7800 serisi       |
| Bellek          | yaklaşık 16 GB (16280 MB)       |
| İşletim sistemi | Windows 10 (10.0.19045), 64 bit |

## Yazılım

| Bileşen                                    | Sürüm                                                                                                                 |
| ------------------------------------------ | --------------------------------------------------------------------------------------------------------------------- |
| Unity Editor                               | 6000.6.7f1                                                                                                            |
| Unity Test Framework                       | 1.8.0                                                                                                                 |
| Unity Performance Testing                  | 6.6.0                                                                                                                 |
| Addressables                               | 2.11.2                                                                                                                |
| Input System                               | 1.20.1                                                                                                                |
| Localization                               | 1.5.13                                                                                                                |
| unity-mcp (CoplayDev)                      | 10.3.0                                                                                                                |
| Oyun                                       | Survivors Roguelike Kit (MIT lisanslı, github.com/Roo-Roo-Roo/survivors-roguelike-kit), kullanılan commit: `3f905381` |
| DOTween (Demigiant, oyunla birlikte gelen) | sürüm: 1.2.765                                                                                                        |

## Çalıştırma ortamı (Unity çıktısındaki oyuncu ayarları)

Windows Editor (PlayMode), Direct3D11, scripting backend Mono2x, renk uzayı Linear, 1920x1080 çözünürlük, 60 Hz ekran, Vsync değeri 1, anti-aliasing 2. Bu ayarlar yalnızca Deney 1 için geçerlidir; Deney 2 VSync kapalı ölçülmüştür.

## Deney 1 düzeneği

- Testler: 11 PlayMode senaryo testi (hareket, hasar, öldürme sayacı, XP, çarpışma), 9 EditMode kayıt testi (SaveGame, FileManager, AttributeSO). Ayrıca her pakette birer smoke test vardır (EditMode toplam 10, PlayMode 12 test); smoke testler hiçbir hata sürümünde kırmızı olmamıştır. Testler `tests-frozen` etiketiyle dondurulmuştur.
- Bot: her koşu 20 saniyelik oyun süresi, sabit adımlı (FixedUpdate) simülasyon; seed 1-20; yön kararları `System.Random(seed)` ile, oyun içi rastgelelik `Random.InitState(seed)` ile sabitlenir. Canlı düşman sayısı 6'nın altındaysa her 0,5 sn'de bir düşman doğurulur (en fazla 6 eş zamanlı düşman); her 0,5 sn'de otomatik silah simülasyonu uygulanır (menzil 7 birim, hasar 6). Kurallar: hata logu, geçersiz konum (300 birim), can sınırı, öldürme sayacının azalması.
- Hatalı sürümler: `tests-frozen` etiketinden açılan `bug/hNN-...` branch'leri, her biri tek satırlık değişiklik. Seçim: sabit tohumlu rastgele örnekleme (`hata_adaylari.md`).
- Analiz: `analiz.py` (pandas, numpy, matplotlib); eşleştirilmiş işaret testi, negatif kontrol (H10, H11) ile gürültü tabanı.

## Depo, etiketler ve branch'ler

- Depo: `blm7037-game-testing` (Unity projesi `survivors-roguelike-kit/` klasöründe).
- Etiketler: `baseline-v1` (hatasız oyun + kayıt testleri), `tests-v1` (işlevsel PlayMode testleri), `tests-frozen` (testler ve bot dondu; tüm hata branch'lerinin çıkış noktası).
- Hata branch'leri (hiçbiri main'e birleştirilmedi): `bug/h02-hiz`, `bug/h04-olum-siniri`, `bug/h05-saldiri-hizi`, `bug/h06-skor-azalir`, `bug/h08-kristal-mesafe`, `bug/h09-miknatis`, `bug/h10-kayit-alan`, `bug/h11-kayit-dosya` (adlar depodaki gerçek adlarla karşılaştırılmalıdır).
- Veriler: `Sonuclar/bot_tum_surumler.csv` (bot, 20 seed × sürüm; tekrar koşular `_tekrar` ekiyle), `Sonuclar/test_sonuclari.csv` (hata başına kırmızı testler), `Sonuclar/analiz/` (tablolar ve şekiller).
