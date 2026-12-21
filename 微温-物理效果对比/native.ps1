param([switch]$Video)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$pf=[Environment]::GetFolderPath('ProgramFilesX86')
$vc=Get-Item -Path "$pf\Microsoft Visual Studio\*\*\VC\Tools\MSVC\*\bin\Hostx64\x64\cl.exe","$env:ProgramFiles\Microsoft Visual Studio\*\*\VC\Tools\MSVC\*\bin\Hostx64\x64\cl.exe" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$vcbase=$vc.Directory.Parent.Parent.Parent.FullName
$kit="$pf\Windows Kits\10"
$version=(Get-ChildItem -LiteralPath "$kit\Include" -Directory | Sort-Object Name -Descending | Select-Object -First 1).Name
$flags=@('/nologo','/O2','/LD','/EHsc','/std:c++17','/MT',"/I$vcbase\include","/I$kit\Include\$version\ucrt","/I$kit\Include\$version\shared","/I$kit\Include\$version\um","/I$kit\Include\$version\winrt")
if ($Video) {
& $vc.FullName @flags src\Video.cpp /Fobuild\Video.obj /link /OUT:build\Video.dll /IMPLIB:build\Video.lib "/LIBPATH:$vcbase\lib\x64" "/LIBPATH:$kit\Lib\$version\ucrt\x64" "/LIBPATH:$kit\Lib\$version\um\x64" mfplat.lib mfreadwrite.lib mfuuid.lib ole32.lib oleaut32.lib uuid.lib
if($LASTEXITCODE -ne 0){throw 'Could not build the Media Foundation preview encoder.'}

}
if(!$Video) {
    $core='vendor\pbd\PositionBasedDynamics'
    $sources=@('src\Bridge.cpp',"$core\XPBD.cpp","$core\PositionBasedDynamics.cpp","$core\MathFunctions.cpp")
    & $vc.FullName @flags /DUSE_DOUBLE /DEIGEN_MPL2_ONLY /Ivendor\pbd /Ivendor\pbd\extern\eigen /utf-8 /bigobj /MP /Fobuild\ @sources /link /OUT:build\WeiXPBD.dll /IMPLIB:build\WeiXPBD.lib "/LIBPATH:$vcbase\lib\x64" "/LIBPATH:$kit\Lib\$version\ucrt\x64" "/LIBPATH:$kit\Lib\$version\um\x64"
    if($LASTEXITCODE -ne 0){throw 'Failed to compile XPBD'}
}
