using System.Numerics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>Stand-in until real gameplay exists: does nothing but clear the screen.</summary>
public sealed class PlaceholderGame : IGame
{
    /// <summary>The clear color (dark blue).</summary>
    public static readonly Vector4 ClearColor = new(0.11f, 0.17f, 0.33f, 1f);

    /// <inheritdoc />
    public void Update(GameTime time, InputState input)
    {
    }

    /// <inheritdoc />
    public void Render(IGraphicsDevice graphics, double alpha)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        graphics.Clear(ClearColor);
    }
}
