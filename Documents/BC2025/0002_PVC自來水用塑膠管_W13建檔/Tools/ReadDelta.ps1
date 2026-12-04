param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference='Stop'
if(Test-Path -LiteralPath $OutputDirectory){throw 'EXECUTION_ALREADY_EXISTS'}
[void](New-Item -ItemType Directory -Path $OutputDirectory)
$service=Get-CimInstance Win32_Service -Filter "Name='MSSQLSERVER'"
$owners=@(Get-NetTCPConnection -LocalPort 1433 -State Listen|Select-Object -ExpandProperty OwningProcess -Unique)
if($env:COMPUTERNAME -ne 'WMULTRA16' -or $service.State -ne 'Running' -or $owners.Count -ne 1 -or $owners[0] -ne $service.ProcessId){throw 'LOOPBACK_IDENTITY_FAILED'}
$c=[System.Data.SqlClient.SqlConnection]::new('Data Source=tcp:127.0.0.1,1433;Initial Catalog=TestProcurixDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False;Connect Timeout=6;Application Name=BC2025 0002 E002 READ ONLY')
try{
 $c.Open()
 $cmd=$c.CreateCommand()
 $cmd.CommandText=@'
SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')) ServerName,DB_NAME() DatabaseName,SUSER_SNAME() LoginName;
SELECT * FROM org.Vendor WHERE TaxIdNumber=N'22198499' OR VendorName LIKE N'%百晨%' OR ShortName=N'百晨' OR Website LIKE N'%nakosin%';
SELECT a.*,u.UnitCode FROM prd.ProductAttribute a LEFT JOIN cmn.Unit u ON u.Id=a.UnitId
WHERE a.AttributeCode IN(N'NOMINAL_DIAMETER_IN',N'APPROX_INNER_DIAMETER_MM',N'APPROX_WALL_THICKNESS_MM',N'ENGINEERING_STANDARD',N'LENGTH_M')
 OR a.AttributeName IN(N'公稱管徑',N'近似內徑',N'近似壁厚',N'工程標準');
SELECT ca.*,a.AttributeCode FROM prd.CategoryAttribute ca JOIN prd.ProductCategory c ON c.Id=ca.ProductCategoryId JOIN prd.ProductAttribute a ON a.Id=ca.ProductAttributeId WHERE c.CategoryCode=N'PIPE';
SELECT * FROM prd.Product WHERE ProductName LIKE N'%PVC%自來水%' OR ProductName LIKE N'%自來水%塑膠管%';
SELECT * FROM prd.ProductSku WHERE ProductId IN(SELECT Id FROM prd.Product WHERE ProductName LIKE N'%PVC%自來水%' OR ProductName LIKE N'%自來水%塑膠管%');
'@
 $ds=[System.Data.DataSet]::new();$a=[System.Data.SqlClient.SqlDataAdapter]::new($cmd);[void]$a.Fill($ds)
 $id=$ds.Tables[0].Rows[0]
 if($id.ServerName -ne 'WMULTRA16' -or $id.DatabaseName -ne 'TestProcurixDb' -or $id.LoginName -ne [Security.Principal.WindowsIdentity]::GetCurrent().Name){throw 'SQL_IDENTITY_FAILED'}
 $names=@('Identity','Vendors','Attributes','CategoryAttributes','Products','Skus')
 for($i=0;$i -lt $names.Count;$i++){
  $rows=@(foreach($row in $ds.Tables[$i].Rows){$o=[ordered]@{};foreach($col in $ds.Tables[$i].Columns){$v=$row[$col];$o[$col.ColumnName]=if($v -is [DBNull]){$null}else{$v}};if($i -eq 0){$o.LoginSHA256=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($o.LoginName))).ToLowerInvariant();$o.Remove('LoginName')};$o})
  [ordered]@{CapturedUtc=[datetime]::UtcNow.ToString('o');BusinessWrites=0;RowCount=$rows.Count;Rows=$rows}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath "$OutputDirectory/$($names[$i]).json" -Encoding utf8
 }
}finally{$c.Dispose()}
