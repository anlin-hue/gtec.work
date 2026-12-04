// LOCAL / TEST ONLY. Not referenced by the application or production SQL execution.
// Credentials are supplied only in the invoking process environment, never in this file or output.
using GTec.Domain.Entities;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

var root=Path.GetFullPath(Directory.GetCurrentDirectory());
if(!string.Equals(root,@"C:\dev\repos\wave0707\Test.Procurix",StringComparison.OrdinalIgnoreCase))throw new Exception("Unexpected workspace.");
const string connection="Server=localhost;Database=TestProcurixDb_R05;Integrated Security=true;Encrypt=false;TrustServerCertificate=true";
var services=new ServiceCollection();
services.AddLogging();
services.AddDbContext<ApplicationDbContext>(o=>o.UseSqlServer(connection));
// Same existing Identity options as Program.cs. Password policy is left at its existing defaults.
services.AddIdentityCore<User>(o=>{o.SignIn.RequireConfirmedAccount=false;o.User.RequireUniqueEmail=true;})
    .AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
await using var provider=services.BuildServiceProvider();
await using var scope=provider.CreateAsyncScope();
var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
await db.Database.OpenConnectionAsync();
await using(var guard=db.Database.GetDbConnection().CreateCommand()) {
    guard.CommandText="SELECT CASE WHEN DB_NAME()=N'TestProcurixDb_R05' AND EXISTS(SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'R05SyntheticVerification') THEN 1 ELSE 0 END";
    if(Convert.ToInt32(await guard.ExecuteScalarAsync())!=1)throw new Exception("Refusing non-R05 fixture database.");
}
var users=scope.ServiceProvider.GetRequiredService<UserManager<User>>();
var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
var email=Environment.GetEnvironmentVariable("R05_LOCAL_EMAIL")??throw new Exception("Missing local test email.");
var user=await users.FindByEmailAsync(email);
var mode=args.FirstOrDefault()??"setup";
if(mode=="setup") {
    if(user!=null)throw new Exception("User already exists; refusing any credential modification.");
    user=new User{UserName=email,Email=email,EmailConfirmed=true,LockoutEnabled=true};
    var preferred=Environment.GetEnvironmentVariable("R05_LOCAL_PREFERRED")??throw new Exception("Missing process credential.");
    var fallback=Environment.GetEnvironmentVariable("R05_LOCAL_FALLBACK")??throw new Exception("Missing process fallback.");
    var result=await users.CreateAsync(user,preferred);
    var fallbackUsed=false;
    if(!result.Succeeded) {
        Console.WriteLine("Preferred credential rejected by unchanged policy: "+string.Join(",",result.Errors.Select(e=>e.Code)));
        if(result.Errors.Any(e=>!e.Code.StartsWith("Password",StringComparison.Ordinal)))throw new Exception("Non-password user creation failure.");
        user=new User{UserName=email,Email=email,EmailConfirmed=true,LockoutEnabled=true};
        result=await users.CreateAsync(user,fallback); fallbackUsed=true;
    }
    Require(result);
    db.UserProfiles.Add(new UserProfile{UserId=user.Id,DisplayNameOverride="R05 Local Runtime",PreferredLanguage="zh-TW",IsActive=true,CreatedAt=DateTime.UtcNow});
    await db.SaveChangesAsync();
    // Existing repository permission seed; no source definition or production seed changes.
    await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(root,"GTec.Infrastructure/Sql/658_StockLookup_Permission_Supplemental_20261009.sql")));
    const string roleName="R05_LOCAL_RUNTIME";
    if(!await roles.RoleExistsAsync(roleName))Require(await roles.CreateAsync(new IdentityRole(roleName)));
    Require(await users.AddToRoleAsync(user,roleName));
    var role=await roles.FindByNameAsync(roleName)??throw new Exception("Missing role.");
    foreach(var code in new[]{"Inventory.StockLookup.Use","Product.Products.Edit"}) {
        var permission=await db.Permissions.SingleAsync(x=>x.PermissionCode==code&&x.IsActive);
        if(!await db.RolePermissions.AnyAsync(x=>x.RoleId==role.Id&&x.PermissionId==permission.Id))
            db.RolePermissions.Add(new RolePermission{RoleId=role.Id,PermissionId=permission.Id,CreatedAt=DateTime.UtcNow});
    }
    await db.SaveChangesAsync();
    Console.WriteLine("Setup PASS; fallbackUsed="+fallbackUsed+"; database=localhost/TestProcurixDb_R05; role=R05_LOCAL_RUNTIME; no administrator grant.");
} else if(mode is "edit-off" or "edit-on") {
    if(user==null)throw new Exception("Missing test account.");
    var role=await roles.FindByNameAsync("R05_LOCAL_RUNTIME")??throw new Exception("Missing local role.");
    if(!await users.IsInRoleAsync(user,role.Name!))throw new Exception("Wrong user/role association.");
    var permission=await db.Permissions.SingleAsync(x=>x.PermissionCode=="Product.Products.Edit");
    var link=await db.RolePermissions.SingleOrDefaultAsync(x=>x.RoleId==role.Id&&x.PermissionId==permission.Id);
    if(mode=="edit-off"&&link!=null)db.RolePermissions.Remove(link);
    if(mode=="edit-on"&&link==null)db.RolePermissions.Add(new RolePermission{RoleId=role.Id,PermissionId=permission.Id,CreatedAt=DateTime.UtcNow});
    await db.SaveChangesAsync(); Console.WriteLine(mode+" PASS; isolated local role only.");
} else throw new Exception("Unknown local bootstrap operation.");

static void Require(IdentityResult result){if(!result.Succeeded)throw new Exception(string.Join(",",result.Errors.Select(e=>e.Code)));}
