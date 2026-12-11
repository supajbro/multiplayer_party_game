param([switch]$BuildInspector)
$ErrorActionPreference = 'Stop'
$captureRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$captureCompiler = Get-ChildItem 'C:/Program Files/Microsoft Visual Studio/2022' -Recurse -Filter cl.exe | Where-Object FullName -Like '*Hostx64/x64/*' | Select-Object -First 1 -ExpandProperty FullName
if (!$captureCompiler) { $captureCompiler = Get-ChildItem 'C:/Program Files/Microsoft Visual Studio/2022' -Recurse -Filter cl.exe | Where-Object FullName -Like '*Hostx64\x64\*' | Select-Object -First 1 -ExpandProperty FullName }
if (!$captureCompiler) { throw 'MSVC x64 compiler not found.' }
$captureMsvc = Split-Path (Split-Path (Split-Path (Split-Path $captureCompiler -Parent) -Parent) -Parent) -Parent
$captureSdk = 'C:/Program Files (x86)/Windows Kits/10'
$captureSdkVersion = Get-ChildItem (Join-Path $captureSdk 'Include') -Directory | Sort-Object Name -Descending | Select-Object -First 1 -ExpandProperty Name
$env:INCLUDE = (@((Join-Path $captureMsvc 'include')) + @(@('ucrt','shared','um','winrt') | ForEach-Object { Join-Path $captureSdk "Include/$captureSdkVersion/$_" })) -join ';'
$env:LIB = (Join-Path $captureMsvc 'lib/x64') + ';' + (Join-Path $captureSdk "Lib/$captureSdkVersion/ucrt/x64") + ';' + (Join-Path $captureSdk "Lib/$captureSdkVersion/um/x64")
$captureOutput = Join-Path $captureRoot 'Assets/_Project/Plugins/x86_64'
$captureTemp = Join-Path $captureRoot 'Temp/NativeCapture'
New-Item -ItemType Directory -Path $captureOutput,$captureTemp -Force | Out-Null
& $captureCompiler /nologo /std:c++17 /O2 /MT /EHsc /LD (Join-Path $PSScriptRoot 'CouchGuysCapture.cpp') "/Fo$captureTemp/CouchGuysCapture.obj" /link "/OUT:$captureOutput/CouchGuysCapture.dll" "/IMPLIB:$captureTemp/CouchGuysCapture.lib" mfplat.lib mfreadwrite.lib mfuuid.lib ole32.lib
if ($LASTEXITCODE -ne 0) { throw 'Native capture build failed.' }
if ($BuildInspector) {
    & $captureCompiler /nologo /std:c++17 /O2 /MT /EHsc (Join-Path $PSScriptRoot 'InspectCapture.cpp') "/Fo$captureTemp/InspectCapture.obj" /link "/OUT:$captureTemp/InspectCapture.exe" mfplat.lib mfreadwrite.lib mfuuid.lib ole32.lib
    if ($LASTEXITCODE -ne 0) { throw 'Capture inspector build failed.' }
}
