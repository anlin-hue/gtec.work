using System.Text.RegularExpressions;
using Microsoft.SqlServer.TransactSql.ScriptDom;
namespace BcPrep;
internal static class BusinessSqlPolicy
{
    internal static void Validate(string sql, string[] objects, string[] writable, bool readOnly = false)
    {
        var parser=new TSql160Parser(true);
        var ast=parser.Parse(new StringReader(sql),out var errors);
        Gate.Require(errors.Count==0,"BUSINESS_SQL_PARSE_ERROR");
        var visitor=new PolicyVisitor(objects,writable,readOnly); ast.Accept(visitor);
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
    private sealed class PolicyVisitor(string[] objects,string[] writable,bool readOnly) : TSqlFragmentVisitor
    {
        internal bool Invalid;
        public override void Visit(NamedTableReference n)
        {
            var name=string.Join('.',n.SchemaObject.Identifiers.Select(x=>x.Value));
            if(!objects.Contains(name,StringComparer.Ordinal)) Invalid=true;
        }
        public override void Visit(InsertStatement n)
        {
            if(readOnly || n.InsertSpecification.Target is not NamedTableReference t ||
               !writable.Contains(string.Join('.',t.SchemaObject.Identifiers.Select(x=>x.Value)),StringComparer.Ordinal)) Invalid=true;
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

}
