---
name: issue-to-pr
description: >
  End-to-end workflow for implementing a GitHub issue in the bagger repo and delivering it as a pull
  request for review. USE FOR: "work on issue #N", "implement #N", "pick up the next issue", picking a
  branch name, opening the draft PR, the pre-review checklist, writing the PR description, marking it
  ready for review, responding to review comments.
  DO NOT USE FOR: drafting new issues (use write-issue).
---

# Issue → branch → PR

The maintainer reviews every PR before it is merged to `main`. Your job ends with a green, reviewable
PR, never with a merge.

## 1. Understand the issue

```bash
gh api repos/{owner}/{repo}/issues/<N>             # title, body, labels
gh api repos/{owner}/{repo}/issues/<N>/comments    # clarifications
gh api repos/{owner}/{repo}/issues/<N>/dependencies/blocked_by \
  --jq '.[] | "#\(.number) \(.state) \(.title)"'  # blockers
```

- **Blockers first.** If any *blocked by* issue is still `open`, do not start: tell the user which
  issues block it and suggest working on the first unblocked one instead. Proceed only if the user
  explicitly says to; then branch from the blocker's branch and note it in the PR.
- "Pick up the next issue": choose the lowest-numbered open issue in the earliest open milestone
  whose blockers are all closed (`gh api 'repos/{owner}/{repo}/issues?state=open&milestone=<n>'`).
  Milestone titles sort in work order (`Phase 1`, `Phase 2`, `Phase 2b`, `Phase 2c`, `Phase 2d`,
  `Phase 3`, `Phase 4`, …), so "earliest" means first by title, not by milestone number. Issues from a later
  milestone are started only when the user names them.

- Extract the **acceptance criteria** and **test expectations**; they define the scope.
- If something essential is ambiguous, ask (comment on the issue or ask the user) before coding.
  Small, reversible decisions: decide, and list them under "Decisions" in the PR.
- Check the architecture rules in `AGENTS.md`; decide which layer each change belongs in
  (Core = logic, Web = interop glue, wwwroot = JS primitives).

## 2. Branch

- Name: `issue-<N>-<short-kebab-slug>`, created from an up-to-date `main`.
- If the environment assigns a branch (e.g. `claude/...` in Claude Code cloud sessions), use it.

## 3. Open a draft PR after the first commit

Make a first small commit early (for example the first unit tests of step 4), then push the branch
and open a **draft** PR right away, so the issue shows as
*In progress* on the maintainer's project board (its *Pull request linked to issue* workflow reacts to
a PR that closes the issue; agents cannot edit the board directly).

- Title in Conventional Commits format with the issue number, e.g. `feat(render): add orbit camera (#7)`.
- Body: the PR template with at least `Closes #<N>` and a one-line summary; fill in the rest in step 6.
- REST (where `gh pr` is unavailable):
  `gh api repos/{owner}/{repo}/pulls -f title=... -f head=<branch> -f base=main -F draft=true -F body=@body.md`.
- Keep committing and pushing to the branch; CI runs on the draft as well.

## 4. Implement test-first

1. Write/extend unit tests in `tests/Bagger.Core.Tests` for new logic; watch them fail.
2. Implement in `src/Bagger.Core`; make the tests pass.
3. Wire browser-facing parts in `src/Bagger.Web` (see the `wasm-interop` and `webgl-rendering` skills).
4. Add E2E coverage in `tests/Bagger.E2E` for anything observable in the browser
   (see `e2e-browser-tests`). Extend `EngineSnapshot` if tests need new observable state.
5. Commit in logical steps using **Conventional Commits** (rules in `AGENTS.md`, Workflow step 4):
   `<type>(<optional scope>): <imperative summary>`, ≤ 72 chars, no trailing period; body explains
   why; footer `Refs #<N>`. Typical sequence for a feature: `feat(core): …`, `feat(web): …`,
   `test(e2e): …`, `docs(agents): …`.

## 5. Pre-review checklist (run all, fix all)

```bash
dotnet build                                  # zero warnings (warnings are errors)
dotnet format --verify-no-changes
dotnet test --project tests/Bagger.Core.Tests --coverage --coverage-output-format cobertura \
  --coverage-output coverage.cobertura.xml --coverage-settings "$PWD/codecoverage.settings.xml" \
  --results-directory "$PWD/TestResults/unit"
dotnet run eng/check-coverage.cs -- TestResults/unit/coverage.cobertura.xml
dotnet test --project tests/Bagger.E2E
```

Also update any docs the change affects (`AGENTS.md`, `README.md`, skills).

## 6. Mark the PR ready for review

- PRs are merged with **rebase and merge**, so **every commit** on the branch reaches `main` and
  counts for the release version (see "Releases" in `AGENTS.md`); the title follows the same rules
  in case of a squash merge.
- Fill every section of `.github/pull_request_template.md` in the PR body (keep `Closes #<N>`):
  `gh api -X PATCH repos/{owner}/{repo}/pulls/<PR> -F body=@body.md`.
- Mark it ready: `gh pr ready <PR>`. Marking ready needs GraphQL; where only REST works, follow the
  environment's own instructions for it (Claude Code cloud sessions document an endpoint).
- Report the PR link to the user. Do not merge, do not approve.

## 7. Review feedback

- Address each comment with a new commit; reply briefly with what changed.
- Do not force-push once review has started. Do not resolve threads you did not address.
- Re-run the full checklist before pushing.
