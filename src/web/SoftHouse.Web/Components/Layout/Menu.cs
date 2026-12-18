using SoftHouse.Web.Common;

namespace SoftHouse.Web.Components.Layout;

public sealed record MenuItem(string Section, string Href, string Icon, string Label);

public static class Menu
{
    private static readonly MenuItem Today = new("My work", "", "house", "Today");
    private static readonly MenuItem Opportunities = new(
        "Sales",
        "opportunities",
        "handshake",
        "Opportunities"
    );
    private static readonly MenuItem Projects = new(
        "Delivery",
        "projects",
        "folder-kanban",
        "Projects"
    );
    private static readonly MenuItem Budgets = new(
        "Delivery",
        "budgets",
        "chart-column",
        "Budgets"
    );

    public static IReadOnlyList<MenuItem> For(Person person) =>
        person.SeesBudgets
            ? [Today, Opportunities, Projects, Budgets]
            : [Today, Opportunities, Projects];

    /// <summary>The item a relative address belongs to, also that of a page under it.</summary>
    public static MenuItem? At(string path)
    {
        var first = path.Split('/', '?', '#')[0];
        return new[] { Today, Opportunities, Projects, Budgets }.FirstOrDefault(item =>
            item.Href == first
        );
    }
}
