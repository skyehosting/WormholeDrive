# Builds the DLL players get. The game's code generator writes the full path of a source file into it, so it is built through a drive
# letter that stands for the folder above for as long as that takes (at the very top of a drive the build leaves most files out): the DLL
# names nobody's user folder then. Nothing is copied or deleted. To be run after a normal build, which it is compared with.
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'bin\Release\WormholeDrive.dll'
$usual = (Get-Item $out).Length
$letter = 'W','V','U','T','S','R' | Where-Object { -not (Test-Path "${_}:\") } | Select-Object -First 1
if (-not $letter) { Write-Output 'No drive letter is free.'; exit 1 }
subst "${letter}:" (Split-Path -Parent $root)
if ($LASTEXITCODE -ne 0) { exit 1 }
try {
    Push-Location "${letter}:\$(Split-Path -Leaf $root)"
    # (Compiled again even if nothing changed: what is there may have been built under the folder's own name.)
    dotnet build WormholeDrive.csproj -c Release --nologo -v q --no-incremental -p:UseSharedCompilation=false
    $built = $LASTEXITCODE
}
finally {
    Pop-Location
    subst "${letter}:" /D
}
if ($built -ne 0) { exit $built }
$dll = [IO.File]::ReadAllBytes($out)
if ([Math]::Abs($dll.Length - $usual) -gt 20000) { Write-Output "Not the same DLL as a normal build: $($dll.Length) bytes, usually $usual."; exit 1 }
foreach ($text in [Text.Encoding]::GetEncoding(28591), [Text.Encoding]::Unicode) {
    # (Text of two bytes a letter may begin at an odd place.)
    if (($text.GetString($dll) + $text.GetString($dll, 1, $dll.Length - 1)).ToLowerInvariant().Contains('\users\')) { Write-Output 'The DLL names a user folder of this PC.'; exit 1 }
}
Write-Output 'BUILT: the DLL names no user folder'
