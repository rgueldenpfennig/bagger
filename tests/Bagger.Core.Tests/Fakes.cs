using System.Numerics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

internal sealed class FakeGraphicsDevice(int width = 640, int height = 480) : IGraphicsDevice
{
    public int Width { get; set; } = width;

    public int Height { get; set; } = height;

    public List<Vector4> Clears { get; } = [];

    public void Clear(Vector4 color) => Clears.Add(color);
}

internal sealed class RecordingGame : IGame
{
    public List<(GameTime Time, InputState Input)> Updates { get; } = [];

    public List<double> Renders { get; } = [];

    public void Update(GameTime time, InputState input) => Updates.Add((time, input));

    public void Render(IGraphicsDevice graphics, double alpha) => Renders.Add(alpha);
}
