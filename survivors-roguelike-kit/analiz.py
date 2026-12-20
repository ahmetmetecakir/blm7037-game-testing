#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
BLM7037 - Deney 1 analizi: senaryo testleri ve rastgele bot, bilerek eklenen hatalar karşısında.

Kullanım (proje kökünden):
    python analiz.py [bot_csv] [test_csv] [cikti_klasoru]

Varsayılanlar:
    bot_csv  = Sonuclar/bot_tum_surumler.csv
    test_csv = Sonuclar/test_sonuclari.csv
    cikti    = Sonuclar/analiz

Gerekli paketler: pandas, numpy, matplotlib
    pip install pandas numpy matplotlib

Üretilen dosyalar (cikti klasörü):
    sonuc_tablosu.md            rapora uygun Türkçe tablolar
    ozet_davranis.csv           sürüm başına bot davranış metrikleri
    tespit_matrisi.csv          hata başına test ve bot sonucu
    tekrarlanabilirlik.csv      sürümler arası birebir aynı seed sayıları
    fig1_tespit_matrisi.png ... fig5_tekrarlanabilirlik.png

Yöntem notları
- Ana ölçüt: kural ihlali (bot) ve kırmızı test (senaryo testleri). Bunlar önceden tanımlıdır.
- Davranış metrikleri (süre, öldürme sayısı) post-hoc, keşif amaçlı analizdir.
- Gürültü tabanı: bot yolunu etkilemeyen hatalar (NEGATIF_KONTROL) baseline ile karşılaştırılır.
- İşaret testi: aynı seed'ler eşleştirilir, eşit çiftler atılır, iki yönlü kesin binom testi.
"""
import os
import sys
from math import comb

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import pandas as pd

BOT_CSV = sys.argv[1] if len(sys.argv) > 1 else "Sonuclar/bot_tum_surumler.csv"
TEST_CSV = sys.argv[2] if len(sys.argv) > 2 else "Sonuclar/test_sonuclari.csv"
CIKTI = sys.argv[3] if len(sys.argv) > 3 else "Sonuclar/analiz"

BASELINE = "baseline"
TEKRAR_EKI = "_tekrar"            # aynı kodla ikinci koşu: surum adı <ad>_tekrar (örn. h02_tekrar)
NEGATIF_KONTROL = ["h10", "h11"]   # kayıt kodu: botun yolunu etkilemez
KARSILASTIRMA_METRIKLERI = ["sure_sn", "oldurme"]
ESIT_KOLONLAR = ["sure_sn", "oldurme", "oyuncu_oldu", "min_hp"]

RENK_BASELINE = "#607d8b"
RENK_KONTROL = "#64b5f6"
RENK_HATA = "#ef6c00"
RENK_IYI = "#66bb6a"
RENK_KOTU = "#e57373"
RENK_GRI = "#cfd8dc"
RENK_SARI = "#ffd54f"

plt.rcParams.update({"font.family": "DejaVu Sans", "axes.spines.top": False, "axes.spines.right": False})


# ---------------------------------------------------------------------------------------------
# yardımcılar
# ---------------------------------------------------------------------------------------------
def isaret_testi(a, b):
    """İki yönlü işaret testi. Dönüş: (eşit olmayan çift sayısı, a<b sayısı, p)."""
    d = [x - y for x, y in zip(a, b) if x != y]
    n = len(d)
    if n == 0:
        return 0, 0, 1.0
    k = sum(1 for v in d if v < 0)
    kk = min(k, n - k)
    p = min(1.0, 2 * sum(comb(n, i) for i in range(kk + 1)) / 2 ** n)
    return n, k, p


def fmt_p(p):
    return "<0,001" if p < 0.001 else f"{p:.3f}".replace(".", ",")


def virgul(x, n=2):
    return f"{x:.{n}f}".replace(".", ",")


def oku_bot(yol):
    df = pd.read_csv(yol, sep=None, engine="python", encoding="utf-8-sig")
    df.columns = [c.strip() for c in df.columns]
    df["surum"] = df["surum"].astype(str).str.strip()
    for c in ["sure_sn", "ihlal_zamani_sn", "oldurme", "oyuncu_oldu", "min_hp", "seed"]:
        df[c] = pd.to_numeric(df[c], errors="coerce")
    df["kural"] = df["kural"].fillna("").astype(str)
    yinelenen = df[df.duplicated(["surum", "seed"], keep=False)]
    if not yinelenen.empty:
        sys.exit("HATA: şu sürümlerde aynı seed birden fazla satırda var: "
                 + ", ".join(sorted(yinelenen.surum.unique()))
                 + "\nİkinci koşunun satırlarında surum adını '<ad>_tekrar' yap (örn. h02_tekrar) ya da o satırları sil.")
    return df.sort_values(["surum", "seed"]).reset_index(drop=True)


def surum_sirasi(df):
    diger = sorted(s for s in df["surum"].unique() if s != BASELINE)
    return [BASELINE] + diger


# ---------------------------------------------------------------------------------------------
# hesaplar
# ---------------------------------------------------------------------------------------------
def davranis_ozeti(df, surumler):
    ref = df[df.surum == BASELINE].set_index("seed").sort_index()
    ihlalli = set(df.loc[df.sonuc == "ihlal", "surum"].unique())  # koşu erken bittiği için süre/öldürme anlamsız

    # gürültü bandı: negatif kontrollerin ortalama farklarının en büyüğü
    bant = {m: 0.0 for m in KARSILASTIRMA_METRIKLERI}
    for v in NEGATIF_KONTROL:
        d = df[df.surum == v].set_index("seed").sort_index()
        if d.empty:
            continue
        ortak = ref.index.intersection(d.index)
        for m in KARSILASTIRMA_METRIKLERI:
            bant[m] = max(bant[m], abs((d.loc[ortak, m] - ref.loc[ortak, m]).mean()))

    satirlar = []
    for v in surumler:
        d = df[df.surum == v].set_index("seed").sort_index()
        ortak = ref.index.intersection(d.index)
        s = {
            "surum": v,
            "n": len(d),
            "ihlal_seed": int((d.sonuc == "ihlal").sum()),
            "ort_sure": d["sure_sn"].mean(),
            "sd_sure": d["sure_sn"].std(ddof=1),
            "ort_oldurme": d["oldurme"].mean(),
            "sd_oldurme": d["oldurme"].std(ddof=1),
            "oyuncu_oldu": int(d["oyuncu_oldu"].sum()),
            "davranis_gecerli": v not in ihlalli,
        }
        s["farkli_seed"] = int((d.loc[ortak, ESIT_KOLONLAR] != ref.loc[ortak, ESIT_KOLONLAR]).any(axis=1).sum()) if v != BASELINE else 0
        for m, kisa in (("sure_sn", "sure"), ("oldurme", "oldurme")):
            if v == BASELINE or v in ihlalli:
                s[f"fark_{kisa}"] = np.nan
                s[f"p_{kisa}"] = np.nan
                s[f"az_{kisa}"] = np.nan
                continue
            n, k, p = isaret_testi(d.loc[ortak, m].tolist(), ref.loc[ortak, m].tolist())
            s[f"fark_{kisa}"] = (d.loc[ortak, m] - ref.loc[ortak, m]).mean()
            s[f"p_{kisa}"] = p
            s[f"az_{kisa}"] = k
        satirlar.append(s)

    tablo = pd.DataFrame(satirlar)

    def sinif(satir):
        v = satir["surum"]
        if v == BASELINE:
            return "referans"
        if v in NEGATIF_KONTROL:
            return "negatif kontrol"
        if satir["ihlal_seed"] > 0:
            return "kural ihlali"
        en_iyi = "gürültü içinde"
        for kisa, m in (("sure", "sure_sn"), ("oldurme", "oldurme")):
            p, f = satir[f"p_{kisa}"], abs(satir[f"fark_{kisa}"])
            buyuk = f > 2 * bant[m]
            if p < 0.05 and buyuk:
                return "belirgin"
            if (p < 0.05) or (p < 0.10 and buyuk):
                en_iyi = "sınırda"
        return en_iyi

    tablo["davranis_degisimi"] = tablo.apply(sinif, axis=1)
    return tablo, bant


def tekrarlanabilirlik(df, surumler, secilen):
    secilen = [s for s in surumler if s in secilen]
    m = pd.DataFrame(0, index=secilen, columns=secilen, dtype=int)
    tablolar = {v: df[df.surum == v].set_index("seed").sort_index() for v in secilen}
    for a in secilen:
        for b in secilen:
            ortak = tablolar[a].index.intersection(tablolar[b].index)
            m.loc[a, b] = int((tablolar[a].loc[ortak, ESIT_KOLONLAR] == tablolar[b].loc[ortak, ESIT_KOLONLAR]).all(axis=1).sum())
    return m


def tekrar_ozeti(df, tekrar_df):
    """Aynı kodla yapılan ikinci koşuları (<ad>_tekrar) ilk koşuyla karşılaştırır."""
    satirlar = []
    for v in sorted(tekrar_df["surum"].unique()):
        ana = v[: -len(TEKRAR_EKI)]
        a = df[df.surum == ana].set_index("seed").sort_index()
        b = tekrar_df[tekrar_df.surum == v].set_index("seed").sort_index()
        ortak = a.index.intersection(b.index)
        if len(ortak) == 0:
            continue
        satirlar.append({
            "surum": ana,
            "n": len(ortak),
            "birebir_ayni": int((a.loc[ortak, ESIT_KOLONLAR] == b.loc[ortak, ESIT_KOLONLAR]).all(axis=1).sum()),
            "oldurme_ayni": int((a.loc[ortak, "oldurme"] == b.loc[ortak, "oldurme"]).sum()),
            "ort_sure_1": a.loc[ortak, "sure_sn"].mean(),
            "ort_sure_2": b.loc[ortak, "sure_sn"].mean(),
            "ort_oldurme_1": a.loc[ortak, "oldurme"].mean(),
            "ort_oldurme_2": b.loc[ortak, "oldurme"].mean(),
        })
    return pd.DataFrame(satirlar)


def tespit_matrisi(df, testler, davranis):
    satirlar = []
    for _, t in testler.iterrows():
        v = t["hata"]
        d = df[df.surum == v]
        kirmizi = []
        for kol in ("edit_mode_kirmizi", "play_mode_kirmizi"):
            if isinstance(t.get(kol), str) and t[kol].strip():
                kirmizi += [x for x in t[kol].split(";") if x]
        ihlal = d[d.sonuc == "ihlal"]
        dv = davranis[davranis.surum == v].iloc[0] if (davranis.surum == v).any() else None
        satirlar.append({
            "hata": v,
            "kisa_ad": t["kisa_ad"],
            "alan": t["alan"],
            "kirmizi_test_sayisi": len(kirmizi),
            "kirmizi_testler": "; ".join(kirmizi),
            "test_tespit": int(len(kirmizi) > 0),
            "bot_ihlal_seed": len(ihlal),
            "bot_toplam_seed": len(d),
            "bot_tespit": int(len(ihlal) > 0),
            "bot_kural": ", ".join(sorted(ihlal["kural"].unique())),
            "bot_ilk_ihlal_ort_sn": ihlal["ihlal_zamani_sn"].mean() if len(ihlal) else np.nan,
            "bot_ilk_ihlal_min_sn": ihlal["ihlal_zamani_sn"].min() if len(ihlal) else np.nan,
            "bot_ilk_ihlal_maks_sn": ihlal["ihlal_zamani_sn"].max() if len(ihlal) else np.nan,
            "davranis_degisimi": dv["davranis_degisimi"] if dv is not None else "",
            "not": t.get("not", ""),
        })
    return pd.DataFrame(satirlar)


# ---------------------------------------------------------------------------------------------
# grafikler
# ---------------------------------------------------------------------------------------------
def renk_surum(v, siniflar):
    if v == BASELINE:
        return RENK_BASELINE
    if v in NEGATIF_KONTROL:
        return RENK_KONTROL
    return RENK_HATA


def fig_tespit_matrisi(tm, yol):
    n = len(tm)
    fig, ax = plt.subplots(figsize=(10.5, 0.75 * n + 2.0))
    kolonlar = ["Senaryo testleri", "Rastgele bot\n(kural ihlali)", "Bot davranış farkı\n(post-hoc)"]
    ax.set_xlim(0, 3)
    ax.set_ylim(0, n)
    for i, (_, r) in enumerate(tm.iterrows()):
        y = n - 1 - i
        # testler
        renk = RENK_IYI if r.test_tespit else RENK_KOTU
        metin = f"{int(r.kirmizi_test_sayisi)} test kırmızı" if r.test_tespit else "kaçırdı"
        ax.add_patch(plt.Rectangle((0, y), 1, 1, facecolor=renk, edgecolor="white", linewidth=2))
        ax.text(0.5, y + 0.5, metin, ha="center", va="center", fontsize=10, color="white", fontweight="bold")
        # bot kural
        renk = RENK_IYI if r.bot_tespit else RENK_KOTU
        metin = f"{int(r.bot_ihlal_seed)}/{int(r.bot_toplam_seed)} seed" if r.bot_tespit else f"kaçırdı (0/{int(r.bot_toplam_seed)})"
        ax.add_patch(plt.Rectangle((1, y), 1, 1, facecolor=renk, edgecolor="white", linewidth=2))
        ax.text(1.5, y + 0.5, metin, ha="center", va="center", fontsize=10, color="white", fontweight="bold")
        # davranış
        dv = r.davranis_degisimi
        if dv == "belirgin":
            renk, metin = RENK_SARI, "belirgin değişim"
        elif dv == "sınırda":
            renk, metin = "#fff3c4", "sınırda"
        elif dv == "gürültü içinde":
            renk, metin = RENK_GRI, "gürültü içinde"
        elif dv == "kural ihlali":
            renk, metin = RENK_GRI, "geçerli değil\n(koşu erken bitti)"
        else:
            renk, metin = RENK_GRI, dv
        ax.add_patch(plt.Rectangle((2, y), 1, 1, facecolor=renk, edgecolor="white", linewidth=2))
        ax.text(2.5, y + 0.5, metin, ha="center", va="center", fontsize=9.5, color="#37474f")
        ax.text(-0.03, y + 0.5, f"{r.hata.upper()}  {r.kisa_ad}", ha="right", va="center", fontsize=10)
    for j, k in enumerate(kolonlar):
        ax.text(j + 0.5, n + 0.12, k, ha="center", va="bottom", fontsize=10.5, fontweight="bold")
    ax.axis("off")
    ax.set_title("Bilerek eklenen hataların tespiti: senaryo testleri ve rastgele bot", pad=62, fontsize=12.5, fontweight="bold")
    toplam_t = int(tm.test_tespit.sum())
    toplam_b = int(tm.bot_tespit.sum())
    both = int(((tm.test_tespit == 1) & (tm.bot_tespit == 1)).sum())
    none = int(((tm.test_tespit == 0) & (tm.bot_tespit == 0)).sum())
    fig.text(0.5, 0.01, f"Testler {toplam_t}/{n}, bot (kural) {toplam_b}/{n} hatayı yakaladı; ikisi birden {both}, ikisi de kaçırdı {none}.",
             ha="center", fontsize=10)
    fig.subplots_adjust(left=0.36, right=0.98, top=0.82, bottom=0.07)
    fig.savefig(yol, dpi=160)
    plt.close(fig)


def fig_kutu(df, davranis, bant, surumler, yol):
    gecerli = [v for v in surumler if davranis.loc[davranis.surum == v, "davranis_gecerli"].iloc[0]]
    fig, axes = plt.subplots(1, 2, figsize=(12, 4.6))
    rng = np.random.default_rng(1)
    for ax, (m, baslik, birim) in zip(axes, (("sure_sn", "Koşu süresi", "sn"), ("oldurme", "Öldürülen düşman", "adet"))):
        veri = [df.loc[df.surum == v, m].values for v in gecerli]
        bp = ax.boxplot(veri, positions=range(len(gecerli)), widths=0.55, patch_artist=True, showfliers=False)
        for patch, v in zip(bp["boxes"], gecerli):
            patch.set_facecolor(renk_surum(v, None))
            patch.set_alpha(0.55)
        for med in bp["medians"]:
            med.set_color("black")
        for i, v in enumerate(gecerli):
            y = df.loc[df.surum == v, m].values
            ax.scatter(i + rng.uniform(-0.15, 0.15, len(y)), y, s=14, color="#37474f", alpha=0.65, zorder=3)
        ort_ref = df.loc[df.surum == BASELINE, m].mean()
        ax.axhline(ort_ref, color=RENK_BASELINE, linestyle="--", linewidth=1)
        ax.axhspan(ort_ref - bant[m], ort_ref + bant[m], color=RENK_KONTROL, alpha=0.25, zorder=0)
        ax.set_xticks(range(len(gecerli)))
        ax.set_xticklabels([v.upper() if v != BASELINE else "BASELINE" for v in gecerli], fontsize=9)
        ax.set_ylabel(f"{baslik} ({birim})")
        ax.set_title(baslik, fontsize=11.5, fontweight="bold")
        ax.grid(axis="y", alpha=0.25)
    fig.suptitle("Rastgele bot: sürüm başına davranış (20 seed). Mavi bant: negatif kontrol gürültü bandı", fontsize=11.5)
    fig.text(0.5, 0.005, "Kural ihlali ile biten koşular (H06) süre ve öldürme sayısı yorumlanamadığı için çıkarıldı.", ha="center", fontsize=9)
    fig.tight_layout(rect=(0, 0.03, 1, 0.95))
    fig.savefig(yol, dpi=160)
    plt.close(fig)


def fig_ciftli(df, davranis, surumler, yol):
    ref = df[df.surum == BASELINE].set_index("seed").sort_index()
    gecerli = [v for v in surumler if v != BASELINE and davranis.loc[davranis.surum == v, "davranis_gecerli"].iloc[0]]
    fig, axes = plt.subplots(1, 2, figsize=(12, 4.6))
    rng = np.random.default_rng(2)
    for ax, (m, baslik, birim) in zip(axes, (("sure_sn", "Süre farkı", "sn"), ("oldurme", "Öldürme farkı", "adet"))):
        for i, v in enumerate(gecerli):
            d = df[df.surum == v].set_index("seed").sort_index()
            ortak = ref.index.intersection(d.index)
            fark = (d.loc[ortak, m] - ref.loc[ortak, m]).values
            ax.scatter(i + rng.uniform(-0.17, 0.17, len(fark)), fark, s=18, color=renk_surum(v, None), alpha=0.75, zorder=3)
            ax.hlines(fark.mean(), i - 0.3, i + 0.3, color="black", linewidth=2, zorder=4)
        ax.axhline(0, color="#37474f", linewidth=1)
        ax.set_xticks(range(len(gecerli)))
        ax.set_xticklabels([v.upper() for v in gecerli], fontsize=9)
        ax.set_ylabel(f"{baslik} ({birim}): sürüm − baseline")
        ax.set_title(baslik, fontsize=11.5, fontweight="bold")
        ax.grid(axis="y", alpha=0.25)
    fig.suptitle("Aynı seed'ler için baseline'a göre fark (çizgi: ortalama). Mavi noktalar: negatif kontrol (H10, H11)", fontsize=11.5)
    fig.tight_layout(rect=(0, 0, 1, 0.95))
    fig.savefig(yol, dpi=160)
    plt.close(fig)


def fig_ihlal_zamani(df, yol):
    ihl = df[df.sonuc == "ihlal"]
    if ihl.empty:
        return False
    surumler = sorted(ihl.surum.unique())
    fig, ax = plt.subplots(figsize=(8.5, 1.9 + 0.9 * len(surumler)))
    rng = np.random.default_rng(3)
    for i, v in enumerate(surumler):
        t = ihl.loc[ihl.surum == v, "ihlal_zamani_sn"].values
        kural = ", ".join(sorted(ihl.loc[ihl.surum == v, "kural"].unique()))
        ax.scatter(t, i + rng.uniform(-0.12, 0.12, len(t)), s=26, color=RENK_HATA, alpha=0.8, zorder=3)
        ax.vlines(np.median(t), i - 0.3, i + 0.3, color="black", linewidth=2, zorder=4)
        ax.text(np.median(t), i - 0.36, f"medyan {virgul(np.median(t))} sn", ha="center", va="top", fontsize=9)
        ax.text(-0.01, i, f"{v.upper()}\n{kural}", transform=ax.get_yaxis_transform(), ha="right", va="center", fontsize=9.5)
    ax.set_ylim(-0.75, len(surumler) - 0.25)
    ax.set_yticks([])
    ax.set_xlabel("İlk kural ihlaline kadar geçen oyun süresi (sn)")
    ax.set_title("Botun ilk kural ihlalini bulma zamanı (her nokta bir seed)", fontsize=11.5, fontweight="bold")
    ax.grid(axis="x", alpha=0.25)
    fig = ax.figure
    fig.subplots_adjust(left=0.27, right=0.97, bottom=0.2, top=0.85)
    fig.savefig(yol, dpi=160)
    plt.close(fig)
    return True


def fig_tekrar(mat, yol):
    n = len(mat)
    fig, ax = plt.subplots(figsize=(5.8 + 0.2 * n, 4.8))
    im = ax.imshow(mat.values, cmap="Blues", vmin=0, vmax=20)
    ax.set_xticks(range(n))
    ax.set_yticks(range(n))
    ax.set_xticklabels([c.upper() for c in mat.columns])
    ax.set_yticklabels([c.upper() for c in mat.index])
    for i in range(n):
        for j in range(n):
            ax.text(j, i, int(mat.values[i, j]), ha="center", va="center", color="white" if mat.values[i, j] > 12 else "black", fontsize=10)
    ax.set_title("Botun tekrarlanabilirliği:\nbirebir aynı sonuç veren seed sayısı (20 üzerinden)", fontsize=11, fontweight="bold")
    fig.colorbar(im, ax=ax, fraction=0.046, pad=0.04)
    fig.tight_layout()
    fig.savefig(yol, dpi=160)
    plt.close(fig)


# ---------------------------------------------------------------------------------------------
# markdown çıktısı
# ---------------------------------------------------------------------------------------------
def md_yaz(yol, tm, davranis, bant, mat, df, tekrar=None):
    n = len(tm)
    t_say = int(tm.test_tespit.sum())
    b_say = int(tm.bot_tespit.sum())
    ikisi = int(((tm.test_tespit == 1) & (tm.bot_tespit == 1)).sum())
    sadece_t = int(((tm.test_tespit == 1) & (tm.bot_tespit == 0)).sum())
    sadece_b = int(((tm.test_tespit == 0) & (tm.bot_tespit == 1)).sum())
    hicbiri = int(((tm.test_tespit == 0) & (tm.bot_tespit == 0)).sum())

    L = []
    L.append("# Deney 1 sonuçları\n")
    L.append("Bu dosya `analiz.py` ile otomatik üretilmiştir. Ana ölçütler (kırmızı test, bot kural ihlali) önceden tanımlıdır; "
             "davranış metrikleri post-hoc, keşif amaçlı analizdir.\n")

    L.append("## 1. Hata tespit tablosu\n")
    L.append("| Hata | Alan | Değişiklik | Kırmızı testler | Bot kural ihlali | Bot ilk ihlal zamanı (oyun sn) | Bot davranış farkı |")
    L.append("|---|---|---|---|---|---|---|")
    for _, r in tm.iterrows():
        kirmizi = r.kirmizi_testler.replace("; ", "<br>") if r.kirmizi_testler else "yok"
        if r.bot_tespit:
            bot = f"{int(r.bot_ihlal_seed)}/{int(r.bot_toplam_seed)} ({r.bot_kural})"
            zaman = f"ort. {virgul(r.bot_ilk_ihlal_ort_sn)} (min {virgul(r.bot_ilk_ihlal_min_sn)}, maks {virgul(r.bot_ilk_ihlal_maks_sn)})"
        else:
            bot = f"0/{int(r.bot_toplam_seed)}"
            zaman = "-"
        dv = "geçerli değil" if r.davranis_degisimi == "kural ihlali" else r.davranis_degisimi
        L.append(f"| {r.hata.upper()} | {r.alan} | {r.kisa_ad} | {kirmizi} | {bot} | {zaman} | {dv} |")
    L.append("")
    L.append(f"**Özet:** Senaryo testleri {n} hatanın {t_say}'ini, bot (kural ihlali) {b_say}'ini yakaladı. "
             f"İkisi birlikte {ikisi}, yalnızca testler {sadece_t}, yalnızca bot {sadece_b}, hiçbiri {hicbiri} hatayı yakaladı.\n")

    L.append("## 2. Bot davranış metrikleri (post-hoc)\n")
    L.append("Eşleştirilmiş (aynı seed) karşılaştırma, baseline'a göre. Fark = sürüm − baseline. p: iki yönlü işaret testi.\n")
    L.append("| Sürüm | n | Ort. süre (sn) | Ort. öldürme | Oyuncu ölen koşu | Baseline'dan farklı seed | Süre farkı (sn) | p (süre) | Öldürme farkı | p (öldürme) | Değerlendirme |")
    L.append("|---|---|---|---|---|---|---|---|---|---|---|")
    for _, r in davranis.iterrows():
        if not r.davranis_gecerli:
            L.append(f"| {r.surum.upper()} | {int(r.n)} | - | - | - | - | - | - | - | - | kural ihlali, koşu erken bitti |")
            continue
        if r.surum == BASELINE:
            L.append(f"| BASELINE | {int(r.n)} | {virgul(r.ort_sure)} | {virgul(r.ort_oldurme)} | {int(r.oyuncu_oldu)}/{int(r.n)} | - | - | - | - | - | referans |")
            continue
        L.append(f"| {r.surum.upper()} | {int(r.n)} | {virgul(r.ort_sure)} | {virgul(r.ort_oldurme)} | {int(r.oyuncu_oldu)}/{int(r.n)} | "
                 f"{int(r.farkli_seed)}/{int(r.n)} | {virgul(r.fark_sure)} | {fmt_p(r.p_sure)} | {virgul(r.fark_oldurme)} | {fmt_p(r.p_oldurme)} | {r.davranis_degisimi} |")
    L.append("")

    L.append("## 3. Gürültü tabanı (negatif kontrol)\n")
    L.append("H10 ve H11 yalnızca kayıt kodunu değiştirdiği için botun yolunu etkilemez. Bu iki sürümün baseline'dan farkı, botun kendi değişkenliğini gösterir.\n")
    L.append(f"- Negatif kontrol ortalama farklarının en büyüğü: süre {virgul(bant['sure_sn'])} sn, öldürme {virgul(bant['oldurme'])} adet.")
    L.append("- Değerlendirme kuralı: p < 0,05 ve |ortalama fark| > 2 × gürültü bandı ise `belirgin`; p < 0,05 (veya p < 0,10 ve büyük fark) ise `sınırda`; aksi halde `gürültü içinde`.\n")

    L.append("## 4. Botun tekrarlanabilirliği\n")
    L.append("Bot yolunu etkilemeyen veya etkisi gürültü içinde kalan sürümler arasında, tüm kolonlarda (süre, öldürme, ölüm, min. can) birebir aynı çıkan seed sayısı (20 üzerinden):\n")
    baslik = "| | " + " | ".join(c.upper() for c in mat.columns) + " |"
    L.append(baslik)
    L.append("|---|" + "---|" * len(mat.columns))
    for i in mat.index:
        L.append(f"| {i.upper()} | " + " | ".join(str(int(mat.loc[i, c])) for c in mat.columns) + " |")
    L.append("")
    farkli = [int(mat.loc[a, b]) for a in mat.index for b in mat.columns if a < b]
    if farkli:
        L.append(f"İkili uyum {min(farkli)}-{max(farkli)}/20 arasında: bot koşuları kısmen tekrarlanabilir; aynı seed zamanlama farklarından dolayı birkaç ayrık sonuçtan birine ulaşabiliyor. "
                 "Bu nedenle tek bir sürüm koşusundaki küçük farklar hata kanıtı sayılmamalıdır.\n")

    if tekrar is not None and len(tekrar):
        L.append("Aynı kodla yapılan tekrar koşular (aynı sürüm, aynı seed'ler):\n")
        L.append("| Sürüm | n | Birebir aynı seed | Öldürme sayısı aynı seed | Ort. süre 1. / 2. koşu (sn) | Ort. öldürme 1. / 2. koşu |")
        L.append("|---|---|---|---|---|---|")
        for _, r in tekrar.iterrows():
            L.append(f"| {r.surum.upper()} | {int(r.n)} | {int(r.birebir_ayni)}/{int(r.n)} | {int(r.oldurme_ayni)}/{int(r.n)} | "
                     f"{virgul(r.ort_sure_1)} / {virgul(r.ort_sure_2)} | {virgul(r.ort_oldurme_1)} / {virgul(r.ort_oldurme_2)} |")
        L.append("")
    L.append("## 5. Zaman karşılaştırması hakkında uyarı\n")
    L.append("- Senaryo testlerinde PlayMode'daki kırmızı testlerin süresi (yaklaşık 5 sn) testin içindeki 5 saniyelik bekleme üst sınırıyla belirlenir, gerçek tespit süresi değildir. EditMode testleri milisaniyeler içinde kırmızı olur.")
    L.append("- Botun ilk ihlal zamanı oyun saniyesi cinsindendir (sabit adımlı simülasyon). İki süre farklı birimlerdedir, doğrudan kıyaslanmamalıdır.\n")

    L.append("## 6. Üretilen şekiller\n")
    L.append("- `fig1_tespit_matrisi.png`: hata başına test ve bot sonucu")
    L.append("- `fig2_davranis_kutu.png`: sürüm başına süre ve öldürme dağılımı, gürültü bandı")
    L.append("- `fig3_ciftli_fark.png`: aynı seed için baseline'a göre fark")
    L.append("- `fig4_ihlal_zamani.png`: botun ilk kural ihlalini bulma zamanı")
    L.append("- `fig5_tekrarlanabilirlik.png`: sürümler arası birebir aynı seed sayısı")
    with open(yol, "w", encoding="utf-8") as f:
        f.write("\n".join(L) + "\n")


# ---------------------------------------------------------------------------------------------
def main():
    os.makedirs(CIKTI, exist_ok=True)
    df = oku_bot(BOT_CSV)
    tekrar_df = df[df.surum.str.endswith(TEKRAR_EKI)].copy()
    df = df[~df.surum.str.endswith(TEKRAR_EKI)].copy()
    testler = pd.read_csv(TEST_CSV, encoding="utf-8-sig")
    surumler = surum_sirasi(df)

    davranis, bant = davranis_ozeti(df, surumler)
    tm = tespit_matrisi(df, testler, davranis)
    tekrar_icin = [v for v in surumler
                   if davranis.loc[davranis.surum == v, "davranis_degisimi"].iloc[0] in ("referans", "negatif kontrol", "gürültü içinde")]
    mat = tekrarlanabilirlik(df, surumler, tekrar_icin)
    tekrar = tekrar_ozeti(df, tekrar_df)
    if len(tekrar):
        tekrar.to_csv(os.path.join(CIKTI, "tekrar_kosular.csv"), index=False, encoding="utf-8")

    davranis.to_csv(os.path.join(CIKTI, "ozet_davranis.csv"), index=False, encoding="utf-8")
    tm.to_csv(os.path.join(CIKTI, "tespit_matrisi.csv"), index=False, encoding="utf-8")
    mat.to_csv(os.path.join(CIKTI, "tekrarlanabilirlik.csv"), encoding="utf-8")

    fig_tespit_matrisi(tm, os.path.join(CIKTI, "fig1_tespit_matrisi.png"))
    fig_kutu(df, davranis, bant, surumler, os.path.join(CIKTI, "fig2_davranis_kutu.png"))
    fig_ciftli(df, davranis, surumler, os.path.join(CIKTI, "fig3_ciftli_fark.png"))
    fig_ihlal_zamani(df, os.path.join(CIKTI, "fig4_ihlal_zamani.png"))
    fig_tekrar(mat, os.path.join(CIKTI, "fig5_tekrarlanabilirlik.png"))
    md_yaz(os.path.join(CIKTI, "sonuc_tablosu.md"), tm, davranis, bant, mat, df, tekrar)

    print(f"Tamam. Çıktılar: {os.path.abspath(CIKTI)}")
    print(tm[["hata", "test_tespit", "bot_ihlal_seed", "davranis_degisimi"]].to_string(index=False))


if __name__ == "__main__":
    main()
