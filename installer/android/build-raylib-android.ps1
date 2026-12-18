<#
.SYNOPSIS
    Builds libraylib.so (raylib 5.5, PLATFORM_ANDROID, OpenGL ES 3.0) for Si Pitung: Legends of Batavia.
    Created by Ariana Mischa Fadhila from Syubadubin Studios.

.DESCRIPTION
    Raylib-cs 7.x binds raylib 5.5 but ships no Android binaries, so this script:
      1. downloads the official raylib 5.5 source tarball (cached under installer/android/.cache),
      2. applies Si Pitung's small Android patches:
           - request a real GLES 3.0 EGL context (so the game's GLSL 330 shaders run as GLSL ES 300),
           - let android_fopen() open absolute paths (assets are extracted to the app's private storage),
           - pause/resume the miniaudio device when the activity loses/gains focus,
      3. compiles raylib + native_app_glue + sipitung_android_shim.c with the Android NDK (clang),
      4. writes src/SiPitung.Android/lib/<abi>/libraylib.so.

.EXAMPLE
    ./installer/android/build-raylib-android.ps1
    ./installer/android/build-raylib-android.ps1 -Abis arm64-v8a,armeabi-v7a,x86_64
#>
[CmdletBinding()]
param(
    [string[]]$Abis = @('arm64-v8a'),
    [string]$RaylibVersion = '5.5',
    [int]$MinApi = 24,
    [string]$NdkRoot = ''
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent (Split-Path -Parent $scriptDir)
$cacheDir = Join-Path $scriptDir '.cache'
$outRoot = Join-Path $repoRoot 'src\SiPitung.Android\lib'

function Find-Ndk {
    if ($NdkRoot -and (Test-Path $NdkRoot)) { return $NdkRoot }
    foreach ($envName in 'ANDROID_NDK_HOME', 'ANDROID_NDK_ROOT', 'ANDROID_NDK') {
        $v = [Environment]::GetEnvironmentVariable($envName)
        if ($v -and (Test-Path $v)) { return $v }
    }
    $sdkCandidates = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, (Join-Path $env:LOCALAPPDATA 'Android\Sdk'), 'C:\Program Files (x86)\Android\android-sdk') | Where-Object { $_ }
    foreach ($sdk in $sdkCandidates) {
        $ndkDir = Join-Path $sdk 'ndk'
        if (Test-Path $ndkDir) {
            $latest = Get-ChildItem $ndkDir -Directory | Sort-Object { [version]($_.Name -replace '[^0-9.].*$', '') } -Descending | Select-Object -First 1
            if ($latest) { return $latest.FullName }
        }
    }
    throw 'Android NDK not found. Install it via Android Studio SDK Manager or pass -NdkRoot.'
}

function Set-Patch([string]$file, [string]$find, [string]$replace, [string]$marker) {
    $text = [IO.File]::ReadAllText($file)
    if ($text.Contains($marker)) { return }
    if (-not $text.Contains($find)) { throw "Patch anchor not found in $(Split-Path -Leaf $file): $find" }
    $idx = $text.IndexOf($find)
    $text = $text.Substring(0, $idx) + $replace + $text.Substring($idx + $find.Length)
    [IO.File]::WriteAllText($file, $text)
}

$ndk = Find-Ndk
$toolBin = Join-Path $ndk 'toolchains\llvm\prebuilt\windows-x86_64\bin'
$clang = Join-Path $toolBin 'clang.exe'
$strip = Join-Path $toolBin 'llvm-strip.exe'
if (-not (Test-Path $clang)) { throw "clang not found in NDK: $clang" }
Write-Host "NDK: $ndk" -ForegroundColor Cyan

# --- 1. Fetch raylib source ---
New-Item -ItemType Directory -Force -Path $cacheDir | Out-Null
$tarball = Join-Path $cacheDir "raylib-$RaylibVersion.tar.gz"
$srcRoot = Join-Path $cacheDir "raylib-$RaylibVersion"
if (-not (Test-Path $tarball)) {
    Write-Host "Downloading raylib $RaylibVersion..." -ForegroundColor Cyan
    Invoke-WebRequest -Uri "https://github.com/raysan5/raylib/archive/refs/tags/$RaylibVersion.tar.gz" -OutFile $tarball -UseBasicParsing
}
if (-not (Test-Path $srcRoot)) {
    tar -xzf $tarball -C $cacheDir
    if ($LASTEXITCODE -ne 0) { throw 'Failed to extract raylib tarball.' }
}
$src = Join-Path $srcRoot 'src'

# --- 2. Apply Si Pitung Android patches (idempotent) ---
$rcoreAndroid = Join-Path $src 'platforms\rcore_android.c'
$utils = Join-Path $src 'utils.c'
$raudio = Join-Path $src 'raudio.c'

Set-Patch $rcoreAndroid `
    "        EGL_CONTEXT_CLIENT_VERSION, 2," `
    "        EGL_CONTEXT_CLIENT_VERSION, (rlGetVersion() == RL_OPENGL_ES_30)? 3 : 2, /* SIPITUNG_PATCH_ES3 */" `
    'SIPITUNG_PATCH_ES3'

Set-Patch $rcoreAndroid `
    "// ANDROID: Process activity lifecycle commands" `
    "extern void SiPitung_SetAudioPaused(bool paused); /* SIPITUNG_PATCH_AUDIO_DECL */`n// ANDROID: Process activity lifecycle commands" `
    'SIPITUNG_PATCH_AUDIO_DECL'

Set-Patch $rcoreAndroid `
    "            CORE.Window.flags &= ~FLAG_WINDOW_UNFOCUSED;`n            //ResumeMusicStream();" `
    "            CORE.Window.flags &= ~FLAG_WINDOW_UNFOCUSED;`n            SiPitung_SetAudioPaused(false); /* SIPITUNG_PATCH_AUDIO_RESUME */" `
    'SIPITUNG_PATCH_AUDIO_RESUME'

Set-Patch $rcoreAndroid `
    "            CORE.Window.flags |= FLAG_WINDOW_UNFOCUSED;`n            //PauseMusicStream();" `
    "            CORE.Window.flags |= FLAG_WINDOW_UNFOCUSED;`n            SiPitung_SetAudioPaused(true); /* SIPITUNG_PATCH_AUDIO_PAUSE */" `
    'SIPITUNG_PATCH_AUDIO_PAUSE'

Set-Patch $utils `
    "FILE *android_fopen(const char *fileName, const char *mode)`n{" `
    "FILE *android_fopen(const char *fileName, const char *mode)`n{`n    /* SIPITUNG_PATCH_ABSPATH: absolute paths go straight to the filesystem */`n    if ((fileName != NULL) && (fileName[0] == '/'))`n    {`n        #undef fopen`n        return fopen(fileName, mode);`n        #define fopen(name, mode) android_fopen(name, mode)`n    }`n" `
    'SIPITUNG_PATCH_ABSPATH'

$audioHook = @'

/* SIPITUNG_PATCH_AUDIO_HOOK: stop the audio device while the Android activity is in the background */
void SiPitung_SetAudioPaused(bool paused)
{
    if (!AUDIO.System.isReady) return;
    if (paused) ma_device_stop(&AUDIO.System.device);
    else ma_device_start(&AUDIO.System.device);
}
'@
$raudioText = [IO.File]::ReadAllText($raudio)
if (-not $raudioText.Contains('SIPITUNG_PATCH_AUDIO_HOOK')) {
    $anchor = '#endif      // SUPPORT_MODULE_RAUDIO'
    $idx = $raudioText.LastIndexOf($anchor)
    if ($idx -lt 0) { throw 'raudio.c anchor not found' }
    $raudioText = $raudioText.Substring(0, $idx) + $audioHook.Replace("`r`n", "`n") + "`n" + $raudioText.Substring($idx)
    [IO.File]::WriteAllText($raudio, $raudioText)
}

# --- 3. Compile per ABI ---
$glue = Join-Path $ndk 'sources\android\native_app_glue'
$shim = Join-Path $scriptDir 'native\sipitung_android_shim.c'
$sources = @('rcore.c', 'rshapes.c', 'rtextures.c', 'rtext.c', 'rmodels.c', 'utils.c', 'raudio.c') | ForEach-Object { Join-Path $src $_ }
$sources += (Join-Path $glue 'android_native_app_glue.c')
$sources += $shim

$targets = @{
    'arm64-v8a'   = 'aarch64-linux-android'
    'armeabi-v7a' = 'armv7a-linux-androideabi'
    'x86_64'      = 'x86_64-linux-android'
    'x86'         = 'i686-linux-android'
}

foreach ($abi in $Abis) {
    if (-not $targets.ContainsKey($abi)) { throw "Unsupported ABI: $abi" }
    $triple = "$($targets[$abi])$MinApi"
    $objDir = Join-Path $cacheDir "obj\$abi"
    New-Item -ItemType Directory -Force -Path $objDir | Out-Null
    Write-Host "Compiling raylib for $abi ($triple)..." -ForegroundColor Cyan

    $cflags = @("--target=$triple", '-std=gnu99', '-O2', '-fPIC', '-ffunction-sections', '-fdata-sections',
        '-DPLATFORM_ANDROID', '-DGRAPHICS_API_OPENGL_ES3', '-DBUILD_LIBTYPE_SHARED', '-D_GNU_SOURCE',
        "-I$src", "-I$glue", '-Wno-everything')
    if ($abi -eq 'armeabi-v7a') { $cflags += @('-mfpu=neon', '-mfloat-abi=softfp', '-mthumb') }

    $objs = @()
    foreach ($s in $sources) {
        $o = Join-Path $objDir ([IO.Path]::GetFileNameWithoutExtension($s) + '.o')
        & $clang @cflags -c $s -o $o
        if ($LASTEXITCODE -ne 0) { throw "Compile failed: $s" }
        $objs += $o
    }

    $abiOut = Join-Path $outRoot $abi
    New-Item -ItemType Directory -Force -Path $abiOut | Out-Null
    $soPath = Join-Path $abiOut 'libraylib.so'
    $ldflags = @("--target=$triple", '-shared', '-Wl,-soname,libraylib.so', '-Wl,--gc-sections', '-Wl,--build-id',
        '-Wl,-z,noexecstack', '-Wl,-z,relro', '-Wl,-z,now', '-Wl,-z,max-page-size=16384',
        '-u', 'ANativeActivity_onCreate')
    & $clang @ldflags @objs -o $soPath -lm -llog -landroid -lEGL -lGLESv3 -lOpenSLES -ldl
    if ($LASTEXITCODE -ne 0) { throw "Link failed for $abi" }
    & $strip --strip-unneeded $soPath
    Write-Host ("  -> {0} ({1:N0} KB)" -f $soPath, ((Get-Item $soPath).Length / 1KB)) -ForegroundColor Green
}

Write-Host 'libraylib.so build complete.' -ForegroundColor Yellow
