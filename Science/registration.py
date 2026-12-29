"""Visual registration of FAFB (µm) to the posed NeuroMechFly head (mm).

No anatomical point, edge or solver input is changed. The fit is checked
against a voxel envelope of the cuticle alone, excluding the two eye meshes.
Run with --all-nodes for an exhaustive check of the local packed trees.
"""
import argparse
import json
import struct
from pathlib import Path

import numpy as np
import trimesh
from scipy.ndimage import binary_closing, binary_fill_holes, distance_transform_edt, map_coordinates
from scipy.spatial.transform import Rotation

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "Assets/StreamingAssets"
RES = ROOT / "Assets/Resources"
OUT = ROOT / "Reports/Registro-cabeza.json"
PITCH = .004  # millimetres
PAIRS = ("LA", "LO", "ME", "AL", "MB_CA", "AOTU")
# Uniform conservative visual fit inside the open CT mesh. Normalized to
# the midpoint of the eye centroids. No anisotropic scaling of FAFB.
SCALE = .714
OFFSET = np.array([-.073, .025, -.023])


def mesh(f):
    n, t = struct.unpack("<ii", f.read(8))
    v = np.fromfile(f, "<f4", 3*n).reshape(-1, 3).astype(float)
    faces = np.fromfile(f, "<i4", t).reshape(-1, 3)
    return v, faces


def meshes():
    body, regs = {}, {}
    with (RES / "Body.bytes").open("rb") as f:
        while True:
            name = bytearray()
            while (c := f.read(1)) not in (b"", b"\0"):
                name += c
            if not name:
                break
            body[name.decode()] = mesh(f)
    with (DATA / "regions.fw").open("rb") as f:
        magic, count = struct.unpack("<4sI", f.read(8))
        assert magic == b"FW03" and count == 78
        for _ in range(count):
            name = f.read(struct.unpack("<H", f.read(2))[0]).decode()
            regs[name] = mesh(f)[0]
    return body, regs


def anchors():
    with (DATA / "cells.fw").open("rb") as f:
        magic, n, entries = struct.unpack("<4sii", f.read(12))
        assert magic == b"FW02" and n == 138639
        for _ in range(entries):
            f.read(struct.unpack("<H", f.read(2))[0])
        cells = np.fromfile(f, dtype=[("id", "<i8"), ("point", "<f4", 3),
                                     ("flag", "u1"), ("tokens", "<u2", 6)], count=n)
        return cells["point"][cells["flag"] > 0]


def orientation(body, reg):
    def unit(v):
        return v / np.linalg.norm(v)

    # FAFB coordinates in the player are already dorsal-up. Average the
    # measured left-right vectors and map animal left to body +Z.
    lateral = unit(sum(reg[k+"_L"].mean(0) - reg[k+"_R"].mean(0) for k in PAIRS))
    forward = unit(np.cross(lateral, [0., 1., 0.]))
    up = np.cross(forward, lateral)
    eye_axes = []
    for side in "LR":
        axis = np.linalg.eigh(np.cov(body[side+"Eye"][0].T))[1][:, -1]
        eye_axes.append(axis * np.sign(axis[1]))
    dorsal = np.mean(eye_axes, axis=0)
    pitch = np.arctan2(-dorsal[0], dorsal[1])
    tilt = Rotation.from_rotvec([0., 0., pitch]).as_matrix()
    rot = tilt @ np.vstack((forward, up, lateral))
    np.testing.assert_allclose(rot @ rot.T, np.eye(3), atol=1e-8)
    center = np.mean([body[k+"Eye"][0].mean(0) for k in "LR"], axis=0) + OFFSET
    return rot*SCALE/1000., center


def check(body, reg, matrix, center, all_nodes):
    model = trimesh.Trimesh(*body["Head"], process=False)
    grid = model.voxelized(PITCH)
    org = grid.transform[:3, 3] - 4*PITCH
    shell = np.pad(grid.matrix, 4)
    inside = binary_fill_holes(shell | binary_closing(shell, iterations=2))
    volume = inside.sum()*PITCH**3
    assert .103 < volume < .133, "Check the CT mesh and units"
    distance = distance_transform_edt(inside)*PITCH

    def world(v):
        return v @ matrix.T + center

    def margins(v):
        idx = (world(v)-org)/PITCH
        return map_coordinates(distance, idx.T, order=1, mode="constant")

    landmarks = {k: world(reg[k].mean(0)) for k in [name+"_"+lr for name in PAIRS for lr in "LR"] + ["GNG", "PB"]}
    for lr, sign in (("L", 1), ("R", -1)):
        assert sign*landmarks["LA_"+lr][2] > sign*landmarks["ME_"+lr][2] > 0.
        assert sign*landmarks["LA_"+lr][2] < sign*body[lr+"Eye"][0].mean(0)[2]
        assert landmarks["AL_"+lr][0] > landmarks["MB_CA_"+lr][0]
    assert landmarks["PB"][1] > landmarks["GNG"][1]
    results = {}
    cloud = np.memmap(DATA / "cloud.fw", "<f4", mode="r", offset=4).reshape(-1, 4)
    for label, v in (("region_vertices", np.vstack(list(reg.values()))),
                     ("annotated_positions", anchors()), ("swc_overview", cloud[:, :3])):
        d = margins(v)
        results[label] = dict(count=len(v), outside=int((d <= 0).sum()), min_grid_margin_um=round(float(d.min()*1000), 2))
    if all_nodes:
        n = outside = 0
        minimum = 1.
        for i in range(4):
            trees = np.memmap(DATA / f"arbors-{i}.fw", [("pos", "<u2", 3), ("parent", "<i4")], mode="r")
            for start in range(0, len(trees), 500000):
                xyz = trees["pos"][start:start+500000] * [.016, -.016, .016] + [-524., 255., -139.]
                d = margins(xyz)
                n += len(d)
                outside += int((d <= 0).sum())
                minimum = min(minimum, d.min())
        assert n == 268127063
        results["swc_nodes"] = dict(count=n, outside=outside, min_grid_margin_um=round(float(minimum*1000), 2))
    print(results, flush=True)
    assert not any(row["outside"] for row in results.values()), "A point falls outside the CT head envelope"
    return dict(visual_fit_only=True, scale=SCALE, grid_pitch_um=PITCH*1000,
                volume_mm3=round(float(volume), 6), region_count=len(reg),
                landmarks_mm={k: p.round(6).tolist() for k, p in landmarks.items()}, checks=results)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--all-nodes", action="store_true")
    parser.add_argument("--write", action="store_true", help="Regenerate the Unity transform and audited report")
    args = parser.parse_args()
    body, reg = meshes()
    matrix, center = orientation(body, reg)
    fit = {"matrix": np.column_stack((matrix, center)).round(11).ravel().tolist()}
    path = RES / "HeadRegistration.json"
    audit = check(body, reg, matrix, center, args.all_nodes)
    if args.write:
        if not args.all_nodes:
            parser.error("--write requires --all-nodes")
        path.write_text(json.dumps(fit, indent=2) + "\n")
        OUT.write_text(json.dumps(audit | fit, indent=2) + "\n")
    else:
        np.testing.assert_allclose(json.loads(path.read_text())["matrix"], fit["matrix"], atol=1.e-8)
        for key, row in audit["checks"].items():
            assert json.loads(OUT.read_text())["checks"][key] == row
