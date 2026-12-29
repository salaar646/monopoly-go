#!/bin/sh
set -eu
# The cloud sandbox has a read-only home directory.
if [ -x /workspace/.tools/dotnet/dotnet ]; then
    export DOTNET_ROOT=/workspace/.tools/dotnet
    export DOTNET_CLI_HOME=/workspace/.tools/cli
    export XDG_DATA_HOME=/workspace/.tools/share
    export TMPDIR=/workspace/.tools/tmp
    mkdir -p "$TMPDIR"
    export NUGET_PACKAGES=/workspace/.tools/packages
    export PATH="$DOTNET_ROOT:$PATH"
fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
exec dotnet "$@"
