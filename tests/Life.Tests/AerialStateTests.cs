using System.Text.Json;
using Life.lib;

namespace Life.Tests
{
    public class AerialStateTests
    {
        // Same options MainWindow uses for save/load: AerialStateObject has public fields.
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { IncludeFields = true };

        [Fact]
        public void GetState_DescribesCurrentField()
        {
            var aerial = TestField.Of(4, 3, (0, 0), (3, 2));

            var state = aerial.GetState();

            Assert.Equal(Config.Version, state.Version);
            Assert.Equal(4, state.XDimension);
            Assert.Equal(3, state.YDimension);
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

            Assert.Equal(StepResult.NORMAL, aerial.Step());
        }

        [Fact]
        public void State_SurvivesJsonRoundTrip()
        {
            var source = TestField.Of(5, 7, (0, 0), (2, 3), (4, 6));

            var json = JsonSerializer.Serialize(source.GetState(), JsonOptions);
            var restored = JsonSerializer.Deserialize<AerialStateObject>(json, JsonOptions);
            var target = new Aerial(1, 1);

            Assert.True(target.LoadState(restored));
            Assert.Equal(5, target.XDimension);
            Assert.Equal(7, target.YDimension);
            Assert.Equal(TestField.AliveCells(source), TestField.AliveCells(target));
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

        private static AerialStateObject CreateInvalidState(string invalidCase)
        {
            var state = new AerialStateObject
            {
                Version = Config.Version,
                XDimension = 2,
                YDimension = 2,
                Aerial = ArrayHelper.CreateArray(2, 2),
            };
            switch (invalidCase)
            {
                case "null": return null;
                case "wrong version": state.Version = Config.Version + "-other"; break;
                case "null version": state.Version = null; break;
                case "zero width": state.XDimension = 0; state.Aerial = new bool[0][]; break;
                case "negative height": state.YDimension = -1; break;
                case "null field": state.Aerial = null; break;
                case "width mismatch": state.Aerial = ArrayHelper.CreateArray(3, 2); break;
                case "null column": state.Aerial[1] = null; break;
                case "height mismatch": state.Aerial[1] = new bool[3]; break;
                default: throw new System.ArgumentOutOfRangeException(nameof(invalidCase), invalidCase, null);
            }
            return state;
        }
    }
}
