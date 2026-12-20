$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$ff=(Get-Command ffmpeg.exe).Source
$probe=(Get-Command ffprobe.exe).Source
if(-not (ffmpeg -hide_banner -filters 2>&1 | Select-String gfxcapture)){throw "Falta gfxcapture"}
$reportClient=Test-Path -LiteralPath obj/report-client.key
if(!$reportClient){Write-Warning 'No relay client configured. Bug reporting will be disabled.'}
dotnet publish NexoClips.csproj "-p:ReportClient=$reportClient" -p:QA=false -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -o obj/installer
if($LASTEXITCODE){throw "Error de publicación"}
Copy-Item -LiteralPath $ff,$probe -Destination obj/installer
Copy-Item (Join-Path (Split-Path (Split-Path $ff)) LICENSE) obj/installer/FFmpeg-LICENSE.txt
Copy-Item THIRD-PARTY.md,README.md,LICENSE obj/installer

Copy-Item licenses/*.txt obj/installer
$runtime=Split-Path (Get-Command dotnet.exe).Source
Copy-Item (Join-Path $runtime LICENSE.txt) obj/installer/DotNet-LICENSE.txt
Copy-Item (Join-Path $runtime ThirdPartyNotices.txt) obj/installer/DotNet-ThirdPartyNotices.txt
$exe=Join-Path $PSScriptRoot 'obj/installer\NexoClips.exe'
foreach($file in 'NexoClips.exe','ffmpeg.exe','ffprobe.exe','libvlc\win-x64\libvlc.dll','libvlc\win-x64\libvlccore.dll','NAudio-LICENSE.txt','LGPL-2.1.txt','FFmpeg-LICENSE.txt','THIRD-PARTY.md'){
 if(!(Test-Path -LiteralPath (Join-Path obj/installer $file) -PathType Leaf)){throw "Falta $file"}
}
if(Get-ChildItem obj/installer -Recurse -File | Where-Object {$_.Name -match '\.pdb$|\.pfx$|\.user$|\.Tests\.dll$|^config\.json'}){throw 'Contenido no distribuible'}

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
$sign=[bool]($env:NEXO_CERT_THUMBPRINT -or $env:NEXO_CERT_PATH)
if($sign){Set-NexoSignature}else{
 Write-Warning 'Sin certificado de firma configurado. NexoClips.exe se distribuye sin firma.'
}


$project=([xml](Get-Content NexoClips.csproj -Raw)).Project.PropertyGroup
$env:NEXO_APP_VERSION=$project.Version
$env:NEXO_VERSION=$project.DistributionVersion
if([version]$env:NEXO_VERSION -lt [version]$env:NEXO_APP_VERSION){throw 'Update the distribution version before packaging.'}
$compiler=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe'
if(!(Test-Path $compiler)){$compiler=(Get-Command ISCC.exe).Source}
& $compiler /Q setup.iss
if($LASTEXITCODE){throw 'Error de Inno Setup'}
$name="NexoClips-Setup-$env:NEXO_VERSION-win-x64.exe"
$exe=Join-Path $PSScriptRoot "dist\$name"
if($sign){Set-NexoSignature}
$hash=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
"$hash  $name"|Set-Content -LiteralPath "$exe.sha256" -Encoding ascii
Write-Output "$name $hash"
$signingKey="NexoClips.Release.v1"
if([Security.Cryptography.CngKey]::Exists($signingKey)){
 $key=[Security.Cryptography.CngKey]::Open($signingKey)
 $ecdsa=[Security.Cryptography.ECDsaCng]::new($key)
 try{
  if([Convert]::ToBase64String($ecdsa.ExportSubjectPublicKeyInfo()) -cne (Get-Content UpdateKey.txt -Raw).Trim()){throw 'Clave pública incorrecta'}
  $data=[Text.Encoding]::ASCII.GetBytes($env:NEXO_VERSION+':'+$hash)
  $sig=$ecdsa.SignData($data,[Security.Cryptography.HashAlgorithmName]::SHA256)
  if(!$ecdsa.VerifyData($data,$sig,[Security.Cryptography.HashAlgorithmName]::SHA256)){throw 'Firma de actualización inválida'}
  [Convert]::ToBase64String($sig)|Set-Content "$exe.sig" -Encoding ascii
 }finally{$ecdsa.Dispose();$key.Dispose()}
}else{Write-Warning 'Sin clave de publicación. No publiques este archivo como actualización automática.'}
