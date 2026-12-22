// Every test resets the live sessions of the one stack it runs against, so tests on one stack run
// one at a time. Parallelism comes from more stacks (tools/e2e-shard.py), never from more threads.
[assembly: DoNotParallelize]
