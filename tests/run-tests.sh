#!/usr/bin/env bash
set -euo pipefail

dotnet=${DOTNET:-dotnet}
repo=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)
out_dir="/tmp/gta5dronefpv-tests"
mkdir -p "$out_dir"

cat > "$out_dir/DroneTests.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>5</LangVersion>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="$repo/src/DroneMath.cs" />
    <Compile Include="$repo/src/DroneSettings.cs" />
    <Compile Include="$repo/src/DronePhysics.cs" />
    <Compile Include="$repo/src/DroneCourses.cs" />
    <Compile Include="$repo/src/DroneMissions.cs" />
    <Compile Include="$repo/src/SaveFile.cs" />
    <Compile Include="$repo/src/Notices.cs" />
    <Compile Include="$repo/tests/DroneTests.cs" />
  </ItemGroup>
</Project>
EOF

"$dotnet" run --project "$out_dir/DroneTests.csproj" --nologo
rm -rf "$out_dir"
