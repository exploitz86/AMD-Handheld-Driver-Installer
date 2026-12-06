param(
    [Parameter(Mandatory=$true)][string]$ManifestPath,
    [Parameter(Mandatory=$true)][string]$OutputPath
)

$ErrorActionPreference='Stop'
[xml]$manifest=Get-Content -LiteralPath $ManifestPath -Raw
$identity=$manifest.SelectSingleNode("/*[local-name()='assembly']/*[local-name()='assemblyIdentity']")
if($null -eq $identity -or [string]$identity.version -notmatch '^\d+\.\d+\.\d+\.\d+$'){
    throw 'The application manifest must contain a four-part assembly version.'
}
$version=[string]$identity.version
$content=@"
using System.Reflection;
[assembly: AssemblyVersion("$version")]
[assembly: AssemblyFileVersion("$version")]
[assembly: AssemblyInformationalVersion("$version")]
[assembly: AssemblyTitle("AMD Handheld Driver Installer")]
[assembly: AssemblyProduct("AMD Handheld Driver Installer")]
[assembly: AssemblyDescription("Official AMD handheld graphics driver installer")]
"@
[IO.File]::WriteAllText($OutputPath,$content,[Text.Encoding]::ASCII)
