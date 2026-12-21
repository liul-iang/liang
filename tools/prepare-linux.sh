#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p build
cd build
fetch() {
  local url="$1" file="$2" hash="$3" verifier=sha256sum
  if [[ "$hash" =~ ^[a-f0-9]{128}$ ]]; then verifier=sha512sum; fi
  if [[ ! -f "$file" ]]; then
    curl --fail --location --retry 2 --output "$file.part" "$url"
    printf '%s  %s\n' "$hash" "$file.part" | "$verifier" -c -
    mv "$file.part" "$file"
  fi
  printf '%s  %s\n' "$hash" "$file" | "$verifier" -c -
}
fetch https://builds.dotnet.microsoft.com/dotnet/Runtime/8.0.34/dotnet-runtime-8.0.34-linux-x64.tar.gz dotnet-8.0.34.tgz 3949c533b04b0f2b8ed7f6a595409806857891de07eca5ff2795c3ffecc5c373c8977ce296ea1124cef0890f8afeb3365a3bb8514d11a91ba79adb5c47c27ddb
fetch https://api.nuget.org/v3-flatcontainer/microsoft.net.compilers.toolset/4.12.0/microsoft.net.compilers.toolset.4.12.0.nupkg microsoft.net.compilers.toolset-4.12.0.zip fe24ef31a6ffcb7c49383d2fd362763dee291ad9b9d98cc0c19ef80203b99ebc
fetch https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net48/1.0.3/microsoft.netframework.referenceassemblies.net48.1.0.3.nupkg microsoft.netframework.referenceassemblies.net48.zip 8a7e348538e7eb91351696911689f49e3d4f63f8bab517432bbe159b8b1104a2
tar xzf dotnet-8.0.34.tgz
unzip -oq microsoft.net.compilers.toolset-4.12.0.zip -d microsoft.net.compilers.toolset
unzip -oq microsoft.netframework.referenceassemblies.net48.zip -d microsoft.netframework.referenceassemblies.net48
