# 打包脚本：自包含发布 + 附带 ffmpeg + 压缩 zip
# 用法：powershell -ExecutionPolicy Bypass -File package.ps1
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $root 'src\WallpaperForge'
$dist = Join-Path $root 'dist'
$zip  = Join-Path $root 'WallpaperEngine-Converter-v1.2.0-win64.zip'

# ffmpeg 来源：可用 WALLPAPERFORGE_FFMPEG_DIR 指定，或放到 engine\ffmpeg
$engineCandidates = @(
    $env:WALLPAPERFORGE_FFMPEG_DIR,
    (Join-Path $root 'engine\ffmpeg'),
    'F:\DEEP\.vibe-film-runtime\ffmpeg\ffmpeg-9.0.2-essentials_build\bin'
) | Where-Object { $_ -and (Test-Path (Join-Path $_ 'ffmpeg.exe')) }
$engine = $engineCandidates | Select-Object -First 1
if (-not $engine) { throw '找不到 ffmpeg.exe：请把 ffmpeg 放到 engine\ffmpeg，或设置 WALLPAPERFORGE_FFMPEG_DIR。' }

Write-Host "ffmpeg 来源：$engine"
Get-Process 壁纸转换器 -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Path $dist | Out-Null

dotnet publish (Join-Path $proj 'WallpaperForge.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -o $dist --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish 失败' }

Copy-Item (Join-Path $engine 'ffmpeg.exe')  $dist -Force
if (Test-Path (Join-Path $engine 'ffprobe.exe')) { Copy-Item (Join-Path $engine 'ffprobe.exe') $dist -Force }
Copy-Item (Join-Path $root 'README.md')     $dist -Force
Copy-Item (Join-Path $root '使用说明.txt')  $dist -Force -ErrorAction SilentlyContinue

if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $dist '*') -DestinationPath $zip -CompressionLevel Optimal

$exe = Get-Item (Join-Path $dist '壁纸转换器.exe')
"发布完成：$($exe.VersionInfo.ProductVersion) · $((Get-ChildItem $dist).Count) 个文件"
"压缩包：$zip · $([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB"
