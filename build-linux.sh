#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 2 ]]; then
    echo "Usage: $0 /path/to/ScriptHookVDotNet3.dll /path/to/net48-reference-directory" >&2
    exit 2
fi

api=$1
references=$2
dotnet=${DOTNET:-dotnet}
repo=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
sdk_version=$("$dotnet" --version)
sdk_root=$("$dotnet" --list-sdks | awk -v version="$sdk_version" '
    $1 == version { sub(/^[^[]*\[/, ""); sub(/\]$/, ""); print; exit }
')
compiler="$sdk_root/$sdk_version/Roslyn/bincore/csc.dll"
if [[ ! -f $api || ! -f $compiler ]]; then
    echo "Cannot find ScriptHookVDotNet3.dll or the C# compiler. Check the API path and .NET SDK." >&2
    exit 2
fi

mkdir -p "$repo/bin"
"$dotnet" "$compiler" -nologo -noconfig -nostdlib -langversion:5 -target:library -optimize+ \
    "-out:$repo/bin/GTA5DroneFPV.dll" "-r:$api" \
    "-r:$references/mscorlib.dll" "-r:$references/System.dll" \
    "-r:$references/System.Core.dll" "-r:$references/System.Drawing.dll" \
    "-r:$references/System.Windows.Forms.dll" "$repo"/src/*.cs
