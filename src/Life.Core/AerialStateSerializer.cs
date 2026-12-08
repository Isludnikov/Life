using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Life.Core;

/// <summary>Reads and writes <see cref="AerialState"/> as JSON, the .life file format.</summary>
public static class AerialStateSerializer
{
    private static readonly JsonSerializerOptions Options = new();

    public static Task SaveAsync(Stream stream, AerialState state, CancellationToken cancellationToken = default) =>
        JsonSerializer.SerializeAsync(stream, state, Options, cancellationToken);

    /// <exception cref="JsonException">The stream does not hold a valid state document.</exception>
    public static ValueTask<AerialState?> LoadAsync(Stream stream, CancellationToken cancellationToken = default) =>
        JsonSerializer.DeserializeAsync<AerialState>(stream, Options, cancellationToken);

    public static string Serialize(AerialState state) => JsonSerializer.Serialize(state, Options);

    /// <exception cref="JsonException">The text is not a valid state document.</exception>
    public static AerialState? Deserialize(string json) => JsonSerializer.Deserialize<AerialState>(json, Options);
}
