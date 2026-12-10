using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExhaustiveDictionary;

[
    ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddMissingEnumValuesCodeFixProvider)),
    Shared
]
public class AddMissingEnumValuesCodeFixProvider : CodeFixProvider
{
    private enum EntryStyle
    {
        // { Color.Red, "" }
        CollectionInitializer,

        // [Color.Red] = ""
        Indexer,
    }

    public sealed override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create(EnumDictionaryAnalyzer.ExhaustiveRule.Id);

    public sealed override FixAllProvider GetFixAllProvider()
    {
        // See https://github.com/dotnet/roslyn/blob/main/docs/analyzers/FixAllProvider.md for more information on Fix All Providers
        return WellKnownFixAllProviders.BatchFixer;
    }

    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await GetSyntaxRootAsync(context.Document, context.CancellationToken)
            .ConfigureAwait(false);

        foreach (var diagnostic in context.Diagnostics)
        {
            // The analyzer reports on the identifier of a field's variable or of a property, so
            // a field declaring several variables gets the fix applied to the reported one.
            var declaration = root.FindToken(diagnostic.Location.SourceSpan.Start)
                .Parent?.AncestorsAndSelf()
                .FirstOrDefault(x => x is VariableDeclaratorSyntax or PropertyDeclarationSyntax);

            if (declaration is null)
                continue;

            context.RegisterCodeFix(
                CodeAction.Create(
                    title: "Add missing values from enum",
                    createChangedDocument: cancellationToken =>
                        AddMissingEnumValuesAsync(context.Document, declaration, cancellationToken),
                    equivalenceKey: "Add missing values from enum"
                ),
                diagnostic
            );
        }
    }

    private static async Task<Document> AddMissingEnumValuesAsync(
        Document document,
        SyntaxNode node,
        CancellationToken cancellationToken
    )
    {
        var semanticModel = await document
            .GetSemanticModelAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"Document '{document.FilePath}' has no semantic model, but C# documents always have one."
            );
        var root = await GetSyntaxRootAsync(document, cancellationToken).ConfigureAwait(false);

        var (typeSyntax, initializer) = node switch
        {
            VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } variable => (
                declaration.Type,
                variable.Initializer
            ),
            PropertyDeclarationSyntax property => (property.Type, property.Initializer),
            // RegisterCodeFixesAsync only passes variable declarators and property declarations,
            // and a variable declarator always sits inside a variable declaration.
            _ => throw new InvalidOperationException(
                $"{nameof(AddMissingEnumValuesAsync)} was called with {node.Kind()}, but only handles variable declarators and property declarations."
            ),
        };

        // The analyzer only reports EXHAUSTIVEDICT0001 after resolving the declared type to a
        // dictionary type with an enum key.
        var keyType = semanticModel.GetTypeInfo(typeSyntax, cancellationToken).Type
            is { } declaredType
            ? SyntaxHelpers.GetDictionaryKeyType(declaredType)
            : null;
        if (keyType is null)
            throw new InvalidOperationException(
                $"Expected '{typeSyntax}' at {typeSyntax.GetLocation().GetLineSpan()} to resolve to a dictionary type."
            );

        var enumValues = keyType
            .GetMembers()
            .OfType<IFieldSymbol>()
            .Where(f => f.HasConstantValue)
            .ToList();

        // Case: no initializer, or a collection expression (e.g. = []) – replace with new() { ... }
        if (initializer is null || initializer.Value is CollectionExpressionSyntax)
        {
            var newCreation = SyntaxFactory
                .ImplicitObjectCreationExpression()
                .WithInitializer(
                    CreateInlineInitializerExpression(
                        CreateInitializerEntries(enumValues, EntryStyle.CollectionInitializer)
                    )
                );
            var equalsClause = SyntaxFactory.EqualsValueClause(newCreation);

            SyntaxNode newDeclaration = node switch
            {
                VariableDeclaratorSyntax variable => variable.WithInitializer(equalsClause),
                PropertyDeclarationSyntax property => property.WithInitializer(equalsClause),
                // Narrowed to these two kinds by the switch above.
                _ => throw new InvalidOperationException(
                    $"Unexpected declaration kind {node.Kind()}."
                ),
            };

            return document.WithSyntaxRoot(root.ReplaceNode(node, newDeclaration));
        }

        var initList = SyntaxHelpers.ExtractInitializerList(initializer);

        // Case: = new() or new Dictionary<K,V>() with no brace initializer
        if (initList is null)
        {
            var newInitList = CreateInlineInitializerExpression(
                CreateInitializerEntries(enumValues, EntryStyle.CollectionInitializer)
            );

            return initializer.Value switch
            {
                ImplicitObjectCreationExpressionSyntax implicitCreation => document.WithSyntaxRoot(
                    root.ReplaceNode(
                        implicitCreation,
                        implicitCreation.WithInitializer(newInitList)
                    )
                ),
                ObjectCreationExpressionSyntax creation => document.WithSyntaxRoot(
                    root.ReplaceNode(creation, creation.WithInitializer(newInitList))
                ),
                _ => document,
            };
        }

        // Case: existing initializer list – find and add missing entries
        var providedKeys = SyntaxHelpers.GetProvidedKeys(
            initList,
            semanticModel,
            cancellationToken
        );
        var missingValues = enumValues
            .Where(x => !providedKeys.Any(key => Equals(key, x.ConstantValue)))
            .ToList();

        if (missingValues.Count == 0)
            return document;

        var entryStyle =
            initList.Expressions.FirstOrDefault() is AssignmentExpressionSyntax
                ? EntryStyle.Indexer
                : EntryStyle.CollectionInitializer;
        var missingEntries = CreateInitializerEntries(missingValues, entryStyle);

        var updatedInitList =
            initList.Expressions.Count == 0
                // Empty ObjectInitializerExpression (e.g. "{ }") must be replaced with the
                // correct CollectionInitializerExpression kind so the syntax is valid.
                ? SyntaxFactory.InitializerExpression(
                    SyntaxKind.CollectionInitializerExpression,
                    SyntaxFactory.SeparatedList(missingEntries)
                )
                : initList.WithExpressions(initList.Expressions.AddRange(missingEntries));

        return document.WithSyntaxRoot(root.ReplaceNode(initList, updatedInitList));
    }

    private static async Task<SyntaxNode> GetSyntaxRootAsync(
        Document document,
        CancellationToken cancellationToken
    )
    {
        return await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"Document '{document.FilePath}' has no syntax root, but C# documents always have one."
            );
    }

    private static IEnumerable<ExpressionSyntax> CreateInitializerEntries(
        IEnumerable<IFieldSymbol> fields,
        EntryStyle entryStyle
    )
    {
        return fields.Select(field =>
        {
            var keyExpression = MakeMemberAccess(field);
            var valueExpression = MakeEmptyString();

            return entryStyle switch
            {
                EntryStyle.Indexer => (ExpressionSyntax)
                    SyntaxFactory.AssignmentExpression(
                        SyntaxKind.SimpleAssignmentExpression,
                        SyntaxFactory.ImplicitElementAccess(
                            SyntaxFactory.BracketedArgumentList(
                                SyntaxFactory.SingletonSeparatedList(
                                    SyntaxFactory.Argument(keyExpression)
                                )
                            )
                        ),
                        valueExpression
                    ),
                EntryStyle.CollectionInitializer => SyntaxFactory.InitializerExpression(
                    SyntaxKind.ComplexElementInitializerExpression,
                    SyntaxFactory.SeparatedList<ExpressionSyntax>(
                        new SyntaxNodeOrToken[]
                        {
                            keyExpression,
                            SyntaxFactory.Token(SyntaxKind.CommaToken),
                            valueExpression,
                        }
                    )
                ),
                _ => throw new InvalidOperationException($"Unhandled entry style {entryStyle}."),
            };
        });
    }

    private static InitializerExpressionSyntax CreateInlineInitializerExpression(
        IEnumerable<ExpressionSyntax> entries
    ) =>
        SyntaxFactory.InitializerExpression(
            SyntaxKind.CollectionInitializerExpression,
            SyntaxFactory.SeparatedList<ExpressionSyntax>().AddRange(entries)
        );

    private static MemberAccessExpressionSyntax MakeMemberAccess(IFieldSymbol field) =>
        SyntaxFactory.MemberAccessExpression(
            SyntaxKind.SimpleMemberAccessExpression,
            SyntaxFactory.IdentifierName(field.ContainingType.Name),
            SyntaxFactory.IdentifierName(field.Name)
        );

    private static LiteralExpressionSyntax MakeEmptyString() =>
        SyntaxFactory.LiteralExpression(
            SyntaxKind.StringLiteralExpression,
            SyntaxFactory.Literal("")
        );
}
