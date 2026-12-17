using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;

namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// Builds a glyph's Type 2 program with its subroutines written in, so it stands alone in an embedded font (spec CF-02;
/// P3.24 plan, rulings 11 to 14 and 16). It walks the program's bytes once: each operator is written with its operands
/// as the source has them, calls, returns and <c>dotsection</c> are dropped, and the glyph's <c>hmtx</c> advance is
/// written first as its width. An accented glyph, <c>endchar</c> with four operands, is written as its own path, then
/// its base's and its accent's, without hints (ruling 15). A damaged program throws <see cref="InvalidDataException"/>,
/// and one that computes values <see cref="NotSupportedException"/>, each naming the glyph. Its state lives in the call,
/// so programs may be built on many threads at once.
/// </summary>
internal sealed class CharStringFlattener
{
    /// <summary>The operands a program may stack before an operator.</summary>
    public const int MaxOperands = 48;

    /// <summary>The stems a program may declare.</summary>
    public const int MaxStems = 96;

    /// <summary>The bytes a program may have with its subroutines written in.</summary>
    public const int MaxLength = 65535;

    /// <summary>The bytes a glyph may read: its program's, and each subroutine's each time it is called.</summary>
    public const int MaxReads = 262144;

    /// <summary>How deep subroutines may nest; the glyph's own program is depth 0.</summary>
    public const int MaxDepth = 10;

    private const int Hstem = 1;
    private const int Vstem = 3;
    private const int Vmoveto = 4;
    private const int Callsubr = 10;
    private const int Return = 11;
    private const int Escape = 12;
    private const int Endchar = 14;
    private const int Hstemhm = 18;
    private const int Hintmask = 19;
    private const int Cntrmask = 20;
    private const int Rmoveto = 21;
    private const int Hmoveto = 22;
    private const int Vstemhm = 23;
    private const int Callgsubr = 29;
    private const int Dotsection = 0x0C00;
    private const long One = 65536;

    private static readonly Dictionary<int, string> ComputingOperators = new()
    {
        [0x0C03] = "and", [0x0C04] = "or", [0x0C05] = "not", [0x0C09] = "abs", [0x0C0A] = "add", [0x0C0B] = "sub",
        [0x0C0C] = "div", [0x0C0E] = "neg", [0x0C0F] = "eq", [0x0C12] = "drop", [0x0C14] = "put", [0x0C15] = "get",
        [0x0C16] = "ifelse", [0x0C17] = "random", [0x0C18] = "mul", [0x0C1A] = "sqrt", [0x0C1B] = "dup",
        [0x0C1C] = "exch", [0x0C1D] = "index", [0x0C1E] = "roll",
    };

    private readonly CffTable _cff;
    private readonly ushort _glyph;
    private readonly CffFontDict _fontDict;
    private readonly ReadBudget _budget;
    private readonly ArrayBufferWriter<byte> _output = new();
    private readonly CharStringOperand[] _stack = new CharStringOperand[MaxOperands];
    private readonly Type2PathTracker _tracker = new();
    private readonly List<(int Start, int Length)> _hints = [];
    private (ushort Glyph, long X, long Y)? _component;
    private bool _moved;
    private int _count;
    private int _stems;
    private int _maskLength = -1;
    private bool _widthSettled;
    private long _reads;
    private bool _ended;

    private CharStringFlattener(CffTable cff, ushort glyph, ReadBudget budget)
    {
        _cff = cff;
        _glyph = glyph;
        _fontDict = cff.FontDictOf(glyph);
        _budget = budget;
    }

    /// <summary>
    /// The budget for one call that builds <paramref name="glyphs"/> programs: 16 entries for each byte of the table,
    /// 1,024 for each glyph, and 262,144 more (P3.24 plan, ruling 12).
    /// </summary>
    public static ReadBudget BudgetFor(CffTable cff, int glyphs) =>
        new((16L * cff.Data.Length) + (1024L * glyphs) + MaxReads);

    /// <summary>The program of <paramref name="glyph"/>, whose advance is <paramref name="advance"/>, standing alone.</summary>
    /// <param name="cff">The font's <c>CFF </c> table.</param>
    /// <param name="glyph">The glyph, which the table has.</param>
    /// <param name="advance">The glyph's advance in <c>hmtx</c>, written as its width.</param>
    /// <param name="budget">The call's budget, which every byte read is spent from.</param>
    /// <exception cref="InvalidDataException">The program is damaged, or the budget runs out.</exception>
    /// <exception cref="NotSupportedException">The program uses an operator that computes values.</exception>
    public static byte[] Flatten(CffTable cff, ushort glyph, int advance, ReadBudget budget)
    {
        var flattener = new CharStringFlattener(cff, glyph, budget);
        var table = new FontTableReader(cff.Data.Span, "CFF ");
        flattener.WriteWidth(table, advance);
        var (start, length) = cff.CharStrings.RangeOf(glyph);
        flattener.Read(table, length);
        flattener.Run(table, start, length, 0);
        return flattener._output.WrittenSpan.ToArray();
    }

    private static bool IsReserved(int op) => op switch
    {
        0 or 2 or 9 or 13 or 15 or 16 or 17 => true,
        Dotsection or (>= 0x0C22 and <= 0x0C25) => false,
        >= 0x0C00 => !ComputingOperators.ContainsKey(op),
        _ => false,
    };

    private static string Code(int op) => op >= 0x0C00 ? $"12 {op & 0xFF}" : op.ToString(CultureInfo.InvariantCulture);

    private static string StemName(int op) => op switch
    {
        Hstem => "hstem",
        Vstem => "vstem",
        Hstemhm => "hstemhm",
        _ => "vstemhm",
    };

    private void WriteWidth(FontTableReader table, int advance)
    {
        if (advance == _fontDict.DefaultWidth)
        {
            return;
        }

        var units = Math.Round((advance - _fontDict.NominalWidth) * One, MidpointRounding.AwayFromZero);
        if (units is < int.MinValue or > int.MaxValue)
        {
            throw Damage(table, $"has a width, {advance} less nominalWidthX {_fontDict.NominalWidth}, outside a Type 2 operand's range");
        }

        Type2Number.Write(_output, (long)units);
    }

    private void Run(FontTableReader table, int start, int length, int depth)
    {
        var program = table.Slice(start, length);
        var position = 0;
        while (position < program.Length)
        {
            var b0 = program[position];
            if (b0 == 28 || b0 >= 32)
            {
                position = Push(table, program, start, position);
                continue;
            }

            int op;
            if (b0 == Escape)
            {
                if (position + 1 >= program.Length)
                {
                    throw Damage(table, $"runs past its end");
                }

                op = 0x0C00 | program[position + 1];
                position += 2;
            }
            else
            {
                op = b0;
                position++;
            }

            switch (op)
            {
                case Callsubr or Callgsubr:
                    Call(table, op == Callsubr, depth);
                    if (_ended)
                    {
                        return;
                    }

                    break;
                case Return:
                    if (depth == 0)
                    {
                        throw Damage(table, $"returns outside a subroutine");
                    }

                    return;
                case Endchar:
                    EndChar(table);
                    _ended = true;
                    return;
                case Hstem or Vstem or Hstemhm or Vstemhm:
                    Stems(table, op);
                    break;
                case Hintmask or Cntrmask:
                    position = Mask(table, op, program, position);
                    break;
                case Dotsection:
                    if (_count > 0)
                    {
                        throw Damage(table, $"gives dotsection operands");
                    }

                    break;
                default:
                    Path(table, op);
                    break;
            }
        }

        if (depth == 0)
        {
            throw Damage(table, $"ends without endchar");
        }
    }

    // Reads the operand at position, pushes it and returns the position after it.
    private int Push(FontTableReader table, ReadOnlySpan<byte> program, int start, int position)
    {
        var b0 = program[position];
        var size = b0 switch
        {
            28 => 3,
            255 => 5,
            >= 247 => 2,
            _ => 1,
        };
        if (position + size > program.Length)
        {
            throw Damage(table, $"runs past its end");
        }

        long units = b0 switch
        {
            28 => BinaryPrimitives.ReadInt16BigEndian(program[(position + 1)..]) * One,
            255 => BinaryPrimitives.ReadInt32BigEndian(program[(position + 1)..]),
            >= 251 => (-((b0 - 251) * 256) - program[position + 1] - 108) * One,
            >= 247 => (((b0 - 247) * 256) + program[position + 1] + 108) * One,
            _ => (b0 - 139) * One,
        };
        if (_count == MaxOperands)
        {
            throw Damage(table, $"has more than {MaxOperands} operands");
        }

        _stack[_count++] = new CharStringOperand(start + position, size, units);
        return position + size;
    }

    private void Call(FontTableReader table, bool local, int depth)
    {
        if (_count == 0)
        {
            throw Damage(table, $"calls a subroutine with no index");
        }

        var operand = _stack[--_count];
        if (!operand.IsInteger)
        {
            throw Damage(table, $"calls a subroutine with an index that isn't a whole number");
        }

        var subrs = local ? _fontDict.LocalSubrs : _cff.GlobalSubrs;
        if (subrs is null || subrs.Count == 0)
        {
            throw local
                ? Damage(table, $"calls a local subroutine, and its Font DICT has none")
                : Damage(table, $"calls a global subroutine, and the font has none");
        }

        var index = (int)(operand.Units / One);
        var bias = subrs.Count < 1240 ? 107 : subrs.Count < 33900 ? 1131 : 32768;
        var biased = index + bias;
        if (biased < 0 || biased >= subrs.Count)
        {
            throw Damage(
                table,
                $"calls {(local ? "local" : "global")} subroutine {index}, which the bias of {bias} makes {biased}, outside 0 to {subrs.Count - 1}");
        }

        if (depth + 1 > MaxDepth)
        {
            throw Damage(table, $"nests subroutines {depth + 1} deep, more than {MaxDepth}");
        }

        var (start, length) = subrs.RangeOf(biased);
        Read(table, length);
        Run(table, start, length, depth + 1);
    }

    // Counts a program's bytes as read: towards the glyph's limit, and from the call's budget. Either running out names
    // the glyph, as every program's error does (CF-01).
    private void Read(FontTableReader table, int length)
    {
        _reads += length;
        if (_reads > MaxReads)
        {
            throw Damage(table, $"reads more than {MaxReads:N0} bytes with its subroutines");
        }

        if (!_budget.TrySpend(length))
        {
            throw Damage(table, $"reads past its call's budget of {_budget.Allowance:N0} bytes, which it shares with the call's other glyphs");
        }
    }

    private void EndChar(FontTableReader table)
    {
        SettleWidth(Endchar);
        if (_count == 4)
        {
            if (_component is { } component)
            {
                throw Damage(table, $"builds an accented glyph from glyph {component.Glyph}, which is accented itself");
            }

            Seac(table);
            return;
        }

        if (_count != 0)
        {
            throw Damage(table, $"gives endchar {_count} operands, not 0 or 4");
        }

        // A component's endchar ends the component; the accented glyph writes its own.
        if (_component is null)
        {
            Write(table, Endchar);
        }
    }

    // adx ady bchar achar endchar: the glyph's own path, written already, then its base at (0, 0) and its accent at
    // (adx, ady), each placed by rewriting its first move. No hints are written (ruling 15).
    private void Seac(FontTableReader table)
    {
        if (_cff.IsCidKeyed)
        {
            throw Damage(table, $"builds an accented glyph, which a CID-keyed font can't have");
        }

        var (adx, ady) = (_stack[0].Units, _stack[1].Units);
        var baseGlyph = ComponentOf(table, _stack[2]);
        var accent = ComponentOf(table, _stack[3]);
        _count = 0;
        if (_tracker.Problem is { } problem)
        {
            throw Damage(table, $"builds an accented glyph, and its own {problem}, which isn't its form");
        }

        DropHints();
        WriteComponent(table, baseGlyph, 0, 0);
        WriteComponent(table, accent, adx, ady);
        Write(table, Endchar);
    }

    // The glyph a seac code names: its SID in the standard encoding, found in the charset.
    private ushort ComponentOf(FontTableReader table, CharStringOperand code)
    {
        if (code.Units % One != 0)
        {
            throw Damage(table, $"builds an accented glyph from a code that isn't a whole number");
        }

        var value = code.Units / One;
        var sid = value is >= 0 and <= 255 ? StandardEncoding.Sid((int)value) : (ushort)0;
        if (sid == 0)
        {
            throw Damage(table, $"builds an accented glyph from code {value}, which the standard encoding doesn't map");
        }

        if (_cff.Charset is not { } charset || !charset.TryGetGlyph(sid, out var glyph))
        {
            throw Damage(table, $"builds an accented glyph from code {value}, whose glyph isn't in the font");
        }

        return glyph;
    }

    // Writes a component's path, placed at (x, y), in its own count of stems and without its width or hints.
    private void WriteComponent(FontTableReader table, ushort glyph, long x, long y)
    {
        _component = (glyph, x, y);
        (_moved, _widthSettled, _stems, _maskLength, _count, _ended) = (false, false, 0, -1, 0, false);
        var (start, length) = _cff.CharStrings.RangeOf(glyph);
        Read(table, length);
        Run(table, start, length, 0);
        _component = null;
        _ended = false;
    }

    // Removes the hints written so far, the accented glyph's own.
    private void DropHints()
    {
        if (_hints.Count == 0)
        {
            return;
        }

        var written = _output.WrittenSpan.ToArray();
        _output.ResetWrittenCount();
        var at = 0;
        foreach (var (start, length) in _hints)
        {
            _output.Write(written.AsSpan(at, start - at));
            at = start + length;
        }

        _output.Write(written.AsSpan(at));
        _hints.Clear();
    }

    private void Stems(FontTableReader table, int op)
    {
        SettleWidth(op);
        if (_maskLength >= 0)
        {
            throw Damage(table, $"declares stems after its first hintmask or cntrmask");
        }

        AddStems(table, StemName(op));
        WriteHint(table, op, []);
    }

    // Writes a mask with its bytes, and returns the position after them.
    private int Mask(FontTableReader table, int op, ReadOnlySpan<byte> program, int position)
    {
        SettleWidth(op);
        if (_maskLength < 0)
        {
            AddStems(table, "vstem");
            _maskLength = (_stems + 7) / 8;
        }
        else if (_count > 0)
        {
            throw Damage(table, $"gives operands to a {(op == Hintmask ? "hintmask" : "cntrmask")} after the first");
        }

        if (position + _maskLength > program.Length)
        {
            throw Damage(table, $"runs past its end");
        }

        WriteHint(table, op, program.Slice(position, _maskLength));
        return position + _maskLength;
    }

    private void Path(FontTableReader table, int op)
    {
        if (ComputingOperators.TryGetValue(op, out var name))
        {
            throw new NotSupportedException(
                $"The 'CFF ' table has glyph {_glyph}, whose program uses '{name}' ({Code(op)}), an operator that computes values, which isn't supported.");
        }

        if (IsReserved(op))
        {
            throw Damage(table, $"uses the reserved operator {Code(op)}");
        }

        SettleWidth(op);
        if (_component is not { } component)
        {
            Follow(op);
        }
        else if (!_moved)
        {
            Place(table, op, component);
            return;
        }
        else if (!Follow(op))
        {
            throw Damage(table, $"builds an accented glyph from glyph {component.Glyph}, whose {_tracker.Problem}, which isn't its form");
        }

        Write(table, op);
    }

    // Rewrites a component's first move as an rmoveto from the current point to the move's point, placed at the
    // component's place.
    private void Place(FontTableReader table, int op, (ushort Glyph, long X, long Y) component)
    {
        if (!Type2PathTracker.IsMove(op))
        {
            throw Damage(table, $"builds an accented glyph from glyph {component.Glyph}, which draws before its first moveto");
        }

        var (fromX, fromY) = (_tracker.X, _tracker.Y);
        if (!Follow(op))
        {
            throw Damage(table, $"builds an accented glyph from glyph {component.Glyph}, whose {_tracker.Problem}, which isn't its form");
        }

        var (x, y) = (component.X + _tracker.X - fromX, component.Y + _tracker.Y - fromY);
        var (dx, dy) = (x - fromX, y - fromY);
        if (dx is < int.MinValue or > int.MaxValue || dy is < int.MinValue or > int.MaxValue)
        {
            throw Damage(table, $"builds an accented glyph from glyph {component.Glyph}, whose first move is outside a Type 2 operand's range");
        }

        Type2Number.Write(_output, dx);
        Type2Number.Write(_output, dy);
        _count = 0;
        Write(table, Rmoveto);
        _tracker.MoveTo(x, y);
        _moved = true;
    }

    // Follows a path operator with the stacked operands.
    private bool Follow(int op)
    {
        Span<long> values = stackalloc long[MaxOperands];
        for (var i = 0; i < _count; i++)
        {
            values[i] = _stack[i].Units;
        }

        return _tracker.Follow(op, values[.._count]);
    }

    // Writes a hint operator with its operands and mask. A component's hints aren't written, and the accented glyph's
    // own are kept track of, so they can be removed.
    private void WriteHint(FontTableReader table, int op, ReadOnlySpan<byte> mask)
    {
        if (_component is not null)
        {
            _count = 0;
            return;
        }

        var start = _output.WrittenCount;
        Write(table, op);
        _output.Write(mask);
        CheckLength(table);
        _hints.Add((start, _output.WrittenCount - start));
    }

    private void AddStems(FontTableReader table, string name)
    {
        if (_count % 2 != 0)
        {
            throw Damage(table, $"gives {name} {_count} operands, not pairs");
        }

        _stems += _count / 2;
        if (_stems > MaxStems)
        {
            throw Damage(table, $"declares {_stems} stems, more than {MaxStems}");
        }
    }

    // At the first operator of all, drops the source's width: the operand one more than the operator's form takes.
    private void SettleWidth(int op)
    {
        if (_widthSettled)
        {
            return;
        }

        _widthSettled = true;
        var hasWidth = op switch
        {
            Hstem or Vstem or Hstemhm or Vstemhm or Hintmask or Cntrmask => _count % 2 == 1,
            Rmoveto => _count == 3,
            Hmoveto or Vmoveto => _count == 2,
            Endchar => _count is 1 or 5,
            _ => false,
        };
        if (hasWidth)
        {
            Array.Copy(_stack, 1, _stack, 0, _count - 1);
            _count--;
        }
    }

    // Writes the stacked operands as the source has them, then the operator, and clears the stack.
    private void Write(FontTableReader table, int op)
    {
        for (var i = 0; i < _count; i++)
        {
            _output.Write(table.Slice(_stack[i].Offset, _stack[i].Length));
        }

        _count = 0;
        var bytes = _output.GetSpan(2);
        if (op >= 0x0C00)
        {
            bytes[0] = Escape;
            bytes[1] = (byte)(op & 0xFF);
            _output.Advance(2);
        }
        else
        {
            bytes[0] = (byte)op;
            _output.Advance(1);
        }

        CheckLength(table);
    }

    private void CheckLength(FontTableReader table)
    {
        if (_output.WrittenCount > MaxLength)
        {
            throw Damage(table, $"is more than {MaxLength:N0} bytes with its subroutines written in");
        }
    }

    private InvalidDataException Damage(FontTableReader table, FormattableString problem) =>
        table.Error(string.Create(CultureInfo.InvariantCulture, $"has glyph {_glyph}, whose program {FormattableString.Invariant(problem)}"));
}
