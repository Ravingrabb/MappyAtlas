param([Parameter(Mandatory)][string]$Archive)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive).Path)
try {
    if (!$zip.GetEntry('MappyAtlas.dll').Length) { throw 'Missing MappyAtlas.dll' }
    $entry = $zip.GetEntry('MappyAtlas.json')
    $reader = [IO.StreamReader]::new($entry.Open())
    try { $plugin = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
    $time = $entry.LastWriteTime.ToUnixTimeSeconds()
} finally { $zip.Dispose() }
if ($plugin.InternalName -cne 'MappyAtlas' -or !$plugin.DalamudApiLevel -or $plugin.AssemblyVersion -notmatch '^(0\.\d+\.\d+)\.0$') {
    throw 'Unexpected manifest. Expected MappyAtlas 0.x.y.0'
}
$version = $Matches[1]
$file = "MappyAtlas-$version.zip"
if ((Split-Path $Archive -Leaf) -cne $file) { throw "Expected $file" }
$repo = 'https://github.com/ravingrabb/MappyAtlas'
$url = "$repo/releases/download/v$version/$file"
$plugin | Add-Member -Force -NotePropertyMembers @{
    RepoUrl = $repo
    IconUrl = "https://raw.githubusercontent.com/Ravingrabb/MappyAtlas/v$version/Mappy/images/icon.png"
    LastUpdate = $time
    DownloadLinkInstall = $url
    DownloadLinkUpdate = $url
    DownloadLinkTesting = $url
    IsHide = $false
    IsTestingExclusive = $false
}
$json = ConvertTo-Json -InputObject @($plugin) -Depth 20
[IO.File]::WriteAllText("$PSScriptRoot/pluginmaster.json", $json.Replace("`r", "") + "`n")
