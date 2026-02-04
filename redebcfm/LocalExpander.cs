using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.Marshalling;
using Loretta.CodeAnalysis;
using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Lua.Syntax;
using BinaryDelegate = System.Func<double, double, double>;
using UnaryDelegate = System.Func<double, double>;
namespace redebcfm
{

    


    /// <summary>
    /// TODO:   ADD DEPENDANCY CHECK
    /// 
    /// </summary>
    internal class LocalExpander : LuaSyntaxRewriter 
    {
        int varCount = 0;
        internal static SyntaxNode spaced = SyntaxFactory.EmptyStatement().WithLeadingTrivia(SyntaxFactory.Space).WithTrailingTrivia(SyntaxFactory.Space);
        internal static bool HasCircularDependencies(AssignmentStatementSyntax var) {
            Console.WriteLine($"Checking dep: {var}");
            if (var.EqualsValues.Values.Count() < 2) return false;
            foreach (var eq in var.EqualsValues.Values)
            {
                if (var.Variables.Select((a) => a.ToString()).Contains(eq.ToString())) return true;
                
            }
            return false;
           
        }
        public static SyntaxNode Rewrite(SyntaxNode node )
        {
            var rewriter = new LocalExpander();
             
            return rewriter.Visit(node);
        }
        internal static ExpressionSyntax nilExp()
        {
            return SyntaxFactory.LiteralExpression(SyntaxKind.NilLiteralExpression);
        }
        public static IEnumerable<LocalVariableDeclarationStatementSyntax> SplitLocal(LocalVariableDeclarationStatementSyntax var)
        {

            if (var.EqualsValues is null || var.EqualsValues?.Values.Count == 0)
            {
                var varList = var.Names.Select((a) => SyntaxFactory.LocalVariableDeclarationStatement(SyntaxFactory.SingletonSeparatedList<LocalDeclarationNameSyntax>(a.WithLeadingTrivia(SyntaxFactory.Space))).WithTrailingTrivia(SyntaxFactory.LineFeed))  ;
                return varList;
            }
            var varlist = new List<LocalVariableDeclarationStatementSyntax>();
            for (int i = 0; i < var.Names.Count; i++)
            {
                
                if (i >= var.EqualsValues!.Values.Count)
                {
                    varlist.Add(SyntaxFactory.LocalVariableDeclarationStatement(SyntaxFactory.SingletonSeparatedList(var.Names[i].WithLeadingTrivia(SyntaxFactory.Space))).WithLeadingTrivia(SyntaxFactory.LineFeed));
                } else
                {
                    varlist.Add(SyntaxFactory.LocalVariableDeclarationStatement(SyntaxFactory.SingletonSeparatedList(var.Names[i].WithTrailingTrivia(SyntaxFactory.Space).WithLeadingTrivia(SyntaxFactory.Space)), SyntaxFactory.SingletonSeparatedList(var.EqualsValues.Values[i].WithLeadingTrivia(SyntaxFactory.Space)) ).WithTrailingTrivia(SyntaxFactory.LineFeed));
                }
            }
            return varlist;
        }
        public static IEnumerable<AssignmentStatementSyntax> SplitAssignment(AssignmentStatementSyntax assign)
        {
            if (HasCircularDependencies(assign))
            {

                Console.Write($"Circular dependancy: {assign}");
                return new List<AssignmentStatementSyntax> { assign };
            }
            var varlist = new List<AssignmentStatementSyntax>();
            for (int i = 0; i < assign.Variables.Count; i++)
            {
                if (i >= assign.EqualsValues.Values.Count)
                {
                    varlist.Add(SyntaxFactory.AssignmentStatement(SyntaxFactory.SingletonSeparatedList(assign.Variables[i].WithTriviaFrom(spaced)), SyntaxFactory.SingletonSeparatedList(nilExp().WithTriviaFrom(spaced))));
                }
                else
                {
                    varlist.Add(SyntaxFactory.AssignmentStatement(SyntaxFactory.SingletonSeparatedList(assign.Variables[i].WithTriviaFrom(spaced)), SyntaxFactory.SingletonSeparatedList(assign.EqualsValues.Values[i].WithTriviaFrom(spaced))));
                }
            }
            return varlist;
         }
        public override SyntaxNode? VisitStatementList(StatementListSyntax node)
            {
                var stmts = node.Statements;
                int i = 0;
                while (true)
                {
                    if (i >= stmts.Count) break;
                    if (stmts[i].IsKind(SyntaxKind.LocalVariableDeclarationStatement))
                    {
                        stmts = stmts.ReplaceRange(stmts[i], SplitLocal((LocalVariableDeclarationStatementSyntax)stmts[i]));

                }
                else if (stmts[i].IsKind(SyntaxKind.AssignmentStatement) ) 
                {
                    stmts = stmts.ReplaceRange(stmts[i], SplitAssignment((AssignmentStatementSyntax)stmts[i]));
                }

                    i++;

                }
                node =node.WithStatements(stmts);
                return base.VisitStatementList(node);

            }
        }
    
    internal class StatementSeperator : LuaSyntaxRewriter
    {
        public static SyntaxNode Rewrite(SyntaxNode node)
        {
            var rewriter = new StatementSeperator();
            return rewriter.Visit(node);


        }
        public override SyntaxNode? VisitStatementList(StatementListSyntax node)
        {
            var stmts = node.Statements.Select((a) => a.WithTrailingTrivia(SyntaxFactory.LineFeed).WithLeadingTrivia(SyntaxFactory.LineFeed));
            
            node = node.WithStatements(SyntaxFactory.List(stmts));
            return base.VisitStatementList(node);
        }
    }
    internal class ConstantMathSolver : LuaSyntaxRewriter
    {

        static private Dictionary<SyntaxKind, BinaryDelegate> binaryDelegates = new Dictionary<SyntaxKind, BinaryDelegate>
        {
            {SyntaxKind.AddExpression,(a,b) => a+b },
            {SyntaxKind.SubtractExpression,(a,b) => a-b},
            {SyntaxKind.MultiplyExpression,(a,b) => a*b },
            {SyntaxKind.DivideExpression, (a,b) => a/b },
            {SyntaxKind.FloorDivideExpression,(a,b) => Math.Floor(a/b) },
            {SyntaxKind.ModuloExpression,(a,b) => a%b },
            {SyntaxKind.ExponentiateExpression,(a,b) => Math.Pow(a,b) }
        };
        internal int passes = 0;
        internal static LiteralExpressionSyntax spacedTrivia = SyntaxFactory.LiteralExpression(SyntaxKind.NumericalLiteralExpression, SyntaxFactory.Literal(1)).WithLeadingTrivia(SyntaxFactory.Space).WithTrailingTrivia(SyntaxFactory.Space);
        public static SyntaxNode Rewrite(SyntaxNode node)
        {
            var rewriter = new ConstantMathSolver();
            rewriter.passes = 1;
            // hack to do it the first time idk
            
            while (rewriter.passes != 0) 
            {
                rewriter.passes = 0;
                node = rewriter.Visit(node);
                Console.WriteLine($"solved with {rewriter.passes} passes");

            }
            return node;
        }
        private bool IsNumLiteralOperands(BinaryExpressionSyntax node)
        {
            
            return node.Left.IsKind(SyntaxKind.NumericalLiteralExpression) && node.Right.IsKind(SyntaxKind.NumericalLiteralExpression);
        }
        public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
        {
            var a = node.Left;
            var b = node.Right;
            if (IsNumLiteralOperands(node)) 
            {
                var aNum = (double)((LiteralExpressionSyntax)a).Token.Value!;
                var bNum = (double)((LiteralExpressionSyntax)b).Token.Value!;
                BinaryDelegate del;
                bool isValidOp = binaryDelegates.TryGetValue(node.Kind(), out del!);
                if (isValidOp)
                {
                    passes++;
                    return (SyntaxFactory.LiteralExpression(SyntaxKind.NumericalLiteralExpression, SyntaxFactory.Literal(del.Invoke(aNum, bNum)))).WithTriviaFrom(spacedTrivia);

                }
                
            }
            return base.VisitBinaryExpression(node);
        }
        public override SyntaxNode? VisitUnaryExpression(UnaryExpressionSyntax node)
        {
            var a = node.Operand;
            if (a.IsKind(SyntaxKind.NumericalLiteralExpression))
            {
                if (node.IsKind(SyntaxKind.UnaryMinusExpression))
                {
                    var aNum = (double)((LiteralExpressionSyntax)a).Token.Value!;
                    passes++;
                    return SyntaxFactory.LiteralExpression(SyntaxKind.NumericalLiteralExpression, SyntaxFactory.Literal(-aNum)).WithTriviaFrom(spacedTrivia);

                }
            }
            
            return base.VisitUnaryExpression(node);
        }
        public override SyntaxNode? VisitParenthesizedExpression(ParenthesizedExpressionSyntax node)
        {
            if (node.Expression.IsKind(SyntaxKind.NumericalLiteralExpression))
            {
                passes++;
                var val = (double)((LiteralExpressionSyntax)node.Expression).Token.Value!;
                return SyntaxFactory.LiteralExpression(SyntaxKind.NumericalLiteralExpression, SyntaxFactory.Literal(val)).WithTriviaFrom(spacedTrivia);
            }
            return base.VisitParenthesizedExpression(node);
        }
    }
   
    
}
