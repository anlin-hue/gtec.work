param([Parameter(Mandatory)][string]$OutputFile)
$ErrorActionPreference='Stop'
if(Test-Path -LiteralPath $OutputFile){throw 'EVIDENCE_ALREADY_EXISTS'}
$c=[System.Data.SqlClient.SqlConnection]::new('Data Source=tcp:WMULTRA16,1433;Initial Catalog=TestProcurixDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False;Connect Timeout=6;Application Name=BC2025 approval READ ONLY')
try{
 $c.Open();$cmd=$c.CreateCommand();$cmd.CommandText="SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')),DB_NAME(),SUSER_SNAME()";$reader=$cmd.ExecuteReader();[void]$reader.Read()
 $server=$reader.GetString(0);$database=$reader.GetString(1);$actor=$reader.GetString(2);$reader.Close()
 $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($actor))).ToLowerInvariant()
 if($env:COMPUTERNAME -ne 'WMULTRA16' -or $server -ne 'WMULTRA16' -or $database -ne 'TestProcurixDb' -or $hash -ne 'c0fa4d678e5f7342f4badf573e04205b7860ca2cad12cd09205ba7c710bda0c9'){throw 'READ_TARGET_IDENTITY_FAILED'}
 $counts=[ordered]@{}
 foreach($object in @('org.Vendor','prd.ProductAttribute','prd.CategoryAttribute','prd.Product','prd.ProductInternalProfile','prd.ProductCommerceProfile','prd.ProductSku','prd.ProductAttributeValue','prd.ProductSpec_PlasticPipe','prd.ProductSkuVendor','log.AuditLog')){
  $cmd.CommandText="SELECT COUNT_BIG(*) FROM $object";$counts[$object]=[long]$cmd.ExecuteScalar()
 }
 [ordered]@{CapturedUtc=[datetime]::UtcNow.ToString('o');Server=$server;Database=$database;ActorSHA256=$hash;ActorName=$actor;Before=$counts;BusinessWrites=0}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $OutputFile -Encoding utf8
}finally{$c.Dispose()}
