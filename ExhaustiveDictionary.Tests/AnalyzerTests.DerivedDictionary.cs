using Verify = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixVerifier<
    ExhaustiveDictionary.EnumDictionaryAnalyzer,
    ExhaustiveDictionary.AddMissingEnumValuesCodeFixProvider,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier
>;

namespace ExhaustiveDictionary.Tests;

public sealed partial class AnalyzerTests
{
    [TestMethod]
    public async Task ReportsMissingValuesInNonGenericTypeDerivedFromDictionary()
    {
        var expected = Verify
            .Diagnostic(EnumDictionaryAnalyzer.ExhaustiveRule)
            .WithSpan(13, 21, 13, 31)
            .WithArguments("ColorToHex", "Color.Green, Color.Blue");

        await TestAnalyzer(
            @"
using System;
using System.Collections.Generic;
using ExhaustiveDictionary;

public static class Program
{
    enum Color { Red, Green, Blue };

    class ColorMap : Dictionary<Color, string> { }

    [Exhaustive]
    static ColorMap ColorToHex = new() { { Color.Red, """" } };
}
",
            expected
        );
    }

    [TestMethod]
    public async Task ReportsErrorIfAttributeUsedOnTypeDerivedFromDictionaryWithNoEnumAsKey()
    {
        var expected = Verify
            .Diagnostic(EnumDictionaryAnalyzer.NotApplicableRule)
            .WithSpan(11, 20, 11, 27);

        await TestAnalyzer(
            @"
using System;
using System.Collections.Generic;
using ExhaustiveDictionary;

public static class Program
{
    class NameMap : Dictionary<string, string> { }

    [Exhaustive]
    static NameMap Mapping = new() { { ""a"", """" } };
}
",
            expected
        );
    }
}
