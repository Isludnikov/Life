using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Life.Core;

/// <summary>
/// Reads and writes <see cref="AerialState"/> as a .life file: JSON with the cells in RLE.
/// <code>
/// { "version": 2, "rows": 33, "columns": 33, "toroidal": true, "generation": 0, "cells": "bo$2bo$3o!" }
/// </code>
/// Files of version 0.1 (a <c>bool[][]</c> matrix, always a torus) are still read; files are always written as version 2.
/// </summary>
public static class AerialStateSerializer
{
    public const int CurrentVersion = 2;
    private const string LegacyVersion = "0.1";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static Task SaveAsync(Stream stream, AerialState state, CancellationToken cancellationToken = default) =>
        JsonSerializer.SerializeAsync(stream, ToFile(state), Options, cancellationToken);

    /// <exception cref="JsonException">The stream does not hold JSON.</exception>
    /// <exception cref="FormatException">The JSON is not a .life document of a known version.</exception>
    public static async ValueTask<AerialState> LoadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        var node = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken);
        return FromNode(node);
    }

    public static string Serialize(AerialState state) => JsonSerializer.Serialize(ToFile(state), Options);

    /// <exception cref="JsonException">The text is not JSON.</exception>
    /// <exception cref="FormatException">The JSON is not a .life document of a known version.</exception>
    public static AerialState Deserialize(string json) => FromNode(JsonNode.Parse(json));

    private static FileV2 ToFile(AerialState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.IsValid(out var error)) throw new ArgumentException(error, nameof(state));

        return new FileV2
        {
            Version = CurrentVersion,
            Rows = state.XDimension,
            Columns = state.YDimension,
            Toroidal = state.Toroidal,
            Generation = state.Generation,
            Cells = Rle.Encode(state.Cells!),
        };
    }

    private static AerialState FromNode(JsonNode? node)
    {
        if (node is not JsonObject document) throw new FormatException(Messages.NotLifeDocument);

        if (document["Version"] is JsonValue legacy)
        {
            var version = legacy.TryGetValue<string>(out var text) ? text : legacy.ToJsonString();
            if (version != LegacyVersion) throw new FormatException(Text.Format(Messages.UnsupportedVersion, version));
            return FromV1(document.Deserialize<FileV1>() ?? throw new FormatException(Messages.EmptyDocument));
        }

        if (document["version"] is JsonValue current && current.TryGetValue<int>(out var number))
        {
            if (number != CurrentVersion) throw new FormatException(Text.Format(Messages.UnsupportedVersion, number));
            return FromV2(document.Deserialize<FileV2>(Options) ?? throw new FormatException(Messages.EmptyDocument));
        }

        throw new FormatException(Messages.NoVersion);
    }

    private static AerialState FromV1(FileV1 file) => new()
    {
        XDimension = file.XDimension,
        YDimension = file.YDimension,
        Toroidal = true,
        Generation = 0,
        Cells = file.Aerial,
    };

    private static AerialState FromV2(FileV2 file)
    {
        if (file.Rows <= 0 || file.Columns <= 0 || file.Rows > Config.MaxDimension || file.Columns > Config.MaxDimension)
        {
            throw new FormatException(Text.Format(Messages.InvalidSize, file.Rows, file.Columns));
        }
        return new AerialState
        {
            XDimension = file.Rows,
            YDimension = file.Columns,
            Toroidal = file.Toroidal,
            Generation = file.Generation,
            Cells = Rle.Decode(file.Cells ?? throw new FormatException(Messages.NoCells), file.Rows, file.Columns),
        };
    }

    /// <summary>The current layout. Rows and columns are the field's X and Y.</summary>
    private sealed class FileV2
    {
        public int Version { get; init; }
        public int Rows { get; init; }
        public int Columns { get; init; }
        public bool Toroidal { get; init; } = true;
        public int Generation { get; init; }
        public string? Cells { get; init; }
    }

    /// <summary>The layout of version 0.1: the whole field as a JSON matrix.</summary>
    private sealed class FileV1
    {
        public int XDimension { get; init; }
        public int YDimension { get; init; }
        public bool[][]? Aerial { get; init; }
    }
}
