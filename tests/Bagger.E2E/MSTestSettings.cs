// Each test gets its own browser context, so tests can run in parallel against the shared server.
[assembly: Parallelize(Workers = 4, Scope = ExecutionScope.MethodLevel)]
