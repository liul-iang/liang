#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "$0")" && pwd)"
tool="$(cd "${MIST_TOOLCHAIN_DIR:-$root/build}" && pwd)"
out="${MIST_BUILD_OUT:-$root/app}"
mkdir -p "$out"
out="$(cd "$out" && pwd)"

if [[ -x "$tool/dotnet" && ! -d "$tool/dotnet" ]]; then
    runtime="$tool/dotnet"
else
    runtime="$tool/dotnet/dotnet"
fi
if [[ -d "$tool/compiler" ]]; then
    compiler="$tool/compiler/tasks/netcore/bincore/csc.dll"
    ref="$tool/refs/build/.NETFramework/v4.8"
else
    compiler="$tool/microsoft.net.compilers.toolset/tasks/netcore/bincore/csc.dll"
    ref="$tool/microsoft.netframework.referenceassemblies.net48/build/.NETFramework/v4.8"
fi
test -x "$runtime" && test -f "$compiler" && test -f "$ref/PresentationFramework.dll" || {
    printf '%s\n' "Missing toolchain. Run bash tools/prepare-linux.sh or set MIST_TOOLCHAIN_DIR to a prepared toolchain." >&2
    exit 1
}

cd "$root/app"
opts=(/nologo /warn:4 /noconfig /nostdlib+ /langversion:5 /optimize+ /deterministic+ /platform:x64 /codepage:65001 "/pathmap:$PWD=/_/Mist/app")
for name in mscorlib System System.Core Microsoft.CSharp System.Web.Extensions System.Management System.Xaml System.Windows.Forms System.Drawing WindowsBase PresentationFramework PresentationCore System.Xml System.Net.Http; do
    opts+=("/r:$ref/$name.dll")
done
opts+=(/win32icon:mist.ico /res:skin.js,skin.js /res:start.js,start.js /res:LICENSE,LICENSE /res:Window.xaml,Window.xaml /res:LUCIDE-LICENSE,LUCIDE-LICENSE)
files=(Studio.cs Editor.cs WindowMirror.cs Wallpaper.cs Desktop.cs Setup.cs Log.cs Templates.cs EditorFeatures.cs)
DOTNET_ROLL_FORWARD=Major "$runtime" "$compiler" "${opts[@]}" /target:winexe /main:Mist.Studio "/out:$out/Mist.exe" "${files[@]}"
DOTNET_ROLL_FORWARD=Major "$runtime" "$compiler" "${opts[@]}" /target:exe /main:Mist.Tests "/out:$out/Tests.exe" "${files[@]}" Tests.cs
