// Class-level: the web host tests start one in-process app per class, so classes run side by side
// and the tests inside a class share that app.
[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]
