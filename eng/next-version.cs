// Calculates the next release version from the Conventional Commits since the last v* tag and writes the
// release notes. Every non-merge commit counts; the largest bump wins:
//   feat → minor; fix, perf, every other type and non-conventional subjects → patch;
//   breaking (`type!:` or a `BREAKING CHANGE:` footer) → minor while 0.x, major from 1.0 on.
// Without a previous tag the version is 0.1.0; without commits since the tag it stays the tag's version.
//
// Usage (from the repository root, with the full history and tags fetched):
//   dotnet run eng/next-version.cs                          prints previous-tag=…, version=…, commits=…
//                                                           (key=value lines, ready for $GITHUB_OUTPUT)
//   dotnet run eng/next-version.cs -- --notes <file> [--repo-url https://github.com/<owner>/<repo>]
//                                                           also writes the release notes (Markdown)
//   dotnet run eng/next-version.cs -- --self-test           checks the calculation against fixture commits
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

if (args.Contains("--self-test"))
{
    return SelfTest.Run();
}

string? Option(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

var notesPath = Option("--notes");
var repoUrl = Option("--repo-url");

var head = Git.Run("rev-parse", "HEAD").Trim();
var previous = Release.LatestTag(Git.Run("tag", "--merged", "HEAD", "--list", "v*").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
var range = previous is null ? "HEAD" : $"{previous.Value.Tag}..HEAD";
var commits = GitCommit.ParseLog(Git.Run("log", "--format=%H%x1f%P%x1f%s%x1f%b%x1e", range));
var plan = Release.Plan(previous?.Version, commits, head);

Console.WriteLine($"previous-tag={previous?.Tag}");
Console.WriteLine($"version={plan.Version}");
Console.WriteLine($"commits={plan.Changes.Count}");
if (notesPath is not null)
{
    File.WriteAllText(notesPath, ReleaseNotes.Render(plan.Changes, repoUrl));
}

return 0;

/// <summary>A commit as <c>git log</c> reports it.</summary>
internal sealed record GitCommit(string Sha, IReadOnlyList<string> Parents, string Subject, string Body)
{
    public bool IsMerge => Parents.Count > 1;

    /// <summary>Parses <c>git log --format=%H%x1f%P%x1f%s%x1f%b%x1e</c>.</summary>
    public static IReadOnlyList<GitCommit> ParseLog(string log) =>
        [.. log.Split('\x1e', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(record => record.Split('\x1f'))
            .Select(fields => new GitCommit(
                fields[0],
                fields[1].Split(' ', StringSplitOptions.RemoveEmptyEntries),
                fields[2],
                fields.Length > 3 ? fields[3].Trim() : string.Empty))];
}

internal readonly record struct SemVersion(int Major, int Minor, int Patch) : IComparable<SemVersion>
{
    public static SemVersion? TryParseTag(string tag)
    {
        var match = Regex.Match(tag, @"^v(\d+)\.(\d+)\.(\d+)$");
        return match.Success
            ? new SemVersion(Number(match.Groups[1].Value), Number(match.Groups[2].Value), Number(match.Groups[3].Value))
            : null;
    }

    public SemVersion Apply(Bump bump) => bump switch
    {
        Bump.Major when Major == 0 => new(0, Minor + 1, 0), // Breaking changes before 1.0 bump the minor version.
        Bump.Major => new(Major + 1, 0, 0),
        Bump.Minor => new(Major, Minor + 1, 0),
        Bump.Patch => new(Major, Minor, Patch + 1),
        _ => this,
    };

    public int CompareTo(SemVersion other) =>
        Major != other.Major ? Major.CompareTo(other.Major)
        : Minor != other.Minor ? Minor.CompareTo(other.Minor)
        : Patch.CompareTo(other.Patch);

    public override string ToString() => $"{Major}.{Minor}.{Patch}";

    private static int Number(string digits) => int.Parse(digits, CultureInfo.InvariantCulture);
}

internal enum Bump
{
    None,
    Patch,
    Minor,
    Major,
}

/// <summary>A commit subject read as a Conventional Commit; <see cref="Type"/> is null when it is not one.</summary>
internal sealed record CommitMessage(string? Type, string? Scope, bool Breaking, string Description, int? Reference)
{
    private static readonly Regex Header = new(@"^(?<type>[A-Za-z]+)(?:\((?<scope>[^()]+)\))?(?<breaking>!)?: (?<description>\S.*)$");
    private static readonly Regex BreakingFooter = new(@"^BREAKING[ -]CHANGE: ", RegexOptions.Multiline);
    private static readonly Regex TrailingReference = new(@"\s*\(#(?<number>\d+)\)\s*$");

    public static CommitMessage Parse(string subject, string body)
    {
        var reference = TrailingReference.Match(subject);
        int? number = reference.Success ? int.Parse(reference.Groups["number"].Value, CultureInfo.InvariantCulture) : null;
        var text = reference.Success ? subject[..reference.Index] : subject.Trim();
        var footerBreaking = BreakingFooter.IsMatch(body);
        var header = Header.Match(text);
        return header.Success
            ? new CommitMessage(
                header.Groups["type"].Value.ToLowerInvariant(),
                header.Groups["scope"].Success ? header.Groups["scope"].Value.Trim() : null,
                header.Groups["breaking"].Success || footerBreaking,
                header.Groups["description"].Value.Trim(),
                number)
            : new CommitMessage(null, null, footerBreaking, text, number);
    }

    public Bump Bump => Breaking ? Bump.Major : Type == "feat" ? Bump.Minor : Bump.Patch;
}

/// <summary>A non-merge commit of a release with the pull request that brought it in, if known.</summary>
internal sealed record Change(GitCommit Commit, CommitMessage Message, int? PullRequest);

internal sealed record ReleasePlan(SemVersion Version, IReadOnlyList<Change> Changes);

internal static class Release
{
    private static readonly Regex MergedPullRequest = new(@"^Merge pull request #(?<number>\d+) ");

    public static (string Tag, SemVersion Version)? LatestTag(IEnumerable<string> tags)
    {
        (string Tag, SemVersion Version)? latest = null;
        foreach (var tag in tags)
        {
            if (SemVersion.TryParseTag(tag) is { } version && (latest is null || version.CompareTo(latest.Value.Version) > 0))
            {
                latest = (tag, version);
            }
        }

        return latest;
    }

    /// <summary>
    /// The version after <paramref name="previous"/> (null: no release yet) for the commits since it (all of
    /// <c>previous..head</c>, newest first as <c>git log</c> lists them, merge commits included). The changes are
    /// the non-merge commits, oldest first.
    /// </summary>
    public static ReleasePlan Plan(SemVersion? previous, IReadOnlyList<GitCommit> commits, string head)
    {
        var pullRequests = PullRequests(commits, head);
        var changes = commits
            .Where(commit => !commit.IsMerge)
            .Reverse()
            .Select(commit =>
            {
                var message = CommitMessage.Parse(commit.Subject, commit.Body);
                return new Change(commit, message, pullRequests.TryGetValue(commit.Sha, out var number) ? number : message.Reference);
            })
            .ToList();

        var bump = changes.Count == 0 ? Bump.None : changes.Max(change => change.Message.Bump);
        var version = previous is null ? new SemVersion(0, 1, 0) : previous.Value.Apply(bump);
        return new ReleasePlan(version, changes);
    }

    // Each "Merge pull request #N" on head's first-parent chain brought in the commits reachable from its
    // second parent but not from its first. Rebase merges leave no merge commit; their (#N) is used instead.
    private static Dictionary<string, int> PullRequests(IReadOnlyList<GitCommit> commits, string head)
    {
        var bySha = commits.ToDictionary(commit => commit.Sha);
        var result = new Dictionary<string, int>();
        for (var sha = head; bySha.TryGetValue(sha, out var commit) && commit.Parents.Count > 0; sha = commit.Parents[0])
        {
            var merge = MergedPullRequest.Match(commit.Subject);
            if (!commit.IsMerge || !merge.Success)
            {
                continue;
            }

            var number = int.Parse(merge.Groups["number"].Value, CultureInfo.InvariantCulture);
            var mainline = Reachable(bySha, commit.Parents[0]);
            foreach (var brought in Reachable(bySha, commit.Parents[1]).Where(sha => !mainline.Contains(sha)))
            {
                result.TryAdd(brought, number);
            }
        }

        return result;
    }

    private static HashSet<string> Reachable(Dictionary<string, GitCommit> bySha, string start)
    {
        var seen = new HashSet<string>();
        var pending = new Stack<string>([start]);
        while (pending.TryPop(out var sha))
        {
            if (bySha.TryGetValue(sha, out var commit) && seen.Add(sha))
            {
                foreach (var parent in commit.Parents)
                {
                    pending.Push(parent);
                }
            }
        }

        return seen;
    }
}

internal static class ReleaseNotes
{
    /// <summary>
    /// Features (<c>feat</c>), fixes (<c>fix</c>, <c>perf</c>) and a collapsed list of other changes (the other
    /// types and non-conventional subjects), each entry linked to its pull request.
    /// </summary>
    public static string Render(IReadOnlyList<Change> changes, string? repoUrl)
    {
        var features = changes.Where(change => change.Message.Type == "feat").ToList();
        var fixes = changes.Where(change => change.Message.Type is "fix" or "perf").ToList();
        var other = changes.Except(features).Except(fixes).ToList();

        var notes = new StringBuilder();
        Section(notes, "## Features", features, repoUrl);
        Section(notes, "## Fixes", fixes, repoUrl);
        if (other.Count > 0)
        {
            notes.Append("<details>\n<summary>Other changes</summary>\n\n");
            Entries(notes, other, repoUrl);
            notes.Append("\n</details>\n");
        }

        return notes.Length == 0 ? "No changes.\n" : notes.ToString();
    }

    private static void Section(StringBuilder notes, string heading, List<Change> changes, string? repoUrl)
    {
        if (changes.Count == 0)
        {
            return;
        }

        notes.Append(heading).Append("\n\n");
        Entries(notes, changes, repoUrl);
        notes.Append('\n');
    }

    private static void Entries(StringBuilder notes, List<Change> changes, string? repoUrl)
    {
        foreach (var change in changes)
        {
            var message = change.Message;
            notes.Append("- ");
            if (message.Breaking)
            {
                notes.Append("**BREAKING:** ");
            }

            if (message.Scope is not null)
            {
                notes.Append("**").Append(message.Scope).Append(":** ");
            }

            notes.Append(message.Description);
            if (change.PullRequest is { } number)
            {
                // /issues/N also opens a pull request, so a (#N) that names an issue links correctly too.
                notes.Append(repoUrl is null
                    ? $" (#{number})"
                    : $" ([#{number}]({repoUrl.TrimEnd('/')}/issues/{number}))");
            }

            notes.Append('\n');
        }
    }
}

internal static class Git
{
    public static string Run(params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start git.");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {error}");
    }
}

internal static class SelfTest
{
    private static int _failures;

    public static int Run()
    {
        NoPreviousTag_IsFirstRelease();
        NoCommits_KeepsVersion();
        OnlyFixes_BumpPatch();
        FeatAndFix_BumpMinor();
        BreakingInZeroX_BumpsMinor();
        BreakingFromOneX_BumpsMajor();
        NonConventional_BumpsPatch();
        Header_ParsesTypeScopeAndBang();
        MergeCommits_AreIgnored();
        PullRequest_FromMergeCommitOrSubject();
        LatestTag_PicksHighestVersionTag();
        Notes_GroupFeaturesFixesAndOtherChanges();
        Log_ParsesGitFormat();

        Console.WriteLine(_failures == 0 ? "next-version self-test passed." : $"next-version self-test: {_failures} failure(s).");
        return _failures == 0 ? 0 : 1;
    }

    private static void NoPreviousTag_IsFirstRelease()
    {
        Expect("no previous tag", "0.1.0", Next(null, Commit("a", "feat!: start")));
    }

    private static void NoCommits_KeepsVersion()
    {
        Expect("no commits", "0.3.1", Next(new(0, 3, 1)));
    }

    private static void OnlyFixes_BumpPatch()
    {
        Expect("only fix", "0.1.1", Next(new(0, 1, 0), Commit("b", "fix(web): b", "a"), Commit("a", "fix: a")));
    }

    private static void FeatAndFix_BumpMinor()
    {
        Expect("feat and fix", "0.2.0", Next(new(0, 1, 3), Commit("c", "fix: c", "b"), Commit("b", "feat(core): b", "a"), Commit("a", "fix: a")));
    }

    private static void BreakingInZeroX_BumpsMinor()
    {
        Expect("breaking ! in 0.x", "0.5.0", Next(new(0, 4, 2), Commit("a", "refactor(core)!: a")));
        Expect("breaking footer in 0.x", "0.5.0", Next(new(0, 4, 2), CommitWithBody("a", "fix: a", "Why.\n\nBREAKING CHANGE: saves are reset")));
    }

    private static void BreakingFromOneX_BumpsMajor()
    {
        Expect("breaking ! in 1.x", "2.0.0", Next(new(1, 2, 3), Commit("b", "fix: b", "a"), Commit("a", "feat(web)!: a")));
        Expect("breaking footer in 1.x", "2.0.0", Next(new(1, 2, 3), CommitWithBody("a", "chore: a", "BREAKING-CHANGE: x")));
    }

    private static void NonConventional_BumpsPatch()
    {
        Expect("non-conventional", "0.1.1", Next(new(0, 1, 0), Commit("a", "Add a feature: the great one")));
        Expect("feature word is not feat", "0.1.1", Next(new(0, 1, 0), Commit("a", "feature: almost conventional")));
    }

    private static void Header_ParsesTypeScopeAndBang()
    {
        var scoped = CommitMessage.Parse("feat(render)!: add instanced mesh batch (#12)", string.Empty);
        Expect("type", "feat", scoped.Type);
        Expect("scope", "render", scoped.Scope);
        Expect("bang", "True", scoped.Breaking.ToString());
        Expect("description without reference", "add instanced mesh batch", scoped.Description);
        Expect("reference", "12", scoped.Reference?.ToString(CultureInfo.InvariantCulture));

        var plain = CommitMessage.Parse("Fix: capitalized type", string.Empty);
        Expect("type is lower-cased", "fix", plain.Type);
        Expect("no scope", null, plain.Scope);
        Expect("no bang", "False", plain.Breaking.ToString());

        var noSpace = CommitMessage.Parse("feat:missing space", string.Empty);
        Expect("missing space is non-conventional", null, noSpace.Type);
        Expect("non-conventional keeps subject", "feat:missing space", noSpace.Description);
    }

    private static void MergeCommits_AreIgnored()
    {
        // The merge's own subject looks like a feature; only the fix it brought in counts.
        var plan = Release.Plan(
            new(0, 1, 0),
            [
                Commit("m", "feat: merge that looks like a feature", "a", "b"),
                Commit("b", "fix: on the branch", "a"),
                Commit("a", "docs: on main"),
            ],
            "m");
        Expect("merge ignored for bump", "0.1.1", plan.Version.ToString());
        Expect("merge ignored in changes", "a,b", string.Join(',', plan.Changes.Select(change => change.Commit.Sha)));
    }

    private static void PullRequest_FromMergeCommitOrSubject()
    {
        // main: a ← m1 (PR #7: b, c) ← d (rebase-merged, "(#9)") ← m2 (PR #8: e, which references issue #3;
        // the branch also merged main back in, which must not re-attribute b and c).
        var plan = Release.Plan(
            new(0, 1, 0),
            [
                Commit("m2", "Merge pull request #8 from owner/e", "d", "x"),
                Commit("x", "Merge branch 'main' into e", "e", "d"),
                Commit("e", "feat: e (#3)", "a"),
                Commit("d", "fix: d (#9)", "m1"),
                Commit("m1", "Merge pull request #7 from owner/bc", "a", "c"),
                Commit("c", "fix: c", "b"),
                Commit("b", "fix: b", "a"),
                Commit("a", "chore: a"),
            ],
            "m2");
        Expect(
            "pull requests",
            "a:-,b:7,c:7,d:9,e:8",
            string.Join(',', plan.Changes.OrderBy(change => change.Commit.Sha, StringComparer.Ordinal).Select(change => $"{change.Commit.Sha}:{change.PullRequest?.ToString(CultureInfo.InvariantCulture) ?? "-"}")));
    }

    private static void LatestTag_PicksHighestVersionTag()
    {
        Expect("highest tag", "v0.10.0", Release.LatestTag(["v0.9.0", "v0.10.0", "v0.2.1", "v1.0", "vnext"])?.Tag);
        Expect("no version tags", null, Release.LatestTag(["v1", "release"])?.Tag);
    }

    private static void Notes_GroupFeaturesFixesAndOtherChanges()
    {
        var plan = Release.Plan(
            new(0, 1, 0),
            [
                Commit("m", "Merge pull request #5 from owner/branch", "d", "e"),
                Commit("e", "docs(agents): describe releases", "d"),
                Commit("d", "Tweak things", "c"),
                Commit("c", "perf(render): batch draws (#4)", "b"),
                Commit("b", "fix: keep the menu visible", "a"),
                Commit("a", "feat(core)!: show the version (#2)"),
            ],
            "m");
        Expect(
            "notes",
            """
            ## Features

            - **BREAKING:** **core:** show the version ([#2](https://github.com/o/r/issues/2))

            ## Fixes

            - keep the menu visible
            - **render:** batch draws ([#4](https://github.com/o/r/issues/4))

            <details>
            <summary>Other changes</summary>

            - Tweak things
            - **agents:** describe releases ([#5](https://github.com/o/r/issues/5))

            </details>

            """.ReplaceLineEndings("\n"),
            ReleaseNotes.Render(plan.Changes, "https://github.com/o/r/"));
        Expect("notes without repo url", "## Fixes\n\n- x (#3)\n\n", ReleaseNotes.Render(Release.Plan(null, [Commit("a", "fix: x (#3)")], "a").Changes, null));
        Expect("empty notes", "No changes.\n", ReleaseNotes.Render([], null));
        foreach (var type in new[] { "refactor", "test", "docs", "ci", "build", "chore", "style" })
        {
            var notes = ReleaseNotes.Render(Release.Plan(null, [Commit("a", $"{type}: x")], "a").Changes, null);
            Expect($"{type} is another change", "<details>", notes[..notes.IndexOf('\n', StringComparison.Ordinal)]);
        }
    }

    private static void Log_ParsesGitFormat()
    {
        var commits = GitCommit.ParseLog("m\u001fa b\u001fMerge pull request #1 from o/b\u001f\u001e\nb\u001fa\u001ffeat: b\u001fWhy.\n\nBREAKING CHANGE: x\n\u001e\na\u001f\u001finit\u001f\u001e\n");
        Expect("log count", "3", commits.Count.ToString(CultureInfo.InvariantCulture));
        Expect("log merge", "True", commits[0].IsMerge.ToString());
        Expect("log body", "Why.\n\nBREAKING CHANGE: x", commits[1].Body);
        Expect("log root has no parents", "0", commits[2].Parents.Count.ToString(CultureInfo.InvariantCulture));
    }

    private static GitCommit Commit(string sha, string subject, params string[] parents) => new(sha, parents, subject, string.Empty);

    private static GitCommit CommitWithBody(string sha, string subject, string body) => new(sha, [], subject, body);

    // Commits newest first, each the parent of the one before (a straight history).
    private static string Next(SemVersion? previous, params GitCommit[] commits) =>
        Release.Plan(previous, commits, commits.Length > 0 ? commits[0].Sha : string.Empty).Version.ToString();

    private static void Expect(string name, string? expected, string? actual)
    {
        if (expected != actual)
        {
            _failures++;
            Console.Error.WriteLine($"FAIL {name}:\n  expected: {expected}\n  actual:   {actual}");
        }
    }
}
