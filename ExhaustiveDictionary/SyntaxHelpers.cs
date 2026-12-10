using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExhaustiveDictionary;

public static class SyntaxHelpers
{
    /// <summary>
    /// Finds the key type through the dictionary interface the type implements, since a type
    /// deriving from a dictionary, such as <c>class ColorMap : Dictionary&lt;Color, string&gt;</c>,
    /// has no type arguments of its own.
    /// </summary>
    public static ITypeSymbol? GetDictionaryKeyType(ITypeSymbol type)
    {
        return new[] { type }
            .Concat(type.AllInterfaces)
            .OfType<INamedTypeSymbol>()
            .FirstOrDefault(candidate =>
                candidate.OriginalDefinition.ToString()
                    is "System.Collections.Generic.IDictionary<TKey, TValue>"
                        or "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>"
            )
            ?.TypeArguments[0];
    }

    public static InitializerExpressionSyntax? ExtractInitializerList(
        EqualsValueClauseSyntax? initializer
    )
    {
        if (initializer is null)
            return null;

        return ExtractFromExpression(initializer.Value);
    }

    private static InitializerExpressionSyntax? ExtractFromExpression(ExpressionSyntax expression)
    {
        return expression switch
        {
            ImplicitObjectCreationExpressionSyntax implicitCreation => implicitCreation.Initializer,
            ObjectCreationExpressionSyntax creation => creation.Initializer,
            // Unwrap chained method calls like .ToFrozenDictionary() / .ToImmutableDictionary()
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax memberAccess } =>
                ExtractFromExpression(memberAccess.Expression),
            _ => null,
        };
    }

    public static List<object> GetProvidedKeys(
        InitializerExpressionSyntax initList,
        SemanticModel semanticModel,
        CancellationToken cancellationToken
    )
    {
        var collectionInitializerKeys = initList
            .Expressions.OfType<InitializerExpressionSyntax>()
            .SelectMany(entry => entry.Expressions.OfType<MemberAccessExpressionSyntax>().Take(1));

        var indexerKeys = initList
            .Expressions.OfType<AssignmentExpressionSyntax>()
            .Select(assignment => assignment.Left)
            .OfType<ImplicitElementAccessSyntax>()
            .SelectMany(elementAccess => elementAccess.ArgumentList.Arguments)
            .Select(argument => argument.Expression);

        return collectionInitializerKeys
            .Concat(indexerKeys)
            .Select(key => semanticModel.GetConstantValue(key, cancellationToken))
            .Where(constant => constant.HasValue)
            .Select(constant => constant.Value)
            .OfType<object>()
            .ToList();
    }
}
