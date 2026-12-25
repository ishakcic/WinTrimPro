using WinTrim.Core.Models;

namespace WinTrim.Core.Graph;

public sealed class DependencyResolver
{
    public IReadOnlyList<string> GetImpactedBy(string componentId, IReadOnlyDictionary<string, ComponentItem> catalog)
    {
        if (!catalog.TryGetValue(componentId, out var root))
            return Array.Empty<string>();

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>(root.RequiredBy);
        var impacted = new List<string>();

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (!visited.Add(cur)) continue;
            impacted.Add(cur);
            if (catalog.TryGetValue(cur, out var next))
            {
                foreach (var child in next.RequiredBy)
                    queue.Enqueue(child);
            }
        }
        return impacted;
    }
}
