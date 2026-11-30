# 성벽 그림(Metro_Bg_Rampart)에서 각도별 성벽 안쪽·바깥쪽 반지름을 뽑아 Core의 WallShape.Data.cs를 만듭니다.
# 성벽 그림을 바꾸면 다시 실행합니다:  powershell -ExecutionPolicy Bypass -File Tools/WallProfile/Make-WallProfile.ps1
# 배치 값은 Assets/Scripts/Game/WorldRenderer.cs의 배경 배치 상수와 같아야 합니다.
param(
    [string]$Image = "$PSScriptRoot/../../Assets/Art/Sprites/World/BG/Metro_Bg_Rampart_0001.png",
    [string]$Out = "$PSScriptRoot/../../Assets/Scripts/Core/WallShape.Data.cs"
)
Add-Type -AssemblyName System.Drawing

$wallRadius = 1200.0
$unitsPerPixel = ($wallRadius + 4.0) / 3050.0     # WorldRenderer.ArtUnitsPerPixel
$bgWallTopPx = 885.0                               # WorldRenderer.BgWallTopPx
$rampartLeftPx = 663.0; $rampartTopPx = 833.0      # 배경 안에서 성벽 그림의 왼쪽 위
$bgCenterXPx = 3840.0
$steps = 360                                       # -180도 ~ 0도를 0.5도 간격으로

$bitmap = [System.Drawing.Bitmap]::FromFile((Resolve-Path $Image))
$rect = New-Object System.Drawing.Rectangle 0, 0, $bitmap.Width, $bitmap.Height
$data = $bitmap.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$bytes = New-Object byte[] ($data.Stride * $bitmap.Height)
[System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length)
$stride = $data.Stride; $w = $bitmap.Width; $h = $bitmap.Height
$bitmap.UnlockBits($data); $bitmap.Dispose()

function Test-Wall([double]$x, [double]$y) {
    # 월드(y 아래 방향) → 성벽 그림 픽셀
    $px = [int][Math]::Floor($bgCenterXPx + $x / $unitsPerPixel - $rampartLeftPx)
    $py = [int][Math]::Floor($bgWallTopPx + ($y + 4.0) / $unitsPerPixel - $rampartTopPx)
    if ($px -lt 0 -or $py -lt 0 -or $px -ge $w -or $py -ge $h) { return $false }
    return $bytes[$py * $stride + $px * 4 + 3] -gt 128
}

$inner = New-Object double[] ($steps + 1); $outer = New-Object double[] ($steps + 1)
for ($i = 0; $i -le $steps; $i++) {
    $angle = -[Math]::PI + [Math]::PI * $i / $steps
    $c = [Math]::Cos($angle); $s = [Math]::Sin($angle)
    $first = -1.0; $last = -1.0
    for ($r = 1000.0; $r -le 1500.0; $r += 0.5) {
        if (Test-Wall ($c * $r) ($wallRadius + $s * $r)) {
            if ($first -lt 0) { $first = $r }
            $last = $r
        } elseif ($first -ge 0 -and $r - $last -gt 6.0) { break }
    }
    if ($first -lt 0) { $first = $wallRadius - 16.0; $last = $wallRadius + 24.0 }
    $inner[$i] = $first; $outer[$i] = $last
}
# 바깥 면은 총안(톱니) 틈에 따라 들쭉날쭉하므로 앞뒤 2칸(±1도) 중 가장 바깥 값을 씀
$outerSmooth = New-Object double[] ($steps + 1)
for ($i = 0; $i -le $steps; $i++) {
    $m = 0.0
    for ($k = [Math]::Max(0, $i - 2); $k -le [Math]::Min($steps, $i + 2); $k++) { $m = [Math]::Max($m, $outer[$k]) }
    $outerSmooth[$i] = $m
}

$culture = [System.Globalization.CultureInfo]::InvariantCulture
function Format-Row($values) { (($values | ForEach-Object { $_.ToString("0.0", $culture) + "f" }) -join ", ") }
$lines = @()
$lines += "// 이 파일은 Tools/WallProfile/Make-WallProfile.ps1이 성벽 그림에서 만듭니다. 손으로 고치지 않습니다."
$lines += "namespace LineDefense.Core"
$lines += "{"
$lines += "    public static partial class WallShape"
$lines += "    {"
$lines += "        // -180도 ~ 0도(성벽 원 중심 기준, 0.5도 간격)의 성벽 안쪽 면·바깥 면 반지름"
$lines += "        private static readonly float[] s_inner = { $(Format-Row $inner) };"
$lines += "        private static readonly float[] s_outer = { $(Format-Row $outerSmooth) };"
$lines += "    }"
$lines += "}"
[System.IO.File]::WriteAllText((Join-Path (Resolve-Path (Split-Path $Out)) (Split-Path $Out -Leaf)), ($lines -join "`r`n") + "`r`n", (New-Object System.Text.UTF8Encoding $true))
"inner min {0:0.0} max {1:0.0} / outer min {2:0.0} max {3:0.0}" -f ($inner | Measure-Object -Minimum).Minimum, ($inner | Measure-Object -Maximum).Maximum, ($outerSmooth | Measure-Object -Minimum).Minimum, ($outerSmooth | Measure-Object -Maximum).Maximum
