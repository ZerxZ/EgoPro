using EraScript.Ast;
using EraScript.Diagnostics;
using EraScript.Parsing;

namespace EgoPro.Backend.Scripting;

/// <summary>离线写卡和 Mod 发现共用的声明子集。只读取 EraScript AST，不加载运行时。</summary>
internal sealed record EraLiteralCall(string Name, EraExpr[] Args, SourceSpan Span)
{
    public static IEnumerable<EraLiteralCall> Read(string source, string file)
    {
        if (source.Length > 65536) throw new InvalidDataException($"{file} 超出 65536 字符。");
        var (ast, diagnostics) = EraParser.Parse(source.TrimStart('\uFEFF'), file);
        if (ast == null || diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
            throw new InvalidDataException($"{file} {string.Join(" / ", diagnostics.Take(3))}");
        foreach (var node in ast.Declarations)
        {
            if (node is not TopLevelStmtDecl { IsExport: false, Statement: ExprStmt { Expression: CallExpr {
                    Callee: IdentExpr fn, IsOptional: false, IsColonCall: false, TypeArguments: null or { Count: 0 }
                } call } }
                || call.Arguments.Any(a => a.Name != null || a.Value is not (StringLiteralExpr or IntLiteralExpr
                    or BoolLiteralExpr or UnaryExpr { Operator: "-", Operand: IntLiteralExpr })))
                throw new InvalidDataException($"{node.Span} 只能使用直接调用和字面量参数。");
            yield return new(fn.Name, call.Arguments.Select(a => a.Value).ToArray(), node.Span);
        }
    }

    public InvalidDataException Error(string reason) => new($"{Span} {Name} {reason}");

    public string Text() => Args is [StringLiteralExpr s] ? s.Value : throw Error("需要一个字符串。");
    public bool Flag() => Args is [BoolLiteralExpr b] ? b.Value : throw Error("需要 true 或 false。");
    public int Number(int min = int.MinValue, int max = int.MaxValue)
    {
        long value = Args switch
        {
            [IntLiteralExpr n] => n.Value,
            [UnaryExpr { Operator: "-", Operand: IntLiteralExpr n }] => -n.Value,
            _ => throw Error("需要一个整数。"),
        };
        return value >= min && value <= max ? (int)value : throw Error($"取值范围 {min} 到 {max}。");
    }
}
