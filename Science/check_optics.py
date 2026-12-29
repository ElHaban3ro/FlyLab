"""Measure the compiled player's RGB captures. No postprocessing of the images."""
import json
import struct
import subprocess
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[1]


def read(name):
    path = Path(f"/tmp/fly-{name}.png")
    with path.open("rb") as f:
        assert f.read(8) == b"\x89PNG\r\n\x1a\n"
        f.seek(16)
        width, height = struct.unpack(">II", f.read(8))
    data = subprocess.check_output(["ffmpeg", "-v", "error", "-i", str(path), "-pix_fmt", "rgb24",
                                    "-f", "rawvideo", "-frames:v", "1", "-"])
    return np.frombuffer(data, dtype=np.uint8).reshape(height, width, 3).astype(np.float32)


def energy(image):
    gray = image @ np.array([.299, .587, .114], np.float32)
    return float(np.mean(abs(np.diff(gray, axis=1))) + np.mean(abs(np.diff(gray, axis=0))))


def check():
    on = read("head")
    off = read("focus-off")
    exterior = read("exterior")
    zero = read("head-zero")
    h, w, _ = on.shape
    scale = np.clip(min(w/1320, h/820), .57, 2.1)
    top = round(68 * scale)
    bottom = h - round(234 * scale)
    height = bottom - top
    width = round(w * 1.08/2.08)
    assert all(pic.shape == on.shape for pic in (off, exterior, zero))

    def crop(pic, x0, x1, y0, y1):
        return pic[top+round(y0*height):top+round(y1*height), round(x0*width):round(x1*width)]

    def change(x0, x1, y0, y1):
        a, b = [energy(crop(img, x0, x1, y0, y1)) for img in (on, off)]
        return round(a / max(b, 1e-6), 5)

    # The same exposure, pose, focus distance, time and stimulus. Exclude
    # the instrument labels, controls and the independent map.
    bg = change(.835, .985, .23, .81)
    focus = change(.37, .57, .37, .515)
    right = np.s_[top+4:bottom-4, width+5:w-1]
    max_map_error = int(max(np.max(abs(on[right] - img[right])) for img in (off, exterior)))
    roi = crop(on-exterior, .28, .67, .28, .60)
    revealed = int(np.sum(roi[:, :, 2]>34))
    differ = crop(abs(on-zero), .17, .84, .19, .8)
    changed = int((differ.max(2)>23).sum())
    edge = crop(abs(on-zero), .0, .14, .20, .81)
    leak = int((edge.max(2)>5).sum())
    result = dict(resolution=[w, h], background_gradient_ratio=bg,
                  brain_gradient_ratio=focus, other_panel_max_change=max_map_error,
                  revealed_blue_pixels=revealed, spike_pixels_above_23=changed,
                  spike_pixels_outside_head_sample=leak)
    print(result, flush=True)
    assert 0 < bg < .88 and .92 < focus < 1.08, "Lens did not isolate the focal plane"
    assert revealed > .009*height*width and max_map_error < 2, "Reveal or map isolation"
    assert changed > .0006*height*width and leak==0, "No neural response or stray signals"
    return result


if __name__ == "__main__":
    output = check()
    (ROOT / "Reports/Optica.json").write_text(json.dumps(output, indent=2) + "\n")
