"""Statistical analysis and publication-ready figure generator for BLM7037 Role A."""

from __future__ import annotations

from pathlib import Path
import sys
import numpy as np
import pandas as pd
from scipy import stats
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt


MODE_ORDER = ["V0_NoPool", "V1_Original", "V2_PoolAndGrid"]
MODE_LABELS = {
    "V0_NoPool": "V0 (No Pool)",
    "V1_Original": "V1 (Original)",
    "V2_PoolAndGrid": "V2 (Pool + Grid)",
}
# Okabe-Ito colorblind-safe palette
MODE_COLORS = {
    "V0_NoPool": "#D55E00",
    "V1_Original": "#0072B2",
    "V2_PoolAndGrid": "#009E73",
}


def cliffs_delta_from_mannwhitney(u_stat: float, n_x: int, n_y: int) -> float:
    """Compute exact Cliff's Delta from Mann-Whitney U1 statistic in O(1)."""
    if n_x == 0 or n_y == 0:
        return 0.0
    return (2.0 * u_stat) / (n_x * n_y) - 1.0


def cliffs_magnitude(delta: float) -> str:
    """Romano et al. (2006) magnitude thresholds for Cliff's Delta."""
    abs_d = abs(delta)
    if abs_d < 0.147:
        return "negligible"
    if abs_d < 0.33:
        return "small"
    if abs_d < 0.474:
        return "medium"
    return "large"


def compare_distributions(
    x: np.ndarray,
    y: np.ndarray,
    baseline_mode: str,
    target_mode: str,
    scope: str,
    enemy_count: int | str,
    metric: str,
) -> dict:
    """Run two-sided Mann-Whitney U test and Cliff's Delta comparing target (x) vs baseline (y)."""
    u_stat, p_val = stats.mannwhitneyu(x, y, alternative="two-sided")
    delta = cliffs_delta_from_mannwhitney(float(u_stat), len(x), len(y))

    base_med = float(np.median(y))
    targ_med = float(np.median(x))
    base_mean = float(np.mean(y))
    targ_mean = float(np.mean(x))
    pct_change_mean = ((targ_mean - base_mean) / base_mean * 100.0) if base_mean != 0 else 0.0

    return {
        "scope": scope,
        "enemy_count": enemy_count,
        "metric": metric,
        "baseline_mode": baseline_mode,
        "target_mode": target_mode,
        "n_baseline": int(len(y)),
        "n_target": int(len(x)),
        "baseline_mean": round(base_mean, 5),
        "target_mean": round(targ_mean, 5),
        "pct_change_mean": round(pct_change_mean, 2),
        "baseline_median": round(base_med, 5),
        "target_median": round(targ_med, 5),
        "u_statistic": float(u_stat),
        "p_value": float(p_val),
        "cliffs_delta": round(delta, 4),
        "effect_magnitude": cliffs_magnitude(delta),
        "significant_0_05": bool(p_val < 0.05),
    }


def one_percent_low_fps(fps_series: pd.Series) -> float:
    """Mean FPS of the slowest 1% of frames (minimum 1 frame)."""
    arr = np.sort(fps_series.to_numpy(dtype=float))
    if len(arr) == 0:
        return 0.0
    k = max(1, int(np.ceil(0.01 * len(arr))))
    return float(np.mean(arr[:k]))


def configure_plot_style() -> None:
    plt.rcParams.update(
        {
            "font.size": 10,
            "axes.titlesize": 11,
            "axes.titleweight": "bold",
            "axes.labelsize": 10,
            "axes.grid": True,
            "grid.alpha": 0.25,
            "grid.linestyle": "--",
            "axes.spines.top": False,
            "axes.spines.right": False,
        }
    )


def analyze_micro(results_dir: Path, figures_dir: Path, stats_rows: list[dict]) -> None:
    micro_summary_rows: list[dict] = []

    query_csv = results_dir / "perf_micro_query.csv"
    if query_csv.exists():
        df_q = pd.read_csv(query_csv)
        df_q["amortized_sync_ms"] = df_q["sync_time_ms"] / df_q["queries_in_batch"].clip(lower=1)
        df_q["effective_query_ms"] = df_q["query_time_ms"] + df_q["amortized_sync_ms"]
        df_q["gc_kb_per_batch"] = df_q["gc_alloc_bytes"] / 1024.0

        for (mode, enemy_count), grp in df_q.groupby(["mode", "enemy_count"], sort=True):
            micro_summary_rows.append(
                {
                    "benchmark": "micro_query",
                    "mode": mode,
                    "group_key": int(enemy_count),
                    "samples": int(len(grp)),
                    "mean_primary_ms": round(float(grp["query_time_ms"].mean()), 5),
                    "median_primary_ms": round(float(grp["query_time_ms"].median()), 5),
                    "p95_primary_ms": round(float(np.percentile(grp["query_time_ms"], 95)), 5),
                    "mean_sync_ms": round(float(grp["sync_time_ms"].mean()), 5),
                    "mean_effective_ms": round(float(grp["effective_query_ms"].mean()), 5),
                    "mean_gc_bytes": round(float(grp["gc_alloc_bytes"].mean()), 1),
                    "median_gc_bytes": round(float(grp["gc_alloc_bytes"].median()), 1),
                }
            )

        for enemy_count, grp in df_q.groupby("enemy_count", sort=True):
            v1 = grp[grp["mode"] == "V1_Original"]
            v2 = grp[grp["mode"] == "V2_PoolAndGrid"]
            if len(v1) > 0 and len(v2) > 0:
                stats_rows.append(
                    compare_distributions(
                        v2["query_time_ms"].to_numpy(),
                        v1["query_time_ms"].to_numpy(),
                        "V1_Original",
                        "V2_PoolAndGrid",
                        "micro_query",
                        int(enemy_count),
                        "query_time_ms",
                    )
                )
                stats_rows.append(
                    compare_distributions(
                        v2["effective_query_ms"].to_numpy(),
                        v1["effective_query_ms"].to_numpy(),
                        "V1_Original",
                        "V2_PoolAndGrid",
                        "micro_query",
                        int(enemy_count),
                        "effective_query_ms_with_sync",
                    )
                )
                stats_rows.append(
                    compare_distributions(
                        v2["gc_alloc_bytes"].to_numpy(),
                        v1["gc_alloc_bytes"].to_numpy(),
                        "V1_Original",
                        "V2_PoolAndGrid",
                        "micro_query",
                        int(enemy_count),
                        "gc_alloc_bytes_per_batch",
                    )
                )

        plot_micro_query(df_q, figures_dir / "fig_micro_query_scaling.png")

    pool_csv = results_dir / "perf_micro_pool.csv"
    if pool_csv.exists():
        df_p = pd.read_csv(pool_csv)
        df_p["gc_kb_per_batch"] = df_p["gc_alloc_bytes"] / 1024.0

        for mode in MODE_ORDER:
            grp = df_p[df_p["mode"] == mode]
            if len(grp) == 0:
                continue
            micro_summary_rows.append(
                {
                    "benchmark": "micro_pool",
                    "mode": mode,
                    "group_key": int(grp["batch_size"].iloc[0]),
                    "samples": int(len(grp)),
                    "mean_primary_ms": round(float(grp["cycle_time_ms"].mean()), 5),
                    "median_primary_ms": round(float(grp["cycle_time_ms"].median()), 5),
                    "p95_primary_ms": round(float(np.percentile(grp["cycle_time_ms"], 95)), 5),
                    "mean_sync_ms": 0.0,
                    "mean_effective_ms": round(float(grp["cycle_time_ms"].mean()), 5),
                    "mean_gc_bytes": round(float(grp["gc_alloc_bytes"].mean()), 1),
                    "median_gc_bytes": round(float(grp["gc_alloc_bytes"].median()), 1),
                }
            )

        for base_m, targ_m in [
            ("V0_NoPool", "V1_Original"),
            ("V1_Original", "V2_PoolAndGrid"),
            ("V0_NoPool", "V2_PoolAndGrid"),
        ]:
            base_g = df_p[df_p["mode"] == base_m]
            targ_g = df_p[df_p["mode"] == targ_m]
            if len(base_g) > 0 and len(targ_g) > 0:
                stats_rows.append(
                    compare_distributions(
                        targ_g["cycle_time_ms"].to_numpy(),
                        base_g["cycle_time_ms"].to_numpy(),
                        base_m,
                        targ_m,
                        "micro_pool",
                        int(base_g["batch_size"].iloc[0]),
                        "cycle_time_ms",
                    )
                )
                stats_rows.append(
                    compare_distributions(
                        targ_g["gc_alloc_bytes"].to_numpy(),
                        base_g["gc_alloc_bytes"].to_numpy(),
                        base_m,
                        targ_m,
                        "micro_pool",
                        int(base_g["batch_size"].iloc[0]),
                        "gc_alloc_bytes_per_batch",
                    )
                )

        plot_micro_pool(df_p, figures_dir / "fig_micro_pool_lifecycle.png")

    if micro_summary_rows:
        out_path = results_dir / "perf_micro_summary.csv"
        pd.DataFrame(micro_summary_rows).to_csv(out_path, index=False)
        print(f"[OK] Wrote {out_path}")


def plot_micro_query(df_q: pd.DataFrame, out_path: Path) -> None:
    fig, axes = plt.subplots(1, 2, figsize=(11.5, 4.5), dpi=300)
    enemy_counts = sorted(df_q["enemy_count"].unique())

    ax_t, ax_gc = axes
    for mode in ["V1_Original", "V2_PoolAndGrid"]:
        sub = df_q[df_q["mode"] == mode]
        means = [sub[sub["enemy_count"] == n]["query_time_ms"].mean() for n in enemy_counts]
        stds = [sub[sub["enemy_count"] == n]["query_time_ms"].std() for n in enemy_counts]
        ax_t.errorbar(
            enemy_counts,
            means,
            yerr=stds,
            marker="o",
            linewidth=2,
            capsize=4,
            color=MODE_COLORS[mode],
            label=MODE_LABELS[mode] if mode == "V1_Original" else "V2 Query Only",
        )

    v2_sub = df_q[df_q["mode"] == "V2_PoolAndGrid"]
    eff_means = [v2_sub[v2_sub["enemy_count"] == n]["effective_query_ms"].mean() for n in enemy_counts]
    ax_t.plot(
        enemy_counts,
        eff_means,
        marker="s",
        linestyle="--",
        linewidth=1.8,
        color="#56B4E9",
        label="V2 Query + Amortized Sync",
    )
    ax_t.set_title("GetNearestEnemies Scaling (CPU ms/query)")
    ax_t.set_xlabel("Active Enemy Count (N)")
    ax_t.set_ylabel("Time per Query (ms)")
    ax_t.set_xticks(enemy_counts)
    ax_t.legend(frameon=False)

    x = np.arange(len(enemy_counts))
    width = 0.35
    v1_gc = [df_q[(df_q["mode"] == "V1_Original") & (df_q["enemy_count"] == n)]["gc_kb_per_batch"].mean() for n in enemy_counts]
    v2_gc = [df_q[(df_q["mode"] == "V2_PoolAndGrid") & (df_q["enemy_count"] == n)]["gc_kb_per_batch"].mean() for n in enemy_counts]
    b1 = ax_gc.bar(x - width / 2, v1_gc, width, color=MODE_COLORS["V1_Original"], label=MODE_LABELS["V1_Original"])
    b2 = ax_gc.bar(x + width / 2, v2_gc, width, color=MODE_COLORS["V2_PoolAndGrid"], label=MODE_LABELS["V2_PoolAndGrid"])
    ax_gc.bar_label(b1, fmt="%.1f", padding=2, fontsize=8)
    ax_gc.bar_label(b2, fmt="%.1f", padding=2, fontsize=8)
    ax_gc.set_title("GC Allocation per 10-Query Batch (KB)")
    ax_gc.set_xlabel("Active Enemy Count (N)")
    ax_gc.set_ylabel("GC Allocated (KB / frame)")
    ax_gc.set_xticks(x, [str(n) for n in enemy_counts])
    ax_gc.legend(frameon=False)

    fig.tight_layout()
    fig.savefig(out_path, dpi=300)
    plt.close(fig)
    print(f"[OK] Saved {out_path}")


def plot_micro_pool(df_p: pd.DataFrame, out_path: Path) -> None:
    fig, axes = plt.subplots(1, 2, figsize=(11, 4.4), dpi=300)
    modes = [m for m in MODE_ORDER if m in df_p["mode"].unique()]
    labels = [MODE_LABELS[m] for m in modes]
    colors = [MODE_COLORS[m] for m in modes]

    cycle_means = [df_p[df_p["mode"] == m]["cycle_time_ms"].mean() for m in modes]
    cycle_stds = [df_p[df_p["mode"] == m]["cycle_time_ms"].std() for m in modes]
    bars1 = axes[0].bar(labels, cycle_means, yerr=cycle_stds, capsize=4, color=colors)
    axes[0].bar_label(bars1, fmt="%.3f ms", padding=3, fontsize=8.5)
    axes[0].set_title("Pool Burst Time (25 Spawn + Return)")
    axes[0].set_ylabel("Burst Time (ms)")

    gc_means = [df_p[df_p["mode"] == m]["gc_kb_per_batch"].mean() for m in modes]
    gc_stds = [df_p[df_p["mode"] == m]["gc_kb_per_batch"].std() for m in modes]
    bars2 = axes[1].bar(labels, gc_means, yerr=gc_stds, capsize=4, color=colors)
    axes[1].bar_label(bars2, fmt="%.1f KB", padding=3, fontsize=8.5)
    axes[1].set_title("GC Allocation per 25-Object Burst")
    axes[1].set_ylabel("GC Allocated (KB / frame)")

    fig.tight_layout()
    fig.savefig(out_path, dpi=300)
    plt.close(fig)
    print(f"[OK] Saved {out_path}")


def analyze_macro(results_dir: Path, figures_dir: Path, stats_rows: list[dict]) -> None:
    raw_csv = results_dir / "perf_raw_frames.csv"
    if not raw_csv.exists():
        print("[INFO] perf_raw_frames.csv not found; skipping macro analysis & macro charts.")
        return

    df = pd.read_csv(raw_csv)
    if df.empty:
        print("[WARN] perf_raw_frames.csv is empty; skipping macro analysis.")
        return

    df["gc_kb"] = df["gc_alloc_bytes"] / 1024.0
    summary_rows: list[dict] = []

    enemy_counts = sorted(df["enemy_count"].unique())
    for mode in MODE_ORDER:
        for n in enemy_counts:
            grp = df[(df["mode"] == mode) & (df["enemy_count"] == n)]
            if grp.empty:
                continue
            summary_rows.append(
                {
                    "mode": mode,
                    "enemy_count": int(n),
                    "sample_frames": int(len(grp)),
                    "mean_fps": round(float(grp["fps"].mean()), 2),
                    "std_fps": round(float(grp["fps"].std()), 2),
                    "one_percent_low_fps": round(one_percent_low_fps(grp["fps"]), 2),
                    "mean_frame_ms": round(float(grp["frame_time_ms"].mean()), 3),
                    "p50_frame_ms": round(float(np.percentile(grp["frame_time_ms"], 50)), 3),
                    "p95_frame_ms": round(float(np.percentile(grp["frame_time_ms"], 95)), 3),
                    "p99_frame_ms": round(float(np.percentile(grp["frame_time_ms"], 99)), 3),
                    "mean_main_thread_ms": round(float(grp["main_thread_ms"].mean()), 3),
                    "mean_gc_kb_per_frame": round(float(grp["gc_kb"].mean()), 2),
                    "p95_gc_kb_per_frame": round(float(np.percentile(grp["gc_kb"], 95)), 2),
                    "mean_used_memory_mb": round(float(grp["used_memory_mb"].mean()), 2),
                    "mean_query_ms": round(float(grp["query_time_ms"].mean()), 4),
                }
            )

    summary_df = pd.DataFrame(summary_rows)
    summary_path = results_dir / "perf_summary.csv"
    summary_df.to_csv(summary_path, index=False)
    print(f"[OK] Wrote {summary_path}")

    for n in enemy_counts:
        sub = df[df["enemy_count"] == n]
        for base_m, targ_m in [
            ("V0_NoPool", "V1_Original"),
            ("V1_Original", "V2_PoolAndGrid"),
            ("V0_NoPool", "V2_PoolAndGrid"),
        ]:
            base_g = sub[sub["mode"] == base_m]
            targ_g = sub[sub["mode"] == targ_m]
            if base_g.empty or targ_g.empty:
                continue
            for metric in ["frame_time_ms", "fps", "gc_alloc_bytes", "query_time_ms"]:
                stats_rows.append(
                    compare_distributions(
                        targ_g[metric].to_numpy(),
                        base_g[metric].to_numpy(),
                        base_m,
                        targ_m,
                        "macro_gameloop",
                        int(n),
                        metric,
                    )
                )

    plot_macro_fps(summary_df, figures_dir / "fig_macro_fps_comparison.png")
    plot_macro_frametime(summary_df, figures_dir / "fig_macro_frametime_percentiles.png")
    plot_macro_gc(summary_df, figures_dir / "fig_macro_gc_allocation.png")
    plot_macro_query(summary_df, figures_dir / "fig_macro_query_time.png")


def plot_macro_fps(summary_df: pd.DataFrame, out_path: Path) -> None:
    fig, axes = plt.subplots(1, 2, figsize=(11.5, 4.5), dpi=300)
    enemy_counts = sorted(summary_df["enemy_count"].unique())

    for mode in MODE_ORDER:
        sub = summary_df[summary_df["mode"] == mode].sort_values("enemy_count")
        if sub.empty:
            continue
        axes[0].plot(
            sub["enemy_count"],
            sub["mean_fps"],
            marker="o",
            linewidth=2,
            color=MODE_COLORS[mode],
            label=MODE_LABELS[mode],
        )
        axes[1].plot(
            sub["enemy_count"],
            sub["one_percent_low_fps"],
            marker="s",
            linewidth=2,
            color=MODE_COLORS[mode],
            label=MODE_LABELS[mode],
        )

    for ax, title, ylabel in [
        (axes[0], "Mean FPS vs. Enemy Density", "Mean FPS (higher is better)"),
        (axes[1], "1% Low FPS vs. Enemy Density", "1% Low FPS (higher is better)"),
    ]:
        ax.axhline(60.0, color="#666666", linestyle=":", linewidth=1.2, label="60 FPS target")
        ax.set_title(title)
        ax.set_xlabel("Active Enemy Count (N)")
        ax.set_ylabel(ylabel)
        ax.set_xticks(enemy_counts)
        ax.legend(frameon=False)

    fig.tight_layout()
    fig.savefig(out_path, dpi=300)
    plt.close(fig)
    print(f"[OK] Saved {out_path}")


def plot_macro_frametime(summary_df: pd.DataFrame, out_path: Path) -> None:
    enemy_counts = sorted(summary_df["enemy_count"].unique())
    fig, axes = plt.subplots(1, len(enemy_counts), figsize=(12.5, 4.4), dpi=300, sharey=True)
    if len(enemy_counts) == 1:
        axes = [axes]

    x = np.arange(len(MODE_ORDER))
    width = 0.25

    for ax, n in zip(axes, enemy_counts):
        sub = summary_df[summary_df["enemy_count"] == n].set_index("mode").reindex(MODE_ORDER)
        ax.bar(x - width, sub["p50_frame_ms"], width, color="#56B4E9", label="p50")
        ax.bar(x, sub["p95_frame_ms"], width, color="#E69F00", label="p95")
        ax.bar(x + width, sub["p99_frame_ms"], width, color="#D55E00", label="p99")
        ax.axhline(16.67, color="#444444", linestyle=":", linewidth=1.2, label="16.67 ms (60 FPS)")
        ax.set_title(f"N = {n} Enemies")
        ax.set_xticks(x, [MODE_LABELS[m] for m in MODE_ORDER], rotation=12)

    axes[0].set_ylabel("Frame Time (ms, lower is better)")
    axes[0].legend(frameon=False, fontsize=8.5)
    fig.suptitle("Frame-Time Percentiles (p50 / p95 / p99)", fontweight="bold")
    fig.tight_layout()
    fig.savefig(out_path, dpi=300)
    plt.close(fig)
    print(f"[OK] Saved {out_path}")


def plot_macro_gc(summary_df: pd.DataFrame, out_path: Path) -> None:
    fig, ax = plt.subplots(figsize=(7.5, 4.5), dpi=300)
    enemy_counts = sorted(summary_df["enemy_count"].unique())
    x = np.arange(len(enemy_counts))
    width = 0.25

    for idx, mode in enumerate(MODE_ORDER):
        sub = summary_df[summary_df["mode"] == mode].set_index("enemy_count").reindex(enemy_counts)
        bars = ax.bar(
            x + (idx - 1) * width,
            sub["mean_gc_kb_per_frame"],
            width,
            color=MODE_COLORS[mode],
            label=MODE_LABELS[mode],
        )
        ax.bar_label(bars, fmt="%.1f", padding=2, fontsize=8)

    ax.set_title("Mean Managed GC Allocation per Frame (KB)")
    ax.set_xlabel("Active Enemy Count (N)")
    ax.set_ylabel("GC Allocation (KB / frame)")
    ax.set_xticks(x, [str(n) for n in enemy_counts])
    ax.legend(frameon=False)
    fig.tight_layout()
    fig.savefig(out_path, dpi=300)
    plt.close(fig)
    print(f"[OK] Saved {out_path}")


def plot_macro_query(summary_df: pd.DataFrame, out_path: Path) -> None:
    fig, ax = plt.subplots(figsize=(7.5, 4.5), dpi=300)
    enemy_counts = sorted(summary_df["enemy_count"].unique())

    for mode in MODE_ORDER:
        sub = summary_df[summary_df["mode"] == mode].sort_values("enemy_count")
        if sub.empty:
            continue
        ax.plot(
            sub["enemy_count"],
            sub["mean_query_ms"],
            marker="o",
            linewidth=2,
            color=MODE_COLORS[mode],
            label=MODE_LABELS[mode],
        )

    ax.set_title("Per-Frame Targeting Block Time (12 Queries + V2 Grid Sync)")
    ax.set_xlabel("Active Enemy Count (N)")
    ax.set_ylabel("Query Block Time (ms / frame)")
    ax.set_xticks(enemy_counts)
    ax.legend(frameon=False)
    fig.tight_layout()
    fig.savefig(out_path, dpi=300)
    plt.close(fig)
    print(f"[OK] Saved {out_path}")


def main() -> int:
    repo_root = Path(__file__).resolve().parent.parent
    results_dir = repo_root / "results"
    figures_dir = results_dir / "figures"
    results_dir.mkdir(parents=True, exist_ok=True)
    figures_dir.mkdir(parents=True, exist_ok=True)

    configure_plot_style()
    stats_rows: list[dict] = []

    analyze_micro(results_dir, figures_dir, stats_rows)
    analyze_macro(results_dir, figures_dir, stats_rows)

    if stats_rows:
        stats_df = pd.DataFrame(stats_rows)
        stats_path = results_dir / "perf_stats_tests.csv"
        stats_df.to_csv(stats_path, index=False)
        print(f"[OK] Wrote {stats_path} ({len(stats_df)} statistical comparisons)")
    else:
        print("[WARN] No benchmark CSV files found in results/.")
        return 1

    return 0


if __name__ == "__main__":
    sys.exit(main())
