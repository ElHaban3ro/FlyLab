#!/bin/zsh
# APFS staging avoids writing four more gigabytes each time Unity rebuilds.
set -eu
cd "${0:A:h:h}"
if pgrep -x -U "$(id -u)" FlyLab >/dev/null; then
    echo "FlyLab sigue abierto. Se conserva la sesión." >&2
    exit 73
fi
method=${1:-Build}
case "$method" in
    Make|Compile|Build) ;;
    *) echo "Uso: ./Engine/stage.sh Make|Compile|Build" >&2; exit 64 ;;
esac
mirror="$PWD/.scratch/Unity"
file="$PWD/.scratch/Release/FlyLab.app"
if [[ "${FLY_TEST:-0}" == 1 ]]; then file="$PWD/.scratch/Verification.app"; fi
export FLY_TARGET="$file"
mkdir -p "$mirror/Assets" "$PWD/.scratch/Release"
rsync -a --exclude='*.fw' --exclude='*.fw.meta' Assets/ "$mirror/Assets/"
rsync -a Packages ProjectSettings "$mirror/"
data="$file/Contents/Resources/Data/StreamingAssets"
if [[ "$method" != Make && -d "$data" ]]; then
    for src in Assets/StreamingAssets/*.fw; do
        if [[ -e "$data/${src:t}" ]]; then unlink "$data/${src:t}"; fi
    done
fi
log="/tmp/fly-stage-$method.log"
"${UNITY_EDITOR:-$(cat unity-path)}" -batchmode -nographics -quit -projectPath "$mirror" -executeMethod "Assemble.$method" -logFile "$log" || {
    tail -60 "$log"
    exit 1
}
if grep -E -m5 'error: USS|Shader error|error CS[0-9]+' "$log" >&2; then
    echo "La compilación contiene errores de interfaz o de renderizado." >&2
    exit 1
fi
rsync -a --ignore-existing --include='*/' --include='*.meta' --exclude='*' "$mirror/Assets/" Assets/
if [[ "$method" != Build ]]; then
    rsync -a "$mirror/Assets/Specimen/" Assets/Specimen/
    cp -p "$mirror/Assets/FlyLab.unity" Assets/FlyLab.unity
fi
if [[ "$method" != Make ]]; then
    for src in Assets/StreamingAssets/*.fw; do cp -cp "$src" "$data/"; done
    /usr/bin/plutil -replace LSMultipleInstancesProhibited -bool YES "$file/Contents/Info.plist"
    /usr/bin/codesign --force --sign - --preserve-metadata=entitlements,flags "$file"
    /usr/bin/codesign --verify --deep --strict "$file"
fi
