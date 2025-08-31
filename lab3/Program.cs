using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

class Program
{
	static volatile int volatileCounter;

    static async Task Main()
    {
        int[] threadCounts = { 4, 8, 16 };
        int[] batchSize = {1, 8, 64, 256, 1024};
        
        // Avoid warmup (bootstarp minimum threads in the threadpool)
        ThreadPool.GetMinThreads(out var minW, out var minIO);
        int desired = Math.Max(minW, 16); // or Math.Max(minW, T)
        ThreadPool.SetMinThreads(desired, minIO);


        foreach (var T in threadCounts)
        {
            Console.WriteLine($"\n=== Workers: {T} ===");
            await RunScenario("Interlocked", T, 1, 1, useInterlocked: true, useSharded: false);
            var shards = new int[]{Environment.ProcessorCount, Environment.ProcessorCount*2, T};
            foreach (var B in batchSize)
            	foreach(var S in shards)
            		await RunScenario("Sharded+Batch counter", T, B, S, useInterlocked: false, useSharded: true);
        }
    }

    static async Task RunScenario(string name, int workers, int batchSize, int shards, bool useInterlocked, bool useSharded)
    {
        const int PADDING = 16;

        int counter = 0;
        int flushCounter = 0;
        int opsPerWorker = 1_000_000 / workers;
        var tasks = new Task[workers];

        var counters = new int[shards*PADDING];
        
        var sw = Stopwatch.StartNew();
        for(int worker = 0; worker < workers; worker++){
            int workerId = worker;
            tasks[worker] = Task.Run(() => {
            	int local = 0;
            	int physicalIndex = (workerId % shards)*PADDING;
                for(int op = 0; op < opsPerWorker; op++){
                    if(workerId == 0 && op % 10_000 == 0)
                         Thread.SpinWait(1000);
        			if(useSharded){
        				if(local == batchSize){
        					Interlocked.Add(ref counters[physicalIndex], local);
        					flushCounter++;
        					local = 0;
        				}
        				local++;
        			}
        			else if(useInterlocked){
                    	Interlocked.Increment(ref counter);
                    } 
                    else {
                        counter++;
                    }
                }
                if(useSharded){
                	Interlocked.Add(ref counters[physicalIndex], local);
                	flushCounter++;
                }
            });
        }

        await Task.WhenAll(tasks);
        if(useSharded){
			for (int s = 0; s < shards; s++)
    			counter += counters[s * PADDING];
    	}
        sw.Stop();
        
        Console.WriteLine($"Workers: {workers}, Scenario: {name}, FinalCount: {counter}, Shards: {shards}, BatchSize: {batchSize}, ElapsedMs: {sw.Elapsed.TotalMilliseconds:F1}, ops: {opsPerWorker}, flushCounter: {flushCounter}");
    }
}
