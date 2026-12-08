using Life.lib;

namespace Life.Tests
{
    public class ArrayHelperTests
    {
        [Theory]
        [InlineData(1, 1)]
        [InlineData(3, 5)]
        [InlineData(33, 33)]
        public void CreateArray_HasRequestedDimensionsAndIsEmpty(int x, int y)
        {
            var array = ArrayHelper.CreateArray(x, y);

            Assert.Equal(x, array.Length);
            Assert.All(array, column =>
            {
                Assert.Equal(y, column.Length);
                Assert.All(column, Assert.False);
            });
        }

        [Fact]
        public void CreateArray_ColumnsAreIndependent()
        {
            var array = ArrayHelper.CreateArray(2, 2);

            array[0][0] = true;

            Assert.False(array[1][0]);
            Assert.NotSame(array[0], array[1]);
        }

        [Fact]
        public void CreateArray_ZeroWidth_ReturnsEmptyArray()
        {
            Assert.Empty(ArrayHelper.CreateArray(0, 5));
        }

        [Fact]
        public void ArrayEqual_SameContent_ReturnsTrue()
        {
            var a = new[] { new[] { true, false }, new[] { false, true } };
            var b = new[] { new[] { true, false }, new[] { false, true } };

            Assert.True(ArrayHelper.ArrayEqual(a, b));
        }

        [Fact]
        public void ArrayEqual_SameInstance_ReturnsTrue()
        {
            var a = new[] { new[] { true, false } };

            Assert.True(ArrayHelper.ArrayEqual(a, a));
        }

        [Fact]
        public void ArrayEqual_EmptyArrays_ReturnsTrue()
        {
            Assert.True(ArrayHelper.ArrayEqual(new bool[0][], new bool[0][]));
        }

        [Fact]
        public void ArrayEqual_DifferentValue_ReturnsFalse()
        {
            var a = new[] { new[] { true, false }, new[] { false, true } };
            var b = new[] { new[] { true, false }, new[] { false, false } };

            Assert.False(ArrayHelper.ArrayEqual(a, b));
        }

        [Fact]
        public void ArrayEqual_DifferentOuterLength_ReturnsFalse()
        {
            var a = new[] { new[] { true } };
            var b = new[] { new[] { true }, new[] { true } };

            Assert.False(ArrayHelper.ArrayEqual(a, b));
            Assert.False(ArrayHelper.ArrayEqual(b, a));
        }

        [Fact]
        public void ArrayEqual_DifferentInnerLength_ReturnsFalse()
        {
            var a = new[] { new[] { true, false } };
            var b = new[] { new[] { true, false, false } };

            Assert.False(ArrayHelper.ArrayEqual(a, b));
            Assert.False(ArrayHelper.ArrayEqual(b, a));
        }
    }
}
