# Bagger: digging design

> **Status: agreed model (decisions D1–D5 taken on 2026-12-12, section 9).** Like [`game-design.md`](game-design.md), this is direction, not
> requirements: issues implement it, and issues win where they differ. It describes how the bucket and the
> soil should interact, so that every rule in `Excavators/` can be checked against one model.
> How the code works today is in [`src/Bagger.Core/Excavators/README.md`](../src/Bagger.Core/Excavators/README.md).

## 1. Why this document

Digging grew issue by issue: #6 (take soil, hold it, dump it), #53 (the bucket cannot pass through the
soil), #54 (gradual cutting and graded resistance). Each rule is sensible on its own, but they don't form
one model, and play-testing finds motions where the result is plainly wrong. The worst one (section 4) moves
soil with motions that cannot move soil.

This document sets out the model all digging rules should follow:

- for **every** motion of the bucket in the soil, what happens to the soil and to the arm;
- the cases players will try, with the expected result (section 7), which become tests;
- the decisions the maintainer still has to make (section 9).

## 2. How a real excavator digs

Side view of a bucket. The machine is on the left; the bucket is curled in, mouth up:

```
                 pin (stick)
                  o_______
                 /        \__  back (shell)
     mouth      /            \
   (opening) → |              |
                \            /  ← floor / heel
       teeth  ◄==\__________/
     cutting edge
```

- **Cutting edge and teeth.** The only part made to enter undisturbed soil. The teeth point along the
  floor of the bucket: the **cutting direction**.
- **Mouth.** The opening between the cutting edge and the top of the back. Soil can only get into the bucket
  through it.
- **Back, floor and side plates.** They can push loose soil, but cannot be driven into undisturbed soil:
  the machine stalls or lifts itself first.

The dig cycle (`game-design.md` §4): position the bucket opened, teeth down → **penetrate** with the teeth
leading (boom down, stick in) → **drag** at a depth of cut while the stick pulls in → **curl** to fill and
close the bucket → **lift** curled → **swing** → **dump** by opening → swing back.

Facts the model has to respect:

1. **Soil enters only when the cutting edge leads.** The edge moves roughly in the cutting direction, or
   sweeps soil into the mouth (curl, drag). A bucket pushed back-first, floor-first or sideways does not
   fill.
2. **Penetration takes force.** The deeper and faster the cut, the more the arm slows (#54, the Fundamental
   Earthmoving Equation).
3. **A full bucket heaps, then spills.** Soil beyond the heap falls over the sides and the edge, back into
   the trench. An operator curls to close the bucket instead of pulling on.
4. **The load stays only while the mouth faces up.** Tilted past horizontal, it pours: above ground at once,
   and once a buried bucket is lifted out, as soon as the mouth clears the soil.
5. **A buried bucket cannot swing.** The trench walls hold it, and the swing motor stalls against the soil.
   Operators lift the bucket out before swinging. Near the surface, swinging drags or pushes soil sideways
   (used to clean up).
6. **The machine does not drive while the bucket is in the soil.**

## 3. The model today (PR #82)

| Rule | Today |
|---|---|
| Cut | Soil is taken while the **tip's speed along the mouth's normal** is at least `MinCuttingSpeed` (0.05 m/s) and the bucket has room. In one tick it takes at most the slice the edge sweeps: width × depth of cut × displacement along the normal. |
| Resistance | Boom, stick and tool are slowed by the cutting force (FEE) while their commanded motion moves the edge along the mouth normal and the edge is below the surface. The swing is never slowed. |
| Contact | A boom, stick or tool step that does **not** cut may not push the tool deeper than `max(0.1 m, current depth)`. The swing is never blocked. |
| Full bucket | Counts as not cutting, so the contact rule holds it at its current depth: a bucket that fills while the stroke still goes deeper stops dead. (PR #82 first let it slice on through the soil; that was undone, see D2 and D5.) |
| Hold and pour | Holds while the mouth faces at most 90° from up. Tilted further, it pours above the surface and keeps its load underground. |
| Drive | Blocked while cutting or deeper than 0.1 m. |

## 4. Where it breaks (play-test findings)

Measured in a unit test on the flat level, built-in bucket, full-speed keys:

| # | Player does | What happens today | Why |
|---|---|---|---|
| B1 | Opens the bucket (`O`), then lowers the boom (`K`) | Sinks **0.72 m** into the soil and takes **0.11 m³** | The mouth and the teeth face back toward the machine, so the floor faces down. The edge moves down and back, about 55° from the teeth, on the floor side: the **floor** leads. A small part of the motion still points into the mouth, and the rule only asks for 0.05 m/s of that part. |
| B2 | Then swings (`Q`) | The buried bucket passes **4.6 m** through solid soil, nothing changes, and the resistance goes back to 100 % | The swing is never blocked or slowed, and is never a cut. |
| B3 | Then raises the boom (`I`) | The 0.11 m³ comes out and pours at the new place | The load from B1 is carried through the soil by B2. |
| B4 | Keeps pulling a full bucket | It stops dead; only raising the boom frees it | A full bucket is not cutting, so the contact rule blocks it. Breaks fact 3: the soil should spill. |
| B5 | Lifts a buried bucket out with the mouth tilted down | It keeps its load until it is above the soil | Breaks fact 4 only at the edge; minor. |

B1 to B3 together break the core promise: **soil may only move where the bucket really carries or pushes
it.**

## 5. Design principles

- **P1. Nothing passes through soil without a consequence.** Every motion of the bucket (from any joint,
  swing included) that reaches into soil does exactly one of three things: **cut** (soil enters through
  the mouth), **push** (soil is shoved ahead and heaps up), or is **blocked** (the joint stalls against the
  soil). There is no fourth "ghost" case.
- **P2. The cutting edge decides.** Soil enters only when the edge leads, judged by the **direction** of
  its motion relative to the bucket, not by a small speed threshold along one axis.
- **P3. Volume is conserved, and soil only moves where the bucket moves it.** Unchanged from AGENTS.md
  rule 11.
- **P4. Arcade, but predictable.** A player who looks at the bucket's angle and the stick's motion can
  predict the result. Few rules, forgiving tolerances, no hidden state.
- **P5. Deterministic and representation-neutral.** Everything goes through `ISoilVolume`, so voxel soil
  can replace the heightfield later.

## 6. Proposed model

### 6.1 Terms

- **e**: the cutting edge (the tip, today `ITool.TipPosition`).
- **c**: the cutting direction, along the teeth (from the heel to the edge along the floor). New in the
  tool data.
- **n**: the mouth normal (today `ToolDigging.OpeningNormal`). For the built-in bucket it is about 17° from
  **c**.
- **f**: the floor's outward normal, at right angles to **c**, on the side away from the mouth. New in the
  tool data.
- **v**: the edge's motion over the whole step, from **all** joints together (swing and drive included).
- **d**: the depth of cut, how far the edge is below the surface (today `DigForce.DepthOfCut`).

### 6.2 What a step does

For each step, with the edge or the bucket's outline below the surface:

| Case | Condition | Soil | Arm |
|---|---|---|---|
| **Cut** | The edge leads (see below). Room left. | The swept slice enters the bucket (as today). | Slowed by the cutting force (FEE), per joint. |
| **Spill** | As *Cut*, but the bucket is full. | The swept slice is removed and deposited at the surface in front of the mouth, back into the trench (D2). | As *Cut*. |
| **Push** | The back, floor or a side plate moves into soil, at most `SkimDepth` deep. | Pushed ahead: removed in front of that face and deposited as a heap just ahead of it (D3). | Slowed by a push force, larger than a cut at the same depth. |
| **Blocked** | Anything else that would take the outline deeper than it is (today's push limit), **swing included**. | Unchanged. | The step stops at the limit, and that joint stalls (speed 0). |
| **Free** | The motion takes the outline out of the soil, or keeps its depth without cutting. | Unchanged. | Not slowed. |

**The edge leads** when **v** points along the teeth (**v**·**c** > 0) and tilts from **c** toward the floor
side by at most `AttackTolerance` (about 20°). Toward the mouth side it may tilt up to 90°: there the edge sweeps
soil into the mouth. In other words, the floor must never lead:

```
          mouth side: up to 90° is a cut (the edge sweeps soil in)
                          ↑   ↗
   heel ═══ floor ═══ edge ────────► c  (along the teeth)
                             ↘  at most AttackTolerance
          floor side: beyond that the floor leads, no cut
```

This accepts penetration along the teeth, the drag (stick in) and the curl. It rejects B1, where the motion
is 55° toward the floor side.

### 6.3 Swing and drive

- The **swing** follows the same table as boom, stick and tool, so it never passes through soil (B2).
  Within `SkimDepth` the bucket's side plate **pushes** soil sideways (D3). Deeper, it is **blocked**.
- The swing meets the soil with a **graded side resistance** first (D4): it is slowed by the push force on
  the side plate against the swing's own hydraulic limit, eased like the other joints (#54), so it comes to
  rest instead of stopping in one tick. It gets a `JointMotion.MaxForce` from the same spec sheet (swing
  torque at the cutting edge's radius).
- The **drive** stays blocked while the bucket is deeper than `SkimDepth` (unchanged).

### 6.4 Holding and pouring

- Unchanged: the load stays while the mouth faces at most `HoldAngle` (90°) from up, and pours when tilted
  further.
- Fix for B5: a bucket whose mouth is above the surface pours, even when the tip is still in the soil.

### 6.5 Resistance

- The cut keeps the FEE of #54; a spill feels the same as a cut.
- A push has its own force, larger than a cut at the same depth: the face pushes the soil ahead of it
  instead of slicing it.
- Boom, stick and tool stall at the contact limit at once, as today. The swing eases into its stall (D4).

### 6.6 What the heightfield can show

- No overhangs. Soil above a buried bucket is "on top" of it, and a cut opens a trench from the surface.
- Pushing and spilling are "remove here, deposit there", which conserves the volume and settles to the
  angle of repose.
- The bucket's back can't leave a hollow in the soil. Under P1 it is blocked instead.

## 7. Scenarios

These become unit tests (the scene and the excavator) and, where visible, E2E tests. "Today" is the build
of PR #82.

| # | Player does | Expected | Today |
|---|---|---|---|
| S1 | Opens a little, lowers until the teeth are 0.2 m in, then stick in and curl | Fills gradually, the arm slows | ✅ |
| S2 | Default bucket angle (mouth facing the machine), lowers the boom | Stops on the surface, takes nothing | ✅ |
| S3 | Bucket fully opened, lowers the boom (B1) | Stops on the surface, or at most skims; takes no measurable soil | ❌ plunges 0.72 m, takes 0.11 m³ |
| S4 | Bucket buried, swings (B2) | The swing slows and comes to rest against the soil; nothing passes through | ❌ swings through freely |
| S5 | Bucket buried and full, raises the boom with the mouth up | Comes out with its load | ✅ |
| S6 | Bucket fills mid-stroke, keeps pulling (B4) | Finishes the stroke; what it sweeps spills visibly in front of the mouth; volume conserved | ❌ stops dead |
| S7 | Curls in place with the teeth 0.3 m in | Fills, the curl slows | ✅ |
| S8 | Teeth 5 cm in, stick in with the bucket flat (grading) | Takes a thin slice, barely slowed | ✅ |
| S9 | Bucket touches the surface, swings | Pushes soil sideways into a heap, slowed; volume conserved | ❌ swings freely, moves nothing |
| S10 | Tries to drive with the bucket in the soil | Does not drive | ✅ |
| S11 | Lifts a buried bucket with the mouth tilted down (B5) | Pours as soon as the mouth clears the soil | ⚠️ pours once the tip is out |
| S12 | Any scripted sequence | Soil + bucket volume constant every tick; same inputs, same result | ✅ |

## 8. Out of scope

- Soil types, hardness, moisture, rock, swell factor (`game-design.md` §10).
- The boom, stick, house or undercarriage touching the soil.
- The soil lifting, tipping or sliding the machine.
- Voxel soil (overhangs, tunnels).

## 9. Decisions

Taken by the maintainer on 2026-12-12.

| # | Question | Decision |
|---|---|---|
| D1 | How far may the motion tilt toward the floor and still cut (`AttackTolerance`)? | **20°**, tuned by play-testing (options were 10°, 20° and 30°). |
| D2 | What does a full bucket do when it keeps cutting? | **Spill:** the slice it sweeps is removed and deposited at the surface in front of the mouth, back into the trench. (Not chosen: blocked like any non-cutting step; passing through, as PR #82 first did.) |
| D3 | Does the bucket push soil (bulldoze, sideways drag) near the surface? | **Yes,** at most `SkimDepth` deep, with its own push force. (Not chosen: always blocked.) |
| D4 | Should the swing be slowed before it is blocked? | **Yes, a graded side resistance first,** so the swing comes to rest against the soil. (Not chosen: blocked at once.) |
| D5 | What happens to PR #82's full-bucket change? | **Undone in #82,** so #82 stays within #54; the spill (D2) gets its own issue. |

`SkimDepth` is today's `DigTuning.MaxPushDepth` (0.1 m), renamed when the push is built.

## 10. Next steps

Issues from this model (with the `write-issue` skill), each with its scenarios from section 7 as acceptance
criteria, in this order:

1. **Cut only while the cutting edge leads** (P2, D1; S3, and S1, S7, S8 stay as they are). Adds **c** and
   **f** to the tool data.
2. **The swing meets the soil** (P1, D4; S4): graded side resistance, then blocked; a swing force from the
   spec sheet.
3. **A full bucket spills what it can't hold** (D2; S6). After 1.
4. **The bucket pushes soil near the surface** (D3; S9): back, floor and side plates, swing included.
   After 1 and 2.
5. **Pour as soon as the mouth clears the soil** (S11). Independent.

`Excavators/README.md` keeps describing the code; this document keeps the model and the decisions.
