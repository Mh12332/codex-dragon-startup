param([switch]$Package, [switch]$Test, [switch]$VisualTests,
      [string]$NodeDir = "$PSScriptRoot\bin\node-v24.24.0-win-x64")
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path $framework)) { $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$refs = 'PresentationCore','PresentationFramework','WindowsBase','System.Xaml','System','System.Core','Microsoft.CSharp','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.Security','UIAutomationClient','UIAutomationTypes' | ForEach-Object {
    $path = Join-Path "$framework\WPF" "$_.dll"
    if (!(Test-Path $path)) { $path = Join-Path $framework "$_.dll" }
    "/reference:$path"
}
$src = Join-Path $root 'source'
$build = Join-Path $root 'bin'
New-Item -ItemType Directory -Path $build -Force | Out-Null
$out = Join-Path $build 'CodexDragon.exe'
$sources = (Get-ChildItem -LiteralPath $src -Filter '*.cs').FullName
$resources = "/win32icon:$src\Dragon.ico", "/resource:$src\Tray.ico,dragon.tray.ico", "/resource:$src\TrayDark.ico,dragon.dark.ico", "/resource:$src\chat-wallpaper.js,dragon.wallpaper.js", "/resource:$src\Orbit.png,dragon.orbit.png", "/resource:$src\AstraFlight.jpg,dragon.astra.jpg"
& "$framework\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /main:DragonTray $resources "/out:$out" $refs $sources
if ($LASTEXITCODE) { throw "编译失败 ($LASTEXITCODE)" }
if ($Test -or $VisualTests) {
    $checks = Join-Path $build 'checks'
    New-Item -ItemType Directory -Path $checks -Force | Out-Null
    Push-Location -LiteralPath (Split-Path $root -Parent)
    try {
        $tests = @('StartupTests')
        if ($VisualTests) {
            Copy-Item -LiteralPath "$root\assets" -Destination $checks -Recurse -Force
            $tests += 'StudioTests','Timings'
        }
        foreach ($testName in $tests) {
            $runner = Join-Path $checks "$testName.exe"
            & "$framework\csc.exe" /nologo /codepage:65001 /target:exe /optimize+ "/main:$testName" $resources "/out:$runner" $refs $sources "$root\tools\$testName.cs"
            if ($LASTEXITCODE) { throw "$testName 编译失败" }
            & $runner
            if ($LASTEXITCODE) { throw "$testName 未通过" }
        }
    } finally { Pop-Location }
    if (!$Package) { return }
}
$dest = Join-Path $root 'CodexDragon.exe'
$pending = Join-Path $root 'CodexDragon.pending.exe'
Copy-Item -LiteralPath $out -Destination $pending -Force
try {
    if (Test-Path $dest) { [IO.File]::Replace($pending, $dest, [System.Management.Automation.Language.NullString]::Value) }
    else { [IO.File]::Move($pending,$dest) }
} catch [IO.IOException] {
    Write-Warning "当前 EXE 正在使用，可直接解压新的 ZIP。编译结果保存在 bin。"
    [IO.File]::Delete($pending)
}
if ($Package) {
    $stage = Join-Path $build ([guid]::NewGuid().ToString())
    try {
        New-Item -ItemType Directory -Path "$stage\assets" | Out-Null
        Copy-Item $out $stage
        & "$NodeDir\node.exe" "$root\tools\package-rayneo.mjs" "$stage\rayneo"
        if ($LASTEXITCODE) { throw "雷鸟组件打包失败" }
        foreach ($name in 'Astra.mp4','intro-eye.png','intro-portrait.png','intro-plate.mp4','intro-bgm.wav','intro-whoosh.wav','intro-voice-en.wav') {
            Copy-Item -LiteralPath (Join-Path "$root\assets" $name) -Destination "$stage\assets"
        }
        Copy-Item -LiteralPath "$root\..\LICENSE","$root\..\CHANGELOG.md" -Destination $stage
        $readme = [IO.File]::ReadAllText("$root\..\README.md")
        $start = $readme.IndexOf('## 效果预览')
        $end = $readme.IndexOf('## 推荐外观配色')
        if ($start -ge 0 -and $end -gt $start) { $readme = $readme.Remove($start,$end-$start) }
        [IO.File]::WriteAllText("$stage\README.md",$readme)
        $check = Start-Process -FilePath "$stage\CodexDragon.exe" -ArgumentList '--check-assets' -Wait -PassThru -WindowStyle Hidden
        if ($check.ExitCode -ne 0) { throw "安装包自检失败" }
        $zip = Join-Path $build 'CodexDragon-Windows.zip'
        Compress-Archive -Path "$stage\*" -DestinationPath "$stage.zip"
        if (Test-Path $zip) { [IO.File]::Replace("$stage.zip",$zip,[System.Management.Automation.Language.NullString]::Value) }
        else { [IO.File]::Move("$stage.zip",$zip) }
        Write-Output $zip
    } finally {
        $resolvedBuild = [IO.Path]::GetFullPath($build)
        $resolvedStage = [IO.Path]::GetFullPath($stage)
        if ([IO.Path]::GetDirectoryName($resolvedStage) -eq $resolvedBuild -and [IO.Path]::GetFileName($resolvedStage) -match '^[a-f0-9-]{36}$') {
            if (Test-Path -LiteralPath $resolvedStage) { Remove-Item -LiteralPath $resolvedStage -Recurse -Force }
            if (Test-Path -LiteralPath "$resolvedStage.zip") { Remove-Item -LiteralPath "$resolvedStage.zip" -Force }
        }
    }
}
