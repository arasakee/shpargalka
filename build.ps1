# Збирає «Шпаргалку» в один файл dist\Shpargalka.exe (не потребує встановленого .NET).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet test Shpargalka.sln
if ($LASTEXITCODE -ne 0) { throw "Тести не пройшли" }
if (Test-Path dist) { Remove-Item -Recurse -Force dist }
dotnet publish src/Shpargalka -c Release -o dist -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=false
if ($LASTEXITCODE -ne 0) { throw "Збирання не вдалося" }
Get-ChildItem dist | Where-Object { $_.Name -ne 'Shpargalka.exe' } | Remove-Item -Recurse -Force
Get-Item dist\Shpargalka.exe | Select-Object Name, @{ n = 'МБ'; e = { [math]::Round($_.Length / 1MB, 1) } }
