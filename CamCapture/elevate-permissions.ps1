# Reserve HTTP URL so CamCapture can run without admin rights.
# Run once per port as Administrator. CamCapture also offers to run this itself.
# Undo with: netsh http delete urlacl url=http://+:8083/

param(
    [string]$Url = "http://+:8083/"
)

#-- require admin
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Error "Run this script as Administrator."
    exit 1
}

# netsh output is localized, so only look for the URL itself
function Test-Reservation {
    $out = netsh http show urlacl url=$Url | Out-String
    return $out.Contains($Url)
}

Write-Host "URL  : $Url"

#-- remove stale reservation if present
if (Test-Reservation) {
    Write-Host "Removing existing reservation..."
    netsh http delete urlacl url=$Url | Out-Host
}

#-- grant listen permission (GX) to the built-in Users group (BU).
#   Independent of the Windows language and of which account was used to elevate.
Write-Host "Adding reservation..."
netsh http add urlacl url=$Url "sddl=D:(A;;GX;;;BU)" | Out-Host

#-- verify by querying back
if (Test-Reservation) {
    Write-Host "Verified - reservation is active." -ForegroundColor Green
    exit 0
}
Write-Error "Reservation not found after adding. Check output above."
exit 1
