$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$ff=(Get-Command ffmpeg.exe).Source
$probe=(Get-Command ffprobe.exe).Source
if(-not (ffmpeg -hide_banner -filters 2>&1 | Select-String gfxcapture)){throw "Falta gfxcapture"}
dotnet publish NexoClips.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o Programa
if($LASTEXITCODE){throw "Error de publicación"}
Copy-Item -LiteralPath $ff,$probe -Destination Programa
Copy-Item (Join-Path (Split-Path (Split-Path $ff)) LICENSE) Programa/FFmpeg-LICENSE.txt
Copy-Item THIRD-PARTY.md Programa
