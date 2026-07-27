param(
  [string]$RepositoryName = "LumaPresence",
  [string]$AppName = "LumaPresence",
  [string]$PublisherName = "kitazilla",
  [ValidateSet("public","private")][string]$Visibility = "public",
  [string]$Version = "2.4.0",
  [bool]$PublishFirstRelease = $true
)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

function Ensure-Command([string]$Name, [string]$WingetId) {
  if (Get-Command $Name -ErrorAction SilentlyContinue) { return }
  if (-not (Get-Command winget -ErrorAction SilentlyContinue)) { throw "$Name is required. Install it and rerun this script." }
  Write-Host "Installing $Name..." -ForegroundColor Cyan
  winget install --id $WingetId --exact --accept-source-agreements --accept-package-agreements
  $env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")
  if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) { throw "Restart PowerShell, then rerun this script." }
}
Ensure-Command git "Git.Git"
Ensure-Command gh "GitHub.cli"

gh auth status *> $null
if ($LASTEXITCODE -ne 0) {
  Write-Host "A browser will open once for GitHub sign-in." -ForegroundColor Yellow
  gh auth login --web --git-protocol https
}
$owner = (gh api user --jq .login).Trim()
if (-not $owner) { throw "Could not determine the signed-in GitHub username." }

$brandFile = Join-Path $PSScriptRoot "LumaPresence\BrandDefaults.cs"
$brand = Get-Content $brandFile -Raw
$brand = [regex]::Replace($brand, 'AppName = "[^"]*"', 'AppName = "' + $AppName.Replace('"','') + '"')
$brand = [regex]::Replace($brand, 'PublisherName = "[^"]*"', 'PublisherName = "' + $PublisherName.Replace('"','') + '"')
Set-Content $brandFile $brand -Encoding UTF8

$configPath = Join-Path $PSScriptRoot "update-config.json"
$config = Get-Content $configPath -Raw | ConvertFrom-Json
$config.owner = $owner
$config.repository = $RepositoryName
$config | ConvertTo-Json -Depth 5 | Set-Content $configPath -Encoding UTF8

$installerPath = Join-Path $PSScriptRoot "installer\LumaPresence.iss"
$installer = Get-Content $installerPath -Raw
$installer = [regex]::Replace($installer, '#define MyAppName "[^"]*"', '#define MyAppName "' + $AppName.Replace('"','') + '"')
$installer = [regex]::Replace($installer, '#define MyAppPublisher "[^"]*"', '#define MyAppPublisher "' + $PublisherName.Replace('"','') + '"')
$installer = [regex]::Replace($installer, '#define MyRepoUrl "[^"]*"', '#define MyRepoUrl "https://github.com/' + $owner + '/' + $RepositoryName + '"')
Set-Content $installerPath $installer -Encoding UTF8

$readmePath = Join-Path $PSScriptRoot "README.md"
$readme = Get-Content $readmePath -Raw
$readme = [regex]::Replace($readme, '(?m)^# .+$', '# ' + $AppName + ' - lightweight Discord Rich Presence', 1)
Set-Content $readmePath $readme -Encoding UTF8

if (-not (Test-Path .git)) { git init -b main }
if (-not (git config user.name)) { git config user.name $PublisherName }
if (-not (git config user.email)) { git config user.email (Read-Host "Git commit email") }
git add --all
if (git status --porcelain) { git commit -m "Prepare $AppName $Version production release" }

$fullRepo = "$owner/$RepositoryName"
gh repo view $fullRepo --json name *> $null
$repoExists = $LASTEXITCODE -eq 0
if (-not $repoExists) {
  gh repo create $fullRepo --$Visibility --source . --remote origin --push --description "Lightweight, customisable Discord Rich Presence for Windows"
} else {
  $remoteUrl = git remote get-url origin 2>$null
  if (-not $remoteUrl) { git remote add origin "https://github.com/$fullRepo.git" }
  git branch -M main
  git push -u origin main
}
gh repo edit $fullRepo --enable-issues=true --enable-wiki=false --delete-branch-on-merge --add-topic discord --add-topic rich-presence --add-topic winforms --add-topic windows
try { gh api -X PUT "repos/$fullRepo/vulnerability-alerts" *> $null } catch { Write-Warning "Enable vulnerability alerts manually in repository security settings." }

if ($PublishFirstRelease) {
  $tag = "v$Version"
  if (-not (git tag --list $tag)) { git tag -a $tag -m "$AppName $Version" }
  git push origin $tag
  Write-Host "Release build started from $tag." -ForegroundColor Green
}
Write-Host "Repository: https://github.com/$fullRepo" -ForegroundColor Green
Write-Host "Actions:    https://github.com/$fullRepo/actions" -ForegroundColor Cyan
Write-Host "Releases:   https://github.com/$fullRepo/releases" -ForegroundColor Cyan
Write-Host "The installer registers the app and creates its uninstaller automatically." -ForegroundColor DarkGray
