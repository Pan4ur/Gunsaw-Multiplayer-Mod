internal sealed class AdvancedLogicCollectionBudget
{
    private const int MaxCollections = 1024;
    private const int MaxElements = 32768;
    private const int MaxCharacters = 4 * 1024 * 1024;
    private readonly List<Allocation> allocations = new();
    internal readonly Random Random = new();
    private int slots;
    private int characters;

    internal sealed class Allocation
    {
        internal readonly WeakReference<object> Owner;
        internal int Size;
        internal int Characters;

        internal Allocation(object owner) => Owner = new WeakReference<object>(owner);
    }

    internal Allocation Allocate(object owner, int size, int stringCharacters = 0)
    {
        EnsureAvailable(size, stringCharacters);
        var allocation = new Allocation(owner) { Size = size, Characters = stringCharacters };
        allocations.Add(allocation);
        slots += size;
        characters += stringCharacters;
        return allocation;
    }

    internal void EnsureAvailable(int size, int stringCharacters = 0)
    {
        if (allocations.Count >= MaxCollections || slots + size > MaxElements || characters + stringCharacters > MaxCharacters) Reclaim();
        if (allocations.Count >= MaxCollections || slots + size > MaxElements)
            throw new InvalidOperationException("Map collection storage limit reached.");
        if (characters + stringCharacters > MaxCharacters)
            throw new InvalidOperationException("Map collection string storage limit reached.");
    }

    internal void Resize(Allocation allocation, int size, int stringCharacters)
    {
        var slotChange = size - allocation.Size;
        var characterChange = stringCharacters - allocation.Characters;
        if (slots + slotChange > MaxElements || characters + characterChange > MaxCharacters) Reclaim();
        if (slots + slotChange > MaxElements)
            throw new InvalidOperationException("Map collection storage limit reached.");
        if (characters + characterChange > MaxCharacters)
            throw new InvalidOperationException("Map collection string storage limit reached.");
        slots += slotChange;
        characters += characterChange;
        allocation.Size = size;
        allocation.Characters = stringCharacters;
    }

    private void Reclaim()
    {
        for (var index = allocations.Count - 1; index >= 0; index--)
        {
            var allocation = allocations[index];
            if (allocation.Owner.TryGetTarget(out _)) continue;
            slots -= allocation.Size;
            characters -= allocation.Characters;
            allocations.RemoveAt(index);
        }
    }

    internal void Clear()
    {
        allocations.Clear();
        slots = 0;
        characters = 0;
    }
}

internal sealed class AdvancedLogicCollection
{
    internal const int Limit = 4096;
    private readonly AdvancedLogicCollectionBudget budget;
    private readonly AdvancedLogicCollectionBudget.Allocation allocation;
    private List<AdvancedLogicValue>? array;
    private Dictionary<AdvancedLogicValue, AdvancedLogicValue>? dictionary;
    internal bool IsArray => array != null;
    internal int Count => array?.Count ?? dictionary!.Count;
    internal AdvancedLogicValue GetArrayItem(int index) => array![index];

    internal AdvancedLogicValue RandomItem(Random generator)
    {
        if (Count == 0) throw new InvalidOperationException("Random requires a nonempty collection.");
        var index = generator.Next(Count);
        if (array != null) return array[index];
        foreach (var item in dictionary!.Values)
            if (index-- == 0) return item;
        throw new InvalidOperationException("Random collection index is out of range.");
    }

    internal AdvancedLogicCollection(AdvancedLogicCollectionBudget budget, bool isArray, int size = 0, int stringCharacters = 0)
    {
        this.budget = budget;
        allocation = budget.Allocate(this, size, stringCharacters);
        if (isArray) array = new List<AdvancedLogicValue>(size);
        else dictionary = new Dictionary<AdvancedLogicValue, AdvancedLogicValue>(size);
    }

    private void Grow(int stringCharacters)
    {
        if (Count >= Limit) throw new InvalidOperationException($"Collection has reached {Limit} elements.");
        if (Count + 1 > allocation.Size || stringCharacters != 0)
            budget.Resize(allocation, Math.Max(allocation.Size, Count + 1), allocation.Characters + stringCharacters);
    }

    private void ChangeCharacters(int change)
    {
        if (change != 0) budget.Resize(allocation, allocation.Size, allocation.Characters + change);
    }

    private void Clear()
    {
        if (IsArray) array = new List<AdvancedLogicValue>();
        else dictionary = new Dictionary<AdvancedLogicValue, AdvancedLogicValue>();
        budget.Resize(allocation, 0, 0);
    }

    private IEnumerable<AdvancedLogicValue> Elements => array != null ? array : dictionary!.Values;

    private void CheckNested(AdvancedLogicValue value)
    {
        if (value.CollectionOrNull is not AdvancedLogicCollection child) return;
        var pending = new Stack<AdvancedLogicCollection>();
        var visited = new HashSet<AdvancedLogicCollection> { child };
        var examined = 0;
        pending.Push(child);
        while (pending.Count != 0)
        {
            var collection = pending.Pop();
            if (collection == this) throw new InvalidOperationException("Collection references cannot form a cycle.");
            foreach (var item in collection.Elements)
            {
                if (++examined > Limit) throw new InvalidOperationException("Nested collection exceeds the traversal limit.");
                if (item.CollectionOrNull is AdvancedLogicCollection nested && visited.Add(nested)) pending.Push(nested);
            }
        }
    }

    internal KeyValuePair<AdvancedLogicValue, AdvancedLogicValue>[] Snapshot()
    {
        budget.EnsureAvailable(Count * 2, allocation.Characters);
        var entries = new KeyValuePair<AdvancedLogicValue, AdvancedLogicValue>[Count];
        budget.Allocate(entries, Count * 2, allocation.Characters);
        if (array != null)
            for (var index = 0; index < array.Count; index++)
                entries[index] = new KeyValuePair<AdvancedLogicValue, AdvancedLogicValue>(new AdvancedLogicValue(index), array[index]);
        else
        {
            var index = 0;
            foreach (var entry in dictionary!) entries[index++] = entry;
        }
        return entries;
    }

    internal AdvancedLogicValue Evaluate(string operation, AdvancedLogicValue b, AdvancedLogicValue c) =>
        IsArray ? EvaluateArray(operation, b, c) : EvaluateDictionary(operation, b, c);

    private AdvancedLogicValue EvaluateArray(string operation, AdvancedLogicValue b, AdvancedLogicValue c)
    {
        var items = array!;
        switch (operation)
        {
            case "GET": return items[Index(b)];
            case "LENGTH": return new AdvancedLogicValue(items.Count);
            case "CONTAINS": return new AdvancedLogicValue(items.Contains(b));
            case "INDEXOF": return new AdvancedLogicValue(items.IndexOf(b));
            case "PUSH":
                CheckNested(b);
                Grow(b.StringCharacters);
                items.Add(b);
                break;
            case "SET":
                var index = Index(b);
                CheckNested(c);
                ChangeCharacters(c.StringCharacters - items[index].StringCharacters);
                items[index] = c;
                break;
            case "POP":
                var last = Index(new AdvancedLogicValue(items.Count - 1));
                var value = items[last];
                RemoveArrayItem(items, last);
                return value;
            case "INSERT":
                var insertAt = Index(b, true);
                CheckNested(c);
                Grow(c.StringCharacters);
                items.Insert(insertAt, c);
                break;
            case "REMOVEAT":
                RemoveArrayItem(items, Index(b));
                break;
            case "REMOVEVALUE":
                var matching = items.IndexOf(b);
                if (matching < 0) return new AdvancedLogicValue(false);
                RemoveArrayItem(items, matching);
                return new AdvancedLogicValue(true);
            case "CLEAR":
                Clear();
                break;
            case "SORT":
                if (items.Count < 2) break;
                var sample = items[0];
                if (sample.IsNumeric && items.All(item => item.IsNumeric))
                    items.Sort((left, right) => left.Number.CompareTo(right.Number));
                else if (sample.Type == AdvancedLogicType.String && items.All(item => item.Type == AdvancedLogicType.String))
                    items.Sort((left, right) => StringComparer.Ordinal.Compare(left.String, right.String));
                else throw new InvalidOperationException("Sort requires all numeric or all String elements.");
                break;
            case "REVERSE":
                items.Reverse();
                break;
            case "SHUFFLE":
                for (var current = items.Count - 1; current > 0; current--)
                {
                    var target = budget.Random.Next(current + 1);
                    (items[current], items[target]) = (items[target], items[current]);
                }
                break;
            case "COPY": return CopyArray(items, items.Count);
            case "SLICE":
                var start = Index(b, true);
                var length = c.Integer;
                if (length < 0 || length > items.Count - start)
                    throw new InvalidOperationException("Slice index or count is outside the array.");
                return CopyArray(items.Skip(start).Take(length), length);
            default: throw new InvalidOperationException("Unknown array operation.");
        }
        return default;
    }

    private AdvancedLogicValue EvaluateDictionary(string operation, AdvancedLogicValue b, AdvancedLogicValue c)
    {
        var entries = dictionary!;
        switch (operation)
        {
            case "GET":
                if (entries.TryGetValue(Key(b), out var value)) return value;
                throw new InvalidOperationException("Dictionary key was not found.");
            case "GETORDEFAULT": return entries.TryGetValue(Key(b), out var found) ? found : c;
            case "CONTAINSKEY": return new AdvancedLogicValue(entries.ContainsKey(Key(b)));
            case "COUNT": return new AdvancedLogicValue(entries.Count);
            case "SET":
                var key = Key(b);
                CheckNested(c);
                if (entries.TryGetValue(key, out var previous)) ChangeCharacters(c.StringCharacters - previous.StringCharacters);
                else Grow(key.StringCharacters + c.StringCharacters);
                entries[key] = c;
                break;
            case "REMOVE":
                var removedKey = Key(b);
                if (!entries.TryGetValue(removedKey, out var removedValue)) return new AdvancedLogicValue(false);
                entries.Remove(removedKey);
                ChangeCharacters(-removedKey.StringCharacters - removedValue.StringCharacters);
                return new AdvancedLogicValue(true);
            case "CLEAR":
                Clear();
                break;
            case "KEYS": return CopyArray(entries.Keys, entries.Count);
            case "VALUES": return CopyArray(entries.Values, entries.Count);
            case "COPY":
                var copy = new AdvancedLogicCollection(budget, false, entries.Count, allocation.Characters);
                foreach (var entry in entries) copy.dictionary!.Add(entry.Key, entry.Value);
                return new AdvancedLogicValue(copy);
            default: throw new InvalidOperationException("Unknown dictionary operation.");
        }
        return default;
    }

    private AdvancedLogicValue CopyArray(IEnumerable<AdvancedLogicValue> items, int count)
    {
        var characters = 0;
        if (allocation.Characters != 0)
            foreach (var item in items) characters += item.StringCharacters;
        var copy = new AdvancedLogicCollection(budget, true, count, characters);
        copy.array!.AddRange(items);
        return new AdvancedLogicValue(copy);
    }

    private void RemoveArrayItem(List<AdvancedLogicValue> items, int index)
    {
        ChangeCharacters(-items[index].StringCharacters);
        items.RemoveAt(index);
    }

    private int Index(AdvancedLogicValue value, bool allowEnd = false)
    {
        var index = value.Integer;
        if (index < 0 || index > Count || (!allowEnd && index == Count))
            throw new InvalidOperationException("Array index is out of range.");
        return index;
    }

    private static AdvancedLogicValue Key(AdvancedLogicValue value) => value.Type is AdvancedLogicType.Integer or AdvancedLogicType.String
        ? value : throw new InvalidOperationException("Dictionary keys must be Integer or String.");
}
