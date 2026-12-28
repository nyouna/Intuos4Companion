using System.Reflection;
using OpenTabletDriver.Plugin.Platform.Keyboard;

namespace Intuos4Companion;

/// <summary>
/// Whether OpenTabletDriver can send F13 and F14. Up to version 0.6.8.1 its keys end at F12 on macOS. This checks the
/// keys themselves and not the version, to work with any version that includes them.
/// </summary>
internal static class FunctionKeys
{
    private static readonly string[] Required = ["F13", "F14"];

    public static bool AreSupported(IVirtualKeyboard? keyboard) => AreIncluded(keyboard?.SupportedKeys ?? GetKeysOfOpenTabletDriver());

    private static bool AreIncluded(IEnumerable<string>? keys) => keys != null && Required.All(keys.Contains);

    /// <summary>
    /// The keys that can be selected in a Key Binding. The type is part of OpenTabletDriver.Desktop, which is not
    /// available as a package, so it is accessed through reflection.
    /// </summary>
    private static IEnumerable<string>? GetKeysOfOpenTabletDriver()
    {
        try
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "OpenTabletDriver.Desktop")?
                .GetType("OpenTabletDriver.Desktop.Binding.KeyBinding")?
                .GetProperty("ValidKeys", BindingFlags.Public | BindingFlags.Static)?
                .GetValue(null) as IEnumerable<string>;
        }
        catch (Exception) // relies on internals of OpenTabletDriver, which may change
        {
            return null;
        }
    }
}
