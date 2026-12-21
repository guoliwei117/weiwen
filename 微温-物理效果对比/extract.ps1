# Build the Jello numerical methods from the pinned upstream files, without loading Unity.
$ErrorActionPreference='Stop'
function Read-JelloMethod([string]$file,[string]$signature) {
    $code=[IO.File]::ReadAllText((Join-Path $PSScriptRoot "vendor\jello\Code\$file"))
    $start=$code.IndexOf($signature)
    if($start -lt 0){ throw "Missing $signature" }
    $end=$code.IndexOf('{',$start)
    $depth=1
    while($depth -gt 0){
        $end++
        if ($code[$end] -eq '{') { $depth++ }
        if ($code[$end] -eq '}') { $depth-- }
    }
    return $code.Substring($start,$end-$start+1)
}
$spring=Read-JelloMethod JelloVectorTools.cs 'public static Vector2 calculateSpringForce(Vector2 positionA'
$normal=Read-JelloMethod JelloVectorTools.cs 'public static Vector2 getPerpendicular(Vector2 vector)'
$integrate=Read-JelloMethod JelloPointMass.cs 'public void integrate (float deltaTime)'
$pressure=Read-JelloMethod Bodies\JelloPressureBody.cs 'public override void accumulateInternalForces(float deltaTime)'
$license=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'vendor\jello\Code\Bodies\JelloPressureBody.cs'))
$license=$license.Substring($license.IndexOf('Copyright'),$license.IndexOf('*/',10)-$license.IndexOf('Copyright'))
Set-Content -Encoding utf8 -LiteralPath 'build\JelloLicense.txt' -Value $license
Set-Content -Encoding utf8 -LiteralPath 'build\JelloMethods.cs' -Value @"
/* $license */
// Extracted from Jello-Physics 1219acf. Compatibility types live in JelloAdapter.cs.
namespace Jello {
    static partial class JelloVectorTools { $spring
        $normal }
    sealed partial class JelloPointMass { $integrate }
    sealed partial class JelloPressureBody { $pressure }
}
"@

