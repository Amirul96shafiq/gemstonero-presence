$exe = 'G:\projects\gemstonero-screen-info-capture\GemstoneRoPresence\bin\Debug\net8.0-windows10.0.22000.0\GemstoneRoPresence.exe'
$item = Get-Item $exe
Write-Output ("exe {0:yyyy-MM-dd HH:mm:ss} {1}" -f $item.LastWriteTime, $item.Length)
Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden
Start-Sleep -Seconds 2
Get-CimInstance Win32_Process -Filter "Name = 'GemstoneRoPresence.exe'" |
    ForEach-Object { Write-Output ("pid={0} created={1} cmd={2}" -f $_.ProcessId, $_.CreationDate, $_.CommandLine) }
