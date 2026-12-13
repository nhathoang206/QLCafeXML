param([string]$AppUrl='http://127.0.0.1:5080',[string]$TestUrl='http://127.0.0.1:5088')
$ErrorActionPreference='Stop'
$passed=0
function Assert([bool]$Condition,[string]$Name){if(!$Condition){throw "FAIL $Name"};$script:passed++;Write-Output "PASS $Name"}
function Get-Page([string]$Path){Invoke-WebRequest -UseBasicParsing -WebSession $script:session -Uri "$TestUrl$Path"}
function Token([string]$Html){$m=[regex]::Match($Html,'name="__RequestVerificationToken" type="hidden" value="([^"]+)"');if(!$m.Success){throw 'Không tìm thấy anti-forgery token'};[Net.WebUtility]::HtmlDecode($m.Groups[1].Value)}
function Version([string]$Html){$m=[regex]::Match($Html,'name="version" value="([^"]*)"');[Net.WebUtility]::HtmlDecode($m.Groups[1].Value)}
function Post([string]$Path,[hashtable]$Body,[string]$Html){$Body['__RequestVerificationToken']=Token $Html;Invoke-WebRequest -UseBasicParsing -WebSession $script:session -Uri "$TestUrl$Path" -Method Post -Body $Body}
$session=New-Object Microsoft.PowerShell.Commands.WebRequestSession
$login=Invoke-WebRequest -UseBasicParsing -Uri "$AppUrl/Account/Login" -SessionVariable realSession
Assert ($login.StatusCode -eq 200 -and $login.Content.Contains('name="password"')) 'Trang đăng nhập thật + form'
$root=Invoke-WebRequest -UseBasicParsing -Uri "$AppUrl/" -WebSession $realSession
Assert ($root.BaseResponse.ResponseUri.AbsolutePath -eq '/Account/Login') 'Dashboard bắt buộc đăng nhập'
try{Invoke-WebRequest -UseBasicParsing -Uri "$AppUrl/Account/Login" -WebSession $realSession -Method Post -Body @{username='admin';password='12345'} | Out-Null;throw 'CSRF bị bỏ qua'}catch{Assert ($_.Exception.Response.StatusCode.value__ -eq 400) 'POST đăng nhập thiếu CSRF bị từ chối'}
foreach($path in @('/Xml','/Xml/Report','/Home/Guide','/Xml/Html?type=menu','/Xml/Html?type=invoices&data=HD001','/Xml/Html?type=employees','/Xml/Schema','/Xml/Download')){$page=Get-Page $path;Assert ($page.StatusCode -eq 200) "GET $path"}
foreach($entity in @('Mon','LoaiMon','NhanVien','Ban')){foreach($engine in @('dom','linq')){$page=Get-Page "/Catalog?entity=$entity&source=xml&engine=$engine";Assert ($page.StatusCode -eq 200 -and $page.Content.Contains('name="source" value="xml"')) "Danh mục $entity / $engine"}}
$edit=Get-Page '/Catalog/Edit?entity=Mon&source=xml&engine=dom'
$body=@{entity='Mon';source='xml';engine='dom';version=(Version $edit.Content);MaMon='THTTP';TenMon='HTTP Coffee';MaLoai='L001';DonGia='31000';TrangThai='Đang bán';MoTa='Kiểm tra form HTTP';HinhAnh=''}
$saved=Post '/Catalog/Save' $body $edit.Content
Assert ($saved.Content.Contains('THTTP')) 'Form thêm món XML qua controller'
$edit=Get-Page '/Catalog/Edit?entity=Mon&source=xml&engine=linq&id=THTTP'
$body=@{entity='Mon';source='xml';engine='linq';originalId='THTTP';version=(Version $edit.Content);MaMon='THTTP';TenMon='HTTP Updated';MaLoai='L001';DonGia='33000';TrangThai='Đang bán';MoTa='Đã sửa';HinhAnh=''}
$updated=Post '/Catalog/Save' $body $edit.Content
Assert ($updated.Content.Contains('HTTP Updated')) 'Form sửa bằng XDocument qua controller'
$filter=Get-Page '/Catalog?entity=Mon&source=xml&engine=linq&q=HTTP%20Updated&category=L001'
Assert ($filter.Content.Contains('THTTP') -and !$filter.Content.Contains('<span class="code-label">M001</span>')) 'Tìm kiếm và lọc form XML'
$edit=Get-Page '/Catalog/Edit?entity=Mon&source=xml&engine=dom&id=THTTP'
$body=@{entity='Mon';source='xml';engine='dom';originalId='THTTP';version=(Version $edit.Content);MaMon='THTTP';TenMon='Invalid';MaLoai='L001';DonGia='-10';TrangThai='Đang bán'}
$invalid=Post '/Catalog/Save' $body $edit.Content
Assert ($invalid.Content.Contains('validation-summary-errors')) 'Form giá âm trả lỗi và giữ form'
$list=Get-Page '/Catalog?entity=Mon&source=xml'
$deleted=Post '/Catalog/Delete' @{entity='Mon';source='xml';engine='dom';id='THTTP';version=(Version $list.Content)} $list.Content
Assert (!$deleted.Content.Contains('<span class="code-label">THTTP</span>')) 'Form xóa món XML qua controller'
$workspace=Get-Page '/Xml'
$xpath=Post '/Xml/XPath' @{expression='count(/NewDataSet/Mon)'} $workspace.Content
Assert ($xpath.Content.Contains('<pre class="xpath-result">15</pre>')) 'XPath scalar qua controller'
$workspace=Get-Page '/Xml'
$bad=Post '/Xml/Validate' @{content='<NewDataSet><Mon/></NewDataSet>';version=(Version $workspace.Content)} $workspace.Content
Assert ($bad.Content.Contains('alert-warning')) 'XSD sai trả lỗi qua controller'
$html=Get-Page '/Xml/Html?type=invoices&data=HD001'
Assert ($html.Content.Contains('HD001') -and !$html.Content.Contains('HD002')) 'HTML XSLT lọc hóa đơn'
Assert ($html.Headers['Content-Security-Policy'].Contains("default-src 'none'")) 'Báo cáo HTML có Content Security Policy'
foreach($path in @('/VerificationPages/Dashboard','/VerificationPages/InvoiceList','/VerificationPages/InvoiceDetail','/VerificationPages/InvoiceDetail?open=true')){
    $page=Get-Page $path
    Assert ($page.StatusCode -eq 200 -and !$page.Content.Contains('System.Data.DataRow')) "Render view với fixture: $path"
}
Write-Output "HTTP RESULT: $passed passed, 0 failed"
