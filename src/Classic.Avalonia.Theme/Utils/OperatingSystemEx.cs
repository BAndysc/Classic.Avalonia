using System;

namespace Classic.Avalonia.Theme.Utils;

internal static class OperatingSystemEx
{
    /// <summary>Whether windows are dragged by the element with the TitleBar decoration role (it has to be hit-testable
    /// then). macOS drags them natively instead.</summary>
    public static bool UsesTitleBarRole => !OperatingSystem.IsMacOS();
}