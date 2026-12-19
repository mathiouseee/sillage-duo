$ErrorActionPreference='Stop'
$c=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $c /nologo /target:exe /optimize+ /platform:x64 /codepage:65001 /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll /define:ESSAI /out:dist\Protocole.exe dist\Version.cs Canal.cs Protocole.cs
if($LASTEXITCODE){throw 'Compilation'}
& .\dist\Protocole.exe
exit $LASTEXITCODE
