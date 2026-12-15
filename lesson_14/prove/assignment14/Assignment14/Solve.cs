using System.Collections.Concurrent;
using System.Net;
using Newtonsoft.Json.Linq;

namespace Assignment14;

// Category: 4 - Meets requirements.
// My solution implements both DFS and BFS and retrieved all people and families in a 6 generation test.
// Both searches completed under the 10-second goal. DFS in 6.74 seconds and BFS in 7.36 seconds.
// I'll also be running this program on my bulkier PC after the break to see how it runs on 16 core 32 thread AMD hardware. (:


public static class Solve
{
    private const int MaxConcurrentRequests = 24;
    private const int MaxRequestAttempts = 3;
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(180)
    };
    private static readonly SemaphoreSlim RequestGate = new(MaxConcurrentRequests);
    public const string TopApiUrl = "http://127.0.0.1:8123";

    // This function retrieves JSON from the server
    public static async Task<JObject> GetDataFromServerAsync(string url)
    {
        Exception? lastError = null;
        int attemptsMade = 0;

        for (int attempt = 1; attempt <= MaxRequestAttempts; attempt++)
        {
            attemptsMade = attempt;
            await RequestGate.WaitAsync();
            try
            {
                var jsonString = await HttpClient.GetStringAsync(url);
                return JObject.Parse(jsonString);
            }
            catch (HttpRequestException e)
            {
                lastError = e;
                if (e.StatusCode == HttpStatusCode.NotFound)
                    break;
            }
            catch (Newtonsoft.Json.JsonReaderException e)
            {
                lastError = e;
            }
            finally
            {
                RequestGate.Release();
            }

            if (attempt < MaxRequestAttempts)
                await Task.Delay(TimeSpan.FromMilliseconds(100 * attempt));
        }

        throw new InvalidOperationException(
            $"Could not retrieve valid JSON from {url} after {attemptsMade} attempt(s).",
            lastError);
    }

    // This function takes in a person ID and retrieves a Person object
    // Hint: It can be used in a "new List<Task<Person?>>()" list
    private static async Task<Person?> FetchPersonAsync(long personId)
    {
        var personJson = await Solve.GetDataFromServerAsync($"{Solve.TopApiUrl}/person/{personId}");
        return personJson != null ? Person.FromJson(personJson.ToString()) : null;
    }

    // This function takes in a family ID and retrieves a Family object
    // Hint: It can be used in a "new List<Task<Family?>>()" list
    private static async Task<Family?> FetchFamilyAsync(long familyId)
    {
        var familyJson = await Solve.GetDataFromServerAsync($"{Solve.TopApiUrl}/family/{familyId}");
        return familyJson != null ? Family.FromJson(familyJson.ToString()) : null;
    }

    // =======================================================================================================
    public static async Task<bool> DepthFS(long familyId, Tree tree)
    {
        // Note: invalid IDs are zero not null

        var visited = new ConcurrentDictionary<long, byte>();
        var visitedPeople = new ConcurrentDictionary<long, byte>();

        async Task VisitFamilyAsync(long currentFamilyId)
        {
            if (currentFamilyId == 0 || !visited.TryAdd(currentFamilyId, 0))
                return;

            Family? family = await FetchFamilyAsync(currentFamilyId);
            if (family == null)
                return;

            tree.AddFamily(family);

            var personIds = new List<long>();

            if (family.HusbandId != 0)
                personIds.Add(family.HusbandId);

            if (family.WifeId != 0)
                personIds.Add(family.WifeId);

            personIds.AddRange(family.Children.Where(id => id != 0));

            personIds = personIds
                .Distinct()
                .Where(id => visitedPeople.TryAdd(id, 0))
                .ToList();

            Task<Person?>[] personTasks =
                personIds.Select(FetchPersonAsync).ToArray();

            Person?[] people = await Task.WhenAll(personTasks);

            var parentIds = new List<long>();

            foreach (Person? person in people.Where(person => person != null))
            {
                tree.AddPerson(person!);

                if (person!.ParentId != 0)
                    parentIds.Add(person.ParentId);
            }

            await Task.WhenAll(
                parentIds.Distinct().Select(VisitFamilyAsync));
        }

        await VisitFamilyAsync(familyId);
        return true;
    }
    // =======================================================================================================
    public static async Task<bool> BreadthFS(long famid, Tree tree)
    {
        // Note: invalid IDs are zero not null
        var familyQueue = new Queue<long>();
        var visitedFamilies = new HashSet<long>();
        var visitedPeople = new HashSet<long>();

        familyQueue.Enqueue(famid);

        while (familyQueue.Count > 0)
        {
            // Collect the next level, skipping invalid and already-visited IDs.
            var currentLevel = new List<long>();
            while (familyQueue.Count > 0)
            {
                long id = familyQueue.Dequeue();
                if (id != 0 && visitedFamilies.Add(id))
                    currentLevel.Add(id);
            }

            Family?[] families =
                await Task.WhenAll(currentLevel.Select(FetchFamilyAsync));

            var personIds = new HashSet<long>();

            foreach (Family? family in families)
            {
                if (family == null)
                    continue;

                tree.AddFamily(family);

                if (family.HusbandId != 0)
                    personIds.Add(family.HusbandId);

                if (family.WifeId != 0)
                    personIds.Add(family.WifeId);

                foreach (long childId in family.Children)
                {
                    if (childId != 0)
                        personIds.Add(childId);
                }
            }

            long[] newPersonIds = personIds
                .Where(id => visitedPeople.Add(id))
                .ToArray();

            Person?[] people =
                await Task.WhenAll(newPersonIds.Select(FetchPersonAsync));

            foreach (Person? person in people)
            {
                if (person == null)
                    continue;

                tree.AddPerson(person);

                if (person.ParentId != 0)
                    familyQueue.Enqueue(person.ParentId);
            }
        }
        return true;
    }
}
