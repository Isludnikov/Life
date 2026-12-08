using Life.lib;

namespace Life.Tests
{
    public class LocatorTests
    {
        [Fact]
        public void Constructor_StoresCoordinates()
        {
            var locator = new Locator(3, 8);

            Assert.Equal(3, locator.X);
            Assert.Equal(8, locator.Y);
        }
    }
}
