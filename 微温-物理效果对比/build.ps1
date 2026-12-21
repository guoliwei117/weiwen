$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$kit = "\Windows Kits\10\UnionMetadata"
$pf = [Environment]::GetFolderPath('ProgramFilesX86')
$compiler = Get-Item -Path "$pf\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe","$env:ProgramFiles\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
if (!$compiler) { throw 'Cannot find Roslyn C# compiler.' }
$meta = Get-ChildItem -LiteralPath ($pf+$kit) -Directory | Where-Object { $_.Name -match '^\d+\.' } | Sort-Object { [Version]$_.Name } -Descending | Select-Object -First 1
if (!$meta) { throw 'A Windows 10/11 SDK is required to compile OCR support.' }
$winmd = Join-Path $meta.FullName 'Windows.winmd'
$ref = Join-Path $pf 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
$managed = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll'
$files = @(Get-ChildItem -LiteralPath 'src' -Recurse -Filter '*.cs' | ForEach-Object FullName)
& .\extract.ps1
$libs = 'mscorlib','System','System.Core','System.Xaml','WindowsBase','PresentationFramework','PresentationCore','System.Drawing','System.Windows.Forms','System.Net.Http','System.Web.Extensions','System.Xml','System.Configuration','Facades\System.Runtime','Facades\System.Runtime.InteropServices.WindowsRuntime','Facades\System.Runtime.InteropServices'
$libs += 'System.Security'
$refs = $libs | ForEach-Object { '/r:' + (Join-Path $ref "$_.dll") }
$opts = @('/nologo','/nostdlib+','/noconfig','/target:exe','/langversion:latest','/platform:x64','/optimize+','/warn:4','/utf8output','/codepage:65001','/deterministic+','/unsafe+','/win32manifest:src\app.manifest',"/r:$winmd","/r:$managed") + $refs
if(!(Test-Path build\WeiXPBD.dll)){& .\native.ps1}
if(!(Test-Path build\Video.dll)){& .\native.ps1 -Video}
& $compiler @opts /out:build\Check.exe /main:WeiWen.Preview @files build\JelloMethods.cs
if($LASTEXITCODE -ne 0){throw 'Test build failed'}
& $compiler @opts /target:winexe /out:build\MaterialLab.exe /main:WeiWen.Preview @files build\JelloMethods.cs
if($LASTEXITCODE -ne 0){throw 'Preview build failed'}
