# Compila la radio en dist\ (no toca dist\datos, donde estan la configuracion y las sesiones)
param([string]$Salida="dist")
$ErrorActionPreference='Stop'; $r=$PSScriptRoot; $d="$r\$Salida"; $f='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'; $w='C:\Windows\System32\WinMetadata'
New-Item -ItemType Directory -Force "$d\ui" | Out-Null
foreach($l in Get-ChildItem "$r\lib\*.dll"){ if(-not (Test-Path "$d\$($l.Name)")){ Copy-Item $l.FullName $d } }
# si la radio esta abierta, su .exe se aparta y el nuevo entra al reabrirla
Remove-Item "$d\*.viejo" -Force -ErrorAction SilentlyContinue
if(Test-Path "$d\RadioSnowRunner.exe"){ Move-Item "$d\RadioSnowRunner.exe" "$d\RadioSnowRunner.$(Get-Date -f HHmmss).viejo" }
 Copy-Item "$r\ui\*" "$d\ui" -Force
& "$f\csc.exe" /nologo /target:winexe "/win32icon:$r\icono\radio.ico" /platform:x64 /optimize /codepage:65001 "/out:$d\RadioSnowRunner.exe" "/r:$d\Microsoft.Web.WebView2.Core.dll" "/r:$d\Microsoft.Web.WebView2.WinForms.dll" /r:System.Web.Extensions.dll /r:System.Web.dll "/r:$f\System.Runtime.dll" "/r:$f\System.Runtime.InteropServices.WindowsRuntime.dll" "/r:$f\System.Threading.Tasks.dll" "/r:$w\Windows.Foundation.winmd" "/r:$w\Windows.Media.winmd" "/r:$w\Windows.Storage.winmd" /r:System.IO.Compression.dll "$r\RadioAuto.cs" "$r\Actualizar.cs" "$r\Audio.cs" "$r\Camara.cs" "$r\Juegos.cs" "$r\Anuncios.cs"
if($LASTEXITCODE){ throw 'No compilo' }; 'Listo'
