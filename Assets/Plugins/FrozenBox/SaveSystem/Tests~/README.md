# Standalone regression checks

From the project root, with .NET 10 installed and the project opened in Unity at least once (the
harness references the Newtonsoft.Json that Unity resolved into `Library/PackageCache`), run:

```powershell
$env:DOTNET_CLI_HOME = Join-Path (Get-Location) 'Assets/FrozenBox/SaveSystem/Tests~/.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet run --project Assets/FrozenBox/SaveSystem/Tests~/SaveSystemValidation.csproj
```

The trailing `~` keeps Unity from importing the harness. Do not add `bin/`, `obj/` or `.dotnet/`
to Perforce.

The harness compiles every file of `../Runtime` except `Runtime/Service` (Unity glue) with small
adapters for UnityEngine, R3 and VContainer. It checks the key-value API and type fallbacks, defaults
and platform overrides, asset validation, the file format, atomic writes, backups and quarantine,
migrations, the cloud sync rule and encryption, using real files in the temp folder. It does not
check Unity serialization of the assets, `SaveService`, Steam, the conflict dialog or Play Mode:
those need the Play Mode checks in `../README.md`.
