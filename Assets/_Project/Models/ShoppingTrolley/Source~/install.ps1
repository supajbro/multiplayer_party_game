$ErrorActionPreference = 'Stop'
$sourceFolder = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$targetFolder = 'C:\Users\Jaden\Documents\MyUnityProjects\multiplayer_party_game\Assets\_Project\Models\ShoppingTrolley'
$expectedTarget = [System.IO.Path]::GetFullPath('C:\Users\Jaden\Documents\MyUnityProjects\multiplayer_party_game\Assets\_Project\Models\ShoppingTrolley')
if ([System.IO.Path]::GetFullPath($targetFolder) -ne $expectedTarget) { throw 'Unexpected trolley destination.' }
New-Item -ItemType Directory -Force -Path $targetFolder | Out-Null
foreach ($item in Get-ChildItem -LiteralPath $sourceFolder) {
    Copy-Item -LiteralPath $item.FullName -Destination $targetFolder -Recurse -Force
}
$sourceFbxHash = (Get-FileHash -LiteralPath (Join-Path $sourceFolder 'ShoppingTrolley.fbx')).Hash
$installedFbxHash = (Get-FileHash -LiteralPath (Join-Path $targetFolder 'ShoppingTrolley.fbx')).Hash
if ($sourceFbxHash -ne $installedFbxHash) { throw 'Installed FBX differs from reviewed FBX.' }
Write-Output "Saved shopping trolley model and assets to $targetFolder"
