# Deney 1 sonuçları

Bu dosya `analiz.py` ile otomatik üretilmiştir. Ana ölçütler (kırmızı test, bot kural ihlali) önceden tanımlıdır; davranış metrikleri post-hoc, keşif amaçlı analizdir.

## 1. Hata tespit tablosu

| Hata | Alan | Değişiklik | Kırmızı testler | Bot kural ihlali | Bot ilk ihlal zamanı (oyun sn) | Bot davranış farkı |
|---|---|---|---|---|---|---|
| H02 | hareket | Oyuncu hızı çarpanı yarıya iniyor | yok | 0/20 | - | belirgin |
| H04 | hasar | Düşman ölüm koşulu <= yerine < | Dusman_Oldurulunce_Oldurme_Sayaci_Bir_Artar | 0/20 | - | belirgin |
| H05 | hasar | Düşman saldırı bekleme süresi 10 kat kısa | yok | 0/20 | - | belirgin |
| H06 | skor | Öldürme sayacı artmak yerine azalıyor | Dusman_Oldurulunce_Oldurme_Sayaci_Bir_Artar | 20/20 (sayac_azaldi) | ort. 5,34 (min 3,36, maks 11,02) | geçerli değil |
| H08 | XP | Kristal toplama mesafesi 10 kat küçük | Kristal_Toplaninca_XP_Beklenen_Kadar_Artar_Ve_Kristal_Kaybolur | 0/20 | - | gürültü içinde |
| H09 | XP | Mıknatıs menzili 10 kat küçük | yok | 0/20 | - | gürültü içinde |
| H10 | kayıt | SaveAttributes Curse alanını kopyalamıyor | Ozellikler_SaveGame_Ve_Json_Uzerinden_Gidis_Donus_Korunur | 0/20 | - | negatif kontrol |
| H11 | kayıt | WriteToFile .tmp dosyasına yazıyor | Dosyaya_Yazip_Okuyunca_Ayni_Icerik_Gelir<br>Dosya_Uzerinden_Kayit_Gidis_Donus_Tum_Alanlari_Korur<br>Dosya_Tasininca_Eski_Yer_Bosalir_Yeni_Yerde_Icerik_Ayni_Olur | 0/20 | - | negatif kontrol |

**Özet:** Senaryo testleri 8 hatanın 5'ini, bot (kural ihlali) 1'ini yakaladı. İkisi birlikte 1, yalnızca testler 4, yalnızca bot 0, hiçbiri 3 hatayı yakaladı.

## 2. Bot davranış metrikleri (post-hoc)

Eşleştirilmiş (aynı seed) karşılaştırma, baseline'a göre. Fark = sürüm − baseline. p: iki yönlü işaret testi.

| Sürüm | n | Ort. süre (sn) | Ort. öldürme | Oyuncu ölen koşu | Baseline'dan farklı seed | Süre farkı (sn) | p (süre) | Öldürme farkı | p (öldürme) | Değerlendirme |
|---|---|---|---|---|---|---|---|---|---|---|
| BASELINE | 20 | 18,31 | 5,15 | 17/20 | - | - | - | - | - | referans |
| H02 | 20 | 15,47 | 4,35 | 20/20 | 20/20 | -2,85 | <0,001 | -0,80 | 0,039 | belirgin |
| H04 | 20 | 16,95 | 3,35 | 18/20 | 20/20 | -1,36 | 0,041 | -1,80 | <0,001 | belirgin |
| H05 | 20 | 9,04 | 1,80 | 20/20 | 20/20 | -9,27 | <0,001 | -3,35 | <0,001 | belirgin |
| H06 | 20 | - | - | - | - | - | - | - | - | kural ihlali, koşu erken bitti |
| H08 | 20 | 18,28 | 5,15 | 17/20 | 8/20 | -0,04 | 0,219 | 0,00 | 0,688 | gürültü içinde |
| H09 | 20 | 18,13 | 4,80 | 17/20 | 10/20 | -0,18 | 0,727 | -0,35 | 0,070 | gürültü içinde |
| H10 | 20 | 18,11 | 4,90 | 17/20 | 10/20 | -0,21 | 0,727 | -0,25 | 0,219 | negatif kontrol |
| H11 | 20 | 18,10 | 4,95 | 17/20 | 6/20 | -0,21 | 0,125 | -0,20 | 0,125 | negatif kontrol |

## 3. Gürültü tabanı (negatif kontrol)

H10 ve H11 yalnızca kayıt kodunu değiştirdiği için botun yolunu etkilemez. Bu iki sürümün baseline'dan farkı, botun kendi değişkenliğini gösterir.

- Negatif kontrol ortalama farklarının en büyüğü: süre 0,21 sn, öldürme 0,25 adet.
- Değerlendirme kuralı: p < 0,05 ve |ortalama fark| > 2 × gürültü bandı ise `belirgin`; p < 0,05 (veya p < 0,10 ve büyük fark) ise `sınırda`; aksi halde `gürültü içinde`.

## 4. Botun tekrarlanabilirliği

Bot yolunu etkilemeyen veya etkisi gürültü içinde kalan sürümler arasında, tüm kolonlarda (süre, öldürme, ölüm, min. can) birebir aynı çıkan seed sayısı (20 üzerinden):

| | BASELINE | H08 | H09 | H10 | H11 |
|---|---|---|---|---|---|
| BASELINE | 20 | 12 | 10 | 10 | 14 |
| H08 | 12 | 20 | 9 | 10 | 12 |
| H09 | 10 | 9 | 20 | 15 | 14 |
| H10 | 10 | 10 | 15 | 20 | 11 |
| H11 | 14 | 12 | 14 | 11 | 20 |

İkili uyum 9-15/20 arasında: bot koşuları kısmen tekrarlanabilir; aynı seed zamanlama farklarından dolayı birkaç ayrık sonuçtan birine ulaşabiliyor. Bu nedenle tek bir sürüm koşusundaki küçük farklar hata kanıtı sayılmamalıdır.

Aynı kodla yapılan tekrar koşular (aynı sürüm, aynı seed'ler):

| Sürüm | n | Birebir aynı seed | Öldürme sayısı aynı seed | Ort. süre 1. / 2. koşu (sn) | Ort. öldürme 1. / 2. koşu |
|---|---|---|---|---|---|
| H02 | 20 | 8/20 | 18/20 | 15,47 / 15,39 | 4,35 / 4,35 |
| H05 | 20 | 16/20 | 19/20 | 9,04 / 9,04 | 1,80 / 1,75 |

## 5. Zaman karşılaştırması hakkında uyarı

- Senaryo testlerinde PlayMode'daki kırmızı testlerin süresi (yaklaşık 5 sn) testin içindeki 5 saniyelik bekleme üst sınırıyla belirlenir, gerçek tespit süresi değildir. EditMode testleri milisaniyeler içinde kırmızı olur.
- Botun ilk ihlal zamanı oyun saniyesi cinsindendir (sabit adımlı simülasyon). İki süre farklı birimlerdedir, doğrudan kıyaslanmamalıdır.

## 6. Üretilen şekiller

- `fig1_tespit_matrisi.png`: hata başına test ve bot sonucu
- `fig2_davranis_kutu.png`: sürüm başına süre ve öldürme dağılımı, gürültü bandı
- `fig3_ciftli_fark.png`: aynı seed için baseline'a göre fark
- `fig4_ihlal_zamani.png`: botun ilk kural ihlalini bulma zamanı
- `fig5_tekrarlanabilirlik.png`: sürümler arası birebir aynı seed sayısı
