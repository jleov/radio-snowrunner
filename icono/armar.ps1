# Junta los PNG en radio.ico (chico.png para 16-32, grande.png para el resto)
Add-Type -AssemblyName System.Drawing; $r=$PSScriptRoot; $ims=@()
foreach($t in 16,20,24,32,48,64,128,256){ $o=[Drawing.Image]::FromFile("$r\$(if($t -le 32){'chico'}else{'grande'}).png"); $b=New-Object Drawing.Bitmap $t,$t; $g=[Drawing.Graphics]::FromImage($b); $g.InterpolationMode='HighQualityBicubic'; $g.PixelOffsetMode='HighQuality'; $a=New-Object Drawing.Imaging.ImageAttributes; $a.SetWrapMode('TileFlipXY'); $g.DrawImage($o,(New-Object Drawing.Rectangle 0,0,$t,$t),0,0,$o.Width,$o.Height,'Pixel',$a); $g.Dispose(); $o.Dispose()
 $m=New-Object IO.MemoryStream
 if($t -eq 256){ $b.Save($m,[Drawing.Imaging.ImageFormat]::Png) } else { $w=New-Object IO.BinaryWriter $m; $w.Write([int]40);$w.Write([int]$t);$w.Write([int]($t*2));$w.Write([int16]1);$w.Write([int16]32);1..6|%{$w.Write([int]0)}
  for($y=$t-1;$y -ge 0;$y--){for($x=0;$x -lt $t;$x++){$w.Write([int]$b.GetPixel($x,$y).ToArgb())}}; $w.Write((New-Object byte[] ([int]([Math]::Ceiling($t/32)*4*$t)))); $w.Flush() }
 $ims+=,@($t,$m.ToArray()); $b.Dispose() }
$f=New-Object IO.BinaryWriter ([IO.File]::Create("$r\radio.ico")); $f.Write([int16]0);$f.Write([int16]1);$f.Write([int16]$ims.Count); $p=6+16*$ims.Count
foreach($i in $ims){ $f.Write([byte]($i[0] % 256));$f.Write([byte]($i[0] % 256));$f.Write([int16]0);$f.Write([int16]1);$f.Write([int16]32);$f.Write([int]$i[1].Length);$f.Write([int]$p);$p+=$i[1].Length }
foreach($i in $ims){ $f.Write([byte[]]$i[1]) }; $f.Close()
$v=New-Object Drawing.Bitmap 480,270; $g=[Drawing.Graphics]::FromImage($v); $g.Clear([Drawing.Color]::FromArgb(70,110,150)); $x=6; foreach($t in 256,48,32,16){ $i=New-Object Drawing.Icon "$r\radio.ico",$t,$t; $g.DrawIcon($i,(New-Object Drawing.Rectangle $x,7,$t,$t)); $x+=$t+14 }; $v.Save("$r\muestra.png"); (Get-Item "$r\radio.ico").Length
