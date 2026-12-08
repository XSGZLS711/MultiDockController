# 远程控制器 Plus：编译 + 全部测试 + 覆盖率。在仓库根目录运行：
#   powershell -ExecutionPolicy Bypass -File tests\run-tests.ps1
# 需要：装了缺氧（默认 E:\steam\...，别处用 -GameManagedDir 指定）、.NET SDK。
# 只编到 tests\RCPlus.Tests\bin 和 _scratch，不会装进 Dev 模组目录。
param(
    [string]$GameManagedDir = "E:\steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed",
    [string]$Out = "$PSScriptRoot\..\_testout"
)
$ErrorActionPreference = "Continue"
$root = Resolve-Path "$PSScriptRoot\.."
New-Item -ItemType Directory -Force $Out | Out-Null
$deploy = Join-Path $Out "deploy_unused"

Write-Host "== 1. 编译模组（Release，和发布一样，装到 $deploy 而不是 Dev）"
dotnet build "$root\MultiDockController.csproj" -c Release -nologo -v q "-p:GameManagedDir=$GameManagedDir" "-p:ModDeployDir=$deploy"
$buildExit = $LASTEXITCODE

Write-Host "== 2. 全部测试 + 覆盖率"
$env:ONI_MANAGED_DIR = $GameManagedDir
dotnet test "$root\tests\RCPlus.Tests\RCPlus.Tests.csproj" -nologo "-p:GameManagedDir=$GameManagedDir" "-p:ModDeployDir=$deploy" `
    --logger "console;verbosity=normal" --logger "trx;LogFileName=results.trx" --results-directory $Out `
    --collect:"XPlat Code Coverage" --settings "$root\tests\coverage.runsettings"
$testExit = $LASTEXITCODE

Write-Host "== 结果：编译退出码 $buildExit，测试退出码 $testExit（0 = 通过）"
exit [Math]::Max($buildExit, $testExit)
