"""Render a realistic 5.56/carbine gunshot with concrete harbor slapback for HBR-30X Nocturne."""
from array import array
import math
from pathlib import Path
import random
import sys
import wave

RATE = 44100
DURATION = 0.56
OUT = Path(__file__).resolve().parents[1] / "Assets/Env/Harbor/Nocturne pulse.wav"


def render():
    n_samples = round(DURATION * RATE)
    dry = [0.0] * n_samples
    rng = random.Random(4104)

    # Filter states for multi-band noise shaping
    hp_prev_x = 0.0
    hp_prev_y = 0.0
    lp_sub = 0.0
    lp_bark = 0.0
    hp_bark_prev = 0.0
    lp_tail = 0.0

    # Phases for chamber pressure punch & steel bolt carrier clack
    pressure_phase = 0.0
    bolt_modes = (1820.0, 4280.0, 6940.0)
    bolt_phases = [0.0, 0.0, 0.0]

    for i in range(n_samples):
        t = i / RATE
        white = rng.uniform(-1.0, 1.0)

        # 1. Supersonic Muzzle Crack (0..6ms): sharp asymmetric high-passed transient
        hp_prev_y = 0.84 * (hp_prev_y + white - hp_prev_x)
        hp_prev_x = white
        crack_env = min(t / 0.00025, 1.0) * math.exp(-t / 0.0022)
        crack = math.tanh((hp_prev_y * 1.45 + 0.25) * 2.2) * crack_env * 0.95

        # 2. Chest-Thumping Chamber Pressure Punch (0..48ms): 155 Hz -> 42 Hz sweep + sub turbulence
        inst_freq = 42.0 + 113.0 * math.exp(-t / 0.0095)
        pressure_phase += math.tau * inst_freq / RATE
        lp_sub += 0.036 * (white - lp_sub)  # ~260 Hz lowpass
        punch_env = min(t / 0.0006, 1.0) * math.exp(-t / 0.017)
        punch = (0.72 * math.sin(pressure_phase) + 0.58 * lp_sub) * punch_env * 0.92

        # 3. Dry Gunpowder Bark (3..115ms): nonlinearly saturated mid-band blast
        lp_bark += 0.38 * (white - lp_bark)
        band_bark = lp_bark - 0.85 * hp_bark_prev
        hp_bark_prev = lp_bark * 0.92
        bark_env = min(max(0.0, t - 0.001) / 0.002, 1.0) * math.exp(-t / 0.028)
        bark = math.tanh(band_bark * 2.55) * bark_env * 0.72

        # 4. Steel Bolt Carrier Clack (14ms unlock & 48ms lock-up)
        bolt = 0.0
        for idx, freq in enumerate(bolt_modes):
            bolt_phases[idx] += math.tau * freq / RATE
        if t >= 0.014:
            dt1 = t - 0.014
            b_env1 = min(dt1 / 0.0004, 1.0) * math.exp(-dt1 / 0.0055)
            bolt += (0.50 * math.sin(bolt_phases[0]) + 0.34 * math.sin(bolt_phases[1]) + 0.22 * math.sin(bolt_phases[2])) * b_env1 * 0.24
        if t >= 0.048:
            dt2 = t - 0.048
            b_env2 = min(dt2 / 0.0004, 1.0) * math.exp(-dt2 / 0.0075)
            bolt += (0.42 * math.sin(bolt_phases[0] * 1.07) + 0.36 * math.sin(bolt_phases[1] * 0.96) + 0.25 * math.sin(bolt_phases[2] * 1.03)) * b_env2 * 0.20

        # Diffuse concrete tail source (pre-filtered noise starting around 30ms)
        lp_tail += 0.14 * (white - lp_tail)
        diffuse_noise = lp_tail * min(max(0.0, t - 0.028) / 0.018, 1.0) * math.exp(-max(0.0, t - 0.028) / 0.125) * 0.28

        dry[i] = crack + punch + bark + bolt + diffuse_noise

    # 5. Open Concrete Harbor Slapback Tail (38ms, 74ms, 122ms, 195ms) + smooth fade-out
    taps = (
        (round(0.038 * RATE), 0.26),
        (round(0.074 * RATE), 0.18),
        (round(0.122 * RATE), 0.11),
        (round(0.195 * RATE), 0.065),
    )
    wet_lp = 0.0
    samples = array("h")
    for i in range(n_samples):
        refl = 0.0
        for delay, gain in taps:
            if i >= delay:
                refl += dry[i - delay] * gain
        wet_lp += 0.22 * (refl - wet_lp)
        t = i / RATE
        fade = min(1.0, (DURATION - t) / 0.035)
        mixed = (dry[i] + wet_lp) * fade
        samples.append(round(31500.0 * math.tanh(mixed * 1.15)))

    if sys.byteorder != "little":
        samples.byteswap()
    with wave.open(str(OUT), "wb") as out:
        out.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        out.writeframes(samples.tobytes())


if __name__ == "__main__":
    render()
