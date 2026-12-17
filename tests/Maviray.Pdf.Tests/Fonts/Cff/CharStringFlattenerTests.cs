using System.Text;
using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// Building a glyph's program with its subroutines written in (P3 CFF fonts spec, CF-02; P3.24 plan, rulings 11 to 14
// and 16). Unless a test says otherwise, the program under test is glyph 1 of a name-keyed table with widths 0 and 0,
// its advance is 0, and the budget is one glyph's.
public sealed class CharStringFlattenerTests
{
    public static TheoryData<bool, int, int, int?> Biases
    {
        get
        {
            var data = new TheoryData<bool, int, int, int?>();
            (int Count, int Index, int? Bias)[] cases =
            [
                (1239, -107, null), (1239, 1131, null), (1239, -108, 107), (1239, 1132, 107),
                (1240, -1131, null), (1240, 108, null), (1240, -1132, 1131), (1240, 109, 1131),
                (33899, -1131, null), (33899, 32767, null), (33899, -1132, 1131),
                (33900, -32768, null), (33900, 1131, null), (33900, 1132, 32768),
            ];
            foreach (var local in new[] { true, false })
            {
                foreach (var (count, index, bias) in cases)
                {
                    data.Add(local, count, index, bias);
                }
            }

            return data;
        }
    }

    public static TheoryData<string, int> ComputingOperators => new()
    {
        { "and", 3 }, { "or", 4 }, { "not", 5 }, { "abs", 9 }, { "add", 10 }, { "sub", 11 }, { "div", 12 },
        { "neg", 14 }, { "eq", 15 }, { "drop", 18 }, { "put", 20 }, { "get", 21 }, { "ifelse", 22 },
        { "random", 23 }, { "mul", 24 }, { "sqrt", 26 }, { "dup", 27 }, { "exch", 28 }, { "index", 29 },
        { "roll", 30 },
    };

    [Fact]
    public void SubroutinesAreWrittenIn()
    {
        var cff = Table(
            "10 20 rmoveto -107 callsubr -107 callgsubr endchar",
            b => b.LocalSubrs(0, Of("30 40 rlineto return")).GlobalSubrs(Of("50 60 rlineto return")));

        AssertProgram("10 20 rmoveto 30 40 rlineto 50 60 rlineto endchar", Flatten(cff));
    }

    [Fact]
    public void OperandsAreCopiedAsWritten() =>
        AssertProgram("0x1C 0x00 0x0A 20 rmoveto endchar", Flatten(Table("0x1C 0x00 0x0A 20 rmoveto endchar")));

    [Fact]
    public void OperandsCarryIntoAndOutOfASubroutine()
    {
        var cff = Table("10 20 -107 callsubr 6 rlineto endchar", b => b.LocalSubrs(0, Of("rmoveto 5 return")));

        AssertProgram("10 20 rmoveto 5 6 rlineto endchar", Flatten(cff));
    }

    [Fact]
    public void EndcharInASubroutineEndsTheGlyph()
    {
        var cff = Table("10 20 rmoveto -107 callsubr", b => b.LocalSubrs(0, Of("30 40 rlineto endchar")));

        AssertProgram("10 20 rmoveto 30 40 rlineto endchar", Flatten(cff));
    }

    [Fact]
    public void ASubroutineThatEndsWithoutReturnReturns()
    {
        var cff = Table("10 20 rmoveto -107 callsubr endchar", b => b.LocalSubrs(0, Of("30 40 rlineto")));

        AssertProgram("10 20 rmoveto 30 40 rlineto endchar", Flatten(cff));
    }

    [Theory]
    [MemberData(nameof(Biases))]
    public void TheBiasFollowsTheCount(bool local, int count, int index, int? bias)
    {
        var subrs = Enumerable.Repeat(Of("return"), count).ToArray();
        var call = local ? "callsubr" : "callgsubr";
        var cff = Table($"10 20 rmoveto {index} {call} endchar", b => _ = local ? b.LocalSubrs(0, subrs) : b.GlobalSubrs(subrs));

        if (bias is { } value)
        {
            var kind = local ? "local" : "global";
            AssertDamage(
                $"calls {kind} subroutine {index}, which the bias of {value} makes {index + value}, outside 0 to {count - 1}",
                () => Flatten(cff));
        }
        else
        {
            AssertProgram("10 20 rmoveto endchar", Flatten(cff));
        }
    }

    [Fact]
    public void CallsWithoutSubroutinesAreDamage()
    {
        AssertDamage("calls a local subroutine, and its Font DICT has none", () => Flatten(Table("-107 callsubr endchar")));
        AssertDamage("calls a global subroutine, and the font has none", () => Flatten(Table("-107 callgsubr endchar")));
    }

    [Fact]
    public void ASubroutineIndexMustBeAWholeNumber()
    {
        void WithSubrs(TestCffBuilder b) => b.LocalSubrs(0, Of("return"));

        AssertDamage(
            "calls a subroutine with an index that isn't a whole number",
            () => Flatten(Table("0.5 callsubr endchar", WithSubrs)));
        AssertDamage("calls a subroutine with no index", () => Flatten(Table("callsubr endchar", WithSubrs)));
    }

    [Fact]
    public void NestingTenDeepIsRead()
    {
        static void Nested(TestCffBuilder b, int count) => b.LocalSubrs(
            0,
            [.. Enumerable.Range(0, count).Select(i => i < count - 1 ? Of($"{i + 1 - 107} callsubr return") : Of("return"))]);

        AssertProgram("10 20 rmoveto endchar", Flatten(Table("10 20 rmoveto -107 callsubr endchar", b => Nested(b, 10))));
        AssertDamage(
            "nests subroutines 11 deep, more than 10",
            () => Flatten(Table("10 20 rmoveto -107 callsubr endchar", b => Nested(b, 11))));
    }

    [Fact]
    public void AReturnOutsideASubroutineIsDamage() =>
        AssertDamage("returns outside a subroutine", () => Flatten(Table("10 20 rmoveto return")));

    [Fact]
    public void AProgramWithoutEndcharIsDamage() =>
        AssertDamage("ends without endchar", () => Flatten(Table("10 20 rmoveto")));

    [Fact]
    public void AnOperandPastTheEndIsDamage() =>
        AssertDamage("runs past its end", () => Flatten(Table("10 20 rmoveto 0x1C 0x00")));

    [Fact]
    public void EachGlyphUsesItsFontDictsSubroutinesAndWidths()
    {
        var program = Of("0 0 rmoveto -107 callsubr endchar");
        var builder = new TestCffBuilder().CidKeyed(2).ClearGlyphs()
            .Glyph(Of("endchar"))
            .Glyph(program, fontDict: 0)
            .Glyph(program, fontDict: 1)
            .LocalSubrs(0, Of("1 1 rlineto return"))
            .LocalSubrs(1, Of("2 2 rlineto return"))
            .Widths(0, 500, 0)
            .Widths(1, 400, 100);
        var cff = CffTable.Read(builder.Build().Data, 3);

        AssertProgram("600 0 0 rmoveto 1 1 rlineto endchar", Flatten(cff, 1, 600));
        AssertProgram("500 0 0 rmoveto 2 2 rlineto endchar", Flatten(cff, 2, 600));
    }

    [Fact]
    public void TheWidthIsTheAdvance()
    {
        void Widths(TestCffBuilder b) => b.Widths(0, 500, 400);

        AssertProgram("200 10 20 rmoveto endchar", Flatten(Table("250 10 20 rmoveto endchar", Widths), advance: 600));
        AssertProgram("10 20 rmoveto endchar", Flatten(Table("250 10 20 rmoveto endchar", Widths), advance: 500));
        AssertProgram("200 10 20 rmoveto endchar", Flatten(Table("10 20 rmoveto endchar", Widths), advance: 600));
    }

    [Theory]
    [InlineData("50 0 10 hstem")]
    [InlineData("50 0 10 hstemhm")]
    [InlineData("50 0 10 vstem")]
    [InlineData("50 0 10 vstemhm")]
    [InlineData("50 0 10 hintmask 0x80")]
    [InlineData("50 0 10 cntrmask 0x80")]
    [InlineData("50 10 20 rmoveto")]
    [InlineData("50 10 hmoveto")]
    [InlineData("50 10 vmoveto")]
    [InlineData("50 endchar")]
    public void EachFirstOperatorCarriesTheWidth(string start)
    {
        var program = start.EndsWith("endchar", StringComparison.Ordinal) ? start : start + " endchar";

        var output = Flatten(Table(program, b => b.Widths(0, 0, -50)));

        AssertProgram(program["50 ".Length..], output);
    }

    [Fact]
    public void ARealNominalWidthWritesAFixedWidth() =>
        AssertProgram(
            "0xFF 0x00 0xC7 0x80 0x00 10 20 rmoveto endchar",
            Flatten(Table("10 20 rmoveto endchar", b => b.Widths(0, 0, 400.5)), advance: 600));

    [Fact]
    public void ASpaceIsItsWidthAndEndchar() => AssertProgram("250 endchar", Flatten(Table("endchar"), advance: 250));

    [Fact]
    public void AWidthOutsideAnOperandsRangeIsDamage() =>
        AssertDamage(
            "has a width, 600 less nominalWidthX -40000, outside a Type 2 operand's range",
            () => Flatten(Table("10 20 rmoveto endchar", b => b.Widths(0, 0, -40000)), advance: 600));

    [Fact]
    public void AnOddStemCountAfterTheWidthIsDamage() =>
        AssertDamage("gives vstem 3 operands, not pairs", () => Flatten(Table("0 10 20 hstem 1 2 3 vstem endchar")));

    [Theory]
    [InlineData(5, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(96, 12)]
    public void TheMaskLengthFollowsTheStems(int stems, int maskBytes)
    {
        var program = $"{Stems(stems)} hintmask {Mask(maskBytes)} 10 20 rmoveto endchar";

        AssertProgram(program, Flatten(Table(program)));
    }

    // In the second program the two vstems make nine stems, so the mask takes two bytes; counted without them, its
    // second byte, 0x00, would be read as a reserved operator.
    [Theory]
    [InlineData("0 10 hstem 0 10 20 10 hintmask 0xE0 10 20 rmoveto endchar")]
    [InlineData("0 10 0 10 0 10 0 10 hstem 0 10 0 10 0 10 vstem 0 10 20 10 hintmask 0xFF 0x00 10 20 rmoveto endchar")]
    public void OperandsBeforeTheFirstMaskAreItsVstems(string program) => AssertProgram(program, Flatten(Table(program)));

    [Fact]
    public void AMaskInASubroutineReadsItsBytesThere()
    {
        var cff = Table("0 10 20 10 hstem -107 callsubr endchar", b => b.LocalSubrs(0, Of("hintmask 0xC0 10 20 rmoveto return")));

        AssertProgram("0 10 20 10 hstem hintmask 0xC0 10 20 rmoveto endchar", Flatten(cff));
    }

    [Fact]
    public void CntrmaskSetsTheLengthToo()
    {
        const string program = "0 10 20 10 hstem cntrmask 0xC0 hintmask 0x80 10 20 rmoveto endchar";

        AssertProgram(program, Flatten(Table(program)));
    }

    [Fact]
    public void StemsAfterTheFirstMaskAreDamage() =>
        AssertDamage(
            "declares stems after its first hintmask or cntrmask",
            () => Flatten(Table("0 10 hstem hintmask 0x80 0 10 vstem endchar")));

    [Fact]
    public void OperandsBeforeALaterMaskAreDamage() =>
        AssertDamage(
            "gives operands to a hintmask after the first",
            () => Flatten(Table("0 10 hstem hintmask 0x80 10 20 hintmask 0x80 endchar")));

    [Fact]
    public void AMaskPastTheEndIsDamage() =>
        AssertDamage("runs past its end", () => Flatten(Table($"{Stems(9)} hintmask 0xFF")));

    [Fact]
    public void NinetySixStemsAreRead()
    {
        var program = $"{Stems(96)} 10 20 rmoveto endchar";

        AssertProgram(program, Flatten(Table(program)));
        AssertDamage("declares 97 stems, more than 96", () => Flatten(Table($"{Stems(97)} 10 20 rmoveto endchar")));
    }

    [Fact]
    public void FortyEightOperandsAreRead()
    {
        var program = $"0 0 rmoveto {Ones(48)} rlineto endchar";

        AssertProgram(program, Flatten(Table(program)));
        AssertDamage("has more than 48 operands", () => Flatten(Table($"0 0 rmoveto {Ones(49)} rlineto endchar")));
    }

    [Fact]
    public void AProgramOfTheLargestLengthIsRead()
    {
        // 3 + 21 * 3,000 + 2,531 + 1 bytes are written: 65,535. A last hlineto of two operands writes one more.
        static CffTable Largest(string last) => Table(
            $"0 0 rmoveto {Repeat("-107 callsubr", 21)} -106 callsubr endchar",
            b => b.LocalSubrs(0, Of($"{Repeat("1 1 rlineto", 1000)} return"), Of($"{Repeat("1 1 rlineto", 843)} {last} return")));

        Assert.Equal(65535, Flatten(Largest("1 hlineto")).Length);
        AssertDamage("is more than 65,535 bytes with its subroutines written in", () => Flatten(Largest("1 1 hlineto")));
    }

    [Fact]
    public void AGlyphThatReadsTheMostIsRead()
    {
        // The program's 266 bytes, 130 calls of 2,001 bytes and one of 1,748 read 262,144. A return makes it 262,145.
        static CffTable Most(string last) => Table(
            $"0 0 rmoveto {Repeat("-107 callsubr", 130)} -106 callsubr endchar",
            b => b.LocalSubrs(0, Of($"{Repeat("dotsection", 1000)} return"), Of($"{Repeat("dotsection", 874)}{last}")));

        AssertProgram("0 0 rmoveto endchar", Flatten(Most("")));
        AssertDamage("reads more than 262,144 bytes with its subroutines", () => Flatten(Most(" return")));
    }

    [Theory]
    [MemberData(nameof(ComputingOperators))]
    public void EachComputingOperatorIsRefused(string name, int code)
    {
        var cff = Table($"10 20 rmoveto 1 2 {name} endchar");

        var error = Assert.Throws<NotSupportedException>(() => Flatten(cff));

        Assert.Equal(
            $"The 'CFF ' table has glyph 1, whose program uses '{name}' (12 {code}), an operator that computes values, which isn't supported.",
            error.Message);
    }

    [Theory]
    [InlineData("op0", "0")]
    [InlineData("op2", "2")]
    [InlineData("op9", "9")]
    [InlineData("op13", "13")]
    [InlineData("op15", "15")]
    [InlineData("op16", "16")]
    [InlineData("op17", "17")]
    [InlineData("esc1", "12 1")]
    [InlineData("esc2", "12 2")]
    [InlineData("esc6", "12 6")]
    [InlineData("esc7", "12 7")]
    [InlineData("esc8", "12 8")]
    [InlineData("esc13", "12 13")]
    [InlineData("esc16", "12 16")]
    [InlineData("esc17", "12 17")]
    [InlineData("esc19", "12 19")]
    [InlineData("esc25", "12 25")]
    [InlineData("esc31", "12 31")]
    [InlineData("esc32", "12 32")]
    [InlineData("esc33", "12 33")]
    [InlineData("esc38", "12 38")]
    [InlineData("esc255", "12 255")]
    public void EachReservedOperatorIsDamage(string token, string code) =>
        AssertDamage($"uses the reserved operator {code}", () => Flatten(Table($"10 20 rmoveto {token} endchar")));

    [Fact]
    public void DotsectionIsDropped()
    {
        AssertProgram("10 20 rmoveto 5 5 rlineto endchar", Flatten(Table("10 20 rmoveto dotsection 5 5 rlineto endchar")));
        AssertDamage("gives dotsection operands", () => Flatten(Table("10 20 rmoveto 5 dotsection endchar")));
    }

    [Theory]
    [InlineData("1 2 3 4 5 6 7 8 9 10 11 12 50 flex")]
    [InlineData("1 2 3 4 5 6 7 hflex")]
    [InlineData("1 2 3 4 5 6 7 8 9 hflex1")]
    [InlineData("1 2 3 4 5 6 7 8 9 10 11 flex1")]
    public void FlexOperatorsAreCopied(string flex)
    {
        var program = $"0 0 rmoveto {flex} endchar";

        AssertProgram(program, Flatten(Table(program)));
    }

    [Fact]
    public void EndcharWithTwoOperandsIsDamage() =>
        AssertDamage("gives endchar 2 operands, not 0 or 4", () => Flatten(Table("1 2 endchar")));

    private static byte[] Of(string program) => TestCharString.Of(program);

    // A name-keyed table of two glyphs, .notdef and the program under test.
    private static CffTable Table(string program, Action<TestCffBuilder>? setUp = null)
    {
        var builder = new TestCffBuilder().ClearGlyphs().Glyph(Of("endchar")).Glyph(Of(program), 1);
        setUp?.Invoke(builder);
        return CffTable.Read(builder.Build().Data, 2);
    }

    private static byte[] Flatten(CffTable cff, ushort glyph = 1, int advance = 0) =>
        CharStringFlattener.Flatten(cff, glyph, advance, CharStringFlattener.BudgetFor(cff, 1));

    private static void AssertProgram(string expected, byte[] actual) =>
        Assert.Equal(Convert.ToHexString(Of(expected)), Convert.ToHexString(actual));

    private static void AssertDamage(string problem, Action flatten)
    {
        var error = Assert.Throws<InvalidDataException>(flatten);

        Assert.Equal($"The 'CFF ' table has glyph 1, whose program {problem}.", error.Message);
    }

    private static string Repeat(string tokens, int count) => string.Join(' ', Enumerable.Repeat(tokens, count));

    private static string Ones(int count) => Repeat("1", count);

    private static string Mask(int bytes) => Repeat("0xFF", bytes);

    // Stems from hstem, then vstem, in operators of at most 24 stems (48 operands).
    private static string Stems(int count)
    {
        var text = new StringBuilder();
        var horizontal = (count + 1) / 2;
        foreach (var (op, stems) in new[] { ("hstem", horizontal), ("vstem", count - horizontal) })
        {
            for (var left = stems; left > 0; left -= 24)
            {
                text.Append(Repeat("0 10", Math.Min(left, 24))).Append(' ').Append(op).Append(' ');
            }
        }

        return text.ToString().TrimEnd();
    }
}
