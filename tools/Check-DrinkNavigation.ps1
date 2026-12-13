param([string]$BaseUrl='http://localhost:5109')
$ErrorActionPreference='Stop'
$passed=0
function Assert([bool]$Condition,[string]$Label){if(!$Condition){throw "FAIL $Label"};$script:passed++;Write-Output "PASS $Label"}
function GetPage([string]$Path){Invoke-WebRequest -UseBasicParsing -WebSession $script:session -Uri "$BaseUrl$Path"}
$login=Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/Account/Login" -SessionVariable session
$token=[Net.WebUtility]::HtmlDecode([regex]::Match($login.Content,'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value)
$dashboard=Invoke-WebRequest -UseBasicParsing -WebSession $session -Uri "$BaseUrl/Account/Login" -Method Post -Body @{username='admin';password='12345';__RequestVerificationToken=$token}
Assert ($dashboard.BaseResponse.ResponseUri.AbsolutePath -eq '/') 'Đăng nhập và dashboard'
foreach($mode in @('source=sql','source=xml&engine=dom','source=xml&engine=linq')){
    $menu=GetPage "/Catalog?entity=Mon&$mode"
    $links=@([regex]::Matches($menu.Content,'href="([^"]*/Catalog/Detail/[^"?]+(?:\?[^"]*)?)"')|ForEach-Object {[Net.WebUtility]::HtmlDecode($_.Groups[1].Value)}|Sort-Object -Unique)
    Assert ($links.Count -eq 15) "Đủ 15 liên kết chi tiết / $mode"
    foreach($link in $links){$detail=GetPage $link; Assert ($detail.StatusCode -eq 200 -and $detail.Content.Contains('drink-detail-photo') -and $detail.Content.Contains('drink-full-description')) "Trang chi tiết $link"}
    foreach($category in @('L001','L002','L003','L004','L005','L006')){
        $filtered=GetPage "/Catalog?entity=Mon&$mode&category=$category"
        Assert ([regex]::Matches($filtered.Content,'class="menu-card ').Count -gt 0) "Bộ lọc nhóm $category / $mode"
    }
    $ascending=GetPage "/Catalog?entity=Mon&$mode&sort=price-up"
    $values=@([regex]::Matches($ascending.Content,'class="menu-price"><strong>([^<]+)</strong>')|ForEach-Object {[long]($_.Groups[1].Value -replace '[^0-9]','')})
    Assert ($values.Count -eq 15 -and ($values -join ',') -eq (($values|Sort-Object) -join ',')) "Sắp xếp giá tăng / $mode"
    $descending=GetPage "/Catalog?entity=Mon&$mode&sort=price-down"
    $values=@([regex]::Matches($descending.Content,'class="menu-price"><strong>([^<]+)</strong>')|ForEach-Object {[long]($_.Groups[1].Value -replace '[^0-9]','')})
    Assert ($values.Count -eq 15 -and ($values -join ',') -eq (($values|Sort-Object -Descending) -join ',')) "Sắp xếp giá giảm / $mode"
}
try{GetPage '/Catalog/Detail/DOESNOTEXIST' | Out-Null;throw 'Món không tồn tại được chấp nhận'}catch{Assert ($_.Exception.Response.StatusCode.value__ -eq 404) 'Món không tồn tại trả HTTP 404'}
$groups=GetPage '/Catalog?entity=LoaiMon'
Assert ([regex]::Matches($groups.Content,'href="[^"<>]*category=L00[1-6][^"<>]*"').Count -eq 6) 'Tên cả 6 nhóm dẫn đến danh sách món'
Assert ([regex]::Matches($dashboard.Content,'href="/Catalog/Detail/M[0-9]+"').Count -ge 4) 'Các món trên dashboard dẫn đến chi tiết'
Write-Output "DRINK NAVIGATION RESULT: $passed passed, 0 failed"
