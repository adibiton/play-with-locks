# play-with-locks
This repo contains small experiments (lab1–lab3) exploring how different synchronization primitives in C# behave under contention.

lab1 covers:
- No lock
- lock
- Monitor.Enter\Exit

lab2 covers:
- Interlocked.Increment

lab3 covers:
- Sharded+Batch counter

Some conclusions:
- No lock
	- Fastest but incorrect: counter++ is a read–modify–write sequence, so increments are lost under concurrency.
- lock / Monitor.Enter-Exit
	- Correct but flat: performance stays ~constant regardless of thread count because all increments serialize through one critical section.
	- Extra overhead from monitor bookkeeping and potential thread blocking/wakeups.
- Interlocked.Increment
	- Faster than `lock` because it’s a single atomic CPU instruction with no kernel involvement (Hardware vs OS).
	- Still doesn’t scale linearly with T (number of cores) because all threads fight over the same cache line, causing cache-coherence ping-pong (Every Interlocked.Increment must take exclusive ownership of the cache line that holds that integer). Effective throughput is bounded by how fast that line can move, not by number of cores.
- Sharded + Batch counter
	- Breaks the single hot-spot: give each thread/core its own shard on a separate cache line, and flush increments in batches.
	- Dramatically reduces contention: number of atomic operations drops from ~N (every increment) to ~N/B (every batch).
	- Scales much better with thread count, approaching “per-core parallelism” as long as shards are padded to avoid false sharing.
	- Shows the general principle: ***to scale shared counters, reduce contention by spreading work (sharding) and doing less synchronized work (batching).***


## Key Takeaways
- Correctness requires synchronization; raw `counter++` is unsafe.
- `lock` is safe but slow; `Interlocked` is leaner but still a single hot spot.
- For true scalability, you need to **change the design**: shard work, batch updates, and avoid single points of contention.
