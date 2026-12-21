$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
& .\build.ps1
& .\build\Check.exe --test
if($LASTEXITCODE -ne 0){throw 'Preview tests failed'}
New-Item -ItemType Directory -Path '试玩','试玩\licenses' -Force | Out-Null
Copy-Item -LiteralPath 'build\MaterialLab.exe' -Destination '试玩\微温双版预览.exe'
Copy-Item -LiteralPath 'build\WeiXPBD.dll' -Destination '试玩\WeiXPBD.dll'
Copy-Item -LiteralPath 'build\JelloLicense.txt' -Destination '试玩\licenses\Jello-Physics.txt'
Copy-Item -LiteralPath 'vendor\pbd\LICENSE' -Destination '试玩\licenses\PositionBasedDynamics.txt'
Copy-Item -Path 'vendor\pbd\extern\eigen\COPYING*' -Destination '试玩\licenses'
Copy-Item -LiteralPath '预览说明.md' -Destination '试玩\预览说明.md'
if((Get-FileHash -LiteralPath 'build\MaterialLab.exe').Hash -ne (Get-FileHash -LiteralPath '试玩\微温双版预览.exe').Hash){throw 'Package check failed'}
