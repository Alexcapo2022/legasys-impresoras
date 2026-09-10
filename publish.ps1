$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Legasys.PrintBridge.csproj'
$output = Join-Path $PSScriptRoot 'publish\win-x64'

dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $output

Write-Host "Ejecutable generado en $output" -ForegroundColor Green
