#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

GAME_DIR="$(realpath ../data)"
SMAPI_DIR="$PWD/lib"
SMAPI_VERSION="${SMAPI_VERSION:-latest}"

# Check Stardew Valley game files
if [ ! -f "$GAME_DIR/Stardew Valley.dll" ]; then
    echo "ERROR: Stardew Valley.dll not found in $GAME_DIR"
    exit 1
fi

mkdir -p "$SMAPI_DIR" ../mods

# Download SMAPI release information
echo "Checking SMAPI version..."

API="https://api.github.com/repos/Pathoschild/SMAPI/releases"

if [ "$SMAPI_VERSION" = "latest" ]; then
    API="$API/latest"
else
    API="$API/tags/$SMAPI_VERSION"
fi

RELEASE=$(curl -fsSL "$API")

VERSION=$(echo "$RELEASE" | jq -er '.tag_name')

DOWNLOAD_URL=$(echo "$RELEASE" | jq -er '
    [.assets[]
    | select(.name | endswith("-installer.zip"))
    | .browser_download_url][0]
')

echo "SMAPI version: $VERSION"

# Download and extract SMAPI if the version has changed
if [ ! -f "$SMAPI_DIR/StardewModdingAPI.dll" ] ||
   [ "$(cat "$SMAPI_DIR/version.txt" 2>/dev/null || true)" != "$VERSION" ]; then

    echo "Downloading SMAPI $VERSION..."

    TMP_DIR=$(mktemp -d)
    trap 'rm -rf "$TMP_DIR"' EXIT

    curl -fL "$DOWNLOAD_URL" -o "$TMP_DIR/smapi.zip"

    unzip -q "$TMP_DIR/smapi.zip" -d "$TMP_DIR/installer"

    INSTALL_DAT=$(find "$TMP_DIR/installer" \
        \( -path '*/unix/install.dat' -o -path '*/linux/install.dat' \) \
        -print -quit)

    if [ -z "$INSTALL_DAT" ]; then
        echo "ERROR: SMAPI install.dat not found"
        exit 1
    fi

    unzip -q "$INSTALL_DAT" -d "$TMP_DIR/smapi"

    SMAPI_DLL=$(find "$TMP_DIR/smapi" \
        -name StardewModdingAPI.dll -print -quit)

    if [ -z "$SMAPI_DLL" ]; then
        echo "ERROR: StardewModdingAPI.dll not found"
        exit 1
    fi

    rm -rf "$SMAPI_DIR"
    mkdir -p "$SMAPI_DIR"

    cp -a "$(dirname "$SMAPI_DLL")/." "$SMAPI_DIR/"

    echo "$VERSION" > "$SMAPI_DIR/version.txt"

else
    echo "SMAPI $VERSION already downloaded."
fi

# Prepare build directory
rm -rf build
mkdir -p build/Farmageddon

# Compile Farmageddon
echo "Compiling Farmageddon..."

docker run --rm \
    --user "$(id -u):$(id -g)" \
    -e HOME=/tmp \
    -e DOTNET_CLI_HOME=/tmp \
    -e XDG_DATA_HOME=/tmp/.local/share \
    -e XDG_CACHE_HOME=/tmp/.cache \
    -e NUGET_PACKAGES=/tmp/.nuget/packages \
    -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    -e DOTNET_NOLOGO=1 \
    -v "$PWD:/src" \
    -v "$GAME_DIR:/game:ro" \
    -w /src \
    mcr.microsoft.com/dotnet/sdk:6.0 \
    dotnet build Farmageddon.csproj \
        -p:GamePath=/game \
        -c Release \
        -o build/Farmageddon

# Include mod files
cp manifest.json index.html build/Farmageddon/

# Create mod ZIP
rm -f ../mods/Farmageddon.zip

(
    cd build
    zip -r ../../mods/Farmageddon.zip Farmageddon \
        -x "*.pdb"
)

echo ""
echo "========================================"
echo "Farmageddon build complete"
echo "SMAPI version: $VERSION"
echo "========================================"

ls -lh ../mods/Farmageddon.zip
