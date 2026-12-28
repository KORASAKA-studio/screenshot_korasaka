param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    $common = @('/nologo','/langversion:5','/optimize+','/warnaserror+','/win32manifest:Screenshot.manifest','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/win32icon:Screenshot.ico','/codepage:65001','Background.cs','Preferences.cs','Orbits.cs','Screenshot.cs','Selection.cs','Editor.cs','Corner.cs')
    & $compiler /platform:x64 /target:winexe /out:Screenshot.exe @common
    if ($LASTEXITCODE) {throw 'Build failed'}
    if ($Test) {
        & $compiler /nologo /platform:x64 /win32manifest:Screenshot.manifest /codepage:65001 HoverChecks.cs
        if ($LASTEXITCODE) {throw 'Hover check build failed'}
        & .\HoverChecks.exe
        if ($LASTEXITCODE) {throw 'Repaint checks failed'}
        $testFile=Join-Path $env:TEMP ("ScreenshotTests-"+[guid]::NewGuid()+".exe")
        try {
            & $compiler /target:exe /main:Screenshot.Checks "/out:$testFile" @common Checks.cs EditorChecks.cs BackgroundChecks.cs StyleChecks.cs
            if ($LASTEXITCODE) {throw 'Test build failed'}
            & $testFile
            if ($LASTEXITCODE) {throw 'Tests failed'}
        } finally {
            if(Test-Path -LiteralPath $testFile){Remove-Item -LiteralPath $testFile}
        }
    }
} finally { Pop-Location }
