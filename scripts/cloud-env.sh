# In einer Bash-Shell mit "source scripts/cloud-env.sh" aktivieren.
export DOTNET_ROOT=/workspace/.amcore-sdk
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_HOME=/workspace/.amcore-tools
export NUGET_PACKAGES=/workspace/.amcore-packages
export XDG_DATA_HOME=/workspace/.amcore-tools/data
export DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true
