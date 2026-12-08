using System;
using System.IO;
using System.Text;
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

        Assert.Equal(Config.Version, state.Version);
        Assert.Equal(4, state.XDimension);
        Assert.Equal(3, state.YDimension);
        Assert.NotNull(state.Aerial);
        Assert.Equal(4, state.Aerial.Length);
        Assert.All(state.Aerial, column => Assert.Equal(3, column.Length));
        Assert.True(state.Aerial[0][0]);
        Assert.True(state.Aerial[3][2]);
        Assert.False(state.Aerial[1][1]);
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
        Assert.Equal(0, target.Iteration);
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
        var source = TestField.Of(5, 7, (0, 0), (2, 3), (4, 6));

        var json = AerialStateSerializer.Serialize(source.GetState());
        var restored = AerialStateSerializer.Deserialize(json);
        var target = new Aerial(1, 1);

        Assert.True(target.LoadState(restored));
        Assert.Equal(5, target.XDimension);
        Assert.Equal(7, target.YDimension);
        Assert.Equal(TestField.AliveCells(source), TestField.AliveCells(target));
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
    public void Deserialize_FileWrittenByEarlierVersion_Loads()
    {
        // Exact shape of a .life file saved before the refactoring.
        const string json = "{\"Version\":\"0.1\",\"XDimension\":2,\"YDimension\":3,"
                          + "\"Aerial\":[[true,false,false],[false,false,true]]}";

        var aerial = new Aerial(1, 1);

        Assert.True(aerial.LoadState(AerialStateSerializer.Deserialize(json)));
        Assert.Equal(TestField.Cells((0, 0), (1, 2)), TestField.AliveCells(aerial));
    }

    [Fact]
    public void Serialize_KeepsFileFormat()
    {
        var json = AerialStateSerializer.Serialize(TestField.Of(1, 2, (0, 1)).GetState());

        Assert.Equal("{\"Version\":\"0.1\",\"XDimension\":1,\"YDimension\":2,\"Aerial\":[[false,true]]}", json);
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

        state.Aerial![0][0] = true;

        Assert.False(aerial.Get(0, 0));
    }

    [Fact]
    public void LoadState_InvalidState_ReportsReason()
    {
        var state = TestField.Of(2, 2).GetState();
        state.Version = "9.9";

        Assert.False(new Aerial(1, 1).LoadState(state, out var error));
        Assert.Contains("9.9", error);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("wrong version")]
    [InlineData("null version")]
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
            Version = Config.Version,
            XDimension = 2,
            YDimension = 2,
            Aerial = CellGrid.Create(2, 2),
        };
        switch (invalidCase)
        {
            case "null": return null;
            case "wrong version": state.Version = Config.Version + "-other"; break;
            case "null version": state.Version = null; break;
            case "zero width": state.XDimension = 0; state.Aerial = []; break;
            case "negative height": state.YDimension = -1; break;
            case "null field": state.Aerial = null; break;
            case "width mismatch": state.Aerial = CellGrid.Create(3, 2); break;
            case "null column": state.Aerial![1] = null!; break;
            case "height mismatch": state.Aerial![1] = new bool[3]; break;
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
