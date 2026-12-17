#!/usr/bin/env bash
set -euo pipefail
cd /workspace/cities_skyline
export DOTNET_ROOT=/workspace/.dotnet
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_HOME=/workspace/scratch/cli DOTNET_GENERATE_ASPNET_CERTIFICATE=false
export NUGET_PACKAGES=/workspace/scratch/nuget DOTNET_TieredCompilation=0 DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build tools/Bench -c Release --disable-build-servers
dotnet tools/Bench/bin/Release/net8.0/Bench.dll "$@"
