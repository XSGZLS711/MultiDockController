# 远程控制器 Plus：编译 + 全部测试 + 覆盖率。在仓库根目录运行：
#   powershell -ExecutionPolicy Bypass -File tests\run-tests.ps1
# 文件存成带 BOM 的 UTF-8：Windows 自带的 PowerShell 5.1 不认无 BOM 的中文。
# 需要：装了缺氧（默认 E:\steam\...，别处用 -GameManagedDir 指定）、.NET SDK 10。
# 只编到仓库的 bin\ 和 _testout\，不会装进 Dev 模组目录。
param(
    [string]$GameManagedDir = "E:\steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed",
    [string]$Out = "$PSScriptRoot\..\_testout",
    [switch]$NoCoverage
)
$ErrorActionPreference = "Continue"
$env:DOTNET_CLI_UI_LANGUAGE = "en"
# 测试名是中文：让控制台按 UTF-8 收 dotnet 的输出
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
$root = (Resolve-Path "$PSScriptRoot\..").Path
New-Item -ItemType Directory -Force $Out | Out-Null
$deploy = Join-Path $Out "deploy_unused"

Write-Host "== 1/3 编译模组 Release（和发布一样，含合并 PLib；装到 _testout 而不是 Dev）"
dotnet build "$root\MultiDockController.csproj" -c Release -nologo "-p:GameManagedDir=$GameManagedDir" "-p:ModDeployDir=$deploy"
$releaseExit = $LASTEXITCODE

Write-Host "== 2/3 编译模组 Debug（给测试用，带 pdb）"
dotnet build "$root\MultiDockController.csproj" -c Debug -nologo "-p:GameManagedDir=$GameManagedDir" "-p:ModDeployDir=$deploy"
$debugExit = $LASTEXITCODE

Write-Host "== 3/3 全部测试$(if (-not $NoCoverage) { ' + 覆盖率' })"
$env:ONI_MANAGED_DIR = $GameManagedDir
$cov = @()
if (-not $NoCoverage) { $cov = @('--collect:XPlat Code Coverage', '--settings', "$root\tests\coverage.runsettings") }
dotnet test "$root\tests\RCPlus.Tests\RCPlus.Tests.csproj" -nologo "-p:GameManagedDir=$GameManagedDir" `
    --logger "console;verbosity=normal" --logger "trx;LogFileName=results.trx" --results-directory $Out @cov
$testExit = $LASTEXITCODE

Write-Host "== 结果：Release 编译 $releaseExit，Debug 编译 $debugExit，测试 $testExit（0 = 通过）"
exit [Math]::Max([Math]::Max($releaseExit, $debugExit), $testExit)
