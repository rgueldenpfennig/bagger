# Digging and soil contact

How the excavator's tool and the soil act on each other: cutting, carrying, dumping, and the contact
that keeps a tool from passing through the ground. This README describes what is implemented. The
rules live in code (`Excavator`, `ToolLoad`, `ToolContact`, `DigTuning`, `ISoilVolume`), and this page
shows how they fit together and why. The direction for later digging work is in
[`docs/game-design.md`](../../../docs/game-design.md) (pillar *Satisfying earthmoving*).

There is no physics engine. Digging is a set of **kinematic rules**: the player's input moves the
joints, and the soil only takes soil up, gives it back, or stops a step. It never pushes the machine.

## One tick of digging

The scene's `World` runs its systems once per 60 Hz tick in a fixed order (AGENTS.md rule 10).
Digging takes part in two phases:

```mermaid
flowchart TD
    input["Input phase<br/>PlayerInputSystem → World.Controls"] --> machine
    subgraph machine["Machine phase: MachineSystem → Excavator.Update(controls, dt, area, soil)"]
        joints["1. Step every joint toward its commanded speed<br/>(boom, stick, tool at DigTuning.Resistance while cutting)"]
        drive["2. Drive: stand still at once while cutting or deeper than MaxPushDepth;<br/>otherwise ease the drive, keep inside the play area, follow the ground"]
        cut{"3. Would this step cut?<br/>ToolLoad.WouldCut + soil in the cutting shape"}
        push["4. Push limit: boom, then stick, then tool;<br/>a step deeper than the limit is bisected back and that joint stops"]
        depth["ToolDepth at the new pose"]
        joints --> drive --> cut
        cut -- "yes: move freely" --> depth
        cut -- "no" --> push --> depth
    end
    machine --> soil
    subgraph soil["Soil phase"]
        dig["DiggingSystem → Excavator.Dig → ToolLoad.Step<br/>cut into the tool, or pour onto the soil; ToolDepth again"]
        settle["SettlingSystem → ISoilVolume.Settle(GameScene.SettleBudget)<br/>slopes relax toward 35°"]
        dig --> settle
    end
    soil --> presentation["Presentation phase: camera<br/>(EngineSnapshot: toolFill, toolDepth, isCutting)"]
```

- The **machine phase** decides where the arm ends up. It reads the soil but never edits it.
- The **soil phase** edits the soil at the pose the machine phase chose: `Dig` removes or deposits soil,
  and `Settle` lets steep slopes slump within a fixed amount of work per tick.
- `ToolDepth` is measured twice: after the move (so the push limit and the drive see it) and after `Dig`,
  because cutting lowers the surface under the tool.
- While the tool cuts, `IsCutting` also slows the next tick's boom, stick and tool and keeps the machine
  from driving.

## The tool's geometry

Each digging tool describes itself in its own frame (origin at the coupler pin, +X toward the cutting
edge) as a `ToolDigging`. For buckets, `BucketProfile` derives it from the side profile:

| Part | What it is | Used for |
|---|---|---|
| `CuttingShape` | An `OrientedBox` over the opening that reaches in to the back of the shell | The soil that goes into the tool while it cuts, and the contact query `VolumeInside` |
| `OpeningNormal` | The direction the opening faces | Whether the tool moves "opening first" (cuts), and whether it holds its soil |
| `Outline` | The profile's five corners on both side plates (10 points) | How deep the tool is in the soil (`ToolContact.Depth`) |
| `TipPosition` (on `ITool`) | The middle of the cutting edge | The tip's velocity, and where poured soil lands |

Everything is placed in the world with the tool's transform from `ExcavatorKinematics`. The soil
only ever sees world-space shapes and points (AGENTS.md rule 11).

## The rules

All tuning values live in `DigTuning`. The tools differ only in their shape and `Capacity`.

### Cutting

The tool **cuts** in a step when all of these hold:

- it has room left (more than `FullTolerance` below its capacity);
- its tip moves at least `MinCuttingSpeed` (0.05 m/s) along `OpeningNormal`, so soil enters through
  the opening;
- there is soil inside its cutting shape.

`ToolLoad.WouldCut` checks the first two. The excavator asks `ISoilVolume.VolumeInside` for the third,
and in `ToolLoad.Step` an empty shape simply removes nothing.

Then `ISoilVolume.Remove` takes the soil inside the cutting shape, up to the room left, and the same
volume is added to `ToolLoad.FillVolume`. Cutting is instant today: whatever lies inside the box is
taken in one tick (#54 makes it gradual).

### Holding and pouring

The tool **holds** its soil while its opening is tilted at most `HoldAngle` (90°) from straight up.
Tilted further, it **pours** at `ReleaseRate` (1 m³/s), but only while its cutting edge is above the soil
surface. The soil is deposited as a cone at the angle of repose below the tip (`ISoilVolume.Deposit`).
Underground, or beyond the edge of the soil, the tool keeps its load.

### Contact: the push limit

A tool that does **not** cut in this step must not be pushed into the ground. This covers moving
back-first, being full, or being too slow. `ToolContact.Depth` is how far the lowest outline point
lies below `SurfaceHeight` (0 above the soil). For each of boom, stick and tool, in that fixed order,
`Excavator.Update`:

1. tries the joint's full step and measures the depth;
2. allows it if the depth stays within `max(MaxPushDepth, current depth)` (`MaxPushDepth` = 0.1 m);
3. otherwise bisects the step 8 times, keeps the farthest part that stays within the limit, and sets
   that joint's speed to 0.

As a result:

- A tool lowered back-first comes to rest about 0.1 m deep and removes nothing.
- A tool that is already deeper, for example one that just filled while cutting, can move out or along,
  but not further in.
- **The swing is never limited.** Swinging the bucket into a bank is allowed (contact of the house, boom
  and stick is out of scope).
- The drive is not limited by contact, but the machine stands still at once while the tool cuts or is
  deeper than `MaxPushDepth`.

The cut check uses the tip's motion over the **whole** step, so a stick-in combined with a curl counts as
one motion. `ToolLoad.Step` uses the same rule (`WouldCut`), so the prediction and the actual cut cannot
drift apart.

## Invariants

- **Volume is conserved.** What a tool removes, it holds; what it pours, the soil gains; `Settle` only
  moves soil. Soil volume plus fill stays constant up to rounding. `DigCarryDumpCycle_…` checks this
  every tick.
- **Deterministic.** There is no randomness or wall-clock time. Joints are checked in a fixed order and
  bisected a fixed number of times, so the same inputs give the same joints, depths and soil heights
  bit for bit (`SameInputSequence_…`).
- **Representation-neutral.** Gameplay code uses only `ISoilVolume`: `SurfaceHeight`, `VolumeInside`,
  `Remove`, `Deposit` and `Settle`. Only `HeightfieldSoil` knows about the grid, so voxel soil could
  replace it without touching these rules. (A heightfield cannot hold an overhang: soil above a removed
  part falls into the gap.)

## A dig cycle

With the keyboard (gamepad and touch give the same `ControlInput`):

1. **Stick out** (`L`) to reach forward.
2. **Lower the boom** (`K`) until the bucket touches the soil. At its default angle the opening faces the
   machine, so lowering is back-first and stops on the surface.
3. **Stick in** (`J`): the bucket moves opening first, cuts and fills.
4. **Raise and curl together** (`I` + `U`): the curl keeps the opening up while the boom lifts the bucket
   out. Raising alone can tip a bucket past its hold angle.
5. **Swing** (`Q`/`E`) and **dump** (`O`) above the soil.

Opening the bucket wide (`O`) before step 2 makes lowering a cut, so the bucket fills completely half a
meter deep in one stroke. Too open to curl in the soil, it then pours most of its load out on the way
up. Gradual filling (#54) is meant to make this natural.

## Testing

- `ToolContactTests` covers depth, the push limit (back-first, slow, full), free motion, swing, drive
  stop and determinism.
- `ToolLoadTests` covers cutting, holding, pouring above and below the surface, `WouldCut` and the bucket
  geometry.
- `HeightfieldSoilTests` covers `VolumeInside` and `Remove`; `SoilSettlingTests` covers settling.
- `DiggingTests` (unit) runs the dig, carry and dump cycle through `GameScene`.
- `DiggingTests` (E2E) covers holding `K` (`toolDepth` ≤ 0.11 m), the dig cycle with keys, dumping, and
  the dug area's color.

## Known limits

- Only the tool touches the soil; the boom, stick, house and undercarriage pass through it.
- Cutting is instant; there is no graded resistance (#54).
- No forces: the soil stops the arm but never lifts, tips or slows the machine.
