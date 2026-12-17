$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    node .\tools\build-icon.cjs
    if ($LASTEXITCODE) { throw 'Icon build failed. Install Node.js and sharp to rebuild the artwork.' }
} finally {
    Pop-Location
}
