using System.Data;
using System.Globalization;
using System.Security.Principal;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.SqlServer.TransactSql.ScriptDom;
using IsolationLevel = System.Data.IsolationLevel;

namespace BcPrep;

// Restricted W13 adapter. The original PREP target/object policy remains unchanged.
internal static class Business0002
{
    private static readonly string[] Objects = ["org.Vendor", "prd.ProductAttribute", "prd.CategoryAttribute",
        "prd.Product", "prd.ProductInternalProfile", "prd.ProductCommerceProfile", "prd.ProductSku",
        "prd.ProductAttributeValue", "prd.ProductSpec_PlasticPipe", "prd.ProductSkuVendor", "log.AuditLog",
        "cmn.Unit", "cmn.Currency", "prd.ProductCategory", "prd.ProductType", "prd.Brand"];
    private static readonly string[] Writable = Objects[..11];
    private sealed record Check(string Id, string Status, string Evidence);
    private sealed record Attempt(string Outcome, int[] Sessions, int[] Transactions, Dictionary<string,long> Before,
        Dictionary<string,long> After, string? Error, bool Readback);
    private const string SkuName = "PVC 自來水用塑膠管 / 3/8吋 / 厚2.5 mm / 長4m / CNS4053-1";
    internal sealed record SqlFile(string FileName,string Sha256);
    internal sealed record BusinessScope(string Batch,string Environment,string Server,string Database,string ActorSHA256,
        string ActorName,string SkuName,string[] Objects,SqlFile[] SqlFiles,Dictionary<string,long> Before,Dictionary<string,long> Inserts);
    internal sealed record BusinessApproval(string Status,string ScopeSHA256,string ExecutionIdentitySHA256);

    internal static async Task<int> ExecuteApproved(string scopeFile,string approvalFile,string auditFile)
    {
        // No connection is opened until an external, independently trusted approval digest passes.
        Gate.Require(!File.Exists(auditFile),"AUDIT_EXISTS");
        var approvalBytes=File.ReadAllBytes(approvalFile);
        var trusted=System.Environment.GetEnvironmentVariable("BC2025_0002_TRUSTED_APPROVAL_SHA256");
        Gate.Require(trusted!=null&&trusted==Gate.Hash(approvalBytes),"WRITE_NOT_AUTHORIZED");
        var a=JsonSerializer.Deserialize<BusinessApproval>(approvalBytes,Gate.Json)??throw new GateException("APPROVAL_INVALID");
        var scopeBytes=File.ReadAllBytes(scopeFile);
        Gate.Require(a.Status=="AUTHORIZED_TEST_WRITE"&&a.ScopeSHA256==Gate.Hash(scopeBytes),"APPROVAL_SCOPE_MISMATCH");
        var scope=JsonSerializer.Deserialize<BusinessScope>(scopeBytes,Gate.Json)??throw new GateException("SCOPE_INVALID");
        ValidateScope(scope,a);
        var parent=Path.GetDirectoryName(Path.GetFullPath(scopeFile))!;
        var sql=new List<string>();
        foreach(var f in scope.SqlFiles){
            Gate.Require(f.FileName==Path.GetFileName(f.FileName),"SQL_PATH_DENIED");
            var bytes=File.ReadAllBytes(Path.Combine(parent,"SQL",f.FileName));
            Gate.Require(f.Sha256==Gate.Hash(bytes),"SQL_HASH_MISMATCH");
            var body=new System.Text.UTF8Encoding(false,true).GetString(bytes);ValidateBusinessSql(body);sql.Add(body);
        }
        using var c=new SqlConnection("Data Source=tcp:WMULTRA16,1433;Initial Catalog=TestProcurixDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False;ConnectRetryCount=0;Connect Timeout=6;Application Name=BC2025 approved 0002");
        await c.OpenAsync();
        var identity=await Query(c,"SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')),DB_NAME(),SUSER_SNAME(),encrypt_option FROM sys.dm_exec_connections WHERE session_id=@@SPID;");
        Gate.Require(identity.Rows.Count==1&&(string)identity.Rows[0][0]==scope.Server&&(string)identity.Rows[0][1]==scope.Database&&
            Gate.Hash(System.Text.Encoding.UTF8.GetBytes((string)identity.Rows[0][2]))==scope.ActorSHA256&&(string)identity.Rows[0][3]=="TRUE","TARGET_IDENTITY_MISMATCH");
        var targetKey=new Guid(Convert.FromHexString(Gate.Hash(System.Text.Encoding.UTF8.GetBytes(scope.Server+"/"+scope.Database+"/0002")))[..16]);
        await Save(auditFile,new{Status="STARTED",ScopeSHA256=Gate.Hash(scopeBytes),Utc=DateTimeOffset.UtcNow});
        var result=await Run(c,sql.ToArray(),targetKey,0,false,scope:scope);
        await Save(auditFile,result);
        Console.WriteLine(result.Outcome);
        return result.Outcome=="COMMITTED"?0:1;
    }
    private static void ValidateScope(BusinessScope s,BusinessApproval a)
    {
        Gate.Require(s.Batch=="0002"&&s.Environment=="TEST"&&s.Server=="WMULTRA16"&&s.Database=="TestProcurixDb"&&
            s.ActorSHA256=="c0fa4d678e5f7342f4badf573e04205b7860ca2cad12cd09205ba7c710bda0c9"&&a.ExecutionIdentitySHA256==s.ActorSHA256&&
            Gate.Hash(System.Text.Encoding.UTF8.GetBytes(s.ActorName))==s.ActorSHA256&&s.SkuName==SkuName&&
            s.Objects.SequenceEqual(Objects)&&s.SqlFiles.Length==5&&s.SqlFiles.Select(f=>f.FileName[..7]).SequenceEqual(new[]{"0002_02","0002_03","0002_04","0002_05","0002_06"})&&
            s.Before.Count==Writable.Length&&s.Inserts.Count==Writable.Length&&Writable.All(o=>s.Before.ContainsKey(o)&&s.Inserts.ContainsKey(o)&&s.Inserts[o]>=0),"BUSINESS_SCOPE_DENIED");
    }

    private static SqlConnection Local(string database) => new(new SqlConnectionStringBuilder {
        DataSource=Gate.LocalInstance, InitialCatalog=database, IntegratedSecurity=true, Encrypt=true,
        TrustServerCertificate=true, Pooling=false, ConnectRetryCount=0, ConnectTimeout=8,
        ApplicationName="BC2025 0002 isolated business AT" }.ConnectionString);

    private static async Task<DataTable> Query(SqlConnection c, string sql, SqlTransaction? tx=null,
        Guid? execution=null)
    {
        using var cmd=new SqlCommand(sql,c,tx){CommandTimeout=30};
        if(sql.Contains("@Actor",StringComparison.Ordinal))cmd.Parameters.Add("@Actor",SqlDbType.NVarChar,100).Value="BC2025 isolated AT";
        if(sql.Contains("@Execution",StringComparison.Ordinal))cmd.Parameters.Add("@Execution",SqlDbType.UniqueIdentifier).Value=execution??Guid.Empty;
        if(sql.Contains("@SkuName",StringComparison.Ordinal))cmd.Parameters.Add("@SkuName",SqlDbType.NVarChar,200).Value=SkuName;
        using var r=await cmd.ExecuteReaderAsync();
        var data=new DataTable(); data.Load(r); return data;
    }
    private static async Task Exec(SqlConnection c,string sql,SqlTransaction? tx=null,Guid? execution=null)
    {
        using var cmd=new SqlCommand(sql,c,tx){CommandTimeout=30};
        if(sql.Contains("@Actor",StringComparison.Ordinal))cmd.Parameters.Add("@Actor",SqlDbType.NVarChar,100).Value="BC2025 isolated AT";
        if(sql.Contains("@Execution",StringComparison.Ordinal))cmd.Parameters.Add("@Execution",SqlDbType.UniqueIdentifier).Value=execution??Guid.Empty;
        if(sql.Contains("@SkuName",StringComparison.Ordinal))cmd.Parameters.Add("@SkuName",SqlDbType.NVarChar,200).Value=SkuName;
        await cmd.ExecuteNonQueryAsync();
    }
    private static string Q(string s)=>"["+s.Replace("]","]]",StringComparison.Ordinal)+"]";
    private static string QN(string s)=>string.Join('.',s.Split('.').Select(Q));
    private static async Task Save(string path,object o)=>
        await File.WriteAllTextAsync(path,JsonSerializer.Serialize(o,Gate.Json));

    internal static void ValidateBusinessSql(string sql)
    {
        var parser=new TSql160Parser(true);
        var ast=parser.Parse(new StringReader(sql),out var errors);
        Gate.Require(errors.Count==0,"BUSINESS_SQL_PARSE_ERROR");
        var visitor=new PolicyVisitor(); ast.Accept(visitor);
        Gate.Require(!visitor.Invalid,"BUSINESS_OBJECT_OR_STATEMENT_DENIED");
        var visited=new HashSet<TSqlFragment>(ReferenceEqualityComparer.Instance);
        void Walk(TSqlFragment node){
            if(!visited.Add(node))return;
            if(node is TSqlStatement)Gate.Require(node.GetType().Name is "SetOnOffStatement" or "PredicateSetStatement" or "IfStatement" or "ThrowStatement" or
                "DeclareVariableStatement" or "ExecuteStatement" or "InsertStatement" or "SelectStatement" or "BeginEndBlockStatement" or "SetVariableStatement","BUSINESS_STATEMENT_DENIED_"+node.GetType().Name);
            if(node is TableReference)Gate.Require(node is NamedTableReference or QualifiedJoin or UnqualifiedJoin or JoinParenthesisTableReference,"BUSINESS_TABLE_SOURCE_DENIED");
            if(node is FunctionCall fn)Gate.Require(fn.CallTarget==null,"BUSINESS_EXTERNAL_FUNCTION_DENIED");
            foreach(var property in node.GetType().GetProperties(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance)){
                if(property.Name==nameof(TSqlFragment.ScriptTokenStream)||!property.CanRead||property.GetIndexParameters().Length!=0)continue;
                if(property.GetValue(node) is TSqlFragment child)Walk(child);
                else if(property.GetValue(node) is System.Collections.IEnumerable list and not string)
                    foreach(var item in list)if(item is TSqlFragment f)Walk(f);
            }
        }
        Walk(ast);
    }
    private sealed class PolicyVisitor : TSqlFragmentVisitor
    {
        internal bool Invalid;
        public override void Visit(NamedTableReference n)
        {
            var name=string.Join('.',n.SchemaObject.Identifiers.Select(x=>x.Value));
            if(!Objects.Contains(name,StringComparer.Ordinal)) Invalid=true;
        }
        public override void Visit(InsertStatement n)
        {
            if(n.InsertSpecification.Target is not NamedTableReference t ||
               !Writable.Contains(string.Join('.',t.SchemaObject.Identifiers.Select(x=>x.Value)),StringComparer.Ordinal)) Invalid=true;
        }
        public override void Visit(UpdateStatement n)=>Invalid=true;
        public override void Visit(DeleteStatement n)=>Invalid=true;
        public override void Visit(MergeStatement n)=>Invalid=true;
        public override void Visit(ExecuteStatement n)
        {
            // Only the frozen lock invocation may execute a stored procedure.
            var tokens=n.ScriptTokenStream.Skip(n.FirstTokenIndex).Take(n.LastTokenIndex-n.FirstTokenIndex+1);
            var text=string.Concat(tokens.Select(t=>t.Text));
            if(!Regex.IsMatch(text,@"^EXEC\s+@lock\s*=\s*sys\.sp_getapplock\b",RegexOptions.IgnoreCase)) Invalid=true;
        }
        public override void Visit(SelectStatement n){if(n.Into!=null)Invalid=true;}
        public override void Visit(BeginTransactionStatement n)=>Invalid=true;
        public override void Visit(CommitTransactionStatement n)=>Invalid=true;
        public override void Visit(RollbackTransactionStatement n)=>Invalid=true;
        public override void Visit(UseStatement n)=>Invalid=true;
        public override void Visit(CreateTableStatement n)=>Invalid=true;
        public override void Visit(AlterTableAddTableElementStatement n)=>Invalid=true;
        public override void Visit(DropTableStatement n)=>Invalid=true;
    }

    internal static async Task<int> VerifyIsolated(string executionDirectory)
    {
        var root=Path.GetFullPath(executionDirectory);
        var evidence=Path.Combine(root,"BusinessAT");
        for(var n=2;Directory.Exists(evidence);n++)evidence=Path.Combine(root,"BusinessAT-"+n.ToString("D2",CultureInfo.InvariantCulture));
        Directory.CreateDirectory(evidence);
        var tests=new List<Check>();
        void Check(string id,bool pass,string proof)=>tests.Add(new(id,pass?"PASS":"FAIL",proof));
        void Reject(string id,Action action){try{action();Check(id,false,"Unexpectedly accepted");}catch(GateException){Check(id,true,"Rejected before opening any write connection");}}
        var marker=Guid.NewGuid(); var database="BC2025Business_"+marker.ToString("N")[..16];
        var sql=Directory.GetFiles(Path.Combine(root,"SQL"),"0002_*.sql").Order(StringComparer.Ordinal).ToArray();
        Gate.Require(sql.Length==5,"FIVE_SQL_FILES_REQUIRED");
        var bodies=sql.Select(File.ReadAllText).ToArray();
        foreach(var body in bodies)ValidateBusinessSql(body);
        Check("ApprovedObjects",true,"All five actual SQL candidates parse under the dedicated business object allowlist; legacy dbo.PrepItems policy unchanged.");
        Reject("UnapprovedObject",()=>ValidateBusinessSql("INSERT dbo.PrepItems(ItemNo) VALUES(1);"));
        Reject("PriceObjectDenied",()=>ValidateBusinessSql("INSERT prd.ProductPrice(ProductId) VALUES(1);"));
        Reject("UpdateDenied",()=>ValidateBusinessSql("UPDATE prd.Product SET ProductName=N'x';"));
        Reject("TransactionControlDenied",()=>ValidateBusinessSql("COMMIT TRANSACTION;"));
        Reject("DdlDenied",()=>ValidateBusinessSql("CREATE SCHEMA unexpected;"));
        var state=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(root,"ApprovalState.json")));
        var actor=state.GetProperty("ActorName").GetString()!;
        var sample=new BusinessScope("0002","TEST","WMULTRA16","TestProcurixDb",Gate.Hash(System.Text.Encoding.UTF8.GetBytes(actor)),actor,SkuName,Objects,
            sql.Select(f=>new SqlFile(Path.GetFileName(f),Gate.Hash(File.ReadAllBytes(f)))).ToArray(),Writable.ToDictionary(o=>o,_=>0L),Writable.ToDictionary(o=>o,_=>0L));
        var sampleApproval=new BusinessApproval("AUTHORIZED_TEST_WRITE","",sample.ActorSHA256);
        ValidateScope(sample,sampleApproval);
        Check("PinnedTestScope",true,"Scope validation only, without TEST write: batch/environment/server/database/identity/objects/files/ExpectedChanges.");
        Reject("ProductionDenied",()=>ValidateScope(sample with{Environment="PRODUCTION"},sampleApproval));
        Reject("WrongTargetDenied",()=>ValidateScope(sample with{Database="ProcurixDb"},sampleApproval));
        Reject("WrongIdentityDenied",()=>ValidateScope(sample with{ActorSHA256=new string('0',64)},sampleApproval));
        var noApproval=Path.Combine(evidence,"NotAuthorized.json");
        await Save(noApproval,new BusinessApproval("PRE_APPROVAL_NO_WRITE","",sample.ActorSHA256));
        try{await ExecuteApproved(Path.Combine(root,"MissingScope.json"),noApproval,Path.Combine(evidence,"MustNotWriteAudit.json"));Check("MissingApprovalDenied",false,"Unexpected authorization");}
        catch(GateException g){Check("MissingApprovalDenied",g.Code=="WRITE_NOT_AUTHORIZED","Untrusted PRE-APPROVAL document rejected before connection open.");}
        await Save(Path.Combine(evidence,"CandidateSqlHashes.json"),sql.Select(f=>new{File=Path.GetFileName(f),Sha256=Gate.Hash(File.ReadAllBytes(f))}));
        var created=false;
        try
        {
            using(var master=Local("master")){
                await master.OpenAsync();
                var server=await Query(master,"SELECT CONVERT(int,SERVERPROPERTY('IsLocalDB')) IsLocal;");
                Gate.Require(Convert.ToInt32(server.Rows[0][0],CultureInfo.InvariantCulture)==1,"AT_NOT_LOCALDB");
                await Exec(master,$"CREATE DATABASE {Q(database)};");created=true;
            }
            using var c=Local(database); await c.OpenAsync();
            await CloneCompatibleSchema(c,evidence);
            await Exec(c,"CREATE TABLE dbo.BC2025Isolation(Marker uniqueidentifier NOT NULL PRIMARY KEY); INSERT dbo.BC2025Isolation VALUES('"+marker+"');");
            Check("Isolation",true,"Unique LocalDB database; actual TEST receives SELECT only; original business columns, defaults, indexes, checks, foreign keys cloned.");
            // Execute actual repository formatter in this tool, without modifying domain code.
            var input=new GTec.Domain.Products.SkuNameFormatter.Input("PVC 自來水用塑膠管",[
                new("公稱管徑","0.375 in",10,"NOMINAL_DIAMETER_IN","Number"),
                new("近似內徑","13 mm",20,"APPROX_INNER_DIAMETER_MM","Number"),
                new("近似壁厚","2.5 mm",30,"APPROX_WALL_THICKNESS_MM","Number"),
                new("長度","4 m",60,"LENGTH_M","Number"),new("工程標準","CNS 4053-1",50,"ENGINEERING_STANDARD","Text")],Category:"PIPE 管材",Type:"MATERIAL 工程材料",Brand:"南亞");
            var generated=GTec.Domain.Products.SkuNameFormatter.Build(input);
            var nameError=GTec.Domain.Products.SkuNameFormatter.Validate(SkuName,input);
            await Save(Path.Combine(evidence,"Naming.json"),new{Proposed=SkuName,Validation=nameError,AutoGenerated=generated,
                Strategy="Explicit approved engineering name, normalized by existing validator; auto formatter omits unrecognized new attributes."});
            Check("SkuName",nameError==null,"Naming.json; original validator with approved five attribute inputs.");
            if(nameError!=null)throw new GateException("SKU_NAME_CONTRACT_FAIL");
            foreach(var fail in new[]{2,3,6}){
                var r=await Run(c,bodies,marker,fail,false);
                await Save(Path.Combine(evidence,$"Rollback{fail}.json"),r);
                Check(fail==6?"PreCommitRollback":$"Step{fail}Rollback",r.Outcome=="ROLLED_BACK"&&r.Error=="INJECTED_STEP_FAILURE"&&r.Sessions.Length==(fail==6?5:fail)&&Same(r.Before,r.After),$"Rollback{fail}.json; intended failure point reached and all business table counts unchanged.");
            }
            var normal=await Run(c,bodies,marker,0,false);
            await Save(Path.Combine(evidence,"Normal.json"),normal);
            Check("SingleTransaction",normal.Outcome=="COMMITTED"&&normal.Sessions.Distinct().Count()==1&&normal.Transactions.All(n=>n==1),"Normal.json; same SPID and @@TRANCOUNT=1 at every precommit step.");
            Check("PostCommitSelect",normal.Readback,"Normal.json; identical 06 SQL read after commit.");
            var product=await Query(c,"SELECT ProductCode,ProductName,BaseUnitId,ProductCategoryId,ProductBrandId FROM prd.Product;");
            Check("ProductCode",product.Rows.Count==1&&Regex.IsMatch((string)product.Rows[0][0],"^PIPE-[0-9]{5}$"),"Actual isolated Product SELECT.");
            var sku=await Query(c,"SELECT SkuCode,SkuName,IsDefault,BaseUnitId FROM prd.ProductSku;");
            Check("SkuCode",sku.Rows.Count==1&&(string)sku.Rows[0][0]==GTec.Domain.Inventory.SkuCodeRules.Next((string)product.Rows[0][0],[]),"Compared with original SkuCodeRules.Next.");
            Check("Product",product.Rows.Count==1&&(string)product.Rows[0][1]=="PVC 自來水用塑膠管","Actual isolated Product readback.");
            Check("Sku",sku.Rows.Count==1&&(string)sku.Rows[0][1]==SkuName,"Actual isolated SKU readback.");
            Check("Default",sku.Rows.Count==1&&(bool)sku.Rows[0][2],"Actual IsDefault=true and filtered unique index cloned.");
            var values=await Query(c,"SELECT a.AttributeCode,v.ValueNumber,v.ValueText FROM prd.ProductAttributeValue v JOIN prd.ProductAttribute a ON a.Id=v.ProductAttributeId;");
            var expected=new Dictionary<string,string>{{"NOMINAL_DIAMETER_IN","0.375000"},{"APPROX_INNER_DIAMETER_MM","13.000000"},{"APPROX_WALL_THICKNESS_MM","2.500000"},{"LENGTH_M","4.000000"},{"ENGINEERING_STANDARD","CNS 4053-1"}};
            Check("FiveAttributeValues",values.Rows.Count==5&&values.Rows.Cast<DataRow>().All(v=>expected[(string)v[0]]==Convert.ToString(v[v.IsNull(1)?2:1],CultureInfo.InvariantCulture)),"Actual five typed numeric/text values.");
            Check("TypedSpecification",(await Query(c,"SELECT * FROM prd.ProductSpec_PlasticPipe WHERE NominalDiameter=N'3/8' AND OuterDiameter IS NULL AND Thickness=2.5 AND Length=4;")).Rows.Count==1,"Actual typed specification; 13mm never assigned OuterDiameter.");
            Check("Profiles",(await Query(c,"SELECT p.ProductId FROM prd.ProductInternalProfile p JOIN prd.ProductCommerceProfile c ON p.ProductId=c.ProductId WHERE p.IsPurchasable=1 AND p.IsStockItem=1 AND c.IsPublished=0 AND c.IsSellable=0;")).Rows.Count==1,"Actual required profile values.");
            Check("Vendor",(await Query(c,"SELECT Id FROM org.Vendor WHERE VendorName=N'百晨企業有限公司' AND ShortName=N'百晨' AND TaxIdNumber=N'22198499' AND VendorCode IS NULL;")).Rows.Count==1,"Actual Vendor natural identity.");
            Check("SkuVendor",(await Query(c,"SELECT * FROM prd.ProductSkuVendor WHERE VendorProductCode IS NULL AND DefaultPurchasePrice IS NULL;")).Rows.Count==1,"Actual SKU foreign key relation, no vendor price.");
            Check("Audit",normal.After["log.AuditLog"]-normal.Before["log.AuditLog"]==8,"Product Create, SKU Create, 5 AttributeAdd, VendorAdd; same transaction.");
            var repeat=await Run(c,bodies,marker,0,false);
            await Save(Path.Combine(evidence,"Repeat.json"),repeat);
            Check("Idempotency",repeat.Outcome=="BLOCKED"&&repeat.Error=="PRIOR_ATTEMPT_REQUIRES_REVIEW"&&Same(repeat.Before,repeat.After),"Repeat.json; durable attempt fence denies resubmission after commit.");
            var unknown=await Run(c,bodies,marker,0,true,"unknown-case");
            await Save(Path.Combine(evidence,"Unknown.json"),unknown);
            var unknownRetry=await Run(c,bodies,marker,0,false,"unknown-case");
            await Save(Path.Combine(evidence,"UnknownRetry.json"),unknownRetry);
            Check("CommitUnknown",unknown.Outcome=="UNKNOWN"&&unknownRetry.Outcome=="BLOCKED"&&Same(unknown.Before,unknownRetry.After),"Unknown.json/UnknownRetry.json; commit executed then acknowledgement failure injected; durable fence rejects retry. No automatic rollback or fence removal.");
            Check("NoPrice",(await Query(c,"SELECT p.ProductId FROM prd.ProductInternalProfile p JOIN prd.ProductCommerceProfile c ON c.ProductId=p.ProductId WHERE p.StandardCost IS NOT NULL OR c.ReferencePrice IS NOT NULL UNION ALL SELECT ProductSkuId FROM prd.ProductSkuVendor WHERE DefaultPurchasePrice IS NOT NULL;")).Rows.Count==0,"All supported prices remain SQL NULL; no other price object in SQL allowlist.");
            var expectedDelta=new long[]{1,4,5,1,1,1,1,5,1,1,8};
            Check("NoUnexpectedChanges",Writable.Select((o,i)=>normal.After[o]-normal.Before[o]==expectedDelta[i]).All(x=>x),"Normal.json; exact per-table counts, UPDATE/DELETE rejected by AST policy.");
            // Lock contention tested using two actual independent sessions, not timing-only mocks.
            using var contender=Local(database);await contender.OpenAsync();
            using(var t=(SqlTransaction)await c.BeginTransactionAsync(IsolationLevel.Serializable)){
                await Exec(c,"DECLARE @lock int; EXEC @lock=sys.sp_getapplock @Resource=N'BC2025.0002',@LockMode=N'Exclusive',@LockOwner=N'Transaction';",t);
                var held=await Query(contender,"DECLARE @lock int; EXEC @lock=sys.sp_getapplock @Resource=N'BC2025.0002',@LockMode=N'Exclusive',@LockOwner=N'Session',@LockTimeout=0; SELECT @lock;");
                Check("Concurrency",Convert.ToInt32(held.Rows[0][0],CultureInfo.InvariantCulture)==-1,"Two SQL sessions contend for the identical batch lock; second session timeout=-1.");
                await t.RollbackAsync();
            }
            await Save(Path.Combine(evidence,"ExpectedChangesObserved.json"),Writable.Select((o,i)=>new{Object=o,Insert=expectedDelta[i],Update=0,Delete=0}));
        }
        catch(Exception e){tests.Add(new("RequiredExecution","FAIL",e is GateException g?g.Code:e.GetType().Name+": "+e.Message));}
        finally{
            // Keep the isolated database for review. Never drop or change the actual TEST database.
            await Save(Path.Combine(evidence,"Isolation.json"),new{Server=Gate.LocalInstance,Database=database,Marker=marker,Created=created,RetainedForReview=true,TestBusinessWrites=0});
            await Save(Path.Combine(evidence,"Tests.json"),tests);
        }
        Console.WriteLine(JsonSerializer.Serialize(tests,Gate.Json));
        return tests.Any(x=>x.Status=="FAIL")?1:0;
    }

    private static bool Same(Dictionary<string,long> a,Dictionary<string,long>b)=>a.All(x=>b[x.Key]==x.Value);
    private static async Task<Dictionary<string,long>> Counts(SqlConnection c,SqlTransaction? tx=null){
        var result=new Dictionary<string,long>();foreach(var o in Writable){var t=await Query(c,$"SELECT COUNT_BIG(*) FROM {QN(o)};",tx);result[o]=Convert.ToInt64(t.Rows[0][0],CultureInfo.InvariantCulture);}return result;
    }
    private static async Task<Attempt> Run(SqlConnection c,string[] sql,Guid marker,int fail,bool unknown,string caseKey="normal",BusinessScope? scope=null)
    {
        var before=await Counts(c);var sessions=new List<int>();var counts=new List<int>();var id=Guid.NewGuid();
        SqlTransaction? tx=null;var committing=false;var committed=false;var readback=false;string outcome;string? error=null;
        string? fence=null;
        try{
            if(scope==null){
                var isolation=await Query(c,"SELECT Marker FROM dbo.BC2025Isolation;");
                Gate.Require(isolation.Rows.Count==1&&(Guid)isolation.Rows[0][0]==marker&&c.DataSource==Gate.LocalInstance&&Regex.IsMatch(c.Database,"^BC2025Business_[a-f0-9]{16}$"),"BUSINESS_TARGET_DENIED");
            }else Gate.Require(c.DataSource=="tcp:WMULTRA16,1433"&&c.Database==scope.Database,"BUSINESS_TARGET_DENIED");
            var fenceRoot=Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),"GTec.Procurix","BC2025BusinessFences",marker.ToString("N"));
            Directory.CreateDirectory(fenceRoot);
            var fencePath=Path.Combine(fenceRoot,caseKey+".attempt");
            try{using var f=new FileStream(fencePath,FileMode.CreateNew,FileAccess.Write,FileShare.Read);f.Write(id.ToByteArray());f.Flush(true);fence=fencePath;}
            catch(IOException)when(File.Exists(fencePath)){throw new GateException("PRIOR_ATTEMPT_REQUIRES_REVIEW");}
            await Exec(c,"SET XACT_ABORT ON;"); tx=(SqlTransaction)await c.BeginTransactionAsync(IsolationLevel.Serializable);
            if(scope!=null)Gate.Require(Same(scope.Before,await Counts(c,tx)),"EXPECTED_BEFORE_MISMATCH");
            for(var i=0;i<sql.Length;i++){
                var state=await Query(c,"SELECT @@SPID,@@TRANCOUNT,XACT_STATE();",tx);sessions.Add((short)state.Rows[0][0]);counts.Add((int)state.Rows[0][1]);
                Gate.Require(Convert.ToInt32(state.Rows[0][2],CultureInfo.InvariantCulture)==1,"TRANSACTION_DOOMED");
                if(fail==(i==4?6:i+1))throw new GateException("INJECTED_STEP_FAILURE");
                if(scope==null)await Exec(c,sql[i],tx,id);
                else{
                    using var cmd=new SqlCommand(sql[i],c,tx){CommandTimeout=30};
                    cmd.Parameters.Add("@Actor",SqlDbType.NVarChar,100).Value=scope.ActorName;
                    cmd.Parameters.Add("@Execution",SqlDbType.UniqueIdentifier).Value=id;
                    cmd.Parameters.Add("@SkuName",SqlDbType.NVarChar,200).Value=scope.SkuName;
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            var inside=await Counts(c,tx);
            if(scope!=null)Gate.Require(Writable.All(o=>inside[o]-scope.Before[o]==scope.Inserts[o]),"EXPECTED_CHANGES_MISMATCH");
            committing=true;
            if(unknown){await tx.CommitAsync();throw new IOException("Injected commit acknowledgement loss after actual isolated commit");}
            await tx.CommitAsync(); committed=true;
            await Query(c,sql[4],execution:id);readback=true;outcome="COMMITTED";
        }catch(Exception e){
            error=e is GateException g?g.Code:e.GetType().Name+": "+e.Message;
            if(committing&&!committed){outcome="UNKNOWN";}
            else if(committed)outcome="COMMITTED_READBACK_FAILED";
            else if(tx==null){outcome="BLOCKED";}
            else {if(tx.Connection!=null)await tx.RollbackAsync();var s=await Query(c,"SELECT @@TRANCOUNT;");outcome=(int)s.Rows[0][0]==0?"ROLLED_BACK":"ROLLBACK_UNVERIFIED";if(outcome=="ROLLED_BACK"&&fence!=null)File.Delete(fence);}
        }finally{if(tx!=null)await tx.DisposeAsync();}
        return new(outcome,sessions.ToArray(),counts.ToArray(),before,await Counts(c),error,readback);
    }

    private static async Task CloneCompatibleSchema(SqlConnection isolated,string evidence)
    {
        // This connection is intentionally SELECT-only in this code path. No connection string is read from web settings.
        Gate.Require(System.Environment.MachineName=="WMULTRA16","TEST_HOST_DENIED");
        using var source=new SqlConnection("Data Source=tcp:WMULTRA16,1433;Initial Catalog=TestProcurixDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False;ConnectRetryCount=0;Connect Timeout=6;Application Name=BC2025 schema metadata READ ONLY");
        await source.OpenAsync();
        var identity=await Query(source,"SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')),DB_NAME(),SUSER_SNAME();");
        Gate.Require((string)identity.Rows[0][0]=="WMULTRA16"&&(string)identity.Rows[0][1]=="TestProcurixDb","TEST_SOURCE_IDENTITY_MISMATCH");
        var actorHash=Gate.Hash(System.Text.Encoding.UTF8.GetBytes((string)identity.Rows[0][2]));
        Gate.Require(actorHash=="c0fa4d678e5f7342f4badf573e04205b7860ca2cad12cd09205ba7c710bda0c9","EXECUTION_IDENTITY_DENIED");
        var ddl=new List<string>();
        foreach(var schema in Objects.Select(x=>x.Split('.')[0]).Distinct())ddl.Add($"CREATE SCHEMA {Q(schema)};");
        foreach(var name in Objects){
            var columns=await Query(source,$"SELECT c.name,ty.name TypeName,c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,d.definition,c.collation_name FROM sys.columns c JOIN sys.types ty ON ty.user_type_id=c.user_type_id LEFT JOIN sys.default_constraints d ON d.object_id=c.default_object_id WHERE c.object_id=OBJECT_ID(N'{name}') ORDER BY c.column_id;");
            Gate.Require(columns.Rows.Count>0,"SCHEMA_OBJECT_MISSING");
            var defs=new List<string>();
            foreach(DataRow r in columns.Rows){
                var type=(string)r[1];var spec=type;
                if(type is "nvarchar" or "varchar" or "varbinary" or "nchar" or "char")spec+="("+((short)r[2]==-1?"max":((short)r[2]/(type.StartsWith('n')?2:1)).ToString(CultureInfo.InvariantCulture))+")";
                if(type is "decimal" or "numeric")spec+=$"({r[3]},{r[4]})";
                if(type=="datetime2")spec+=$"({r[4]})";
                defs.Add(Q((string)r[0])+" "+spec+(r.IsNull(8)?"":" COLLATE "+r[8])+((bool)r[6]?" IDENTITY(1,1)":"")+((bool)r[5]?" NULL":" NOT NULL")+(r.IsNull(7)?"":" DEFAULT "+r[7]));
            }
            ddl.Add($"CREATE TABLE {QN(name)}({string.Join(',',defs)});");
            var indexes=await Query(source,$"SELECT i.name,i.is_unique,i.is_primary_key,i.filter_definition,STRING_AGG(CONVERT(nvarchar(max),QUOTENAME(c.name)+CASE WHEN ic.is_descending_key=1 THEN N' DESC' ELSE N' ASC' END),N',') WITHIN GROUP(ORDER BY ic.key_ordinal) Cols FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE i.object_id=OBJECT_ID(N'{name}') AND ic.key_ordinal>0 GROUP BY i.name,i.is_unique,i.is_primary_key,i.filter_definition;");
            foreach(DataRow i in indexes.Rows)ddl.Add((bool)i[2]?$"ALTER TABLE {QN(name)} ADD CONSTRAINT {Q((string)i[0])} PRIMARY KEY ({i[4]});":$"CREATE {((bool)i[1]?"UNIQUE ":"")}INDEX {Q((string)i[0])} ON {QN(name)}({i[4]}){(i.IsNull(3)?"":" WHERE "+i[3])};");
            var checks=await Query(source,$"SELECT name,definition FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'{name}');");
            foreach(DataRow r in checks.Rows)ddl.Add($"ALTER TABLE {QN(name)} ADD CONSTRAINT {Q((string)r[0])} CHECK {r[1]};");
            var triggers=await Query(source,$"SELECT name FROM sys.triggers WHERE parent_id=OBJECT_ID(N'{name}') AND is_disabled=0;");
            Gate.Require(triggers.Rows.Count==0,"BUSINESS_TRIGGER_REQUIRES_REVIEW");
        }
        foreach(var name in Objects){
            var fk=await Query(source,$"SELECT fk.name,pc.name,rs.name+N'.'+rt.name RefObject,rc.name,fk.delete_referential_action_desc FROM sys.foreign_keys fk JOIN sys.foreign_key_columns f ON f.constraint_object_id=fk.object_id JOIN sys.columns pc ON pc.object_id=f.parent_object_id AND pc.column_id=f.parent_column_id JOIN sys.tables rt ON rt.object_id=f.referenced_object_id JOIN sys.schemas rs ON rs.schema_id=rt.schema_id JOIN sys.columns rc ON rc.object_id=f.referenced_object_id AND rc.column_id=f.referenced_column_id WHERE fk.parent_object_id=OBJECT_ID(N'{name}');");
            foreach(DataRow f in fk.Rows){
                Gate.Require(Objects.Contains((string)f[2],StringComparer.Ordinal),"EXTERNAL_FOREIGN_KEY_REQUIRES_REVIEW");
                ddl.Add($"ALTER TABLE {QN(name)} ADD CONSTRAINT {Q((string)f[0])} FOREIGN KEY({Q((string)f[1])}) REFERENCES {QN((string)f[2])}({Q((string)f[3])}) ON DELETE {((string)f[4]).Replace('_',' ')};");
            }
        }
        await File.WriteAllTextAsync(Path.Combine(evidence,"IsolatedCompatibleSchema.sql"),string.Join('\n',ddl));
        foreach(var d in ddl)await Exec(isolated,d);
        // Seed only existing lookup rows, never actual Product/SKU/Vendor business rows.
        foreach(var name in new[]{"cmn.Unit","cmn.Currency","prd.ProductType","prd.ProductCategory","prd.Brand","prd.ProductAttribute"}){
            var data=await Query(source,$"SELECT * FROM {QN(name)}"+(name=="prd.ProductAttribute"?" WHERE AttributeCode=N'LENGTH_M'":"")+";");
            using var bulk=new SqlBulkCopy(isolated,SqlBulkCopyOptions.KeepIdentity,null){DestinationTableName=QN(name)};
            foreach(DataColumn col in data.Columns)bulk.ColumnMappings.Add(col.ColumnName,col.ColumnName);
            await bulk.WriteToServerAsync(data);
        }
        await Save(Path.Combine(evidence,"SourceIdentity.json"),new{Server="WMULTRA16",Database="TestProcurixDb",ActorSHA256=actorHash,BusinessWrites=0,Objects});
    }
}
