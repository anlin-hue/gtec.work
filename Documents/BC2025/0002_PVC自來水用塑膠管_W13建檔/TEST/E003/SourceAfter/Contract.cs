using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace BcPrep;

internal sealed record Step(string StepId, string FileName, string Sha256, string ExecutionMode,
    bool Required, long ExpectedResult, string ApprovedEnvironment, string Phase);
internal sealed record Batch(string BatchId, string ApprovedEnvironment, string ExecutionMode, Step[] Steps);
internal sealed record Approval(string Server, string Database, Guid Marker, string Environment, string ManifestSha256);
internal sealed record Target(string Server, string Database, Guid Marker, int TimeoutSeconds = 4, int LockMilliseconds = 700, bool TrustLocalCertificate = false);
internal sealed record CommandStep(Step Step, string Sql);
internal sealed record GateResult(Batch Batch, string ManifestSha256, CommandStep[] Steps);
internal sealed class GateException(string code) : Exception(code)
{
    internal string Code { get; } = code;
}
internal static class Gate
{
    internal const string Environment = "ISOLATED_PREP";
    internal const string LocalInstance = @"(localdb)\Codex_664_R12_At";
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    internal static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition, string code)
    {
        if (!condition) throw new GateException(code);
    }

    internal static void ValidateTarget(Target t)
    {
        Require(t.Server.Equals(LocalInstance, StringComparison.OrdinalIgnoreCase)
            && Regex.IsMatch(t.Database, "^BC2025Prep_[a-f0-9]{16}$", RegexOptions.CultureInvariant)
            && t.Marker != Guid.Empty && t.TimeoutSeconds is >= 1 and <= 60
            && t.LockMilliseconds is >= 0 and <= 5000, "TARGET_NOT_ISOLATED");
    }

    internal static GateResult Load(string manifest, Target t, bool write, string? approval, string? approvalHash)
    {
        ValidateTarget(t);
        Require(!string.IsNullOrWhiteSpace(manifest) && File.Exists(manifest), "MANIFEST_MISSING");
        var bytes = ReadFile(manifest);
        var batch = JsonSerializer.Deserialize<Batch>(bytes, Json) ?? throw new GateException("MANIFEST_NULL");
        var digest = Hash(bytes);
        Require(Regex.IsMatch(batch.BatchId ?? "", "^[0-9]{4}$") && batch.ApprovedEnvironment == Environment,
            "ENVIRONMENT_OR_BATCH_INVALID");
        Require(batch.ExecutionMode is "READ" or "WRITE", "BATCH_MODE_INVALID");
        Require(batch.Steps is { Length: > 0 and <= 99 } && batch.Steps.All(s => s != null), "STEPS_INVALID");
        if (batch.ExecutionMode == "WRITE")
        {
            Require(write && !string.IsNullOrWhiteSpace(approval) && File.Exists(approval), "WRITE_NOT_AUTHORIZED");
            var approvalBytes = ReadFile(approval!);
            Require(EqualHash(approvalHash, Hash(approvalBytes)), "APPROVAL_UNTRUSTED");
            var a = JsonSerializer.Deserialize<Approval>(approvalBytes, Json) ?? throw new GateException("APPROVAL_NULL");
            Require(a.Environment == Environment && a.Marker == t.Marker && a.Database == t.Database
                && string.Equals(a.Server, t.Server, StringComparison.OrdinalIgnoreCase)
                && EqualHash(a.ManifestSha256, digest), "APPROVAL_SCOPE_MISMATCH");
        }
        else Require(!write, "READ_MODE_MISMATCH");

        Require(batch.Steps.Select(s => s.StepId).Distinct(StringComparer.Ordinal).Count() == batch.Steps.Length,
            "STEP_DUPLICATE");
        var steps = batch.Steps.OrderBy(s => s.StepId, StringComparer.Ordinal).ToArray();
        var order = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["PRECHECK"] = 0, ["WRITE"] = 1, ["CHECK"] = 2, ["READBACK"] = 3
        };
        var root = Path.GetDirectoryName(Path.GetFullPath(manifest))!;
        var commands = new List<CommandStep>();
        var previous = -1;
        foreach (var s in steps)
        {
            Require(Regex.IsMatch(s.StepId ?? "", "^(0[1-9]|[1-9][0-9])$")
                && s.ApprovedEnvironment == Environment && s.Phase != null && order.ContainsKey(s.Phase)
                && s.ExpectedResult >= 0, "STEP_INVALID");
            Require(order[s.Phase] >= previous, "PHASE_ORDER_INVALID");
            previous = order[s.Phase];
            Require(s.ExecutionMode == (s.Phase == "WRITE" ? "WRITE" : "READ")
                && (s.ExecutionMode != "WRITE" || batch.ExecutionMode == "WRITE"), "STEP_ACCESS_INVALID");
            Require(s.FileName != null && Regex.IsMatch(s.FileName,
                "^" + batch.BatchId + "_" + s.StepId + @"_[\p{L}\p{N}_-]+\.sql$", RegexOptions.CultureInvariant)
                && s.FileName == Path.GetFileName(s.FileName), "SQL_FILENAME_INVALID");
            var path = Path.Combine(root, s.FileName!);
            if (!File.Exists(path) && !s.Required) continue;
            Require(File.Exists(path), "SQL_REQUIRED_MISSING");
            var body = ReadFile(path);
            Require(EqualHash(s.Sha256, Hash(body)), "SQL_HASH_MISMATCH");
            var sql = new UTF8Encoding(false, true).GetString(body).TrimStart('\uFEFF');
            ValidateSql(sql, s.ExecutionMode);
            commands.Add(new CommandStep(s, sql));
        }
        Require(commands.Count > 0, "NO_EXECUTABLE_STEPS");
        if (batch.ExecutionMode == "WRITE")
            Require(new[] { "PRECHECK", "WRITE", "CHECK", "READBACK" }.All(p =>
                commands.Any(c => c.Step.Phase == p && c.Step.Required)), "WRITE_PHASE_MISSING");
        return new GateResult(batch, digest, commands.ToArray());
    }

    private static byte[] ReadFile(string path)
    {
        var f = new FileInfo(path);
        Require(!f.Attributes.HasFlag(FileAttributes.ReparsePoint) && f.Length <= 1024 * 1024, "INPUT_FILE_UNSAFE");
        return File.ReadAllBytes(path);
    }

    private static bool EqualHash(string? supplied, string actual) =>
        supplied is not null && Regex.IsMatch(supplied, "^[0-9a-fA-F]{64}$") &&
        CryptographicOperations.FixedTimeEquals(Convert.FromHexString(supplied), Convert.FromHexString(actual));

    internal static void ValidateSql(string sql, string mode)
    {
        var parser = new TSql160Parser(true);
        var ast = parser.Parse(new StringReader(sql), out var errors) as TSqlScript;
        Require(errors.Count == 0 && ast is not null, "SQL_PARSE_ERROR");
        Require(!ast!.ScriptTokenStream.Any(t => t.TokenType == TSqlTokenType.Go), "GO_UNSUPPORTED");
        Require(ast.Batches.Count == 1 && ast.Batches[0].Statements.Count == 1, "SQL_SINGLE_STATEMENT_REQUIRED");
        var stmt = ast.Batches[0].Statements[0];
        Require(mode == "READ" ? stmt is SelectStatement : stmt is InsertStatement or UpdateStatement or DeleteStatement,
            "SQL_STATEMENT_NOT_ALLOWED");
        var seen = new HashSet<TSqlFragment>(ReferenceEqualityComparer.Instance);
        void Inspect(TSqlFragment f)
        {
            if (!seen.Add(f)) return;
            Require(f is not SelectStatement sel || sel.Into is null, "SELECT_INTO_NOT_ALLOWED");
            Require(f is not OutputIntoClause && f is not OutputClause, "OUTPUT_NOT_ALLOWED");
            Require(f is not TableReference || f is NamedTableReference && ((NamedTableReference)f).TableHints.Count == 0,
                "TABLE_SOURCE_NOT_ALLOWED");
            if (f is SchemaObjectName obj)
                Require(obj.Identifiers.Count == 2 && obj.SchemaIdentifier?.Value == "dbo"
                    && obj.BaseIdentifier.Value == "PrepItems", "OBJECT_NOT_ALLOWED");
            if (f is FunctionCall fun)
                Require(fun.CallTarget is null && (fun.FunctionName.Value.ToUpperInvariant() is
                    "COUNT" or "COUNT_BIG" or "XACT_STATE" or "COALESCE"), "FUNCTION_NOT_ALLOWED");
            Require(f is not NextValueForExpression && f is not GlobalFunctionTableReference
                && f is not OptimizerHint && f is not OpenJsonTableReference, "SQL_FEATURE_NOT_ALLOWED");
            foreach (var prop in f.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (prop.Name == nameof(TSqlFragment.ScriptTokenStream) || !prop.CanRead || prop.GetIndexParameters().Length != 0) continue;
                if (prop.GetValue(f) is TSqlFragment child) Inspect(child);
                else if (prop.GetValue(f) is IEnumerable list and not string)
                    foreach (var item in list) if (item is TSqlFragment node) Inspect(node);
            }
        }
        Inspect(stmt);
    }
}

