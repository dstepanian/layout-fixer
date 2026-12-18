# Builds dist\LayoutFixer.exe and dist\LayoutFixer.zip using the C# compiler that ships with Windows.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src  = Get-ChildItem "$root\src\*.cs" | ForEach-Object { $_.FullName }
$refs = '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Core.dll', '/r:Microsoft.CSharp.dll'
$obj  = "$root\obj"; $dist = "$root\dist"
New-Item -ItemType Directory -Force $obj, $dist | Out-Null

# 1) build once without an icon, use it to draw the icon
& $csc /nologo /target:winexe /optimize+ "/out:$obj\LayoutFixer.exe" @refs @src
if ($LASTEXITCODE) { throw 'compile failed' }
Start-Process "$obj\LayoutFixer.exe" -ArgumentList '--make-icon', "`"$obj\app.ico`"" -Wait

# 2) final build with the icon
& $csc /nologo /target:winexe /optimize+ "/win32icon:$obj\app.ico" "/out:$dist\LayoutFixer.exe" @refs @src
if ($LASTEXITCODE) { throw 'compile failed' }

# 3) package
Copy-Item "$root\README.txt" "$dist\README.txt" -Force
$zip = "$dist\LayoutFixer.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path "$dist\LayoutFixer.exe", "$dist\README.txt" -DestinationPath $zip
Get-ChildItem $dist | Select-Object Name, Length
