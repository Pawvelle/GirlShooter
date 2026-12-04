"""Render the original single-shot cue for Vesper's fictional port-service emitter."""
from array import array
import math
from pathlib import Path
import random
import sys
import wave

RATE = 44100
OUT = Path(__file__).resolve().parents[1] / "Assets/Env/Harbor/Nocturne pulse.wav"


def render():
    samples = array("h")
    rng = random.Random(4104)
    filtered = 0.0
    for i in range(round(.24 * RATE)):
        t = i / RATE
        # Integrate exponential pitch glides so the two coil resonances keep continuous phase.
        body_phase = math.tau * (76*t + 2.60*(1-math.exp(-63*t)))
        coil_phase = math.tau * (610*t + 12.8*(1-math.exp(-65*t)))
        body = .56*math.sin(body_phase)*math.exp(-28*t)
        coil = (.29*math.sin(coil_phase) + .12*math.sin(1.49*coil_phase))*math.exp(-61*t)
        noise = rng.uniform(-1,1)
        filtered += .29*(noise-filtered)
        tap = .30*(noise-filtered)*math.exp(-362*t)
        release = max(0,t-.062)
        latch = .13*math.sin(math.tau*1570*release)*math.exp(-130*release)
        sample = (body+coil+tap+latch)*min(t*2200,1)*min((.24-t)*160,1)
        samples.append(round(30000*math.tanh(sample)))
    if sys.byteorder != "little":
        samples.byteswap()
    with wave.open(str(OUT), "wb") as out:
        out.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        out.writeframes(samples.tobytes())


if __name__ == "__main__":
    render()
