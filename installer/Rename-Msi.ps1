<#
  できた MSI を、バージョン入りの名前（ServerSetup-1.2.0.msi など）でコピーする。
  Visual Studio Installer Projects には、出力のファイル名にバージョンを入れる設定がないため、ビルドのあとにこれを呼ぶ。
  セットアップのプロジェクトのプロパティの PostBuildEvent に、次のように書く（$(BuiltOuputPath) はできた MSI の場所。綴りは VS の元のまま）：
    powershell -NoProfile -ExecutionPolicy Bypass -File "$(ProjectDir)..\installer\Rename-Msi.ps1" "$(BuiltOuputPath)"
  バージョンは MSI の中の ProductVersion（セットアップのプロジェクトの Version）を読む。
  元の MSI は残す（Visual Studio が次のビルドで、その名前を前提に扱うため）。
  ※ このファイルは BOM 付きの UTF-8 で保存すること（.editorconfig）。BOM がないと、Windows PowerShell 5.1 が
    日本語のコメントを Shift-JIS として読み違えて、構文エラー（「'}' がありません」など）になる
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$MsiPath
)

$ErrorActionPreference = 'Stop'

# MSI の中の Property 表から ProductVersion を読む。
# Windows Installer の COM は型情報がないので、InvokeMember で呼ぶ（Windows PowerShell 5 でも動くように）
function Get-MsiProperty([string]$path, [string]$name) {
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $database = $installer.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $installer, @($path, 0))
    $query = "SELECT Value FROM Property WHERE Property = '$name'"
    $view = $database.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $database, @($query))
    $view.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $view, $null) | Out-Null
    $record = $view.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $view, $null)
    $value = if ($record) { $record.GetType().InvokeMember('StringData', 'GetProperty', $null, $record, 1) } else { $null }
    $view.GetType().InvokeMember('Close', 'InvokeMethod', $null, $view, $null) | Out-Null
    # COM を放して、MSI のファイルをつかみっぱなしにしない（つかんだままだと、次のビルドで MSI を上書きできない）
    [System.Runtime.InteropServices.Marshal]::ReleaseComObject($view) | Out-Null
    [System.Runtime.InteropServices.Marshal]::ReleaseComObject($database) | Out-Null
    [System.Runtime.InteropServices.Marshal]::ReleaseComObject($installer) | Out-Null
    return $value
}

$MsiPath = (Resolve-Path $MsiPath).Path
$version = Get-MsiProperty $MsiPath 'ProductVersion'
if (-not $version) { throw "ProductVersion was not found in $MsiPath." }

$folder = Split-Path $MsiPath -Parent
$baseName = [System.IO.Path]::GetFileNameWithoutExtension($MsiPath)
$target = Join-Path $folder "$baseName-$version.msi"

Copy-Item $MsiPath $target -Force
Write-Host "Copied to $target"
