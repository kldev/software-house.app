using System.ComponentModel;
using System.Text.Json.Serialization;

namespace SoftHouse.SharedKernel;

/// <summary>
/// The currencies the software house sells in: Poland and the rest of Europe. Unlike the other enums it is stored and
/// sent by name everywhere, because the name is the ISO 4217 code.
/// </summary>
[Description("ISO 4217 currency code.")]
[JsonConverter(typeof(JsonStringEnumConverter<Currency>))]
public enum Currency
{
    // ReSharper disable once InconsistentNaming - the ISO code, as it is written in JSON
    EUR = 1,

    // ReSharper disable once InconsistentNaming - the ISO code, as it is written in JSON
    PLN = 2,
}
