using System.ComponentModel;

namespace SoftHouse.Sales.Domain;

/// <summary>What the client does. The numbers are explicit because stored events hold them: never renumber, only add.</summary>
[Description("The client's line of business.")]
public enum Industry
{
    Technology = 1,
    Finance = 2,
    Healthcare = 3,
    Retail = 4,
    Manufacturing = 5,
    Logistics = 6,
    Education = 7,
    Media = 8,
    PublicSector = 9,
    Other = 10,
}
