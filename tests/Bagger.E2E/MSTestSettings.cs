// Each test gets its own browser context, so tests can run in parallel against the shared server. A test
// spends most of its time waiting for the page (startup, animation frames), not on the CPU, so running more
// tests than there are cores still finishes sooner.
[assembly: Parallelize(Workers = 8, Scope = ExecutionScope.MethodLevel)]
