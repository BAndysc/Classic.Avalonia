using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Classic.Avalonia.Theme;

/// <summary>
/// Invisible resize zones along the edges of a window without system decorations (no native frame, so no
/// shadow and no rounded corners): they carry the WindowDecorationProperties.ElementRole resize roles, so the
/// platform resizes the window from them the way it would from a native frame (Windows, X11).
/// Hidden when the window can't be resized, is maximized or full screen, and on macOS (it can't use the roles,
/// ClassicWindow makes the native window resizable instead).
/// Put it on top of the window template.
/// </summary>
public class WindowResizeGrips : Panel
{
    public static readonly StyledProperty<double> GripSizeProperty =
        AvaloniaProperty.Register<WindowResizeGrips, double>(nameof(GripSize), 4);

    /// <summary>
    /// The thickness of the edge zones; the corner zones are twice as big so they are easier to hit.
    /// </summary>
    public double GripSize
    {
        get => GetValue(GripSizeProperty);
        set => SetValue(GripSizeProperty, value);
    }

    private readonly Border top, bottom, left, right, topLeft, topRight, bottomLeft, bottomRight;
    private Window? window;

    public WindowResizeGrips()
    {
        // edges first, corners on top of them
        top = Grip(WindowDecorationsElementRole.ResizeN, StandardCursorType.TopSide, HorizontalAlignment.Stretch, VerticalAlignment.Top);
        bottom = Grip(WindowDecorationsElementRole.ResizeS, StandardCursorType.BottomSide, HorizontalAlignment.Stretch, VerticalAlignment.Bottom);
        left = Grip(WindowDecorationsElementRole.ResizeW, StandardCursorType.LeftSide, HorizontalAlignment.Left, VerticalAlignment.Stretch);
        right = Grip(WindowDecorationsElementRole.ResizeE, StandardCursorType.RightSide, HorizontalAlignment.Right, VerticalAlignment.Stretch);
        topLeft = Grip(WindowDecorationsElementRole.ResizeNW, StandardCursorType.TopLeftCorner, HorizontalAlignment.Left, VerticalAlignment.Top);
        topRight = Grip(WindowDecorationsElementRole.ResizeNE, StandardCursorType.TopRightCorner, HorizontalAlignment.Right, VerticalAlignment.Top);
        bottomLeft = Grip(WindowDecorationsElementRole.ResizeSW, StandardCursorType.BottomLeftCorner, HorizontalAlignment.Left, VerticalAlignment.Bottom);
        bottomRight = Grip(WindowDecorationsElementRole.ResizeSE, StandardCursorType.BottomRightCorner, HorizontalAlignment.Right, VerticalAlignment.Bottom);
        UpdateGripSizes();
        IsVisible = false;
    }

    private Border Grip(WindowDecorationsElementRole role, StandardCursorType cursor, HorizontalAlignment horizontal, VerticalAlignment vertical)
    {
        var grip = new Border
        {
            Background = Brushes.Transparent, // hit-testable
            HorizontalAlignment = horizontal,
            VerticalAlignment = vertical,
            Cursor = new Cursor(cursor)
        };
        WindowDecorationProperties.SetElementRole(grip, role);
        Children.Add(grip);
        return grip;
    }

    private void UpdateGripSizes()
    {
        var size = GripSize;
        top.Height = bottom.Height = size;
        left.Width = right.Width = size;
        topLeft.Width = topLeft.Height = topRight.Width = topRight.Height = size * 2;
        bottomLeft.Width = bottomLeft.Height = bottomRight.Width = bottomRight.Height = size * 2;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GripSizeProperty)
            UpdateGripSizes();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        window = TopLevel.GetTopLevel(this) as Window;
        if (window != null)
            window.PropertyChanged += OnWindowPropertyChanged;
        UpdateVisibility();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (window != null)
            window.PropertyChanged -= OnWindowPropertyChanged;
        window = null;
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty ||
            e.Property == Window.CanResizeProperty ||
            e.Property == Window.WindowDecorationsProperty)
            UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        IsVisible = !OperatingSystem.IsMacOS() &&
                    window is { CanResize: true, WindowDecorations: WindowDecorations.None } &&
                    window.WindowState is not (WindowState.Maximized or WindowState.FullScreen);
    }
}
