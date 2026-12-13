# Chỉ đọc INSERT trong SQL gốc; không kết nối hoặc thay đổi database.
$ErrorActionPreference='Stop'
$project=Join-Path $PSScriptRoot '../QLCafeXML'
$sql=Get-Content -Encoding utf8 -Raw -LiteralPath (Join-Path $project 'tài liệu Công Nghệ XML/Quanlyquancafe.sql')
$sql=[regex]::Replace($sql,'(?m)--[^\r\n]*','')
$doc=New-Object System.Xml.XmlDocument
$doc.AppendChild($doc.CreateXmlDeclaration('1.0','utf-8',$null)) | Out-Null
$root=$doc.CreateElement('NewDataSet');$doc.AppendChild($root) | Out-Null
foreach($table in @('LoaiMon','NhanVien','Ban','Mon','HoaDon','ChiTietHoaDon')) {
    $statement=[regex]::Match($sql,"(?is)INSERT\s+INTO\s+$table\s*\((.*?)\)\s*VALUES\s*(.*?);",'IgnoreCase')
    if(!$statement.Success){throw "Không tìm thấy INSERT $table"}
    $columns=$statement.Groups[1].Value.Split(',') | ForEach-Object {$_.Trim()}
    foreach($tuple in [regex]::Matches($statement.Groups[2].Value,"\(([^()]*)\)")) {
        $tokens=[regex]::Matches($tuple.Groups[1].Value,"N?'(?:[^']|'')*'|NULL|-?\d+(?:\.\d+)?")
        if($tokens.Count -ne $columns.Count){throw "Sai số cột $table"}
        $row=$doc.CreateElement($table)
        for($i=0;$i -lt $columns.Count;$i++) {
            $raw=$tokens[$i].Value
            if($raw -eq 'NULL'){continue}
            if($raw.StartsWith("N'")){$raw=$raw.Substring(1)}
            if($raw.StartsWith("'")){$raw=$raw.Substring(1,$raw.Length-2).Replace("''", "'")}
            if($columns[$i] -in @('NgaySinh','NgayLap')){$raw=([datetime]::Parse($raw,[cultureinfo]::InvariantCulture)).ToString('yyyy-MM-ddTHH:mm:ss',[cultureinfo]::InvariantCulture)}
            $node=$doc.CreateElement($columns[$i]);$node.InnerText=$raw;$row.AppendChild($node) | Out-Null
        }
        $root.AppendChild($row) | Out-Null
    }
}
$path=Join-Path $project 'XMLData/QLCAFE.xml'
if(Test-Path -LiteralPath $path){throw 'XML đã tồn tại; không ghi đè thay đổi.'}
$settings=New-Object Xml.XmlWriterSettings;$settings.Indent=$true;$settings.Encoding=New-Object Text.UTF8Encoding($false)
$writer=[Xml.XmlWriter]::Create($path,$settings);try{$doc.Save($writer)}finally{$writer.Dispose()}
Write-Output "Đã tạo XML từ INSERT SQL gốc: $path"
