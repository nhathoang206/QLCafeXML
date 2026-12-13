param([string]$TestUrl='http://127.0.0.1:5088')
$ErrorActionPreference='Stop'
$passed=0
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../artifacts/verification'))
$data=Join-Path $root 'XMLData/QLCAFE.xml'
$schema=Join-Path $root 'Schemas/QLCAFE.xsd'
$stylesheet=Join-Path $root 'XSLT/ThucDon.xslt'
function Assert([bool]$Condition,[string]$Label){if(!$Condition){throw "FAIL $Label"};$script:passed++;Write-Host "PASS $Label"}
function Page([string]$Path,[int]$Status=200){
    try{$response=Invoke-WebRequest -UseBasicParsing -Uri "$TestUrl$Path" -WebSession $script:session;$actual=$response.StatusCode;$body=$response.Content}
    catch{if(!$_.Exception.Response){throw};$actual=[int]$_.Exception.Response.StatusCode;$reader=[IO.StreamReader]::new($_.Exception.Response.GetResponseStream());try{$body=$reader.ReadToEnd()}finally{$reader.Dispose()}}
    Assert ($actual -eq $Status) "HTTP $Status $Path"
    $body=[Net.WebUtility]::HtmlDecode($body)
    Assert (!$body.Contains('System.Data.SqlClient.') -and !$body.Contains('at QLCafeXML.') -and !$body.Contains('DeveloperExceptionPage')) "Không lộ stack trace $Path"
    return $body
}
function Hidden([string]$Html,[string]$Name){$match=[regex]::Match($Html,'name="'+[regex]::Escape($Name)+'"[^>]*value="([^"]*)"');if(!$match.Success){throw "Thiếu $Name"};[Net.WebUtility]::HtmlDecode($match.Groups[1].Value)}
function Post([string]$Path,[hashtable]$Body,[string]$Html){$Body['__RequestVerificationToken']=Hidden $Html '__RequestVerificationToken';$response=Invoke-WebRequest -UseBasicParsing -Uri "$TestUrl$Path" -WebSession $script:session -Method Post -Body $Body;Assert ($response.StatusCode -eq 200) "POST $Path";[Net.WebUtility]::HtmlDecode($response.Content)}
$null=Invoke-WebRequest -UseBasicParsing -Uri "$TestUrl/Xml" -SessionVariable session
$original=[IO.File]::ReadAllText($data,[Text.Encoding]::UTF8)
$center=Page '/Xml'
Assert ($center.Contains('Thống kê số món theo loại từ XML')) 'Thống kê LINQ có giao diện'
$null=Page '/Home/Index' 500
$list=Page '/Catalog?entity=Mon&source=xml&engine=linq&maxPrice=29999'
Assert ([regex]::Matches($list,'class="menu-card ').Count -eq 4) 'XML LINQ vẫn chạy khi SQL mất kết nối'
foreach($xpath in @('//Mon','//Mon[DonGia < 30000]',"//Mon[MaLoai='L001']")){$result=Post '/Xml/XPath' @{expression=$xpath} $center;Assert ($result.Contains('xpath-result')) "XPath thật $xpath"}
$bad=Post '/Xml/XPath' @{expression='//Mon['} $center
Assert ($bad.Contains('Biểu thức XPath không hợp lệ')) 'XPath sai thông báo tiếng Việt'
$valid=Post '/Xml/Validate' @{content=$original;version=(Hidden $center 'version')} $center
Assert ($valid.Contains('✓ XML hợp lệ theo XSD')) 'Validation hợp lệ thật'
$bad=Post '/Xml/Validate' @{content='<NewDataSet><Mon/></NewDataSet>';version=(Hidden $center 'version')} $center
Assert ($bad.Contains('Lỗi XSD') -and !$bad.Contains('✓ XML hợp lệ theo XSD')) 'XSD sai có lỗi cụ thể, không báo hợp lệ giả'
foreach($type in @('menu','employees','invoices')){$null=Page "/Xml/Html?type=$type"}
$null=Page '/Catalog?entity=Mon&source=xml&engine=linq&minPrice=40000&maxPrice=20000' 400
$null=Page '/Xml/Report?from=2026-10-03&to=2026-10-01' 400
$null=Page '/Xml/Report?from=abc' 400
try{[IO.File]::Move($data,$data+'.off');$missing=Page '/Xml';Assert ($missing.Contains('Chưa có XML')) 'XML chưa tồn tại có hướng dẫn';$null=Page '/Xml/Report' 400}finally{if([IO.File]::Exists($data+'.off')){[IO.File]::Move($data+'.off',$data)}}
try{[IO.File]::WriteAllText($data,'<NewDataSet>',[Text.UTF8Encoding]::new($false));$invalid=Page '/Xml';Assert ($invalid.Contains('XML sai cú pháp')) 'XML sai cú pháp không crash Trung tâm';$null=Page '/Xml/Report' 400}finally{[IO.File]::WriteAllText($data,$original,[Text.UTF8Encoding]::new($false))}
try{[IO.File]::WriteAllText($data,'<Cafe/>',[Text.UTF8Encoding]::new($false));$invalid=Page '/Xml';Assert ($invalid.Contains('Lỗi XSD')) 'XML sai cấu trúc có lỗi XSD';$null=Page '/Catalog?entity=Mon&source=xml' 400}finally{[IO.File]::WriteAllText($data,$original,[Text.UTF8Encoding]::new($false))}
try{[IO.File]::Move($schema,$schema+'.off');$invalid=Page '/Xml';Assert ($invalid.Contains('Không thể đọc lược đồ XSD')) 'XSD bị thiếu không crash Trung tâm'}finally{if([IO.File]::Exists($schema+'.off')){[IO.File]::Move($schema+'.off',$schema)}}
$xslt=[IO.File]::ReadAllText($stylesheet)
try{[IO.File]::WriteAllText($stylesheet,'<invalid/>');$invalid=Page '/Xml/Html?type=menu' 500;Assert ($invalid.Contains('Không thể chuyển đổi XSLT')) 'XSLT sai có thông báo tiếng Việt'}finally{[IO.File]::WriteAllText($stylesheet,$xslt,[Text.UTF8Encoding]::new($false))}
Assert ([IO.File]::ReadAllText($data) -eq $original) 'Khôi phục XML fixture sau kiểm tra lỗi'
Write-Output "XML ERROR RESULT: $passed passed, 0 failed"
