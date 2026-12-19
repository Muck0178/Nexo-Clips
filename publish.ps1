$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$ff=(Get-Command ffmpeg.exe).Source
$probe=(Get-Command ffprobe.exe).Source
if(-not (ffmpeg -hide_banner -filters 2>&1 | Select-String gfxcapture)){throw "Falta gfxcapture"}
dotnet publish NexoClips.csproj -p:QA=false -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o Programa
if($LASTEXITCODE){throw "Error de publicación"}
Copy-Item -LiteralPath $ff,$probe -Destination Programa
Copy-Item (Join-Path (Split-Path (Split-Path $ff)) LICENSE) Programa/FFmpeg-LICENSE.txt
Copy-Item THIRD-PARTY.md Programa

Copy-Item licenses/*.txt Programa
$exe=Join-Path $PSScriptRoot 'Programa\NexoClips.exe'
foreach($file in 'NexoClips.exe','ffmpeg.exe','ffprobe.exe','libvlc\win-x64\libvlc.dll','libvlc\win-x64\libvlccore.dll','NAudio-LICENSE.txt','LGPL-2.1.txt','FFmpeg-LICENSE.txt','THIRD-PARTY.md'){
 if(!(Test-Path -LiteralPath (Join-Path Programa $file) -PathType Leaf)){throw "Falta $file"}
}
if(Get-ChildItem Programa -Recurse -File | Where-Object {$_.Name -match '\.pdb$|\.pfx$|\.user$|\.Tests\.dll$|^config\.json'}){throw 'Contenido no distribuible'}
