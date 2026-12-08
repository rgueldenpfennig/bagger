using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>A game driven by <see cref="GameLoop"/>. Implementations contain the actual gameplay.</summary>
public interface IGame
{
    /// <summary>
    /// Advances the simulation by exactly one fixed step under <paramref name="actions"/>, the combined input of all
    /// devices for this step. Must be deterministic.
    /// </summary>
    void Update(GameTime time, in ActionFrame actions);

    /// <summary>
    /// Draws the current state. <paramref name="alpha"/> (0..1) is the fraction of the next step already
    /// elapsed and can be used to interpolate between the previous and current simulation state.
    /// </summary>
    void Render(IGraphicsDevice graphics, double alpha);
}
