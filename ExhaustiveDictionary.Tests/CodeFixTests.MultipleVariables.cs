using Verify = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixVerifier<
    ExhaustiveDictionary.EnumDictionaryAnalyzer,
    ExhaustiveDictionary.AddMissingEnumValuesCodeFixProvider,
    Microsoft.CodeAnalysis.Testing.DefaultVerifier
>;

namespace ExhaustiveDictionary.Tests;

public sealed partial class CodeFixTests
{
    [TestMethod]
    public async Task AddsMissingEnumValuesToTheReportedVariableOnly()
    {
        var expected = Verify
            .Diagnostic(EnumDictionaryAnalyzer.ExhaustiveRule)
            .WithSpan(11, 38, 11, 43)
            .WithArguments("First", "Color.Red, Color.Green");

        await TestCodeFix(
            @"
using System;
using System.Collections.Generic;
using ExhaustiveDictionary;

public static class Program
{
    enum Color { Red, Green };

    [Exhaustive]
    static Dictionary<Color, string> First,
        Second = new() { { Color.Red, """" }, { Color.Green, """" } };
}
",
            expected,
            @"
using System;
using System.Collections.Generic;
using ExhaustiveDictionary;

public static class Program
{
    enum Color { Red, Green };

    [Exhaustive]
    static Dictionary<Color, string> First = new()
    {
        {
            Color.Red,
            """"
        },
        {
            Color.Green,
            """"
        }
    },
        Second = new() { { Color.Red, """" }, { Color.Green, """" } };
}
"
        );
    }

    [TestMethod]
    public async Task AddsMissingEnumValuesToTypeDerivedFromDictionary()
    {
        var expected = Verify
            .Diagnostic(EnumDictionaryAnalyzer.ExhaustiveRule)
            .WithSpan(13, 21, 13, 31)
            .WithArguments("ColorToHex", "Color.Green");

        await TestCodeFix(
            @"
using System;
using System.Collections.Generic;
using ExhaustiveDictionary;

public static class Program
{
    enum Color { Red, Green };

    class ColorMap : Dictionary<Color, string> { }

    [Exhaustive]
    static ColorMap ColorToHex = new() { { Color.Red, """" } };
}
",
            expected,
            @"
using System;
using System.Collections.Generic;
using ExhaustiveDictionary;

public static class Program
{
    enum Color { Red, Green };

    class ColorMap : Dictionary<Color, string> { }

    [Exhaustive]
    static ColorMap ColorToHex = new() { { Color.Red, """" }, { Color.Green, """" } };
}
"
        );
    }
}
