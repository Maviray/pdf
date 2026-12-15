using System.Reflection;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

// Every element that holds one child gives it as OnlyChild, so a heading, a section, a tally or a link finds a ShowWhen
// through it (spec MN-01), and no element of no child or several does. An element added later that holds one child, as
// P3.18's transforms, P3.19's corner radius and shadow, and P3.21's columns will, fails here until it gives its child or
// is named below with its reason.
public sealed class OnlyChildTests
{
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    // The elements that hold one child and end the search (P3.17 plan, ruling 3).
    private static readonly string[] EndTheSearch =
    [
        nameof(Slot), // sits only under an element of several children, a contents entry or a page part
        nameof(PageComponent), // builds its child again on each page
    ];

    [Fact]
    public void EveryElementOfOneChildGivesItAsOnlyChild()
    {
        var elements = typeof(Element).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(Element)))
            .ToList();

        var ofOneChild = elements.Where(HoldsOneChild).Select(type => type.Name).Except(EndTheSearch).ToList();
        var givingIt = elements.Where(GivesOnlyChild).Select(type => type.Name).ToList();

        Assert.Contains(nameof(Padding), ofOneChild);

        // Elements that hold one child and don't give it.
        Assert.Empty(ofOneChild.Except(givingIt).Order());

        // Elements that give a child and hold none, several, or one that ends the search.
        Assert.Empty(givingIt.Except(ofOneChild).Order());
    }

    // One field of type Element, on the element or a base below Element. An array or a list of elements is several.
    private static bool HoldsOneChild(Type type)
    {
        var fields = 0;
        for (var current = type; current != typeof(Element); current = current.BaseType!)
        {
            fields += current.GetFields(Declared).Count(field => field.FieldType == typeof(Element));
        }

        return fields == 1;
    }

    private static bool GivesOnlyChild(Type type) =>
        type.GetProperty(nameof(Element.OnlyChild), BindingFlags.Instance | BindingFlags.NonPublic)!.DeclaringType != typeof(Element);
}
