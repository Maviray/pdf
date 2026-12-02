namespace Maviray.Pdf.Elements;

/// <summary>
/// Rows that row spans hold together (spec TB-04), from <paramref name="First"/> to <paramref name="Last"/>, from 0. A
/// row that no span crosses is a band of its own.
/// </summary>
internal readonly record struct TableBand(int First, int Last);
