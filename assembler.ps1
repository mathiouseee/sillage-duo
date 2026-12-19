# Windows x64, PowerShell 7 et Node.js. Exécuter avec un compte standard.
#Requires -Version 7.0
param(
  [switch]$Tests,
  [string]$PaquetWebView2
)
$ErrorActionPreference='Stop'
if(!$IsWindows -or ![Environment]::Is64BitOperatingSystem){throw 'Windows x64 requis'}
if($PaquetWebView2){$PaquetWebView2=(Resolve-Path -LiteralPath $PaquetWebView2).Path}
Set-Location -LiteralPath $PSScriptRoot
node --check centre.js
if($LASTEXITCODE){throw 'Interface'}
node assembler.mjs
if($LASTEXITCODE){throw 'Simulation'}
node icone.mjs
if($LASTEXITCODE){throw 'Icône'}
$csc=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw '.NET Framework 4.8 requis'}
$d=(Resolve-Path -LiteralPath 'dist\Duo').Path
# Archive du SDK Microsoft. Le runtime WebView2 reste fourni par le système.
$version='1.0.4402.50'
$attendu='CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
if(!$PaquetWebView2){
  $cache=New-Item -ItemType Directory -Force -Path '.cache'
  $PaquetWebView2=Join-Path $cache.FullName "microsoft.web.webview2.$version.nupkg"
  if(!(Test-Path -LiteralPath $PaquetWebView2)){
    $uri="https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
    $temporaire=Join-Path $cache.FullName ([Guid]::NewGuid().ToString('N')+'.part')
    Invoke-WebRequest -Uri $uri -OutFile $temporaire -MaximumRedirection 0 -TimeoutSec 100
    if((Get-FileHash -LiteralPath $temporaire -Algorithm SHA256).Hash -ne $attendu){throw 'Archive Microsoft inattendue'}
    Move-Item -LiteralPath $temporaire -Destination $PaquetWebView2
  }
}
$choix=[ordered]@{
  'lib/net462/Microsoft.Web.WebView2.Core.dll'='Microsoft.Web.WebView2.Core.dll'
  'lib/net462/Microsoft.Web.WebView2.WinForms.dll'='Microsoft.Web.WebView2.WinForms.dll'
  'runtimes/win-x64/native/WebView2Loader.dll'='WebView2Loader.dll'
  'LICENSE.txt'='Microsoft-WebView2-LICENSE.txt'
  'NOTICE.txt'='Microsoft-WebView2-NOTICE.txt'
}
$lecture=[IO.File]::OpenRead($PaquetWebView2)
try{
  if((Get-FileHash -InputStream $lecture -Algorithm SHA256).Hash -ne $attendu){throw 'Empreinte du SDK inattendue'}
  $lecture.Position=0
  $zip=[IO.Compression.ZipArchive]::new($lecture,[IO.Compression.ZipArchiveMode]::Read)
  try {
    foreach($nom in $choix.Keys){
      $f=Join-Path $d $choix[$nom]
      [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($nom),$f,$true)
      if($nom.EndsWith('.dll')){
        $s=Get-AuthenticodeSignature -LiteralPath $f
        if($s.Status -ne 'Valid' -or $s.SignerCertificate.GetNameInfo('SimpleName',$false) -ne 'Microsoft Corporation'){throw 'Bibliothèque Microsoft non reconnue'}
      }
    }
  }finally{$zip.Dispose()}
}finally{$lecture.Dispose()}
if($Tests){
  pwsh -NoProfile -File verifier.ps1
  if($LASTEXITCODE){throw 'Protocole'}
}
function Compiler-Duo([string]$Destination,[string]$Mode) {
  $f=Join-Path $Destination 'Sillage-Duo.exe'
  $def=if($Mode){'/define:ESSAI'}else{'/define:DISTRIBUTION'}
  & $csc /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.dll /r:System.Core.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:dist\Duo\Microsoft.Web.WebView2.Core.dll /r:dist\Duo\Microsoft.Web.WebView2.WinForms.dll /win32manifest:Duo.manifest /win32icon:dist\Duo.ico /out:$f $def dist\Version.cs Canal.cs Systeme.cs Graphiques.cs Centre.cs
  if($LASTEXITCODE){throw 'Compilation Duo'}
}
Compiler-Duo $d ''
if($Tests){
  $test=New-Item -ItemType Directory -Path ('dist\verification-'+[Guid]::NewGuid().ToString('N').Substring(0,10))
  Set-Content -LiteralPath 'dist\verification.txt' -Value $test.Name -Encoding utf8NoBOM
  Copy-Item 'dist\Duo\*.dll' -Destination $test.FullName
  Copy-Item -LiteralPath 'dist\Duo\Interface' -Destination $test.FullName -Recurse
  Compiler-Duo $test.FullName 'essai'
}
Get-ChildItem 'dist\Duo\Sillage-Duo.exe' | ForEach-Object {$_.Name+' '+$_.Length+' octets'}
