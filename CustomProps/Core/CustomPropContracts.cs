using UnityEngine;

public enum CustomPropFieldType
{
    Text,
    Integer,
    Float,
    Boolean
}

public enum CustomPropCategory
{
    Basic,
    Obstacle,
    Enemy,
    Decor,
    Misc,
    Trigger,
    AdvancedLogic
}

public sealed class CustomPropField
{
    public string Label;
    public string Placeholder;
    public CustomPropFieldType Type;
    public Func<object, string> Read;
    public Action<object, string> Write;
    internal string? ExpectedType;
    internal bool IsValueInput;
    internal (string Name, Func<object, object?> Read)? DataBinding;
    internal (string Name, string Value)[]? Choices;
    internal Func<object, IEnumerable<(string Name, string Value)>>? ChoiceSource;
    internal bool HasChoices => Choices != null || ChoiceSource != null;

    internal static IEnumerable<(string Name, string Value)> NamedChoices(IEnumerable<string> names) =>
        names.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase).Select(name => (name, name));
    public string SecondaryPlaceholder;
    public CustomPropFieldType SecondaryType;
    public Func<object, string> ReadSecondary;
    public Action<object, string> WriteSecondary;

    public CustomPropField(
        string label,
        string placeholder,
        CustomPropFieldType type,
        Func<object, string> read,
        Action<object, string> write)
    {
        Label = label;
        Placeholder = placeholder;
        Type = type;
        Read = read;
        Write = write;
    }

    public CustomPropField(
        string label,
        string placeholder,
        CustomPropFieldType type,
        Func<object, string> read,
        Action<object, string> write,
        string secondaryPlaceholder,
        CustomPropFieldType secondaryType,
        Func<object, string> readSecondary,
        Action<object, string> writeSecondary)
        : this(label, placeholder, type, read, write)
    {
        SecondaryPlaceholder = secondaryPlaceholder;
        SecondaryType = secondaryType;
        ReadSecondary = readSecondary;
        WriteSecondary = writeSecondary;
    }
}

public interface ICustomPropDefinition
{
    string TypeId { get; }
    string DisplayName { get; }
    string Description { get; }
    CustomPropCategory EditorCategory { get; }
    Sprite Icon { get; }
    object CreateDefaultData();
    string SerializeData(object data);
    object DeserializeData(string json);
    CustomPropField[] Fields { get; }
    void CreateRuntime(GameObject gameObject, object data);
}

public interface ICustomPropAreaDefinition : ICustomPropDefinition
{
    void ConfigureEditorRenderer(SpriteRenderer renderer);
    
    void CreateRuntime(GameObject gameObject, object data, Vector2 size);
}

public abstract class CustomPropDefinition<TData> : ICustomPropDefinition
    where TData : new()
{
    public abstract string TypeId { get; }
    public abstract string DisplayName { get; }
    public abstract string Description { get; }
    public virtual CustomPropCategory EditorCategory => CustomPropCategory.Misc;
    public abstract Sprite Icon { get; }
    public abstract CustomPropField[] Fields { get; }

    public virtual TData CreateDefault()
    {
        return new TData();
    }

    public abstract void CreateRuntime(GameObject gameObject, TData data);

    object ICustomPropDefinition.CreateDefaultData()
    {
        return CreateDefault();
    }

    string ICustomPropDefinition.SerializeData(object data) => Serialize((TData)data);

    protected virtual string Serialize(TData data) => JsonUtility.ToJson(data);

    object ICustomPropDefinition.DeserializeData(string json) => Deserialize(json)!;

    protected virtual TData Deserialize(string json)
    {
        if (string.IsNullOrEmpty(json)) return CreateDefault();
        try
        {
            var result = JsonUtility.FromJson<TData>(json);
            return result == null ? CreateDefault() : result;
        }
        catch
        {
            return CreateDefault();
        }
    }

    void ICustomPropDefinition.CreateRuntime(GameObject gameObject, object data)
    {
        CreateRuntime(gameObject, (TData)data);
    }

    protected static CustomPropField Text(
        string label,
        string placeholder,
        Func<TData, string> getter,
        Action<TData, string> setter)
    {
        return new CustomPropField(
            label,
            placeholder,
            CustomPropFieldType.Text,
            value => getter((TData)value) ?? string.Empty,
            (value, text) => setter((TData)value, text ?? string.Empty));
    }

    protected static CustomPropField Integer(
        string label,
        string placeholder,
        Func<TData, int> getter,
        Action<TData, int> setter,
        int minimum)
    {
        return new CustomPropField(
            label,
            placeholder,
            CustomPropFieldType.Integer,
            value => getter((TData)value).ToString(),
            (value, text) =>
            {
                int parsed;
                if (int.TryParse(text, out parsed)) setter((TData)value, Mathf.Max(minimum, parsed));
            });
    }

    protected static CustomPropField IntegerChoice(
        string label,
        string placeholder,
        Func<TData, int> getter,
        Action<TData, int> setter,
        params string[] choices)
    {
        var field = Integer(label, placeholder, getter, setter, 0);
        field.Choices = choices.Select((choice, index) => ($"{index} · {choice}", index.ToString())).ToArray();
        return field;
    }

    protected static CustomPropField Float(
        string label,
        string placeholder,
        Func<TData, float> getter,
        Action<TData, float> setter,
        float minimum)
    {
        return new CustomPropField(
            label,
            placeholder,
            CustomPropFieldType.Float,
            value => getter((TData)value).ToString("0.##"),
            (value, text) =>
            {
                float parsed;
                if (float.TryParse(text, out parsed)) setter((TData)value, Mathf.Max(minimum, parsed));
            });
    }

    protected static CustomPropField FloatIntegerPair(
        string label,
        string floatPlaceholder,
        Func<TData, float> floatGetter,
        Action<TData, float> floatSetter,
        float floatMinimum,
        string integerPlaceholder,
        Func<TData, int> integerGetter,
        Action<TData, int> integerSetter,
        int integerMinimum)
    {
        return new CustomPropField(
            label,
            floatPlaceholder,
            CustomPropFieldType.Float,
            value => floatGetter((TData)value).ToString("0.##"),
            (value, text) =>
            {
                float parsed;
                if (float.TryParse(text, out parsed)) floatSetter((TData)value, Mathf.Max(floatMinimum, parsed));
            },
            integerPlaceholder,
            CustomPropFieldType.Integer,
            value => integerGetter((TData)value).ToString(),
            (value, text) =>
            {
                int parsed;
                if (int.TryParse(text, out parsed)) integerSetter((TData)value, Mathf.Max(integerMinimum, parsed));
            });
    }
}

public abstract class CustomPropAreaDefinition<TData> : CustomPropDefinition<TData>, ICustomPropAreaDefinition where TData : new()
{
    public virtual void ConfigureEditorRenderer(SpriteRenderer renderer) { }

    public sealed override void CreateRuntime(GameObject gameObject, TData data) =>
        CreateRuntime(gameObject, data, CustomPropInstance.DefaultSize);

    public abstract void CreateRuntime(GameObject gameObject, TData data, Vector2 size);

    void ICustomPropAreaDefinition.CreateRuntime(GameObject gameObject, object data, Vector2 size) =>
        CreateRuntime(gameObject, (TData)data, size);
}
