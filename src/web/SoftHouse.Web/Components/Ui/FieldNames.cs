using Microsoft.AspNetCore.Components.Forms;

namespace SoftHouse.Web.Components.Ui;

/// <summary>The fields a form shows, by their name in the request. Kept in the form's <see cref="EditContext"/>.</summary>
public sealed class FieldNames
{
    private readonly Dictionary<string, (object Owner, FieldIdentifier Identifier)> _fields = new(
        StringComparer.OrdinalIgnoreCase
    );

    public static FieldNames Of(EditContext form)
    {
        if (form.Properties.TryGetValue(typeof(FieldNames), out var known))
            return (FieldNames)known;
        var names = new FieldNames();
        form.Properties[typeof(FieldNames)] = names;
        return names;
    }

    public void Add(string name, object owner, FieldIdentifier identifier) =>
        _fields[name] = (owner, identifier);

    /// <summary>Unless another field has the name by now: lines of a list move up when one is removed.</summary>
    public void Remove(string name, object owner)
    {
        if (_fields.TryGetValue(name, out var field) && field.Owner == owner)
            _fields.Remove(name);
    }

    public FieldIdentifier? Find(string name) =>
        _fields.TryGetValue(name, out var field) ? field.Identifier : null;
}
