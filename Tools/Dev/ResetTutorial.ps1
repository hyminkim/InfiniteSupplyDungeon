# Clears the first-run tutorial flag (PlayerPrefs "isd.tutorial.done") of the Windows build,
# so the next new game plays the tutorial again. Saves and other settings are untouched.
# Unity stores PlayerPrefs at HKCU\Software\<companyName>\<productName> and appends a hash
# to each value name (isd.tutorial.done_h1234...), so match by prefix.
# If companyName/productName in Player Settings change, update $key.
# File is UTF-8 with BOM on purpose: Windows PowerShell 5.1 misreads Korean without it.

$key = 'HKCU:\Software\DefaultCompany\InfiniteSupplyDungeon'

if (-not (Test-Path $key)) {
    Write-Host '게임을 아직 한 번도 실행하지 않았습니다. 그대로 실행하면 튜토리얼이 나옵니다.'
    exit 0
}

$names = @((Get-Item $key).Property | Where-Object { $_ -like 'isd.tutorial.done*' })
if ($names.Count -eq 0) {
    Write-Host '이미 초기화된 상태입니다. 새 게임을 시작하면 튜토리얼이 나옵니다.'
} else {
    $names | ForEach-Object { Remove-ItemProperty -Path $key -Name $_ }
    Write-Host '튜토리얼을 초기화했습니다. 게임을 켜고 새 게임을 시작하세요.'
}
Write-Host ''
Write-Host '(게임이 켜져 있었다면 끄고 다시 실행하세요. 켜진 게임은 종료할 때 플래그를 다시 저장합니다.)'
