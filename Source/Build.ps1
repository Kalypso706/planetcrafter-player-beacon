param([string]$Game="G:\SteamLibrary\steamapps\common\The Planet Crafter")
$ErrorActionPreference="Stop"
$managed=Join-Path $Game 'Planet Crafter_Data\Managed'
$core=Join-Path $Game 'BepInEx\core'
$compiler=Join-Path (Get-ChildItem (Join-Path (Split-Path (Get-Command dotnet).Source) "sdk") -Directory | Sort-Object {[version]($_.Name.Split("-")[0])} | Select-Object -Last 1).FullName "Roslyn\bincore\csc.dll"
$refs=foreach($name in 'mscorlib','netstandard','System','System.Core','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.IMGUIModule','UnityEngine.TextRenderingModule','Unity.Netcode.Runtime','Unity.Collections','Unity.Mathematics','Unity.TextMeshPro'){"/r:$managed\$name.dll"}
$dest=Join-Path $PSScriptRoot '..\BepInEx\plugins\PlayerBeacon'
New-Item -Force -ItemType Directory $dest | Out-Null
dotnet $compiler /nologo /target:library /optimize+ /deterministic /nostdlib @refs "/r:$core\BepInEx.dll" "/r:$core\0Harmony.dll" "/out:$dest\PlayerBeacon.dll" "$PSScriptRoot\PlayerBeacon.cs"
if($LASTEXITCODE){throw "Build failed"}
