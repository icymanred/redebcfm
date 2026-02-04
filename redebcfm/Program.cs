// See https://aka.ms/new-console-template for more information
using Loretta.CodeAnalysis;
using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Lua.Syntax;
using Loretta.CodeAnalysis.Text;
using redebcfm;
using System.Runtime.InteropServices;

if (args.Length < 1)
{
    Console.WriteLine("Error: File argument not passed in");
    return;
}
if (!File.Exists(args[0]))
{
    Console.WriteLine("Error: Path passed in doesn't exist");
    return;
}
SourceText text;
var stream = File.OpenRead(args[0]);
text = SourceText.From(stream);
var ParseOptions = new LuaParseOptions(LuaSyntaxOptions.Luau);
var ast = LuaSyntaxTree.ParseText(text, ParseOptions, args[0]);
var hasErrs = false;
foreach (var diagnostic in ast.GetDiagnostics().OrderByDescending(diag => diag.Severity))
{
    Console.WriteLine(diagnostic.ToString());
    hasErrs |= diagnostic.Severity == DiagnosticSeverity.Error;
}
if (hasErrs)
{
    Console.Write("Error while parsing file");
    return;
}


var newAst = Pipeline(ast.GetRoot());
File.WriteAllText($"{args[0]}.deobf",newAst.ToString());



static SyntaxNode Pipeline(SyntaxNode original) 
{
    return StatementSeperator.Rewrite(LocalExpander.Rewrite((ConstantMathSolver.Rewrite(original))));
    // local expander should be last as the easiest way i found to check for circular dependancies is just checking the tostring of expressions, which means that before solver, it wouldn't identify a[1],a[2] = 3,a[4/4]
}
//TODO:
// FIX ISSUE IN TABLE DERYPTER
// SIG = for T,j
// BUG IS = A,B,C = 3,A,A != A = 3, B = A; C = A; MORE LIKE TEMP = A; A = 3; B = TEMP, C = TEMP