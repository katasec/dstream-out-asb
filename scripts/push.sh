#!/usr/bin/env bash
set -eo pipefail

# Push dstream-out-asb as OCI artifact to GHCR
# Binary names use Go platform convention (plugin.<os>_<arch>) for CLI compatibility

export PATH="/usr/local/bin:$PATH"

REPO="katasec/dstream-out-asb"
TAG="${TAG:-$(git describe --tags --abbrev=0 2>/dev/null || echo 'v0.1.0')}"
TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

DOTNET="${DOTNET:-dotnet}"

echo "Building cross-platform .NET binaries for ${TAG}..."

# Build each platform: go_name -> dotnet_rid
build_platform() {
  local go_name="$1" rid="$2"
  local outfile="plugin.${go_name}"
  [[ $go_name == windows_* ]] && outfile+=".exe"

  echo "   ${outfile} (${rid})"
  $DOTNET publish dstream-out-asb.csproj \
    --configuration Release \
    --runtime "$rid" \
    --self-contained true \
    --output "${TMP_DIR}/${rid}" \
    /p:PublishSingleFile=true \
    /p:PublishTrimmed=false \
    -v quiet

  local src="${TMP_DIR}/${rid}/dstream-out-asb"
  [[ $go_name == windows_* ]] && src+=".exe"
  cp "$src" "${TMP_DIR}/${outfile}"
}

build_platform "linux_amd64"   "linux-x64"
build_platform "linux_arm64"   "linux-arm64"
build_platform "darwin_amd64"  "osx-x64"
build_platform "darwin_arm64"  "osx-arm64"
build_platform "windows_amd64" "win-x64"

# Create provider manifest
cat > "${TMP_DIR}/provider.json" << EOF
{
  "name": "dstream-out-asb",
  "version": "${TAG}",
  "description": "DStream output provider for Azure Service Bus with Pulumi infrastructure lifecycle",
  "type": "output",
  "sdk_version": "0.1.1",
  "platforms": ["linux_amd64", "linux_arm64", "darwin_amd64", "darwin_arm64", "windows_amd64"]
}
EOF

# Push OCI artifact
cd "$TMP_DIR"
echo "Pushing to ghcr.io/${REPO}:${TAG}..."
oras push "ghcr.io/${REPO}:${TAG}" \
  --artifact-type "application/vnd.dstream.provider" \
  --annotation "org.opencontainers.image.description=DStream Azure Service Bus output provider" \
  --annotation "org.opencontainers.image.source=https://github.com/${REPO}" \
  --annotation "org.opencontainers.image.version=${TAG}" \
  plugin.linux_amd64 \
  plugin.linux_arm64 \
  plugin.darwin_amd64 \
  plugin.darwin_arm64 \
  plugin.windows_amd64.exe \
  provider.json

echo "Pushed: ghcr.io/${REPO}:${TAG}"
