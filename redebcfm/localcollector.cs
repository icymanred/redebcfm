using System.Collections.Immutable;
using Loretta.CodeAnalysis;
using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Lua.Syntax;

namespace redebcfm
{
    internal class localcollector : LuaSyntaxWalker
    {
        public static ImmutableArray<Loretta.CodeAnalysis.Lua.Syntax.LocalVariableDeclarationStatementSyntax> Collect(SyntaxNode Node)
        {
            var collector = new localcollector();
            collector.Visit(Node);
            return collector._vardecs.ToImmutable();
        }
        private readonly ImmutableArray<LocalVariableDeclarationStatementSyntax>.Builder _vardecs;
        private localcollector() : base(SyntaxWalkerDepth.Node)
        {
            _vardecs = ImmutableArray.CreateBuilder<LocalVariableDeclarationStatementSyntax>();
        }
        public override void VisitLocalVariableDeclarationStatement(LocalVariableDeclarationStatementSyntax node)
        {
            _vardecs.Add(node);
            base.VisitLocalVariableDeclarationStatement(node);
        }

    }
}
