namespace Bagger.Core.Simulation;

/// <summary>
/// The stable numeric id of an entity in a <see cref="World"/>. Ids are assigned in spawn order starting at 1 and
/// never reused, so an id keeps naming the same entity (or nothing, after it is despawned).
/// </summary>
/// <param name="Value">The id; 0 is <see cref="None"/>.</param>
public readonly record struct EntityId(int Value)
{
    /// <summary>No entity.</summary>
    public static EntityId None => default;

    /// <inheritdoc />
    public override string ToString() => $"#{Value}";
}

/// <summary>An entity in a <see cref="World"/>: its id and the object itself (e.g. an excavator).</summary>
/// <param name="Id">The entity's id.</param>
/// <param name="Value">The entity.</param>
public readonly record struct WorldEntity(EntityId Id, object Value);
