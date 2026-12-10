using System.Reflection;

namespace ExhaustiveDictionary.Tests;

[TestClass]
public sealed class CompilerCompatibilityTests
{
    // Roslyn 5.0 shipped with the .NET 10.0.100 SDK. A compiler older than the Roslyn version an
    // analyzer references skips the analyzer with only warning CS9057, so users would silently
    // lose the checks. See the comment on Microsoft.CodeAnalysis.CSharp in Directory.Packages.props.
    private static readonly Version _oldestSupportedRoslyn = new(5, 0, 0, 0);

    [TestMethod]
    public void ShippedAssembliesDoNotRequireANewerCompilerThanTheOldestSupportedSdk()
    {
        Assembly[] shippedAssemblies =
        [
            typeof(EnumDictionaryAnalyzer).Assembly,
            typeof(AddMissingEnumValuesCodeFixProvider).Assembly,
        ];

        var roslynReferences = shippedAssemblies
            .SelectMany(assembly =>
                assembly
                    .GetReferencedAssemblies()
                    .Where(reference =>
                        reference.Name?.StartsWith(
                            "Microsoft.CodeAnalysis",
                            StringComparison.Ordinal
                        ) == true
                    )
                    .Select(reference => (Assembly: assembly.GetName().Name, Reference: reference))
            )
            .ToList();

        // Guards against the rule passing without checking anything, e.g. if the references are renamed.
        Assert.IsNotEmpty(
            roslynReferences,
            "Expected the shipped assemblies to reference Microsoft.CodeAnalysis assemblies."
        );

        var violations = roslynReferences
            .Where(x => x.Reference.Version is null || x.Reference.Version > _oldestSupportedRoslyn)
            .Select(x => $"{x.Assembly} references {x.Reference.Name} {x.Reference.Version}")
            .ToList();

        Assert.IsEmpty(
            violations,
            $"""
            The shipped analyzer must not reference a Roslyn version newer than {_oldestSupportedRoslyn},
            or it will silently not load for users on an older .NET SDK or Visual Studio:
            {string.Join(Environment.NewLine, violations)}
            Keep Microsoft.CodeAnalysis.CSharp and Microsoft.CodeAnalysis.CSharp.Workspaces at 5.0.0 in
            Directory.Packages.props. If the analyzer really needs a newer Roslyn API, raise both this
            version and the packages together, and release it as at least a minor version.
            """
        );
    }
}
