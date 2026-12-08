using Life.Core;

namespace Life.Tests;

public class CellGridTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 5)]
    [InlineData(33, 33)]
    public void Create_HasRequestedDimensionsAndIsEmpty(int x, int y)
    {
        var array = CellGrid.Create(x, y);

        Assert.Equal(x, array.Length);
        Assert.All(array, column =>
        {
            Assert.Equal(y, column.Length);
            Assert.All(column, Assert.False);
        });
    }

    [Fact]
    public void Create_ColumnsAreIndependent()
    {
        var array = CellGrid.Create(2, 2);

        array[0][0] = true;

        Assert.False(array[1][0]);
        Assert.NotSame(array[0], array[1]);
    }

    [Fact]
    public void Create_ZeroWidth_ReturnsEmptyArray()
    {
        Assert.Empty(CellGrid.Create(0, 5));
    }

    [Fact]
    public void Equal_SameContent_ReturnsTrue()
    {
        var a = new[] { new[] { true, false }, new[] { false, true } };
        var b = new[] { new[] { true, false }, new[] { false, true } };

        Assert.True(CellGrid.Equal(a, b));
    }

    [Fact]
    public void Equal_SameInstance_ReturnsTrue()
    {
        var a = new[] { new[] { true, false } };

        Assert.True(CellGrid.Equal(a, a));
    }

    [Fact]
    public void Equal_EmptyArrays_ReturnsTrue()
    {
        Assert.True(CellGrid.Equal([], []));
    }

    [Fact]
    public void Equal_DifferentValue_ReturnsFalse()
    {
        var a = new[] { new[] { true, false }, new[] { false, true } };
        var b = new[] { new[] { true, false }, new[] { false, false } };

        Assert.False(CellGrid.Equal(a, b));
    }

    [Fact]
    public void Equal_DifferentOuterLength_ReturnsFalse()
    {
        var a = new[] { new[] { true } };
        var b = new[] { new[] { true }, new[] { true } };

        Assert.False(CellGrid.Equal(a, b));
        Assert.False(CellGrid.Equal(b, a));
    }

    [Fact]
    public void Equal_DifferentInnerLength_ReturnsFalse()
    {
        var a = new[] { new[] { true, false } };
        var b = new[] { new[] { true, false, false } };

        Assert.False(CellGrid.Equal(a, b));
        Assert.False(CellGrid.Equal(b, a));
    }

    [Fact]
    public void Clone_CopiesContentIntoNewArrays()
    {
        var source = new[] { new[] { true, false }, new[] { false, true } };

        var clone = CellGrid.Clone(source);

        Assert.True(CellGrid.Equal(source, clone));
        Assert.NotSame(source, clone);
        Assert.NotSame(source[0], clone[0]);

        clone[0][1] = true;
        Assert.False(source[0][1]);
    }
}
