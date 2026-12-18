using SoftHouse.Web.Common;

namespace SoftHouse.Web.Components.Layout;

/// <param name="IsFor">Who finds it in the menu.</param>
public sealed record MenuItem(
    string Section,
    string Href,
    string Icon,
    string Label,
    Func<Person, bool> IsFor
);

public static class Menu
{
    private static readonly MenuItem[] Items =
    [
        new("My work", "", "house", "Today", _ => true),
        new("My work", "month", "table", "My month", person => person.BooksHours),
        new("Sales", "opportunities", "handshake", "Opportunities", _ => true),
        new("Sales", "clients", "building-2", "Clients", person => person.SellsDeals),
        new("Sales", "funnel", "funnel", "Funnel", person => person.SeesFunnel),
        new("Delivery", "projects", "folder-kanban", "Projects", _ => true),
        new("Delivery", "approvals", "calendar-check", "Approvals", person => person.ApprovesHours),
        new("Delivery", "hours", "clock", "Hours", person => person.SeesHours),
        new("Delivery", "budgets", "chart-column", "Budgets", person => person.SeesBudgets),
        new("Organization", "people", "users", "People", person => person.ManagesPeople),
    ];

    public static IEnumerable<MenuItem> For(Person person) =>
        Items.Where(item => item.IsFor(person));

    /// <summary>The item a relative address belongs to, also that of a page under it.</summary>
    public static MenuItem? At(string path)
    {
        var first = path.Split('/', '?', '#')[0];
        return Items.FirstOrDefault(item => item.Href == first);
    }
}
