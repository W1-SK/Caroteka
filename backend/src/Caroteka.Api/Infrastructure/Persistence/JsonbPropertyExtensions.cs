using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Caroteka.Api.Infrastructure.Persistence;

internal static class JsonbPropertyExtensions
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static PropertyBuilder<T> HasJsonbConversion<T>(this PropertyBuilder<T> builder)
        where T : class, new()
    {
        var converter = new ValueConverter<T, string>(
            value => Serialize(value),
            json => Deserialize<T>(json));

        var comparer = new ValueComparer<T>(
            (left, right) => Serialize(left) == Serialize(right),
            value => Serialize(value).GetHashCode(StringComparison.Ordinal),
            value => Deserialize<T>(Serialize(value)));

        builder.HasConversion(converter);
        builder.HasColumnType("jsonb");
        builder.Metadata.SetValueComparer(comparer);
        return builder;
    }

    private static string Serialize<T>(T? value) where T : class, new() =>
        JsonSerializer.Serialize(value ?? new T(), SerializerOptions);

    private static T Deserialize<T>(string? json) where T : class, new() =>
        string.IsNullOrWhiteSpace(json)
            ? new T()
            : JsonSerializer.Deserialize<T>(json, SerializerOptions) ?? new T();
}
