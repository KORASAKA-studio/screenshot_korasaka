param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    $common = @('/nologo','/langversion:5','/optimize+','/warnaserror+','/win32manifest:Screenshot.manifest','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/win32icon:Screenshot.ico','/codepage:65001','Background.cs','Preferences.cs','Screenshot.cs','Selection.cs','Editor.cs','Corner.cs')
    & $compiler /target:winexe /out:Screenshot.exe @common
    if ($LASTEXITCODE) {throw 'Build failed'}
    if ($Test) {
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
