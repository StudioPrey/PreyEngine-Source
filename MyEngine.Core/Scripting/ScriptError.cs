using MyEngine.Core.ECS;

namespace MyEngine.Core.Scripting;

/// <summary>An exception that escaped user script code. The engine has already disabled
/// <paramref name="Source"/>; subscribe to <c>Scene.ScriptFaulted</c> to show it to the user.</summary>
/// <param name="Source">The script that threw.</param>
/// <param name="Callback">The script method that was running, for example <c>OnUpdate</c>.</param>
/// <param name="Exception">What it threw.</param>
public readonly record struct ScriptError(Component Source, string Callback, Exception Exception)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"Script '{Source.GetType().Name}' on '{Source.Owner.Name}' threw in {Callback} and was disabled: {Exception}";
}
