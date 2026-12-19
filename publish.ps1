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

function Set-NexoSignature {
 $sdk=Get-Command signtool.exe -ErrorAction SilentlyContinue
 if($sdk){$tool=$sdk.Source}else{
 $tool=Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin\*\x64\signtool.exe' | Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
 }
 if(!$tool){throw 'Instala SignTool desde Windows SDK'}
 $timestamp=if($env:NEXO_TIMESTAMP_URL){$env:NEXO_TIMESTAMP_URL}else{'http://timestamp.digicert.com'}
 $arguments=@('sign','/fd','SHA256','/tr',$timestamp,'/td','SHA256')
 if($env:NEXO_CERT_THUMBPRINT){
  $arguments+=@('/sha1',$env:NEXO_CERT_THUMBPRINT)
 }else{
  $arguments+=@('/f',$env:NEXO_CERT_PATH)
  if($env:NEXO_CERT_PASSWORD){$arguments+=@('/p',$env:NEXO_CERT_PASSWORD)}
 }
 & $tool @arguments $exe
 if($LASTEXITCODE){throw 'Falló Authenticode'}
 & $tool verify /pa /v $exe
 if($LASTEXITCODE -or !(Get-AuthenticodeSignature -LiteralPath $exe).TimeStamperCertificate){throw 'Firma o sello de tiempo inválido'}
}
if($env:NEXO_CERT_THUMBPRINT -or $env:NEXO_CERT_PATH){Set-NexoSignature}else{
 Write-Warning 'Sin certificado de firma configurado. NexoClips.exe se distribuye sin firma.'
}

$version=([xml](Get-Content NexoClips.csproj -Raw)).Project.PropertyGroup.Version
$name="NexoClips-v$version-win-x64.zip"
$zip=Join-Path $PSScriptRoot $name
Compress-Archive -Path Programa,README.md,LICENSE,THIRD-PARTY.md -DestinationPath $zip -CompressionLevel Fastest -Force
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
"$hash  $name"|Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
Write-Output "$name $hash"
