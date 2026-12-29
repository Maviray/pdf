namespace Maviray.Pdf.Imaging;

/// <summary>How a code in two dimensions goes on in its row (ITU-T T.6, 2.2.3).</summary>
internal enum FaxMode
{
    /// <summary>The colour changes left of where it does so in the row above, by as many pixels as the number.</summary>
    Left3 = -3,
    Left2 = -2,
    Left1 = -1,

    /// <summary>The colour changes right below where it does so in the row above.</summary>
    Vertical = 0,

    /// <summary>The colour changes right of where it does so in the row above, by as many pixels as the number.</summary>
    Right1 = 1,
    Right2 = 2,
    Right3 = 3,

    /// <summary>The next run of the row above has nothing below it: the colour goes on to its end.</summary>
    Pass = 4,

    /// <summary>The codes of two runs follow.</summary>
    Horizontal = 5,

    /// <summary>No code.</summary>
    None = 6,
}
