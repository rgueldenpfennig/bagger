using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class PlaceholderGameTests
{
    [TestMethod]
    public void Render_ClearsWithPlaceholderColor()
    {
        var graphics = new FakeGraphicsDevice();
        var game = new PlaceholderGame();

        game.Update(new GameTime(0, 1.0 / 60), InputState.None);
        game.Render(graphics, alpha: 0);

        Assert.HasCount(1, graphics.Clears);
        Assert.AreEqual(PlaceholderGame.ClearColor, graphics.Clears[0]);
    }

    [TestMethod]
    public void Render_RejectsNullGraphics()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new PlaceholderGame().Render(null!, 0));
    }
}
