using Verify = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixVerifier<
    ExhaustiveDictionary.EnumDictionaryAnalyzer,
    ExhaustiveDictionary.AddMissingEnumValuesCodeFixProvider,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier
>;

namespace ExhaustiveDictionary.Tests;

public sealed partial class AnalyzerTests
{
    [TestMethod]
    public async Task ReportsMissingValuesForEveryVariableInAFieldDeclaration()
    {
        var expectedFirst = Verify
            .Diagnostic(EnumDictionaryAnalyzer.ExhaustiveRule)
            .WithSpan(11, 38, 11, 43)
            .WithArguments("First", "Color.Green, Color.Blue");
        var expectedSecond = Verify
            .Diagnostic(EnumDictionaryAnalyzer.ExhaustiveRule)
            .WithSpan(12, 9, 12, 15)
            .WithArguments("Second", "Color.Red, Color.Blue");

        await TestAnalyzer(
            @"
using System;
using System.Collections.Generic;
using ExhaustiveDictionary;

public static class Program
{
    enum Color { Red, Green, Blue };

    [Exhaustive]
    static Dictionary<Color, string> First = new() { { Color.Red, """" } },
        Second = new() { { Color.Green, """" } };
}
",
            expectedFirst,
            expectedSecond
        );
    }
}
