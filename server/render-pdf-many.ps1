param([string]$InputPath,[string]$OutputDir,[string]$Pages,[int]$Width=600,[string]$Prefix='p',[int]$ThumbWidth=0,[int]$AutoMax=6)
# v3.7: render several PDF pages in ONE process (WinRT start-up costs ~2 s per call). Writes <OutputDir>\<Prefix><page>.png
# and prints one JSON line per page: {"page":n,"path":...,"width":w,"height":h,"width_mm":..,"height_mm":..}
# v3.29 analyze: -Pages auto = every page when the PDF has at most -AutoMax pages, none otherwise. -ThumbWidth > 0 also
# renders, at that width (prefix t, "thumb":true), the pages the list left out when the PDF is long or the list was given,
# for the contact sheets. With either one, a last line {"page_count":n} follows.
$ErrorActionPreference='Stop'
# v3.29: WinRT GetFileFromPathAsync refuses forward slashes (C:/x/plano.pdf)
$InputPath=[IO.Path]::GetFullPath($InputPath)
$allowed=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'generated\drawing_read'))
$out=[IO.Path]::GetFullPath($OutputDir)
# v3.7 review: real boundary (a sibling folder sharing the prefix is not inside) and no junction on the way
if(-not ($out.Equals($allowed,[StringComparison]::OrdinalIgnoreCase) -or $out.StartsWith($allowed.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase))) {throw 'Salida permitida solo dentro de generated/drawing_read'}
if($Width -lt 50 -or $Width -gt 3000) {throw 'Width debe estar entre 50 y 3000'}
if($ThumbWidth -ne 0 -and ($ThumbWidth -lt 50 -or $ThumbWidth -gt 3000)) {throw 'ThumbWidth debe ser 0 o estar entre 50 y 3000'}
if($Prefix -notmatch '^[A-Za-z0-9_-]{1,40}$') {throw 'Prefix inválido'}
New-Item -ItemType Directory -Force $out | Out-Null
$probe=$out; while($probe.Length -ge $allowed.Length) { if(((Get-Item -LiteralPath $probe -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw 'Directorio de salida redirigido (junction): rechazado'}; $probe=[IO.Path]::GetDirectoryName($probe) }
Add-Type -AssemblyName System.Runtime.WindowsRuntime
[Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime] | Out-Null
[Windows.Data.Pdf.PdfDocument,Windows.Data.Pdf,ContentType=WindowsRuntime] | Out-Null
[Windows.Storage.Streams.InMemoryRandomAccessStream,Windows.Storage.Streams,ContentType=WindowsRuntime] | Out-Null
function AwaitOperation($Operation,[Type]$ResultType) {
    $method=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 -and $_.GetGenericArguments().Count -eq 1 } | Select-Object -First 1
    $task=$method.MakeGenericMethod($ResultType).Invoke($null,@($Operation))
    $task.GetAwaiter().GetResult()
}
$actionMethod=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and -not $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 } | Select-Object -First 1
$file=AwaitOperation ([Windows.Storage.StorageFile]::GetFileFromPathAsync($InputPath)) ([Windows.Storage.StorageFile])
$doc=AwaitOperation ([Windows.Data.Pdf.PdfDocument]::LoadFromFileAsync($file)) ([Windows.Data.Pdf.PdfDocument])
$auto=($Pages -eq 'auto')
$list=@()
if($auto) { if($doc.PageCount -le $AutoMax) { $list=1..$doc.PageCount } }
elseif($Pages -eq '' -or $Pages -eq 'all') { $list=1..$doc.PageCount } else {
  foreach($part in $Pages.Split(',')) { $part=$part.Trim(); if($part -match '^(\d+)-(\d+)$') { $list+= [int]$Matches[1]..[int]$Matches[2] } elseif($part -match '^\d+$') { $list+= [int]$part } else { throw "Páginas inválidas: $part" } } }
function RenderPage([int]$n,[int]$w,[string]$pre,[bool]$thumb) {
  $pdfPage=$doc.GetPage($n-1); $stream=New-Object Windows.Storage.Streams.InMemoryRandomAccessStream
  try {
    $options=New-Object Windows.Data.Pdf.PdfPageRenderOptions
    $rw=$pdfPage.Size.Width; $rh=$pdfPage.Size.Height
    $options.DestinationWidth=$w; $options.DestinationHeight=[uint32][Math]::Max(1,[Math]::Round($w*$rh/$rw))
    ($actionMethod.Invoke($null,@($pdfPage.RenderToStreamAsync($stream,$options)))).GetAwaiter().GetResult() | Out-Null
    $stream.Seek(0) | Out-Null
    $path=Join-Path $out ("{0}{1}.png" -f $pre,$n)
    $in=[System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($stream); $fs=[System.IO.File]::Create($path)
    try {$in.CopyTo($fs)} finally {$fs.Dispose(); $in.Dispose()}
    $line='{{"page":{0},"path":"{1}","width":{2},"height":{3},"width_mm":{4},"height_mm":{5}' -f $n,($path -replace '\\','\\'),$options.DestinationWidth,$options.DestinationHeight,([Math]::Round($rw*25.4/96,2)).ToString([Globalization.CultureInfo]::InvariantCulture),([Math]::Round($rh*25.4/96,2)).ToString([Globalization.CultureInfo]::InvariantCulture)
    if($thumb) { $line+=',"thumb":true' }
    $line+'}'
  } finally { $stream.Dispose(); $pdfPage.Dispose() }
}
$done=@{}
foreach($n in $list) {
  if($n -lt 1 -or $n -gt $doc.PageCount -or $done.ContainsKey($n)) { continue }
  $done[$n]=1; RenderPage $n $Width $Prefix $false
}
if($ThumbWidth -gt 0 -and ($doc.PageCount -gt $AutoMax -or -not $auto)) {
  foreach($n in 1..$doc.PageCount) { if(-not $done.ContainsKey($n)) { RenderPage $n $ThumbWidth 't' $true } }
}
if($auto -or $ThumbWidth -gt 0) { '{{"page_count":{0}}}' -f $doc.PageCount }
