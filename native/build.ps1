param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$revision = '8fc22dd0255aebf05d1aa777dd2920ebdcdd472a'
$src = Join-Path $Destination 'upstream'
git clone --filter=blob:none --no-checkout https://github.com/walidboulanouar/freefall.git $src
if ($LASTEXITCODE) { throw 'Cannot fetch Freefall sources' }
git -C $src checkout --detach $revision
if ($LASTEXITCODE) { throw 'Missing pinned Freefall revision' }
Copy-Item "$PSScriptRoot\freefall-session.rs" "$src\clients\windows\src\bin\"
cargo build --locked --release --manifest-path "$src\clients\Cargo.toml" --target-dir "$Destination\target" -p freefall-windows --bin freefall-session
if ($LASTEXITCODE) { throw 'Freefall Windows native build failed' }
