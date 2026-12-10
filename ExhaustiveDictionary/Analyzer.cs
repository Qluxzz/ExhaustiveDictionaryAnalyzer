using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ExhaustiveDictionary;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class EnumDictionaryAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor ExhaustiveRule = new(
        "EXHAUSTIVEDICT0001",
        "Dictionary with [Exhaustive] attribute must define values for all Enum keys",
        "Dictionary '{0}' need to define values for the following keys: {1}",
        "Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    public static readonly DiagnosticDescriptor DuplicatedEntryRule = new(
        "EXHAUSTIVEDICT0002",
        "Dictionary with [Exhaustive] attribute must define values for all Enum keys",
        "Dictionary '{0}' has duplicated values for keys: {1}",
        "Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    public static readonly DiagnosticDescriptor NotApplicableRule = new(
        "EXHAUSTIVEDICT0003",
        "The [Exhaustive] attribute can only be used on a Dictionary where the key is an Enum",
        messageFormat: "The [Exhaustive] attribute can only be used on a Dictionary where the key is an Enum",
        category: "Usage",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(ExhaustiveRule, DuplicatedEntryRule, NotApplicableRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            AnalyzeDictionaryInitializer,
            SyntaxKind.FieldDeclaration,
            SyntaxKind.PropertyDeclaration
        );
    }

    private static void AnalyzeDictionaryInitializer(SyntaxNodeAnalysisContext context)
    {
        var node = context.Node;
        var (typeSyntax, declarations) = node switch
        {
            FieldDeclarationSyntax field => (
                field.Declaration.Type,
                field
                    .Declaration.Variables.Select(variable =>
                        (variable.Identifier, variable.Initializer)
                    )
                    .ToList()
            ),
            PropertyDeclarationSyntax property => (
                property.Type,
                [(property.Identifier, property.Initializer)]
            ),
            // Initialize only registers this action for field and property declarations.
            _ => throw new InvalidOperationException(
                $"{nameof(AnalyzeDictionaryInitializer)} was registered for {node.Kind()}, but only handles field and property declarations."
            ),
        };

        if (
            !node.ChildNodes()
                .OfType<AttributeListSyntax>()
                .SelectMany(x => x.Attributes)
                .Any(attribute =>
                {
                    return context
                            .SemanticModel.GetSymbolInfo(attribute, context.CancellationToken)
                            .Symbol
                            is IMethodSymbol attributeConstructor
                        && attributeConstructor.ContainingType.ToString()
                            == "ExhaustiveDictionary.ExhaustiveAttribute";
                })
        )
            return;

        var declaredType = context
            .SemanticModel.GetTypeInfo(typeSyntax, context.CancellationToken)
            .Type;

        if (
            declaredType is null
            || SyntaxHelpers.GetDictionaryKeyType(declaredType)
                is not { TypeKind: TypeKind.Enum } keyType
        )
        {
            foreach (var (identifier, _) in declarations)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(NotApplicableRule, identifier.GetLocation())
                );
            }
            return;
        }

        var enumValues = keyType
            .GetMembers()
            .OfType<IFieldSymbol>()
            .Where(f => f.HasConstantValue)
            .ToList();

        foreach (var (identifier, initializer) in declarations)
        {
            AnalyzeDeclaration(context, identifier, initializer, enumValues);
        }
    }

    private static void AnalyzeDeclaration(
        SyntaxNodeAnalysisContext context,
        SyntaxToken identifier,
        EqualsValueClauseSyntax? initializer,
        List<IFieldSymbol> enumValues
    )
    {
        var initList = SyntaxHelpers.ExtractInitializerList(initializer);

        if (initList is null || initList.Expressions.Count == 0)
        {
            var diagnostic = Diagnostic.Create(
                ExhaustiveRule,
                identifier.GetLocation(),
                identifier.ValueText,
                string.Join(", ", enumValues.Select(FormatEnumName))
            );
            context.ReportDiagnostic(diagnostic);
            return;
        }

        var providedKeys = SyntaxHelpers.GetProvidedKeys(
            initList,
            context.SemanticModel,
            context.CancellationToken
        );

        var duplicatedKeys = enumValues
            .Where(x => providedKeys.Count(key => Equals(key, x.ConstantValue)) > 1)
            .Select(FormatEnumName)
            .ToList();

        if (duplicatedKeys.Count > 0)
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    DuplicatedEntryRule,
                    identifier.GetLocation(),
                    identifier.ValueText,
                    string.Join(", ", duplicatedKeys)
                )
            );
        }

        var missingKeys = enumValues
            .Where(x => !providedKeys.Any(key => Equals(key, x.ConstantValue)))
            .Select(FormatEnumName)
            .ToList();

        if (missingKeys.Count > 0)
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    ExhaustiveRule,
                    identifier.GetLocation(),
                    identifier.ValueText,
                    string.Join(", ", missingKeys)
                )
            );
        }
    }

    private static string FormatEnumName(IFieldSymbol enumValue)
    {
        var parts = enumValue.OriginalDefinition.ToString().Split('.');

        return string.Join(".", parts[parts.Length - 2], parts[parts.Length - 1]);
    }
}
