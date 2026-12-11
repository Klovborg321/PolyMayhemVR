# Generates the Apache Strike radio WAVs with a male Windows OneCore voice
# (Microsoft George when installed, otherwise any installed male voice).
# Requires the .NET SDK; the voice list and lines live in Tools/ApacheRadioGen.
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
  dotnet run --project Tools/ApacheRadioGen -- @args
} finally {
  Pop-Location
}
