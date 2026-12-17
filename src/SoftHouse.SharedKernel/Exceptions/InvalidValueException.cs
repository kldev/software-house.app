namespace SoftHouse.SharedKernel.Exceptions;

/// <summary>A value object refused its input (an empty title, a negative rate) - a 400.</summary>
public sealed class InvalidValueException(string message) : Exception(message);
