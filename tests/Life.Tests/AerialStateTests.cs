using System;
using System.IO;
using System.Threading.Tasks;
using Life.Core;

namespace Life.Tests;

public class AerialStateTests
{
    [Fact]
    public void GetState_DescribesCurrentField()
    {
        var aerial = TestField.Of(4, 3, (0, 0), (3, 2));

        var state = aerial.GetState();

        Assert.Equal(4, state.XDimension);
        Assert.Equal(3, state.YDimension);
        Assert.True(state.Toroidal);
        Assert.Equal(0, state.Generation);
        Assert.NotNull(state.Cells);
        Assert.Equal(4, state.Cells.Length);
        Assert.All(state.Cells, column => Assert.Equal(3, column.Length));
        Assert.True(state.Cells[0][0]);
        Assert.True(state.Cells[3][2]);
        Assert.False(state.Cells[1][1]);
    }

    [Fact]
    public void GetState_CarriesEdgesAndGeneration()
    {
        var aerial = TestField.Of(5, 5, toroidal: false, (1, 2), (2, 2), (3, 2));
        aerial.Step();
        aerial.Step();

        var state = aerial.GetState();

        Assert.False(state.Toroidal);
        Assert.Equal(2, state.Generation);
    }

    [Fact]
    public void LoadState_RestoresEdgesAndGeneration()
    {
        var source = TestField.Of(5, 5, toroidal: false, (1, 2), (2, 2), (3, 2));
        for (var i = 0; i < 7; i++) source.Step();
        var target = new Aerial(3, 3);

        Assert.True(target.LoadState(source.GetState()));

        Assert.False(target.IsToroidal);
        Assert.Equal(7, target.Iteration);
    }

    [Fact]
    public void LoadState_FromGetState_RestoresFieldAndDimensions()
    {
        var source = TestField.Of(6, 4, (1, 1), (5, 3));
        var target = TestField.Of(3, 3, (0, 0));
        target.Step();

        Assert.True(target.LoadState(source.GetState()));

        Assert.Equal(6, target.XDimension);
        Assert.Equal(4, target.YDimension);
        Assert.Equal(source.Iteration, target.Iteration);
        Assert.Equal(TestField.AliveCells(source), TestField.AliveCells(target));
    }

    [Fact]
    public void LoadState_ClearsHistory()
    {
        var aerial = TestField.Of(5, 5, (1, 2), (2, 2), (3, 2));
        var state = aerial.GetState();
        aerial.Step();
        aerial.Step();

        Assert.True(aerial.LoadState(state));

        Assert.Equal(StepResult.Normal, aerial.Step());
    }

    [Fact]
    public void State_SurvivesJsonRoundTrip()
    {
        var source = TestField.Of(5, 7, toroidal: false, (0, 0), (2, 3), (4, 6), (4, 5));
        source.Step();

        var json = AerialStateSerializer.Serialize(source.GetState());
        var restored = AerialStateSerializer.Deserialize(json);
        var target = new Aerial(1, 1);

        Assert.True(target.LoadState(restored));
        Assert.Equal(5, target.XDimension);
        Assert.Equal(7, target.YDimension);
        Assert.False(target.IsToroidal);
        Assert.Equal(1, target.Iteration);
        Assert.Equal(TestField.AliveCells(source), TestField.AliveCells(target));
    }

    [Fact]
    public void State_SurvivesJsonRoundTrip_EmptyAndFullFields()
    {
        var empty = new Aerial(4, 6);
        var full = new Aerial(3, 75);
        full.Sow(1.0);

        foreach (var source in new[] { empty, full })
        {
            var target = new Aerial(1, 1);
            Assert.True(target.LoadState(AerialStateSerializer.Deserialize(AerialStateSerializer.Serialize(source.GetState()))));
            Assert.Equal(TestField.AliveCells(source), TestField.AliveCells(target));
        }
    }

    [Fact]
    public async Task State_SurvivesStreamRoundTrip()
    {
        var source = TestField.Of(4, 4, (1, 2), (3, 0));
        using var stream = new MemoryStream();

        await AerialStateSerializer.SaveAsync(stream, source.GetState(), TestContext.Current.CancellationToken);
        stream.Position = 0;
        var restored = await AerialStateSerializer.LoadAsync(stream, TestContext.Current.CancellationToken);

        var target = new Aerial(1, 1);
        Assert.True(target.LoadState(restored));
        Assert.Equal(TestField.AliveCells(source), TestField.AliveCells(target));
    }

    [Fact]
    public void Deserialize_FileOfVersion01_Loads()
    {
        // Exact shape of a .life file of version 0.1.
        const string json = "{\"Version\":\"0.1\",\"XDimension\":2,\"YDimension\":3,"
                          + "\"Aerial\":[[true,false,false],[false,false,true]]}";

        var aerial = new Aerial(1, 1, toroidal: false);

        Assert.True(aerial.LoadState(AerialStateSerializer.Deserialize(json)));
        Assert.Equal(TestField.Cells((0, 0), (1, 2)), TestField.AliveCells(aerial));
        Assert.True(aerial.IsToroidal);
        Assert.Equal(0, aerial.Iteration);
    }

    [Fact]
    public void Serialize_KeepsFileFormat()
    {
        var aerial = TestField.Of(3, 4, toroidal: false, (0, 1), (2, 0), (2, 1), (2, 2));

        var json = AerialStateSerializer.Serialize(aerial.GetState());

        Assert.Equal("{\"version\":2,\"rows\":3,\"columns\":4,\"toroidal\":false,\"generation\":0,"
                   + "\"cells\":\"bo2$3o!\"}", json);
    }

    [Fact]
    public void Deserialize_FileOfVersion2_Loads()
    {
        const string json = "{\"version\":2,\"rows\":3,\"columns\":4,\"toroidal\":false,\"generation\":12,"
                          + "\"cells\":\"bo2$3o!\"}";

        var aerial = new Aerial(1, 1);

        Assert.True(aerial.LoadState(AerialStateSerializer.Deserialize(json)));
        Assert.Equal(TestField.Cells((0, 1), (2, 0), (2, 1), (2, 2)), TestField.AliveCells(aerial));
        Assert.False(aerial.IsToroidal);
        Assert.Equal(12, aerial.Iteration);
    }

    [Theory]
    [InlineData("{\"Version\":\"9.9\",\"XDimension\":1,\"YDimension\":1,\"Aerial\":[[true]]}", "9.9")]
    [InlineData("{\"version\":3,\"rows\":1,\"columns\":1,\"cells\":\"o!\"}", "3")]
    [InlineData("{\"rows\":1,\"columns\":1,\"cells\":\"o!\"}", "version")]
    [InlineData("{\"version\":2,\"rows\":1,\"columns\":1}", "cells")]
    [InlineData("{\"version\":2,\"rows\":1,\"columns\":1,\"cells\":\"2o!\"}", "longer")]
    [InlineData("{\"version\":2,\"rows\":0,\"columns\":1,\"cells\":\"!\"}", "size")]
    [InlineData("{\"version\":2,\"rows\":1,\"columns\":1000,\"cells\":\"!\"}", "size")]
    [InlineData("[]", "document")]
    public void Deserialize_BadDocument_ThrowsWithReason(string json, string reason)
    {
        var exception = Assert.Throws<FormatException>(() => AerialStateSerializer.Deserialize(json));

        Assert.Contains(reason, exception.Message);
    }

    [Fact]
    public void GetState_IsSnapshot_NotAffectedByLaterChanges()
    {
        var aerial = TestField.Of(3, 3, (1, 1));
        var state = aerial.GetState();

        aerial.Set(0, 0, true);
        aerial.Step();

        Assert.Equal(TestField.Cells((1, 1)), CellsOf(state));
    }

    [Fact]
    public void LoadState_CopiesField_LaterChangesToStateDoNotLeakIn()
    {
        var state = TestField.Of(3, 3, (1, 1)).GetState();
        var aerial = new Aerial(1, 1);
        Assert.True(aerial.LoadState(state));

        state.Cells![0][0] = true;

        Assert.False(aerial.Get(0, 0));
    }

    [Fact]
    public void LoadState_InvalidState_ReportsReason()
    {
        var state = TestField.Of(2, 2).GetState();
        state.Generation = -5;

        Assert.False(new Aerial(1, 1).LoadState(state, out var error));
        Assert.Contains("-5", error);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("negative generation")]
    [InlineData("too large")]
    [InlineData("zero width")]
    [InlineData("negative height")]
    [InlineData("null field")]
    [InlineData("width mismatch")]
    [InlineData("null column")]
    [InlineData("height mismatch")]
    public void LoadState_InvalidState_IsRejectedAndFieldUnchanged(string invalidCase)
    {
        var aerial = TestField.Of(3, 3, (1, 1));
        var cellsBefore = TestField.AliveCells(aerial);

        Assert.False(aerial.LoadState(CreateInvalidState(invalidCase)));

        Assert.Equal(3, aerial.XDimension);
        Assert.Equal(3, aerial.YDimension);
        Assert.Equal(cellsBefore, TestField.AliveCells(aerial));
    }

    private static AerialState? CreateInvalidState(string invalidCase)
    {
        var state = new AerialState
        {
            XDimension = 2,
            YDimension = 2,
            Cells = CellGrid.Create(2, 2),
        };
        switch (invalidCase)
        {
            case "null": return null;
            case "negative generation": state.Generation = -1; break;
            case "too large":
                state.XDimension = Config.MaxDimension + 1;
                state.Cells = CellGrid.Create(Config.MaxDimension + 1, 2);
                break;
            case "zero width": state.XDimension = 0; state.Cells = []; break;
            case "negative height": state.YDimension = -1; break;
            case "null field": state.Cells = null; break;
            case "width mismatch": state.Cells = CellGrid.Create(3, 2); break;
            case "null column": state.Cells![1] = null!; break;
            case "height mismatch": state.Cells![1] = new bool[3]; break;
            default: throw new ArgumentOutOfRangeException(nameof(invalidCase), invalidCase, null);
        }
        return state;
    }

    private static System.Collections.Generic.HashSet<(int x, int y)> CellsOf(AerialState state)
    {
        var aerial = new Aerial(1, 1);
        Assert.True(aerial.LoadState(state));
        return TestField.AliveCells(aerial);
    }
}
