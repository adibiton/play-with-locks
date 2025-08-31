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

        // Avoid warmup
        ThreadPool.GetMinThreads(out var minW, out var minIO);
        int desired = Math.Max(minW, 16); // or Math.Max(minW, T)
        ThreadPool.SetMinThreads(desired, minIO);


        foreach (var T in threadCounts)
        {
            Console.WriteLine($"\n=== Workers: {T} ===");
            await RunScenario("No lock", T, useLock:false, useMonitor:false, useInterlocked: false, useVolatile: false);
            await RunScenario("lock(obj)", T, useLock:true, useMonitor:false, useInterlocked: false, useVolatile: false);
            await RunScenario("Monitor.Enter/Exit", T, useLock:false, useMonitor:true, useInterlocked: false, useVolatile: false);
            await RunScenario("Interlocked", T, useLock:false, useMonitor:false, useInterlocked: true, useVolatile: false);
            await RunScenario("VolatileOnly", T, useLock:false, useMonitor:false, useInterlocked: false, useVolatile: true);
        }
    }

    static async Task RunScenario(string name, int workers, bool useLock, bool useMonitor, bool useInterlocked, bool useVolatile)
    {
        if(useVolatile)
        	volatileCounter = 0;
        
        int counter = 0;

        int opsPerWorker = 1_000_000 / workers;
        var gate = new object();
        var tasks = new Task[workers];
        
        var sw = Stopwatch.StartNew();
        for(int worker = 0; worker < workers; worker++){
            int workerId = worker;
            tasks[worker] = Task.Run(() => {
                for(int op = 0; op < opsPerWorker; op++){
                    if(workerId == 0 && op % 10_000 == 0)
                         Thread.SpinWait(1000);
                    if(useLock){
                       lock(gate){
                       	counter++;    
                       } 
                    } else if(useMonitor) {
                        bool taken = false;
                        try {
                            Monitor.Enter(gate, ref taken);
                            counter++;                            
                        } finally {
                            if(taken)
                                Monitor.Exit(gate);   
                        }
                    } else if(useInterlocked){
                    	Interlocked.Increment(ref counter);
                    } else if(useVolatile){
                    	volatileCounter++;
                    }
                    else {
                        counter++;
                    }
                }
            });
        }

        await Task.WhenAll(tasks);
        sw.Stop();
        if(useVolatile)
        	Console.WriteLine($"Workers: {workers}, Scenario: {name}, FinalCount: {volatileCounter}, ElapsedMs: {sw.Elapsed.TotalMilliseconds:F1}, ops: {opsPerWorker}");
        else
        	Console.WriteLine($"Workers: {workers}, Scenario: {name}, FinalCount: {counter}, ElapsedMs: {sw.Elapsed.TotalMilliseconds:F1}, ops: {opsPerWorker}");
    }
}
