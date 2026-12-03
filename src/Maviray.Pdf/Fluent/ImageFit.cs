namespace Maviray.Pdf;

/// <summary>How an image fills the space it is given.</summary>
public enum ImageFit
{
    /// <summary>As wide as its space, and as tall as its aspect ratio makes it. Where it doesn't fit the height left on a
    /// page, it moves to the next page whole.</summary>
    Width = 0,

    /// <summary>The largest size of its aspect ratio within its space. It takes the height it is given, which in a column
    /// is what is left of the page, so give it a height, such as with <c>Height</c>.</summary>
    Contain = 1,

    /// <summary>Its whole space, whatever its aspect ratio. It takes the height it is given, which in a column is what is
    /// left of the page, so give it a height, such as with <c>Height</c>.</summary>
    Stretch = 2,
}
