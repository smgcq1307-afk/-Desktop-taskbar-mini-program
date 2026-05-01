$project = Join-Path $PSScriptRoot "DailyTaskBar.csproj"
$output = Join-Path $PSScriptRoot "artifacts\publish\win-x64"

dotnet publish $project `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -o $output `
  /p:PublishSingleFile=true `
  /p:IncludeNativeLibrariesForSelfExtract=true `
  /p:PublishReadyToRun=true
