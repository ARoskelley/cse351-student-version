using System.Diagnostics;
using System.Collections.Concurrent;
using System.Threading;

namespace assignment11;

public class Assignment11
{
    private const long START_NUMBER = 10_000_000_000;
    private const int RANGE_COUNT = 1_000_000;
    private static readonly object OutputLock = new object();

    private static bool IsPrime(long n)
    {
        if (n <= 3) return n > 1;
        if (n % 2 == 0 || n % 3 == 0) return false;

        for (long i = 5; i * i <= n; i = i + 6)
        {
            if (n % i == 0 || n % (i + 2) == 0)
                return false;
        }
        return true;
    }

    private static void Worker(
        BlockingCollection<long> numbers,
        int[] workerPrimeCounts,
        int workerIndex)
    {
        foreach (long number in numbers.GetConsumingEnumerable())
        {
            if (IsPrime(number))
            {
                workerPrimeCounts[workerIndex]++;

                lock (OutputLock)
                {
                    Console.Write($"{number}, ");
                }
            }
        }
    }

    public static void Main(string[] args)
    {
        int numbersProcessed = 0;
        const int workerCount = 10;
        int[] workerPrimeCounts = new int[workerCount];
        Thread[] workers = new Thread[workerCount];

        Console.WriteLine("Prime numbers found:");

        var stopwatch = Stopwatch.StartNew();
        using (var numbers = new BlockingCollection<long>())
        {
            for (int i = 0; i < workerCount; i++)
            {
                int workerIndex = i;
                workers[i] = new Thread(
                    () => Worker(numbers, workerPrimeCounts, workerIndex));
                workers[i].Start();
            }

            for (long number = START_NUMBER; number < START_NUMBER + RANGE_COUNT; number++)
            {
                numbers.Add(number);
                numbersProcessed++;
            }

            numbers.CompleteAdding();

            foreach (Thread worker in workers)
            {
                worker.Join();
            }
        }

        stopwatch.Stop();

        Console.WriteLine();

        int primeCount = 0;
        foreach (int workerPrimeCount in workerPrimeCounts)
        {
            primeCount += workerPrimeCount;
        }

        Console.WriteLine($"Numbers processed = {numbersProcessed}");
        Console.WriteLine($"Primes found      = {primeCount}");
        Console.WriteLine($"Total time        = {stopwatch.Elapsed}");
    }
}