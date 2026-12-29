#!/bin/zsh
set -eu
cd "${0:A:h}"
dest=../Assets/Plugins/macOS
mu=../Science/.venv/lib/python3.12/site-packages/mujoco
flags=(-std=c++17 -arch arm64 -mmacosx-version-min=12.0 -O3 -ffp-contract=off -fvisibility=hidden -dynamiclib)
clang++ $flags -Wl,-install_name,@loader_path/libFlyBrain.dylib FlyBrain.cpp -o libFlyBrain.dylib
cp "$mu/libmujoco.4.2.0.dylib" libmujoco.dylib
install_name_tool -id @loader_path/libmujoco.dylib libmujoco.dylib
clang++ $flags -Wl,-install_name,@loader_path/libFlyBody.dylib -I"$mu/include" Animal.cpp ./libFlyBrain.dylib ./libmujoco.dylib -o libFlyBody.dylib
for lib in libFlyBrain.dylib libmujoco.dylib libFlyBody.dylib; do
    codesign -fs - "$lib"
    cp "$lib" "$dest/$lib"
done
licenses="$mu-4.2.0.dist-info/licenses"
cat "$licenses/LICENSE" "$licenses/LICENSES_THIRD_PARTY.md" > ../Assets/StreamingAssets/MuJoCo-Licenses.txt
