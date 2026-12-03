namespace Maviray.Pdf.Tests.Imaging;

/// <summary>Tests that measure time, run alone, so the rest of the suite doesn't share their processors.</summary>
[CollectionDefinition(nameof(TimingCollection), DisableParallelization = true)]
public sealed class TimingCollection;
