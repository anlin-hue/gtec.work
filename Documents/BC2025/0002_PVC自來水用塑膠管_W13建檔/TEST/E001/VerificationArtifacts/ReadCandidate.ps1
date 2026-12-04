$ErrorActionPreference='Stop'
$r=Split-Path $PSCommandPath
$actual=Get-CimInstance Win32_Service -Filter "Name='MSSQLSERVER'"
$owners=@(Get-NetTCPConnection -LocalPort 1433 -State Listen | Select-Object -ExpandProperty OwningProcess -Unique)
if($actual.State -ne 'Running' -or $owners.Count -ne 1 -or $owners[0] -ne $actual.ProcessId -or $env:COMPUTERNAME -ne 'WMULTRA16'){throw 'LOOPBACK_IDENTITY_FAILED'}
$settings=[System.Data.SqlClient.SqlConnectionStringBuilder]::new()
$settings['Data Source']='tcp:127.0.0.1,1433'
$settings['Initial Catalog']='TestProcurixDb'
$settings['Integrated Security']=$true
$settings['Encrypt']=$true
$settings['TrustServerCertificate']=$true
$settings['Connect Timeout']=6
$settings['Pooling']=$false
$settings['Application Name']='BC2025 candidate READ'
$conn=[System.Data.SqlClient.SqlConnection]::new($settings.ToString())
function FillSet([string]$sql){
 $cmd=$conn.CreateCommand()
 $cmd.CommandText=$sql
 $cmd.CommandTimeout=20
 $adapter=[System.Data.SqlClient.SqlDataAdapter]::new($cmd)
 $set=[System.Data.DataSet]::new()
 try{[void]$adapter.Fill($set);return ,$set}finally{$adapter.Dispose();$cmd.Dispose()}
}
try{
 $conn.Open()
 $id=FillSet @'
SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')) AS ServerIdentity,
 CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')) AS MachineIdentity,DB_NAME() AS DatabaseName,
 SUSER_SNAME() AS EffectiveLogin,encrypt_option AS Encryption,auth_scheme AS Authentication,
 net_transport AS Transport,local_tcp_port AS ServerPort,client_net_address AS ClientAddress,
 HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','VIEW DEFINITION') AS CanViewDefinition
FROM sys.dm_exec_connections WHERE session_id=@@SPID;
'@
 $row=$id.Tables[0].Rows[0]
 if($row.ServerIdentity -ne 'WMULTRA16' -or $row.MachineIdentity -ne $env:COMPUTERNAME -or $row.DatabaseName -ne 'TestProcurixDb' -or $row.Encryption -ne 'TRUE' -or $row.Transport -ne 'TCP' -or $row.ServerPort -ne 1433 -or $row.ClientAddress -notin @('127.0.0.1','::1')){throw 'SQL_IDENTITY_FAILED'}
 if($row.EffectiveLogin -ne [Security.Principal.WindowsIdentity]::GetCurrent().Name){throw 'WINDOWS_IDENTITY_FAILED'}
 $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($row.EffectiveLogin))).ToLowerInvariant()
 $identity=[ordered]@{TargetEnvironment='TEST';EnvironmentEvidence='Pinned E002 server/machine + local MSSQLSERVER listener ownership + explicit DB target';Server=$row.ServerIdentity;Machine=$row.MachineIdentity;Database=$row.DatabaseName;Port=$row.ServerPort;LoginMatchesWindows=$true;LoginSHA256=$hash;Encryption=$row.Encryption;Authentication=$row.Authentication;Transport=$row.Transport;TrustServerCertificate=$true;ExceptionScope='This approved loopback TEST connection only';CanViewDefinition=$row.CanViewDefinition;CapturedUtc=[datetime]::UtcNow.ToString('o')}
 $identity|ConvertTo-Json|Set-Content "$r/DatabaseIdentity.json" -Encoding utf8
 $permissions=FillSet @'
SELECT s.name+N'.'+t.name AS ObjectName,
 HAS_PERMS_BY_NAME(s.name+N'.'+t.name,'OBJECT','SELECT') AS CanSelect,
 HAS_PERMS_BY_NAME(s.name+N'.'+t.name,'OBJECT','INSERT') AS CanInsert,
 HAS_PERMS_BY_NAME(s.name+N'.'+t.name,'OBJECT','UPDATE') AS CanUpdate,
 HAS_PERMS_BY_NAME(s.name+N'.'+t.name,'OBJECT','VIEW DEFINITION') AS CanViewDefinition
FROM sys.tables AS t JOIN sys.schemas AS s ON s.schema_id=t.schema_id
WHERE (s.name=N'prd' AND t.name IN(N'Product',N'ProductSku',N'ProductAttributeValue',N'ProductInternalProfile',N'ProductCommerceProfile',N'ProductSkuVendor',N'ProductSpec_PlasticPipe',N'ProductAttribute',N'CategoryAttribute'))
 OR (s.name=N'org' AND t.name=N'Vendor') OR (s.name=N'log' AND t.name=N'AuditLog');
'@
 if(@($permissions.Tables[0].Rows|Where-Object {$_.CanSelect -ne 1 -or $_.CanViewDefinition -ne 1}).Count -gt 0){throw 'READ_METADATA_PERMISSION_FAILED'}
 $sql=Get-Content "$r/CandidatePrecheck.sql" -Raw
 if($sql -match '(?im)^\s*(INSERT|UPDATE|DELETE|MERGE|CREATE|ALTER|DROP|EXEC|USE|TRUNCATE|GO)\b'){throw 'NON_READ_SQL_BLOCKED'}
 $set=FillSet $sql
 $names=@('Products','ProductAliases','Skus','Vendors','Category','Units','Brand','AttributeDefinitions','CategoryAttributes','AttributeValues','TypedFitting','SkuVendors','InternalProfiles','CommerceProfiles','SchemaColumns','SchemaIndexes','SchemaForeignKeys','SchemaChecks','EnvironmentMarker')
 if($set.Tables.Count -ne $names.Count){throw 'RESULTSET_COUNT_FAILED'}
 $dir=New-Item -ItemType Directory -Path "$r/PrecheckResults" -Force
 $summary=@()
 function WriteTable($table,$name){
  $columns=@($table.Columns|ForEach-Object {$_.ColumnName})
  $records=@(foreach($row in $table.Rows){$record=[ordered]@{};foreach($col in $columns){$value=$row[$col];$record[$col]=if($value -is [DBNull]){$null}else{$value}};[pscustomobject]$record})
  [ordered]@{Columns=$columns;RowCount=$records.Count;Rows=$records}|ConvertTo-Json -Depth 8|Set-Content "$dir/$name.json" -Encoding utf8
  $script:summary+=@{name=$name;rowCount=$records.Count}
 }
 WriteTable $permissions.Tables[0] 'Permissions'
 for($i=0;$i -lt $names.Count;$i++){WriteTable $set.Tables[$i] $names[$i]}
 [ordered]@{CompletedUtc=[datetime]::UtcNow.ToString('o');QueryMode='READ ONLY';BusinessWrites=0;Results=$summary}|ConvertTo-Json -Depth 4|Set-Content "$r/PrecheckExecution.json" -Encoding utf8
 $summary|ConvertTo-Json
}finally{$conn.Dispose()}

