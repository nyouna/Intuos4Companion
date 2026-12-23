using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;

namespace Intuos4Companion;

/// <summary>
/// Optional labels for the button displays. A tool of its own to keep them apart from the other
/// settings, as OpenTabletDriver shows all settings of a tool in a single list.
/// </summary>
[PluginName(CompanionTool.Name + " - Label Overrides"), SupportedPlatform(PluginPlatform.MacOS)]
public sealed class LabelOverridesTool : ITool
{
    private const string LabelToolTip =
        "Leave this empty to show the name of the action set in Auxiliary Settings, such as Undo.\n" +
        "Enter a text to show it instead, or - to show nothing.\n" +
        "Buttons are counted from the top.";

    [Property("Button 1 Label"), PropertyUnvalidatedStringPlaceholder("Automatic"), ToolTip(LabelToolTip)]
    public string Label1 { get; set; } = string.Empty;

    [Property("Button 2 Label"), PropertyUnvalidatedStringPlaceholder("Automatic"), ToolTip(LabelToolTip)]
    public string Label2 { get; set; } = string.Empty;

    [Property("Button 3 Label"), PropertyUnvalidatedStringPlaceholder("Automatic"), ToolTip(LabelToolTip)]
    public string Label3 { get; set; } = string.Empty;

    [Property("Button 4 Label"), PropertyUnvalidatedStringPlaceholder("Automatic"), ToolTip(LabelToolTip)]
    public string Label4 { get; set; } = string.Empty;

    [Property("Button 5 Label"), PropertyUnvalidatedStringPlaceholder("Automatic"), ToolTip(LabelToolTip)]
    public string Label5 { get; set; } = string.Empty;

    [Property("Button 6 Label"), PropertyUnvalidatedStringPlaceholder("Automatic"), ToolTip(LabelToolTip)]
    public string Label6 { get; set; } = string.Empty;

    [Property("Button 7 Label"), PropertyUnvalidatedStringPlaceholder("Automatic"), ToolTip(LabelToolTip)]
    public string Label7 { get; set; } = string.Empty;

    [Property("Button 8 Label"), PropertyUnvalidatedStringPlaceholder("Automatic"), ToolTip(LabelToolTip)]
    public string Label8 { get; set; } = string.Empty;

    public bool Initialize()
    {
        DisplaySettings.SetOverrides([Label1, Label2, Label3, Label4, Label5, Label6, Label7, Label8]);
        return true;
    }

    // Also called before settings are applied, in which case Initialize follows if the tool is still enabled
    public void Dispose() => DisplaySettings.SetOverrides(null);
}
