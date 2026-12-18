using System.ComponentModel;

namespace SoftHouse.SharedKernel;

/// <summary>How the client pays. The numbers are explicit for the same reason as in <see cref="WorkType"/>.</summary>
[Description("How the client pays: for the hours worked, or one amount for the whole.")]
public enum PricingModel
{
    /// <summary>An hourly rate per work type, with estimated hours.</summary>
    TimeAndMaterials = 1,

    /// <summary>One amount for the whole; the hours per work type are an internal estimate, the delivery's budget.</summary>
    FixedPrice = 2,
}
