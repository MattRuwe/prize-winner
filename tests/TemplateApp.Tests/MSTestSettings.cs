// Class-level, not method-level: the integration tests share one SQL Server container per class,
// and an in-memory database is named per test, so classes never touch each other's data.
[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]
