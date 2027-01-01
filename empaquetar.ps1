# Arma RadioSnowRunner.zip para compartir, sin dist\datos (configuracion y sesiones propias)
$ErrorActionPreference='Stop'; $r=$PSScriptRoot; $p="$r\paquete\Radio SnowRunner"
if(Test-Path "$r\paquete"){ Remove-Item "$r\paquete" -Recurse -Force }
New-Item -ItemType Directory -Force $p | Out-Null
Copy-Item "$r\dist\RadioSnowRunner.exe","$r\dist\*.dll","$r\dist\ui","$r\LEEME.txt","$r\lib\LICENCIA-WebView2.txt" $p -Recurse
Compress-Archive -Path $p -DestinationPath "$r\RadioSnowRunner.zip" -Force
