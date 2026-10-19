"""Otomatik testin kaydettiği WAV'ları ölçer: kırpılma, tık/çatırtı, seviye, tizlik + spektrogram."""
import sys
import wave
from pathlib import Path

import numpy as np
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt


def load(path):
    with wave.open(str(path), "rb") as w:
        ch, rate, n = w.getnchannels(), w.getframerate(), w.getnframes()
        raw = np.frombuffer(w.readframes(n), dtype=np.int16).astype(np.float32) / 32768.0
    return raw.reshape(-1, ch).mean(axis=1), rate


def analyze(path, out_dir):
    x, rate = load(path)
    if len(x) == 0:
        print(f"{path.name}: BOŞ")
        return
    dur = len(x) / rate
    peak = np.max(np.abs(x))
    rms = np.sqrt(np.mean(x ** 2)) + 1e-9
    clipped = np.mean(np.abs(x) > 0.98) * 100
    d = np.abs(np.diff(x))
    # 2 kHz'e kadar içerikte doğal örnek farkı ~0.15; üstü süreksizlik (tık) belirtisi
    clicks = int(np.sum(d > 0.25))
    spec = np.abs(np.fft.rfft(x * np.hanning(len(x))))
    freqs = np.fft.rfftfreq(len(x), 1 / rate)
    energy = spec ** 2
    centroid = float(np.sum(freqs * energy) / np.sum(energy))
    harsh = float(np.sum(energy[freqs > 4000]) / np.sum(energy) * 100)
    sub = float(np.sum(energy[freqs < 60]) / np.sum(energy) * 100)
    # 50 ms pencerelerde seviye sıçraması (ani patlama / üst üste binme)
    win = int(rate * 0.05)
    frames = x[: len(x) // win * win].reshape(-1, win)
    levels = 20 * np.log10(np.sqrt(np.mean(frames ** 2, axis=1)) + 1e-6)
    jumps = int(np.sum(np.diff(levels) > 12))
    print(f"{path.name}: {dur:.1f}s  tepe {20*np.log10(peak+1e-9):.1f} dBFS  RMS {20*np.log10(rms):.1f} dBFS  "
          f"kırpılma %{clipped:.3f}  tık {clicks}  ani-seviye {jumps}  merkez {centroid:.0f} Hz  "
          f">4kHz %{harsh:.1f}  <60Hz %{sub:.1f}")

    fig, ax = plt.subplots(2, 1, figsize=(11, 6))
    t = np.arange(len(x)) / rate
    ax[0].plot(t, x, lw=0.4)
    ax[0].set_ylim(-1, 1)
    ax[0].set_title(f"{path.name} dalga formu")
    ax[1].specgram(x, NFFT=2048, Fs=rate, noverlap=1536, cmap="magma", vmin=-120)
    ax[1].set_ylim(0, 6000)
    ax[1].set_ylabel("Hz")
    fig.tight_layout()
    fig.savefig(out_dir / (path.stem + "_spektrum.png"), dpi=80)
    plt.close(fig)


if __name__ == "__main__":
    d = Path(sys.argv[1])
    for p in sorted(d.glob("ses_*.wav")):
        analyze(p, d)
