using System.Globalization;
using BcPrep;

try
{
    if (args.Length == 4 && args[0] == "business-run")
        return await BusinessRunner.ExecuteApproved(args[1],args[2],args[3]);
    if (args.Length == 3 && args[0] == "business-package")
    {
        var packageManifest=System.Text.Json.JsonSerializer.Deserialize<BusinessManifest>(File.ReadAllBytes(args[2]),Gate.Json) ?? throw new GateException("MANIFEST_INVALID");
        BusinessManifestPolicy.Validate(packageManifest);
        BusinessRunner.Package(Path.GetFullPath(args[1]),packageManifest);
        return 0;
    }
    if (args.Length == 2 && args[0] == "targeted-finalization")
        return await TargetedFinalization.Run(args[1]);
    if (args.Length == 2 && args[0] == "business-at-0002")
        return await Business0002.VerifyIsolated(args[1]);
    if (args.Length == 4 && args[0] == "business-run-0002")
        return await Business0002.ExecuteApproved(args[1],args[2],args[3]);
    if (args.Length == 2 && args[0] == "self-test")
        return await Fixture.Run(args[1]);
    if (args.Length < 6 || args[0] != "run")
    {
        Console.Error.WriteLine("BcPrepRunner run <manifest> <audit> <server> <database> <marker> [--allow-write <approval>] [--trust-local-certificate]");
        return 2;
    }
    var manifest = args[1];
    var audit = args[2];
    var server = args[3];
    var db = args[4];
    if (!Guid.TryParse(args[5], out var marker)) return 2;
    var write = false;
    var trust = false;
    string? approval = null;
    for (var i = 6; i < args.Length; i++)
    {
        if (args[i] == "--allow-write" && !write && i + 1 < args.Length)
        {
            write = true;
            approval = args[++i];
        }
        else if (args[i] == "--trust-local-certificate" && !trust) trust = true;
        else return 2;
    }
    var target = new Target(server, db, marker, TrustLocalCertificate: trust);
    var result = await Runner.Run(target, manifest, write, approval,
        Environment.GetEnvironmentVariable("BC_PREP_TRUSTED_APPROVAL_SHA256"), audit);
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{result.ExecutionId} {result.Outcome}"));
    return result.Outcome is "COMMITTED" or "READ_COMPLETED" ? 0 : 1;
}
catch (Exception e)
{
    Console.Error.WriteLine("Runner could not complete. " + (e is GateException gate ? gate.Code : e.GetType().Name));
    return 2;
}

