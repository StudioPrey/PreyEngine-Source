using System.Globalization;
using System.Reflection;
using Microsoft.Xna.Framework;
using MyEngine.Core.Scripting;

namespace MyEngine.Core.SceneSystem;

/// <summary>
/// Captures and restores the public instance fields of a Script for scene/prefab persistence, using
/// plain string values so ScriptComponentData.Fields stays a simple, JSON-friendly Dictionary&lt;string,string&gt;.
///
/// Supported field types are the common scalar values plus Vector2 and enums. Public fields are exposed by
/// default; private fields can opt in with [SerializeField].
/// </summary>
public static class ScriptSerialization
{
    /// <summary>Public instance fields of <paramref name="scriptType"/> that can be persisted/edited — used
    /// by both serialization here and the Inspector's generic script field UI, so they always agree on
    /// exactly which fields are exposed.</summary>
    public static IEnumerable<FieldInfo> GetEditableFields(Type scriptType)
    {
        for (var type = scriptType; type != null && type != typeof(object); type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (field.IsStatic || field.IsInitOnly || field.IsNotSerialized) continue;
                if (field.GetCustomAttribute<HideInInspectorAttribute>() != null) continue;
                if (!field.IsPublic && field.GetCustomAttribute<SerializeFieldAttribute>() == null) continue;
                if (IsSupportedFieldType(field.FieldType)) yield return field;
            }
        }
    }

    public static bool IsSupportedFieldType(Type type) =>
        type == typeof(float) || type == typeof(int) || type == typeof(bool) ||
        type == typeof(string) || type == typeof(Vector2) || type.IsEnum;

    public static RangeAttribute? GetRange(FieldInfo field) => field.GetCustomAttribute<RangeAttribute>();

    public static TooltipAttribute? GetTooltip(FieldInfo field) => field.GetCustomAttribute<TooltipAttribute>();

    public static HeaderAttribute? GetHeader(FieldInfo field) => field.GetCustomAttribute<HeaderAttribute>();

    public static ScriptComponentData Capture(Script script)
    {
        // FullName (namespace-qualified), not the bare class name — see ScriptRegistry's doc comment for
        // why: two scripts named the same thing in different namespaces is a normal thing for a project to
        // have, and only the qualified name can tell them apart reliably on load.
        var data = new ScriptComponentData { TypeName = script.GetType().FullName ?? script.GetType().Name };
        foreach (var field in GetEditableFields(script.GetType()))
            data.Fields[field.Name] = ToStringValue(field.GetValue(script));
        return data;
    }

    public static void Apply(Script script, ScriptComponentData data)
    {
        foreach (var field in GetEditableFields(script.GetType()))
        {
            if (!data.Fields.TryGetValue(field.Name, out var raw)) continue;
            var value = FromStringValue(raw, field.FieldType);
            if (value != null) field.SetValue(script, value);
        }
    }

    private static string ToStringValue(object? value) => value switch
    {
        float f => f.ToString("R", CultureInfo.InvariantCulture),
        int i => i.ToString(CultureInfo.InvariantCulture),
        bool b => b.ToString(CultureInfo.InvariantCulture),
        string s => s,
        Vector2 v => $"{v.X.ToString("R", CultureInfo.InvariantCulture)},{v.Y.ToString("R", CultureInfo.InvariantCulture)}",
        Enum e => e.ToString(),
        _ => "",
    };

    private static object? FromStringValue(string raw, Type targetType)
    {
        try
        {
            if (targetType == typeof(float)) return float.Parse(raw, CultureInfo.InvariantCulture);
            if (targetType == typeof(int)) return int.Parse(raw, CultureInfo.InvariantCulture);
            if (targetType == typeof(bool)) return bool.Parse(raw);
            if (targetType == typeof(string)) return raw;
            if (targetType == typeof(Vector2))
            {
                var parts = raw.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length == 2 &&
                    float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                    return new Vector2(x, y);
            }
            if (targetType.IsEnum) return Enum.Parse(targetType, raw, ignoreCase: true);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            // a hand-edited scene file with a corrupt value shouldn't crash the load — just keep the
            // field's compiled-in default instead of applying garbage.
        }
        return null;
    }
}
