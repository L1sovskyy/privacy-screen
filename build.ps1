$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 '/out:Privacy Screen.exe' /r:System.Windows.Forms.dll /r:System.Drawing.dll Studio.cs Dashboard.cs Effects.cs
    if ($LASTEXITCODE) { throw 'Compilation failed' }
} finally { Pop-Location }
