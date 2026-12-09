[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ConfigPath
)
# Maps each release package variant (framework-dependent, self-contained) to the Nexus Mods file
# that mirrors it. The mapping is read from the default branch, never from the released ref.
# An unmapped variant is not an error: it is simply not mirrored.
$ErrorActionPreference = 'Stop'
$variants = @('framework-dependent', 'self-contained')
$config = Get-Content -LiteralPath $ConfigPath -Raw | ConvertFrom-Json
$targets = [System.Collections.Generic.List[object]]::new()
$versionOwners = 0

if ($config.files) {
    foreach ($property in $config.files.PSObject.Properties) {
        $variant = $property.Name
        $entry = $property.Value
        if ($variant -notin $variants) { throw "Unknown variant '$variant'. Use one of: $($variants -join ', ')." }
        $fileId = 0L
        if (-not [long]::TryParse([string]$entry.file_id, [ref]$fileId) -or $fileId -lt 1) { throw "Invalid file_id for '$variant'." }
        $category = if ($entry.category) { [string]$entry.category } else { 'main' }
        if ($category -notmatch '^[a-z_]+$') { throw "Invalid category for '$variant'." }
        $updateModVersion = $false
        if ($null -ne $entry.update_mod_version) {
            if ($entry.update_mod_version -isnot [bool]) { throw "update_mod_version for '$variant' must be true or false." }
            $updateModVersion = $entry.update_mod_version
        }
        if ($updateModVersion) { $versionOwners++ }
        $targets.Add([ordered]@{
            variant = $variant
            file_id = $fileId
            category = $category
            update_mod_version = $updateModVersion.ToString().ToLowerInvariant()
        })
        Write-Host "$variant mirrors to Nexus Mods file $fileId ($category)."
    }
}
# The mod page has a single version field; two uploads racing to set it would be ambiguous.
if ($versionOwners -gt 1) { throw 'Set update_mod_version to true for at most one variant.' }
if (-not $targets.Count) { Write-Host 'No Nexus Mods file is mapped; skipping the mirror.' }

if ($env:GITHUB_OUTPUT) {
    "any=$(([bool]$targets.Count).ToString().ToLowerInvariant())" >> $env:GITHUB_OUTPUT
    "matrix=$(ConvertTo-Json -InputObject @($targets) -Compress -Depth 3)" >> $env:GITHUB_OUTPUT
}
$targets
