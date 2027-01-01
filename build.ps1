$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $root '新机开荒助手.exe'
$res = @()
Get-ChildItem (Join-Path $root 'mascot\*.png') | ForEach-Object { $res += "/resource:$($_.FullName),$($_.BaseName)" }
Get-ChildItem (Join-Path $root 'mascot\*.ico') | ForEach-Object { $res += "/resource:$($_.FullName),$($_.Name)" }
$srcs = @('Program.cs','MainForm.cs','Core.cs','Controls.cs','Updater.cs','DownloadManager.cs','UiKit.cs','Mascot.cs','Ini.cs') | ForEach-Object { Join-Path $root "src\$_" }
$args2 = @('/nologo','/target:winexe','/optimize+',"/out:$out",
  '/r:System.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Core.dll','/r:System.Web.Extensions.dll',
  "/win32icon:$root\mascot\m.deepy.ico") + $res + $srcs
& $csc @args2
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
Get-Item $out | Select-Object Name, Length, LastWriteTime

