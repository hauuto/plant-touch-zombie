"""Generate declared synthetic pointer paths for Unity integration checks, not human evaluation data."""
import json
import math
import random
from pathlib import Path


def line(vertices, samples=12):
    points = []
    for a, b in zip(vertices, vertices[1:]):
        for i in range(samples):
            t = i / samples
            points.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return points + [vertices[-1]]


def generate():
    tau = 2 * math.pi
    circle = [(0.5 + 0.4 * math.cos(tau * i / 96), 0.5 + 0.4 * math.sin(tau * i / 96)) for i in range(97)]
    heart = []
    for i in range(129):
        t = tau * i / 128
        heart.append((16 * math.sin(t) ** 3, -(13 * math.cos(t) - 5 * math.cos(2*t) - 2 * math.cos(3*t) - math.cos(4*t))))
    xmin, xmax = min(p[0] for p in heart), max(p[0] for p in heart)
    ymin, ymax = min(p[1] for p in heart), max(p[1] for p in heart)
    heart = [(0.1 + 0.8*(x-xmin)/(xmax-xmin), 0.1 + 0.8*(y-ymin)/(ymax-ymin)) for x, y in heart]
    star = [(0.5 + (0.43 if i % 2 == 0 else 0.19)*math.cos(-math.pi/2 + math.pi*i/5),
             0.5 + (0.43 if i % 2 == 0 else 0.19)*math.sin(-math.pi/2 + math.pi*i/5)) for i in range(11)]
    hexagon = [(0.5 + 0.43*math.cos(-math.pi/2 + tau*i/6), 0.5 + 0.43*math.sin(-math.pi/2 + tau*i/6)) for i in range(7)]
    shapes = {
        "dash": [line([(0.1,0.5),(0.9,0.5)])],
        "I": [line([(0.5,0.1),(0.5,0.9)])],
        "circle": [circle],
        "wave": [[(0.1+0.8*i/96,0.5-0.15*math.sin(tau*i/96)) for i in range(97)]],
        "V": [line([(0.1,0.1),(0.5,0.9),(0.9,0.1)])],
        "L": [line([(0.25,0.1),(0.25,0.9),(0.8,0.9)])],
        "heart": [heart],
        "triangle": [line([(0.5,0.1),(0.9,0.85),(0.1,0.85),(0.5,0.1)])],
        "N": [line([(0.2,0.9),(0.2,0.1),(0.8,0.9),(0.8,0.1)])],
        "lightning": [line([(0.75,0.1),(0.35,0.45),(0.65,0.45),(0.25,0.9)])],
        "M": [line([(0.1,0.9),(0.1,0.1),(0.5,0.6),(0.9,0.1),(0.9,0.9)])],
        "square": [line([(0.15,0.15),(0.85,0.15),(0.85,0.85),(0.15,0.85),(0.15,0.15)])],
        "E": [line([(0.28,0.1),(0.28,0.9)]), line([(0.28,0.1),(0.8,0.1)]),
              line([(0.28,0.5),(0.7,0.5)]), line([(0.28,0.9),(0.8,0.9)])],
        "star": [line(star)],
        "hexagon": [line(hexagon)],
    }
    # Synthetic polyline paths for lane-command digits 2..6 (NOT real human handwriting)
    digit_shapes = {
        "two": [line([(0.2,0.28),(0.35,0.12),(0.65,0.12),(0.8,0.28),(0.75,0.45),(0.2,0.88),(0.82,0.88)], 8)],
        "three": [line([(0.22,0.15),(0.75,0.15),(0.75,0.45),(0.38,0.5),(0.78,0.58),(0.78,0.85),(0.22,0.85)], 8)],
        "four": [line([(0.62,0.12),(0.18,0.62),(0.85,0.62)], 8), line([(0.65,0.12),(0.65,0.88)], 10)],
        "five": [line([(0.78,0.14),(0.25,0.14),(0.25,0.46),(0.72,0.46),(0.8,0.66),(0.7,0.86),(0.22,0.86)], 8)],
        "six": [line([(0.72,0.14),(0.45,0.16),(0.26,0.36),(0.22,0.66),(0.34,0.86),(0.62,0.88),(0.78,0.72),(0.72,0.52),(0.46,0.48),(0.24,0.60)], 8)],
    }
    def case(name, expected, strokes, target=None):
        return {"name": name, "expectedId": expected, "targetId": target or expected or "dash",
                "strokes": [{"points": [{"x": round(x,6),"y": round(y,6)} for x,y in stroke]} for stroke in strokes]}
    cases = [case(k,k,v) for k,v in shapes.items()]
    cases.extend(case(f"digit_{k}", k, v, "dash") for k, v in digit_shapes.items())
    cases.append(case("valid_circle_wrong_target", "circle", shapes["circle"], "dash"))
    cases.append(case("valid_wave_wrong_target", "wave", shapes["wave"], "dash"))
    cases.append(case("single_tap", None, [[(0.5,0.5)]]))
    rng = random.Random(42)
    cases.append(case("unknown_scribble", None, [line([(rng.uniform(0.1,0.9),rng.uniform(0.1,0.9)) for _ in range(16)], 3)]))
    destination = Path(__file__).resolve().parents[2] / "unity/Assets/Editor/Fixtures/ai-stroke-cases.json"
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(json.dumps({"kind":"synthetic_pointer_replay", "coordinateOrigin":"top-left", "cases":cases},indent=2)+"\n",encoding="utf-8")
    print(destination)


if __name__ == "__main__":
    generate()
