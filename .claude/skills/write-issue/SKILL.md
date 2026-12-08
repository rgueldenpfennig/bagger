---
name: write-issue
description: >
  Draft or refine GitHub issues for the bagger game so an agent can implement each one in a single PR.
  USE FOR: "write an issue for…", "turn this idea into issues", splitting a feature into iterations,
  reviewing an issue for missing acceptance criteria or test expectations.
  DO NOT USE FOR: implementing issues (use issue-to-pr).
---

# Writing implementable issues

Issues are the requirements for this project. A good issue can be implemented and reviewed as **one
PR** (roughly ≤ 1 day of work, ≤ ~500 changed lines excluding tests).

## Structure (matches `.github/ISSUE_TEMPLATE/feature.yml`)

1. **Goal**: one or two sentences, from the player's or developer's point of view.
2. **Context**: why now, links to related issues, constraints.
3. **Acceptance criteria**: a checklist of observable, testable outcomes. Prefer
   Given/When/Then or concrete numbers ("the excavator arm rotates at most 90°/s").
4. **Test expectations**: which behavior needs unit tests, which needs browser (E2E) tests, and
   which state the E2E tests must be able to observe via `window.bagger.getState()`.
5. **Out of scope**: what must *not* be done in this issue (prevents scope creep).
6. **Notes**: optional design hints, references, open questions.

## Guidelines

- Start from `docs/game-design.md`: new issues should fit its pillars, input platforms and planned
  systems (S1–S13). Refer to the system or section an issue implements in its Context. When the
  maintainer makes a new product decision, add it to the decision log there (in a docs PR).
- Gameplay and learning content must be realistic. Real-world facts shown to players (dimensions,
  safety limits, colour codes) need a named source in the issue.
- UI and input issues must cover keyboard, gamepad and touch, or say explicitly which are out of
  scope.
- One concern per issue; split "X and Y" features. Order issues so each builds on merged work.
- Make criteria verifiable by automated tests. Avoid "looks good" / "feels smooth" unless paired
  with a measurable proxy (frame time, step count, pixel color at a point, position after N steps).
- Name keyboard inputs by `KeyboardEvent.code` (`KeyW`, `ArrowLeft`, `Space`).
- **Text and units:** an issue that adds player-facing text asks for translation keys in every
  supported language (English and German), with real trade terms in each and the source for them;
  texts with values use placeholders. Quantities are specified in SI units and shown through the unit
  formatter (metric and imperial); state which quantity each displayed value is (length, volume,
  speed, mass, angle). See `AGENTS.md` rule 9 and `docs/game-design.md` section 7.
- Respect the architecture in `AGENTS.md` (Core vs Web, determinism, `IGraphicsDevice`).
- Labels: `feature`, `engine`, `rendering`, `gameplay`, `testing`, `tooling`, `bug`.
- **Dependencies:** after creating an issue, record each prerequisite as a native *blocked by*
  relationship (the API takes the blocker's numeric `id`, not its number):
  `gh api -X POST repos/{owner}/{repo}/issues/<N>/dependencies/blocked_by -F issue_id=$(gh api repos/{owner}/{repo}/issues/<blocker> --jq .id)`.
  Avoid cycles; mention the dependencies in the issue's Context section as well.
- **Milestone:** assign the issue to the phase milestone it belongs to
  (`gh api -X PATCH repos/{owner}/{repo}/issues/<N> -F milestone=<milestone number>`); list them with
  `gh api repos/{owner}/{repo}/milestones`.
- Show the draft to the user before creating it on GitHub, unless they asked you to file it
  directly. REST: `gh api repos/{owner}/{repo}/issues -f title=... -F body=@issue.md`.
