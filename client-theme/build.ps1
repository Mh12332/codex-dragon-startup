param([switch]$Package, [switch]$Test, [switch]$VisualTests, [switch]$StudioTests, [switch]$SkipInstall,
      [string]$NodeDir = "$PSScriptRoot\bin\node-v24.24.0-win-x64", [switch]$Benchmark)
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
# Inline only local, bundled CSS in the static renderer. Theme files provide
# typed preferences, never stylesheet text or scripts.
$scriptText = [IO.File]::ReadAllText("$src\chat-wallpaper.js")
foreach ($pane in 'messages','composer','sidebar','home','motifs','finishes') {
    $rules = [IO.File]::ReadAllText("$src\workspace-$pane.css")
    $marker = "/* dragon:workspace-$pane */"
    if (!$scriptText.Contains($marker) -or !$rules.Trim() -or $rules -match '`|\$\{|@import\b') { throw "工作区样式不完整 $pane" }
    $scriptText = $scriptText.Replace($marker,$rules)
}
$motifSource = [IO.File]::ReadAllText("$src\workspace-motifs.js")
if (!$motifSource.Contains('function motifChart(') -or !$scriptText.Contains('/* dragon:motif-library */')) { throw '缺少纹样库' }
$scriptText = $scriptText.Replace('/* dragon:motif-library */',$motifSource)
[IO.File]::WriteAllText("$build\chat-wallpaper.js",$scriptText)
$resources = "/win32icon:$src\Dragon.ico", "/resource:$src\Tray.ico,dragon.tray.ico", "/resource:$src\TrayDark.ico,dragon.dark.ico", "/resource:$build\chat-wallpaper.js,dragon.wallpaper.js", "/resource:$src\Orbit.png,dragon.orbit.png", "/resource:$src\AstraFlight.jpg,dragon.astra.jpg"
$artwork = 'intro-eye.png','intro-portrait.png','astra-eclipse.png','astra-invitation.png',
           'astra-desk.png','astra-white.png','astra-codex.png','astra-pair.png',
           'astra-manga.png','astra-pencil.png','astra-pixel.png','astra-tide.png',
           'astra-bloom.png','astra-rain.png','astra-maple.png','astra-snow.png',
           'astra-coast.png','astra-radio.png','astra-mint.png','astra-shuttle.png','astra-press.png','astra-kite.png',
           'astra-pudding.png',
           'astra-whale.png',
           'astra-friday.png',
           'astra-bug.png',
           'astra-soda.png',
           'astra-cat.png',
           'astra-office.png',
           'astra-enter.png',
           'astra-quest.png',
           'astra-roof.png'
if ($artwork.Count -ne 32) { throw '主题缩略图与运行包的插画清单不完整' }
$gallery = Join-Path $build 'gallery'
$tiles = @($artwork | ForEach-Object { Get-Item -LiteralPath "$root\assets\$_" })
& "$framework\csc.exe" /nologo /codepage:65001 /target:exe /optimize+ "/out:$build\BuildGallery.exe" $refs "$root\tools\BuildGallery.cs"
if ($LASTEXITCODE) { throw '生成主题画廊工具失败' }
& "$build\BuildGallery.exe" $gallery $tiles.FullName
if ($LASTEXITCODE) { throw '生成主题画廊缓存失败' }
foreach ($image in $tiles) {
    $resource = $image.Name + '.' + $image.Length + '.jpg'
    $resources += "/resource:$gallery\$resource,dragon.$resource"
}
& "$framework\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /main:DragonTray $resources "/out:$out" $refs $sources
if ($LASTEXITCODE) { throw "编译失败 ($LASTEXITCODE)" }
if ($Test -or $VisualTests -or $StudioTests -or $Benchmark) {
    $checks = Join-Path $build 'checks'
    New-Item -ItemType Directory -Path $checks -Force | Out-Null
    Push-Location -LiteralPath (Split-Path $root -Parent)
    try {
        $tests = @('StartupTests','LauncherGateTests','TrayHealthTests','TrayIconTests','TaskActivityTests','TaskDeskTests')
        if ($VisualTests -or $StudioTests -or $Benchmark) {
            Copy-Item -LiteralPath "$root\assets" -Destination $checks -Recurse -Force
            if ($VisualTests -or $StudioTests) { $tests += 'TaskPanelTests','ThemeLibraryTests','SessionShutdownTests','TitleBoundsTests','CrownTrial','CrownSeasonTests','SeasonThemeTests','StudioTests','LibraryFlowTests','AutomationTests','FinishTests' }
            if ($VisualTests) { $tests += 'Timings' }
            if ($Benchmark) { $tests += 'StudioBench' }
        }
        foreach ($testName in $tests) {
            $runner = Join-Path $checks "$testName.exe"
            & "$framework\csc.exe" /nologo /codepage:65001 /target:exe /optimize+ "/main:$testName" $resources "/out:$runner" $refs $sources "$root\tools\$testName.cs"
            if ($LASTEXITCODE) { throw "$testName 编译失败" }
            & $runner
            if ($LASTEXITCODE) { throw "$testName 未通过" }
            if ($testName -eq 'StudioBench') {
                & $runner studio
                if ($LASTEXITCODE) { throw "工作区整窗基准未通过" }
            }
        }
    } finally { Pop-Location }
    if (!$Package) { return }
}
if ($Package) {
    $stage = Join-Path $build ([guid]::NewGuid().ToString())
    try {
        New-Item -ItemType Directory -Path "$stage\assets" | Out-Null
        Copy-Item $out $stage
        & "$NodeDir\node.exe" "$root\tools\package-rayneo.mjs" "$stage\rayneo"
        if ($LASTEXITCODE) { throw "雷鸟组件打包失败" }
        foreach ($name in $artwork + @('Astra.mp4','intro-plate.mp4','intro-bgm.wav','intro-whoosh.wav','intro-voice-en.wav')) {
            Copy-Item -LiteralPath (Join-Path "$root\assets" $name) -Destination "$stage\assets"
        }
        Copy-Item -LiteralPath "$root\assets\角色画册.html" -Destination "$stage\assets"
        Copy-Item -LiteralPath "$root\..\LICENSE","$root\..\CHANGELOG.md" -Destination $stage
        $readme = [IO.File]::ReadAllText("$root\..\README.md")
        $start = $readme.IndexOf('## 效果预览')
        $end = $readme.IndexOf('## 安装与启动')
        if ($start -ge 0 -and $end -gt $start) { $readme = $readme.Remove($start,$end-$start) }
        $readme = $readme.Replace('./client-theme/rayneo/', './rayneo/')
        $readme = $readme -replace '(?m)^\*\*\[上一公开版 [^\r\n]+', '[更新日志](./CHANGELOG.md)'
        [IO.File]::WriteAllText("$stage\README.md",$readme)
        $check = Start-Process -FilePath "$stage\CodexDragon.exe" -ArgumentList '--check-assets' -Wait -PassThru -WindowStyle Hidden
        if ($check.ExitCode -ne 0) { throw "安装包自检失败" }
        $zip = Join-Path $build 'CodexDragon-Windows.zip'
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::CreateFromDirectory($stage, "$stage.zip")
        $archive = [IO.Compression.ZipFile]::OpenRead("$stage.zip")
        try {
            $files = @{}
            foreach ($entry in $archive.Entries) { $files[$entry.FullName.Replace('\','/')] = $entry.Length }
            foreach ($image in $artwork) {
                if (!$files["assets/$image"]) { throw "运行包缺少 $image" }
            }
            foreach ($item in 'CodexDragon.exe','assets/Astra.mp4','assets/intro-plate.mp4','assets/角色画册.html','rayneo/node.exe',
                'rayneo/live.mjs','rayneo/progress-bridge.mjs','rayneo/src/protocol.ts','rayneo/node_modules/ws/package.json') {
                if (!$files[$item]) { throw "运行包缺少 $item" }
            }
        } finally { $archive.Dispose() }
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

if (!$SkipInstall) {
    $dest = Join-Path $root 'CodexDragon.exe'
    $pending = Join-Path $root 'CodexDragon.pending.exe'
    Copy-Item -LiteralPath $out -Destination $pending -Force
    try {
        if (Test-Path $dest) { [IO.File]::Replace($pending, $dest, [System.Management.Automation.Language.NullString]::Value) }
        else { [IO.File]::Move($pending,$dest) }
    } catch [IO.IOException] {
        Write-Warning "当前 EXE 正在使用，请退出旧版托盘后再更新。编译结果保存在 bin。"
        [IO.File]::Delete($pending)
    }
}
