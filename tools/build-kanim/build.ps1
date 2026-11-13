# 在 Windows 上把 make_scml.py 生成的 scml 转成 kanim，放进 mod 的 anim/assets/<name>/。
# 用法：powershell -File tools\build-kanim\build.ps1 -Scml <scml 路径> [-Kanimal D:\Tools\kanimal-SE\kanimal-cli.exe]
param(
  [Parameter(Mandatory=$true)][string]$Scml,
  [string]$Kanimal = "D:\Tools\kanimal-SE\kanimal-cli.exe"
)
$ErrorActionPreference = "Stop"
$name = [IO.Path]::GetFileNameWithoutExtension($Scml)
$repo = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$out = Join-Path $repo "anim\assets\$name"
$tmp = Join-Path $env:TEMP "build-kanim-$name"
Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
& $Kanimal kanim -o $tmp $Scml
New-Item -ItemType Directory -Force $out | Out-Null
# kanimal-SE 1.3.31 出的图集叫 <name>.png，游戏要的是 <name>_0.png
Get-ChildItem $tmp | ForEach-Object {
  $dest = if ($_.Name -eq "$name.png") { "${name}_0.png" } else { $_.Name }
  Copy-Item $_.FullName (Join-Path $out $dest) -Force
}
Get-ChildItem $out | ForEach-Object { "{0} {1}" -f $_.Name, $_.Length }
