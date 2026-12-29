"""Pixel tests on unmodified frames rendered by the macOS player with -artFly."""
from pathlib import Path
import json
import re
import sys

import numpy as np
from check_optics import ROOT, read
from check_titles import caption_heights


def check(log):
    text = log.read_text()
    assert "Art check passed." in text
    for face in ("Baskerville Regular", "Baskerville Italic", "Futura Medium", "Menlo Regular"):
        assert "Tipografía editorial · " + face in text, face
    glyphs = re.search(r"Rótulos de presentación · (\d+) glifos de Futura",text)
    assert glyphs and int(glyphs.group(1)) >= 85, "Presentation text did not load"
    assert "Assay 42, 410 cells fired, 16330 spikes, L=60, R=89" in text
    stars = json.loads((ROOT / "Assets/Resources/Orbita.json").read_text())
    assert len(stars) == 480
    reference = read("art-ready")
    h, w = reference.shape[:2]
    # In a paused trial only the 480 discs may vary with film time. The
    # allowance covers antialiasing and fractional panel placement.
    occupied = np.zeros((h,w), dtype=bool)
    changed = abs(read("art-sky") - reference).max(2) > 1
    visible = 0
    quadrants = [0]*4
    for x, y, radius in stars:
        px, py, r = x*w/1000, y*h/750, 2+radius*w/1000
        roi = np.s_[max(0,int(py-r)):int(py+r+1), max(0,int(px-r)):int(px+r+1)]
        occupied[roi] = True
        if changed[roi].any():
            visible += 1
            quadrants[2*int(y>375)+int(x>500)] += 1
    assert visible > 210 and min(quadrants)>25, (visible, quadrants)
    assert not changed[~occupied].any(), "The sky changed something outside its own stars."
    for name in ("art-back", "art-interrupt"):
        error = abs(read(name)-reference).max(2)
        assert error[~occupied].max() <= 1, (name,error.max())
    assert np.mean(abs(read("art-original")-reference).max(2)>8)>.75
    figure = read("art-figure")
    names = ("art-figure","art-after-enter","art-plate","art-assay","art-single")
    labels = {n:caption_heights(read(n)) for n in names}
    heights = [v for pair in labels.values() for v in pair]
    assert min(heights) >= 14 and max(heights)<=39, ("Incomplete labels",labels)
    assert np.allclose(labels["art-figure"],labels["art-after-enter"],atol=1.5), labels
    assay = read("art-assay")
    # A resting overview has no warm or cool activation, even when a
    # neuron is selected in the lab. It lights up with measured spikes.
    def colors(pic):
        panel = pic[int(.25*h):int(.74*h),int(.53*w):]
        return int((np.ptp(panel,axis=2)>25).sum())
    quiet, active = colors(figure), colors(assay)
    assert quiet == 0 and active>.00025*h*w, (quiet, active)
    delta = abs(assay-read("art-no-strips")).max(2)>2
    assert not delta[:int(.81*h)].any(), "Graph toggle moved the specimen or clock."
    assert delta[:, :w//2].sum() > 80 and delta[:, w//2:].sum() > 80
    return dict(resolution=[w,h], stars=len(stars), varying_stars=visible,
                by_quadrant=quadrants, changed_outside_stars=int(changed[~occupied].sum()),
                active_color_at_rest=quiet, active_color_at_one_second=active,
                minimum_caption_height=round(min(heights),2),
                maximum_caption_height=round(max(heights),2), caption_glyphs=int(glyphs.group(1)),
                graph_pixels=int(delta.sum()), measured_spikes=16330, MN9=[60,89])


if __name__ == "__main__":
    result = check(Path(sys.argv[1]))
    print(json.dumps(result,ensure_ascii=False))
    if len(sys.argv)>2:
        Path(sys.argv[2]).write_text(json.dumps(result,indent=2)+"\n")
