# Standalone regression checks

From the project root, with .NET 10 installed, run:

```powershell
$env:DOTNET_CLI_HOME = Join-Path (Get-Location) 'Assets/FrozenBox/StatsSystem/Tests~/.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
dotnet run --project Assets/FrozenBox/StatsSystem/Tests~/StatsValidation.csproj
```

The project has no external package dependencies. The trailing `~` prevents Unity from importing the adapters and generated build files.

The harness compiles linked production sources and uses minimal adapters for Unity, R3 and NGO. The NGO adapter models Distributed Authority: the owner is the authority and writes the snapshot, other peers receive it. It checks stat arithmetic, snapshots and delta serialization, controller publication and late-join application, and saturation-affector behavior. It does not validate Unity compilation, native NGO serialization, generated RPC execution or transport. These still require host/client Play Mode tests in Unity.
