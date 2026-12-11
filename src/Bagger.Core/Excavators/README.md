# Digging and soil contact

How the excavator's tool and the soil act on each other: cutting, carrying, dumping, and the contact
that keeps a tool from passing through the ground. This README describes what is implemented. The
rules live in code (`Excavator`, `ToolLoad`, `ToolContact`, `DigForce`, `DigTuning`, `ISoilVolume`), and this page
shows how they fit together and why. The direction for later digging work is in
[`docs/game-design.md`](../../../docs/game-design.md) (pillar *Satisfying earthmoving*).

There is no physics engine. Digging is a set of **kinematic rules**: the player's input moves the
joints, and the soil takes soil up, gives it back, stops a step, or slows the joints that push a cut. It
never pushes the machine.

## One tick of digging

The scene's `World` runs its systems once per 60 Hz tick in a fixed order (AGENTS.md rule 10).
Digging takes part in two phases:

```mermaid
flowchart TD
    input["Input phase<br/>PlayerInputSystem → World.Controls"] --> machine
    subgraph machine["Machine phase: MachineSystem → Excavator.Update(controls, dt, area, soil)"]
        resist["1. Dig resistance: each of boom, stick and tool that pushes the cut<br/>eases toward clamp(1 − F / Fmax, 0, 1) of its speed"]
        joints["2. Step every joint toward its commanded speed × that scale"]
        drive["3. Drive: stand still at once while cutting or deeper than MaxPushDepth;<br/>otherwise ease the drive, keep inside the play area, follow the ground"]
        cut{"4. Would this step slice through the soil?<br/>ToolLoad.WouldSlice + edge below the surface + soil in the cutting shape"}
        push["5. Push limit: boom, then stick, then tool;<br/>a step deeper than the limit is bisected back and that joint stops"]
        depth["ToolDepth at the new pose"]
        resist --> joints --> drive --> cut
        cut -- "yes: move freely" --> depth
        cut -- "no" --> push --> depth
    end
    machine --> soil
    subgraph soil["Soil phase"]
        dig["DiggingSystem → Excavator.Dig → ToolLoad.Step<br/>cut the swept slice into the tool, or pour onto the soil;<br/>depth of cut, cutting speed and ToolDepth again"]
        settle["SettlingSystem → ISoilVolume.Settle(GameScene.SettleBudget)<br/>slopes relax toward 35°"]
        dig --> settle
    end
    soil --> presentation["Presentation phase: camera<br/>(EngineSnapshot: toolFill, toolDepth, isCutting, digResistance)"]
```

- The **machine phase** decides where the arm ends up. It reads the soil but never edits it.
- The **soil phase** edits the soil at the pose the machine phase chose: `Dig` removes or deposits soil,
  and `Settle` lets steep slopes slump within a fixed amount of work per tick.
- `ToolDepth` is measured twice: after the move (so the push limit and the drive see it) and after `Dig`,
  because cutting lowers the surface under the tool.
- The dig resistance of the next tick uses the depth of cut and cutting speed that `Dig` measured. While the
  tool cuts, `IsCutting` also keeps the machine from driving.

## The tool's geometry

Each digging tool describes itself in its own frame (origin at the coupler pin, +X toward the cutting
edge) as a `ToolDigging`. For buckets, `BucketProfile` derives it from the side profile:

| Part | What it is | Used for |
|---|---|---|
| `CuttingShape` | An `OrientedBox` over the opening that reaches in to the back of the shell | The soil that goes into the tool while it cuts, and the contact query `VolumeInside`; its width is the `CuttingWidth` (between the side plates), its length along the opening the `OpeningLength` |
| `OpeningNormal` | The direction the opening faces | Whether the tool moves "opening first" (cuts), and whether it holds its soil |
| `Outline` | The profile's five corners on both side plates (10 points) | How deep the tool is in the soil (`ToolContact.Depth`) |
| `TipPosition` (on `ITool`) | The middle of the cutting edge | The tip's velocity, and where poured soil lands |

Everything is placed in the world with the tool's transform from `ExcavatorKinematics`. The soil
only ever sees world-space shapes and points (AGENTS.md rule 11).

## The rules

All tuning values live in `DigTuning`. The tools differ only in their shape and `Capacity`; the joints
differ in their hydraulic limit `JointMotion.MaxForce`.

### Cutting

The tool **cuts** in a step when all of these hold:

- it has room left (more than `FullTolerance` below its capacity);
- its tip moves at least `MinCuttingSpeed` (0.05 m/s) along `OpeningNormal`, so soil enters through
  the opening;
- there is soil inside its cutting shape.

`ToolLoad.WouldCut` checks the first two. The excavator asks `ISoilVolume.VolumeInside` for the third,
and in `ToolLoad.Step` an empty shape simply removes nothing.

A **full** tool that still leads with its edge fast enough **slices** on (`ToolLoad.WouldSlice`: the
second rule without the first): it moves through the soil like a cutting tool, against the same
resistance, but takes nothing in. The soil it sweeps counts as spilling over its sides and stays in the
ground, so the volume is conserved. This lets the player finish a stroke after the bucket filled deep in
the soil, instead of raising the boom to get it out.

Cutting is **gradual**: in one tick the tool takes at most the slice its cutting edge sweeps,

> cutting width × depth of cut × the edge's displacement along `OpeningNormal` × (1 + `SweptVolumeTolerance`),

and never more than the room left. `ISoilVolume.Remove` takes that much from the cutting shape (a
heightfield lowers every column under the box by the same share), and the same volume is added to
`ToolLoad.FillVolume`. The **depth of cut** (`DigForce.DepthOfCut`) is how far the cutting edge lies below
the surface, at most the `OpeningLength`. The surface is the higher of the one above the edge and the one
`CutLookahead` (0.25 m) ahead of it, because the cut itself has already lowered the soil right above the
edge. Dragging the 0.7 m³ bucket (0.92 m between the side plates) 0.3 m deep fills it after about 2.5 m.

### Resistance

While the cutting edge is below the surface, full or not, the soil resists with a force
(`DigForce.Cutting`), a simplified form of the Fundamental Earthmoving Equation (Reece 1964; McKyes,
*Soil Cutting and Tillage*, 1985):

> F = w · (γ · d² · Nγ + c · d · Nc) · (1 + k · v)

with the cutting width w, the depth of cut d, the cutting speed v along the opening, and one soil type in
`DigTuning`: unit weight γ = 17.7 kN/m³, cohesion c = 10 kPa, Nγ = 18, Nc = 5, k = 0.1 s/m. The
factors are larger than for real soil: they are tuned so the arm feels the soil against the spec-sheet
forces.

Each joint has a hydraulic limit `JointMotion.MaxForce`, the force its cylinders exert at the cutting
edge. The built-in values are those of a Komatsu PC170LC-11 (17.5–18.7 t, 2.61 m arm; brochure, ISO 6015,
without Power Max): bucket digging force 113 kN for the tool, arm crowd force 80.4 kN for the stick.
Spec sheets give no boom force, so the boom gets the bucket digging force; the swing has none.

Before the joints move (`Excavator.Update`), each of boom, stick and tool whose **commanded** motion moves
the cutting edge the way the opening faces (a finite difference of the forward kinematics) pushes the cut
and aims for `DigForce.SpeedScale` = clamp(1 − F / MaxForce, 0, 1) of its speed. Every other joint (one
that pulls the tool out back first, or does not move) aims for full speed, and the swing is never slowed.
The scale eases toward its target (`DigForce.Ease`): exponentially with `ResistanceTimeConstant` (0.15 s),
by at least `MinResistanceRate` (1 per second, so it arrives) and at most `MaxResistanceStep` (20
percentage points) per tick. The joint's input is multiplied by the scale.

With the bucket and the built-in joints, at any cutting speed up to the stick's top speed:

| Depth of cut | Stick | Boom and tool |
|---|---|---|
| 5 cm (a scrape) | 95–96 % | 96–97 % |
| 0.3 m | 35–50 % | 54–64 % |
| 0.45 m | stalls | 8–29 % |
| 0.52 m and deeper (the opening is 1.33 m long) | stalls | 10 % or less |

`Excavator.DigResistance` (and `digResistance` in the snapshot) is the scale of the slowest of boom, stick
and tool. A stalled joint stays stalled while the player pushes on; easing off the input, or lifting the
tool out with a joint that is not slowed, frees it within half a second.

### Holding and pouring

The tool **holds** its soil while its opening is tilted at most `HoldAngle` (90°) from straight up.
Tilted further, it **pours** at `ReleaseRate` (1 m³/s), but only while its cutting edge is above the soil
surface. The soil is deposited as a cone at the angle of repose below the tip (`ISoilVolume.Deposit`).
Underground, or beyond the edge of the soil, the tool keeps its load.

### Contact: the push limit

A tool that does **not** slice in this step must not be pushed into the ground. This covers moving
back-first or too slowly (a full tool that leads with its edge slices on, see Cutting). `ToolContact.Depth` is how far the lowest outline point
lies below `SurfaceHeight` (0 above the soil). For each of boom, stick and tool, in that fixed order,
`Excavator.Update`:

1. tries the joint's full step and measures the depth;
2. allows it if the depth stays within `max(MaxPushDepth, current depth)` (`MaxPushDepth` = 0.1 m);
3. otherwise bisects the step 8 times, keeps the farthest part that stays within the limit, and sets
   that joint's speed to 0.

As a result:

- A tool lowered back-first comes to rest about 0.1 m deep and removes nothing.
- A tool that is already deeper, for example one that cut there and is now pulled back-first, can move
  out or along, but not further in.
- **The swing is never limited.** Swinging the bucket into a bank is allowed (contact of the house, boom
  and stick is out of scope).
- The drive is not limited by contact, but the machine stands still at once while the tool cuts or is
  deeper than `MaxPushDepth`.

The slice check uses the tip's motion over the **whole** step, so a stick-in combined with a curl counts as
one motion. `ToolLoad.Step` uses the same rule (`WouldCut`, which is `WouldSlice` with room left), so the
prediction and the actual cut cannot drift apart.

## Invariants

- **Volume is conserved.** What a tool removes, it holds; what it pours, the soil gains; `Settle` only
  moves soil. Soil volume plus fill stays constant up to rounding. `DigCarryDumpCycle_…` checks this
  every tick.
- **Deterministic.** There is no randomness or wall-clock time. Joints are checked in a fixed order and
  bisected a fixed number of times, so the same inputs give the same joints, depths, fill, dig resistance
  and soil heights bit for bit (`SameInputSequence_…`).
- **Representation-neutral.** Gameplay code uses only `ISoilVolume`: `SurfaceHeight`, `VolumeInside`,
  `Remove`, `Deposit` and `Settle`. Only `HeightfieldSoil` knows about the grid, so voxel soil could
  replace it without touching these rules. (A heightfield cannot hold an overhang: soil above a removed
  part falls into the gap.)

## A dig cycle

With the keyboard (gamepad and touch give the same `ControlInput`):

1. **Stick out** (`L`) to reach forward.
2. **Open the bucket** (`O`) a little, so its teeth lead and the opening faces forward and down.
3. **Lower the boom** (`K`) until the teeth are a little way in the soil. Lowering the opened bucket is a
   cut, so it does not stop on the surface: lowered fast and long, it plunges until the soil stalls the boom.
4. **Stick in and curl** (`J` + `U`): the bucket moves opening first and fills gradually while the soil
   slows the arm. A shallow stroke is fast and takes little; a deep one is slow and can stall. A stroke
   that starts 0.15–0.3 m deep fills most of the bucket. A bucket that fills before the stroke ends slices
   on through the soil, so the stroke can be finished.
5. **Raise and curl together** (`I` + `U`): the curl keeps the opening up while the boom lifts the bucket
   out. Raising alone can tip a bucket past its hold angle and pour its soil out.
6. **Swing** (`Q`/`E`) and **dump** (`O`) above the soil.

At the bucket's default angle the opening faces the machine: lowering it is back-first and stops on the
surface, and the teeth stay above it, so the stick alone only scrapes.

## Testing

- `ToolContactTests` covers depth, the push limit (back-first, slow, full and slow), a full bucket that
  slices on, free motion, swing, drive stop and determinism.
- `ToolLoadTests` covers cutting (the swept slice per tick, the constant-depth drag), holding, pouring above
  and below the surface, `WouldCut`, `WouldSlice` and the bucket geometry.
- `DigForceTests` covers the force, the speed scale of the built-in joints at 5 cm, 0.3 m and over-deep
  cuts, the ditch bucket, the easing and the depth of cut.
- `HeightfieldSoilTests` covers `VolumeInside` and `Remove`; `SoilSettlingTests` covers settling.
- `DiggingTests` (unit) runs the dig, carry and dump cycle through `GameScene`, checks which joints the
  soil slows and how they recover, and that a bucket that fills deep in the soil finishes its stroke.
- `DiggingTests` (E2E) covers holding `K` (`toolDepth` ≤ 0.11 m), the dig cycle, dumping, the dug area's
  color, and `digResistance` and the gradual fill during a realistic dig. The digs use the scripted
  gamepad at part speed: in headless Chromium a held key overshoots by many ticks and plunges the bucket.

## Known limits

- Only the tool touches the soil; the boom, stick, house and undercarriage pass through it.
- One soil type; no hardness, moisture, rock or swell factor.
- The soil slows the arm but never lifts, tips or slides the machine.
- While a step cuts or slices, the arm moves freely; the push limit only acts on steps that do not. So a fast
  boom can push an opened bucket deeper than the soil's slowdown catches up with (it eases over 0.15 s).
