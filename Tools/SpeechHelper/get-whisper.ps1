# Downloads the speech model and program that are too large for the Git repository, and checks them.
# Run from anywhere: powershell -ExecutionPolicy Bypass -File Tools\SpeechHelper\get-whisper.ps1
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$to = Join-Path $PSScriptRoot '..\..\Assets\StreamingAssets\Whisper'; $tmp = Join-Path $env:TEMP 'scenespeak-whisper'
New-Item -ItemType Directory -Force $to, $tmp | Out-Null
function Get-Checked($url, $file, $sha) {
    if (-not (Test-Path $file) -or (Get-FileHash $file).Hash -ne $sha) { Invoke-WebRequest $url -OutFile $file -UseBasicParsing }
    if ((Get-FileHash $file).Hash -ne $sha) { throw "$file doesn't match its checksum." }
}
Get-Checked 'https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small.en-q5_1.bin' "$to\ggml-small.en-q5_1.bin" 'bfdff4894dcb76bbf647d56263ea2a96645423f1669176f4844a1bf8e478ad30'
Get-Checked 'https://github.com/ggml-org/whisper.cpp/releases/download/v1.9.2/whisper-bin-x64.zip' "$tmp\whisper.zip" '49dcc16de826f20bd53d44f947a1ae49dfa81f86cad67a64d80820cb192d674a'
Expand-Archive "$tmp\whisper.zip" $tmp -Force
Copy-Item "$tmp\Release\whisper-server.exe", "$tmp\Release\whisper.dll", "$tmp\Release\ggml.dll", "$tmp\Release\ggml-base.dll", "$tmp\Release\ggml-cpu-*.dll" $to -Force
Write-Host 'Whisper is ready.'
