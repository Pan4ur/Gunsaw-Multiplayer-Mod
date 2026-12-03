using System.Globalization;
using System.Text;
using UnityEngine;
using Random = System.Random;

internal static class AdvancedLogicComputation
{
    internal static AdvancedLogicValue Vector(string operation, AdvancedLogicValue a, AdvancedLogicValue b, AdvancedLogicValue c)
    {
        if (operation == "COMPOSE") return Components(a.Number, b.Number);
        var source = a.Vector;
        var x = (double)source.x;
        var y = (double)source.y;
        if (operation is "GETX" or "GETY") return new AdvancedLogicValue(operation == "GETX" ? x : y);
        if (operation is "NORMALIZE" or "LENGTH")
        {
            var length = Math.Sqrt(x * x + y * y);
            return operation == "LENGTH" ? new AdvancedLogicValue(length) : length == 0 ? Components(0, 0) : Components(x / length, y / length);
        }
        if (operation is "MULTIPLY" or "DIVIDE")
        {
            var scalar = b.Number;
            if (operation == "MULTIPLY") return Components(x * scalar, y * scalar);
            if (scalar == 0) throw new InvalidOperationException("Cannot divide a vector by zero.");
            return Components(x / scalar, y / scalar);
        }
        if (operation == "ROTATE")
        {
            var sine = Math.Sin(b.Number);
            var cosine = Math.Cos(b.Number);
            return Components(x * cosine - y * sine, x * sine + y * cosine);
        }

        var target = b.Vector;
        var dx = target.x - x;
        var dy = target.y - y;
        var dot = x * target.x + y * target.y;
        return operation switch
        {
            "ADD" => Components(x + target.x, y + target.y),
            "SUBTRACT" => Components(-dx, -dy),
            "DISTANCE" => new AdvancedLogicValue(Math.Sqrt(dx * dx + dy * dy)),
            "DOT" => new AdvancedLogicValue(dot),
            "ANGLE" => new AdvancedLogicValue(Math.Atan2(x * target.y - y * target.x, dot)),
            "LERP" => Components(x + dx * c.Number, y + dy * c.Number),
            _ => throw new InvalidOperationException("Unknown vector operation.")
        };
    }

    private static AdvancedLogicValue Components(double x, double y)
    {
        if (!(Math.Abs(x) <= float.MaxValue && Math.Abs(y) <= float.MaxValue))
            throw new InvalidOperationException("Vector components must be finite.");
        return new AdvancedLogicValue(new Vector2((float)x, (float)y));
    }

    internal static AdvancedLogicValue ColorValue(string operation, AdvancedLogicValue a, AdvancedLogicValue b, AdvancedLogicValue c)
    {
        if (operation == "COMPOSE") return new AdvancedLogicValue(new Color(Channel(a), Channel(b), Channel(c), 1));
        var color = a.Color;
        switch (operation)
        {
            case "GETRED": return new AdvancedLogicValue((double)color.r);
            case "GETGREEN": return new AdvancedLogicValue((double)color.g);
            case "GETBLUE": return new AdvancedLogicValue((double)color.b);
            case "GETALPHA": return new AdvancedLogicValue((double)color.a);
            case "WITHRED": color.r = Channel(b); break;
            case "WITHGREEN": color.g = Channel(b); break;
            case "WITHBLUE": color.b = Channel(b); break;
            case "WITHALPHA": color.a = Channel(b); break;
            case "LERP": color = Color.Lerp(color, b.Color, (float)Math.Max(0, Math.Min(1, c.Number))); break;
            default: throw new InvalidOperationException("Unknown color operation.");
        }
        return new AdvancedLogicValue(color);
    }

    private static float Channel(AdvancedLogicValue value) => value.Number is >= 0 and <= 1
        ? (float)value.Number : throw new InvalidOperationException("Color channels must be between zero and one.");

    internal static AdvancedLogicValue Text(string operation, AdvancedLogicValue a, AdvancedLogicValue b, AdvancedLogicValue c,
        AdvancedLogicCollectionBudget budget)
    {
        if (operation == "JOIN") return new AdvancedLogicValue(Join(a.Collection, b.String));
        var text = a.String;
        return operation switch
        {
            "CONCAT" => new AdvancedLogicValue(text + b.String),
            "FORMAT" => new AdvancedLogicValue(Format(text, b)),
            "LENGTH" => new AdvancedLogicValue(text.Length),
            "CONTAINS" => new AdvancedLogicValue(text.IndexOf(b.String, StringComparison.Ordinal) >= 0),
            "STARTSWITH" => new AdvancedLogicValue(text.StartsWith(b.String, StringComparison.Ordinal)),
            "ENDSWITH" => new AdvancedLogicValue(text.EndsWith(b.String, StringComparison.Ordinal)),
            "SUBSTRING" => new AdvancedLogicValue(Substring(text, b.Integer, c.Integer)),
            "REPLACE" => new AdvancedLogicValue(Replace(text, b.String, c.String)),
            "SPLIT" => Split(text, b.String, budget),
            "UPPERCASE" => new AdvancedLogicValue(text.ToUpperInvariant()),
            "LOWERCASE" => new AdvancedLogicValue(text.ToLowerInvariant()),
            "TRIM" => new AdvancedLogicValue(text.Trim()),
            _ => throw new InvalidOperationException("Unknown string operation.")
        };
    }

    private static string Substring(string text, int start, int count) =>
        start >= 0 && count >= 0 && start <= text.Length && count <= text.Length - start
            ? text.Substring(start, count) : throw new InvalidOperationException("Substring is outside the string.");

    private static string Replace(string text, string search, string replacement)
    {
        if (search.Length == 0) throw new InvalidOperationException("Replace requires a nonempty search string.");
        var output = new StringBuilder(text.Length);
        var start = 0;
        while (true)
        {
            var match = text.IndexOf(search, start, StringComparison.Ordinal);
            if (match < 0) break;
            Append(output, text, start, match - start);
            Append(output, replacement);
            start = match + search.Length;
        }
        Append(output, text, start, text.Length - start);
        return output.ToString();
    }

    private static AdvancedLogicValue Split(string text, string separator, AdvancedLogicCollectionBudget budget)
    {
        if (separator.Length == 0) throw new InvalidOperationException("Split requires a nonempty separator.");
        var pieces = text.Split([separator], StringSplitOptions.None);
        if (pieces.Length > AdvancedLogicCollection.Limit) throw new InvalidOperationException("Split produced too many elements.");
        var output = new AdvancedLogicCollection(budget, true, pieces.Length);
        foreach (var piece in pieces) output.Evaluate("PUSH", new AdvancedLogicValue(piece), default);
        return new AdvancedLogicValue(output);
    }

    private static string Join(AdvancedLogicCollection array, string separator)
    {
        if (!array.IsArray) throw new InvalidOperationException("Join requires an array of strings.");
        var output = new StringBuilder();
        for (var index = 0; index < array.Count; index++)
        {
            if (index != 0) Append(output, separator);
            Append(output, array.GetArrayItem(index).String);
        }
        return output.ToString();
    }

    private static string Format(string pattern, AdvancedLogicValue argument)
    {
        var array = argument.CollectionOrNull;
        if (array?.IsArray == false) throw new InvalidOperationException("Format arguments require an array or a single value.");
        var output = new StringBuilder(pattern.Length);
        for (var index = 0; index < pattern.Length; index++)
        {
            var character = pattern[index];
            if (character == '{' && (index + 1 == pattern.Length || pattern[index + 1] != '{'))
            {
                var end = pattern.IndexOf('}', index + 1);
                if (end < 0 || !int.TryParse(pattern.Substring(index + 1, end - index - 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var slot) || slot >= (array?.Count ?? 1))
                    throw new InvalidOperationException("Use indexed Format placeholders such as {0}.");
                Append(output, (array == null ? argument : array.GetArrayItem(slot)).ToString());
                index = end;
                continue;
            }
            if (character is '{' or '}')
            {
                if (index + 1 >= pattern.Length || pattern[index + 1] != character)
                    throw new InvalidOperationException("A literal brace in Format must be doubled.");
                index++;
            }
            Append(output, pattern, index, 1);
        }
        return output.ToString();
    }

    private static void Append(StringBuilder output, string text) => Append(output, text, 0, text.Length);

    private static void Append(StringBuilder output, string text, int start, int count)
    {
        if (output.Length + count > AdvancedLogicValue.MaxString)
            throw new InvalidOperationException("String exceeds 4096 characters.");
        output.Append(text, start, count);
    }

    internal static int RandomInteger(Random generator, int min, int max)
    {
        if (max < min) throw new InvalidOperationException("Random maximum must not be smaller than the minimum.");
        var count = (ulong)((long)max - min + 1);
        var space = 1UL << 32;
        var limit = space - space % count;
        uint sample;
        do { sample = ((uint)generator.Next(65536) << 16) | (uint)generator.Next(65536); } while (sample >= limit);
        return (int)(min + (long)(sample % count));
    }

    internal static AdvancedLogicValue RandomFloat(Random generator, double min, double max)
    {
        if (max < min) throw new InvalidOperationException("Random maximum must not be smaller than the minimum.");
        var fraction = generator.NextDouble();
        return new AdvancedLogicValue((1 - fraction) * min + fraction * max);
    }
}
