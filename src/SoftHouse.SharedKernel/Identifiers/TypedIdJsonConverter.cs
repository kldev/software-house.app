using System.Text.Json;
using System.Text.Json.Serialization;

namespace SoftHouse.SharedKernel.Identifiers;

/// <summary>
/// Writes a typed id as its plain Guid. Without it the serializer writes <c>{"Value": ...}</c> and, finding no public
/// constructor, silently reads back an empty id.
/// </summary>
public sealed class TypedIdJsonConverter<TId> : JsonConverter<TId>
    where TId : struct, ITypedId<TId>
{
    public override TId Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    ) => TId.From(reader.GetGuid());

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value);
}
