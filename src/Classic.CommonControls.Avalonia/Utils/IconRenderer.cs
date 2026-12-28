using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Metadata;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace Classic.CommonControls;

public class IconRenderer : Control
{
    private static float[] grayscaleMatrix = {
        0.43f, 0.43f, 0.43f, 0.0f, 0.0f,
        0.43f, 0.43f, 0.43f, 0.0f, 0.0f,
        0.43f, 0.43f, 0.43f, 0.0f, 0.0f,
        0.0f,  0.0f,  0.0f,  1.0f, 0.0f
    };

    public static readonly StyledProperty<Bitmap?> SourceProperty =
        AvaloniaProperty.Register<IconRenderer, Bitmap?>(nameof(Source));

    public static readonly StyledProperty<Bitmap?> LargeSourceProperty =
        AvaloniaProperty.Register<IconRenderer, Bitmap?>(nameof(LargeSource));

    public static readonly StyledProperty<IconStyle> IconStyleProperty =
        AvaloniaProperty.Register<IconRenderer, IconStyle>(nameof(IconStyle));

    public static readonly StyledProperty<Color> SelectedColorProperty = AvaloniaProperty.Register<IconRenderer, Color>(nameof(SelectedColorProperty), Colors.DarkBlue);
    public static readonly StyledProperty<Color> DisabledColorProperty = AvaloniaProperty.Register<IconRenderer, Color>(nameof(DisabledColor), Colors.Gray);
    public static readonly StyledProperty<Color> DisabledShadowColorProperty = AvaloniaProperty.Register<IconRenderer, Color>(nameof(DisabledShadowColor), Colors.White);

    public static readonly StyledProperty<BitmapInterpolationMode> InterpolationModeProperty = AvaloniaProperty.Register<IconRenderer, BitmapInterpolationMode>(nameof(InterpolationMode), BitmapInterpolationMode.None);

    static IconRenderer()
    {
        AffectsRender<IconRenderer>(InterpolationModeProperty, IconStyleProperty, SelectedColorProperty, DisabledColorProperty, DisabledShadowColorProperty, SourceProperty, LargeSourceProperty);
        AffectsArrange<IconRenderer>(SourceProperty, LargeSourceProperty);
        AffectsMeasure<IconRenderer>(SourceProperty, LargeSourceProperty);
    }

    [Content]
    public Bitmap? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public Bitmap? LargeSource
    {
        get => GetValue(LargeSourceProperty);
        set => SetValue(LargeSourceProperty, value);
    }

    public IconStyle IconStyle
    {
        get => GetValue(IconStyleProperty);
        set => SetValue(IconStyleProperty, value);
    }

    public Color DisabledColor
    {
        get => GetValue(DisabledColorProperty);
        set => SetValue(DisabledColorProperty, value);
    }

    public Color SelectedColor
    {
        get => GetValue(SelectedColorProperty);
        set => SetValue(SelectedColorProperty, value);
    }

    public Color DisabledShadowColor
    {
        get => GetValue(DisabledShadowColorProperty);
        set => SetValue(DisabledShadowColorProperty, value);
    }

    /// <summary>How a picture which is drawn bigger or smaller than it is gets its pixels. The classic look keeps them sharp.
    /// A picture which fits exactly is never smoothed.</summary>
    public BitmapInterpolationMode InterpolationMode
    {
        get => GetValue(InterpolationModeProperty);
        set => SetValue(InterpolationModeProperty, value);
    }

    /// <summary>The pixels of a picture for Skia, made once.</summary>
    private sealed class DecodedPicture
    {
        private const int HalfBrightness = 255 * 3 / 2;
        private static readonly ConditionalWeakTable<Bitmap, DecodedPicture> Cache = new();

        private readonly SKBitmap pixels;
        private SKImage? withoutBrightPixels;

        private DecodedPicture(Bitmap bitmap)
        {
            using var stream = new MemoryStream();
            bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            stream.Position = 0;
            pixels = SKBitmap.Decode(stream);
            Image = SKImage.FromBitmap(pixels);
        }

        public static DecodedPicture Of(Bitmap bitmap) => Cache.GetValue(bitmap, static b => new DecodedPicture(b));

        public SKImage Image { get; }

        /// <summary>For the silhouette of a disabled icon.</summary>
        public SKImage WithoutBrightPixels => withoutBrightPixels ??= RemoveBrightPixels();

        private SKImage RemoveBrightPixels()
        {
            using var copy = pixels.Copy();
            copy.Pixels = Array.ConvertAll(copy.Pixels, static pixel => pixel.Red + pixel.Green + pixel.Blue >= HalfBrightness ? SKColor.Empty : pixel);
            return SKImage.FromBitmap(copy);
        }
    }

    class CustomDrawOp : ICustomDrawOperation
    {
        private readonly Bitmap bitmap;
        private readonly IconStyle iconStyle;
        private readonly Color lightLightColor;
        private readonly Color grayTextColor;
        private readonly Color selectedColor;
        private readonly BitmapInterpolationMode interpolation;
        public Rect Bounds { get; }

        private static Dictionary<CacheKey, SKPaint> cache = new();
        private static SKPaint grayscalePaint;
        private record struct CacheKey(BitmapInterpolationMode mode, Color? colorFilter, SKBlendMode? blendMode);
        private static SKPaint GetPaint(BitmapInterpolationMode mode, Color? colorFilter, SKBlendMode? blendMode)
        {
            var key = new CacheKey(mode, colorFilter, blendMode);
            if (cache.TryGetValue(key, out var paint))
                return paint;

            paint = new SKPaint();
            if (colorFilter != null)
                paint.ColorFilter = SKColorFilter.CreateBlendMode(colorFilter.Value.ToSKColor(), blendMode ?? SKBlendMode.SrcIn);
            if (blendMode != null)
                paint.BlendMode = blendMode.Value;
            cache[key] = paint;
            return paint;
        }

        public CustomDrawOp(Bitmap source,
            BitmapInterpolationMode interpolation,
            IconStyle iconStyle,
            Rect bounds,
            Color lightLightColor,
            Color grayTextColor,
            Color selectedColor)
        {
            this.interpolation = interpolation;
            this.bitmap = source;
            this.iconStyle = iconStyle;
            this.lightLightColor = lightLightColor;
            this.grayTextColor = grayTextColor;
            this.selectedColor = selectedColor;
            Bounds = bounds;
        }

        public void Dispose() { }

        public bool HitTest(Point p) => Bounds.Contains(p);

        public bool Equals(ICustomDrawOperation? other) => false;

        static CustomDrawOp()
        {
            grayscalePaint = new SKPaint
            {
                ColorFilter =  SKColorFilter.CreateColorMatrix(grayscaleMatrix)
            };
        }

        /// <summary>
        /// This method handles the rendering of the chart using SkiaSharp.
        /// </summary>
        /// <param name="context">The drawing context.</param>
        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is ISkiaSharpApiLeaseFeature leaseFeature)
            {
                using var lease = leaseFeature.Lease();
                var canvas = lease.SkCanvas;
                // drawn past Avalonia, which leaves the opacity to us
                using var opacityPaint = lease.CurrentOpacity < 1 ? new SKPaint { Color = SKColors.White.WithAlpha((byte)(lease.CurrentOpacity * 255)) } : null;
                if (opacityPaint != null)
                    canvas.SaveLayer(opacityPaint);
                else
                    canvas.Save();

                var picture = DecodedPicture.Of(bitmap);
                var skImage = iconStyle == IconStyle.Disabled ? picture.WithoutBrightPixels : picture.Image;
                // smoothing would only blur a picture whose pixels are the ones of the screen
                var fits = Math.Abs(canvas.TotalMatrix.ScaleX * Bounds.Width - skImage.Width) < 0.5 && Math.Abs(canvas.TotalMatrix.ScaleY * Bounds.Height - skImage.Height) < 0.5;
                var sampling = (fits ? BitmapInterpolationMode.None : interpolation).ToSKSamplingOptions();

                SKPaint? brush = GetPaint(interpolation, null, null);
                if (iconStyle == IconStyle.Disabled)
                {
                    canvas.DrawImage(skImage,Bounds.WithX(1).WithY(1).ToSKRect(),
                        sampling, GetPaint(interpolation, lightLightColor, default));

                    brush = GetPaint(interpolation, grayTextColor, default);
                }
                else if (iconStyle == IconStyle.Grayscale)
                {
                    brush = grayscalePaint;
                }

                canvas.DrawImage(skImage, Bounds.ToSKRect(), sampling, brush);
                if (iconStyle == IconStyle.SelectedItem)
                {
                    using var patternBitmap = new SKBitmap((int)Bounds.Width, (int)Bounds.Height);
                    using var patternCanvas = new SKCanvas(patternBitmap);
                    var paint = GetPaint(interpolation, default, default);
                    using (var pattern = new SKBitmap(2, 2))
                    {
                        pattern.SetPixel(0, 0, selectedColor.ToSKColor());
                        pattern.SetPixel(1, 1, selectedColor.ToSKColor());

                        // Create a repeating shader from the 2x2 pattern.
                        paint.Shader = SKShader.CreateBitmap(pattern,
                            SKShaderTileMode.Repeat,
                            SKShaderTileMode.Repeat);
                    }

                    // Step 4: Draw the repeating pattern onto the pattern bitmap.
                    patternCanvas.DrawRect(new SKRect(0, 0, patternBitmap.Width, patternBitmap.Height), paint);

                    // Step 5: Blend the pattern with the original image's alpha channel.
                    var alphaPaint = GetPaint(interpolation, default, SKBlendMode.DstIn);
                    alphaPaint.BlendMode = SKBlendMode.DstIn;
                    patternCanvas.DrawImage(skImage, Bounds.ToSKRect(), sampling, alphaPaint);

                    // Step 6: Draw the alpha-masked pattern onto the main canvas.
                    canvas.DrawBitmap(patternBitmap, new SKPoint(0, 0));
                }

                canvas.Restore();
            }
        }
    }

    public override void Render(DrawingContext context)
    {
        if (LargeSource == null && Source == null)
            return;

        context.Custom(new CustomDrawOp(SourceFor(Bounds.Height * (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1)), InterpolationMode, IconStyle,
            new Rect(0, 0, Bounds.Width, Bounds.Height), DisabledShadowColor, DisabledColor, SelectedColor));
    }

    /// <summary>A picture which has to grow is never as sharp as one which has to shrink.</summary>
    /// <param name="pixels">the height on the screen</param>
    private Bitmap SourceFor(double pixels)
    {
        if (LargeSource is not { } large || Source is not { } small)
            return LargeSource ?? Source!;
        return small.PixelSize.Height >= Math.Floor(pixels) ? small : large;
    }

    /// <summary>Measures the control.</summary>
    /// <param name="availableSize">The available size.</param>
    /// <returns>The desired size of the control.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        var stretch = Stretch.Fill;
        IImage? source = this.Source ?? LargeSource;
        Size size = new Size();
        if (source != null)
            size = stretch.CalculateSize(availableSize, source.Size);
        return size;
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        var stretch = Stretch.Fill;
        IImage? source = this.Source ?? LargeSource;
        if (source == null)
            return new Size();
        Size size = source.Size;
        return stretch.CalculateSize(finalSize, size);
    }
}