using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace GameMetadataManager.Services;

public enum MiximageScreenshotFit
{
    Crop,
    Contain,
    Stretch
}

public enum MiximageAssetSize
{
    Small,
    Medium,
    Large
}

public enum MiximageScaling
{
    Sharp,
    Smooth
}

public enum MiximageBlankAreaFill
{
    Black,
    Frame
}

public enum MiximageGenerationStatus
{
    Generated,
    SkippedExisting,
    MissingScreenshot,
    Failed
}

/// <summary>
/// Settings for the local Miximage compositor. Defaults follow ES-DE's common
/// output size and its optional-artwork/fallback behavior.
/// </summary>
public sealed record MiximageOptions
{
    public int Width { get; init; } = 1280;
    public int Height { get; init; } = 960;
    public MiximageScreenshotFit HorizontalScreenshotFit { get; init; } = MiximageScreenshotFit.Crop;
    public MiximageScreenshotFit VerticalScreenshotFit { get; init; } = MiximageScreenshotFit.Contain;
    public MiximageBlankAreaFill BlankAreaFill { get; init; } = MiximageBlankAreaFill.Frame;
    public MiximageScaling ScreenshotScaling { get; init; } = MiximageScaling.Sharp;
    public MiximageAssetSize BoxSize { get; init; } = MiximageAssetSize.Medium;
    public MiximageAssetSize PhysicalMediaSize { get; init; } = MiximageAssetSize.Medium;
    public bool IncludeMarquee { get; init; } = true;
    public bool IncludeBox { get; init; } = true;
    public bool UseCoverFallback { get; init; } = true;
    public bool IncludePhysicalMedia { get; init; } = true;
    public bool RemoveLetterboxes { get; init; }
    public bool RemovePillarboxes { get; init; }
    public bool RotateHorizontalBoxes { get; init; }
    public bool UseHighAspectThreshold { get; init; } = true;
    public bool OverwriteExisting { get; init; }
    public bool GenerateAfterScrape { get; init; }
    public bool ExportToEsDeMediaRoot { get; init; }
    public string EsDeMediaRoot { get; init; } = string.Empty;
}

/// <summary>
/// Paths for assets belonging to one game and one metadata provider.
/// All paths must come from the same provider workspace.
/// </summary>
public sealed record MiximageAssets(
    string? ScreenshotPath,
    string? MarqueePath = null,
    string? Box3DPath = null,
    string? CoverPath = null,
    string? PhysicalMediaPath = null);

public sealed record MiximageGenerationResult(
    MiximageGenerationStatus Status,
    string OutputPath,
    string Message);

/// <summary>
/// Creates ES-DE-style composite artwork from already downloaded local media.
/// It deliberately performs no network requests and never mixes providers.
/// </summary>
public sealed class MiximageGeneratorService
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp"];

    public async Task<MiximageGenerationResult> GenerateForGameAsync(
        string platformId,
        string provider,
        string romFileName,
        string? romRelativeDirectory,
        MiximageOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new MiximageOptions();
        var sourceDirectory = AppPaths.GetSourceDirectory(platformId, provider);
        var screenshot = FindAsset(sourceDirectory, "screenshot", romFileName, romRelativeDirectory);
        var marquee = FindAsset(sourceDirectory, "marquee", romFileName, romRelativeDirectory);
        var box3d = FindAsset(sourceDirectory, "box3d", romFileName, romRelativeDirectory);
        var cover = FindAsset(sourceDirectory, "image", romFileName, romRelativeDirectory);
        var physicalMedia = FindAsset(sourceDirectory, "physicalmedia", romFileName, romRelativeDirectory);
        var outputDirectory = AppPaths.GetMediaDirectory(
            platformId, provider, "miximage", romRelativeDirectory);
        var outputPath = Path.Combine(outputDirectory,
            Path.GetFileNameWithoutExtension(romFileName) + ".png");

        return await GenerateAsync(new MiximageAssets(screenshot, marquee, box3d, cover, physicalMedia),
            outputPath, options, cancellationToken).ConfigureAwait(false);
    }

    public Task<MiximageGenerationResult> GenerateAsync(
        MiximageAssets assets,
        string outputPath,
        MiximageOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        options ??= new MiximageOptions();
        ValidateOptions(options);

        return Task.Run(() => GenerateCore(assets, outputPath, options, cancellationToken),
            cancellationToken);
    }

    public static string? FindAsset(
        string sourceDirectory,
        string mediaKey,
        string romFileName,
        string? romRelativeDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(romFileName);

        var categories = mediaKey.Equals("marquee", StringComparison.OrdinalIgnoreCase)
            ? new[] { "marquee", "wheel" }
            : mediaKey.Equals("image", StringComparison.OrdinalIgnoreCase)
                ? new[] { "image", "cover" }
                : new[] { mediaKey };
        var baseName = Path.GetFileNameWithoutExtension(romFileName);
        foreach (var category in categories)
        {
            var directory = AppPaths.AppendRomRelativeDirectory(
                Path.Combine(sourceDirectory, AppPaths.GetMediaSubdirectory(category)), romRelativeDirectory);
            if (!Directory.Exists(directory)) continue;

            foreach (var extension in ImageExtensions)
            {
                var exact = Path.Combine(directory, baseName + extension);
                if (File.Exists(exact) && IsReadableImage(exact)) return exact;
                var caseInsensitive = Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
                    .FirstOrDefault(path =>
                        Path.GetFileName(path).Equals(baseName + extension, StringComparison.OrdinalIgnoreCase) &&
                        IsReadableImage(path));
                if (caseInsensitive is not null) return caseInsensitive;
            }
        }

        return null;
    }

    private static MiximageGenerationResult GenerateCore(
        MiximageAssets assets,
        string outputPath,
        MiximageOptions options,
        CancellationToken cancellationToken)
    {
        if (File.Exists(outputPath) && !options.OverwriteExisting)
            return new(MiximageGenerationStatus.SkippedExisting, outputPath,
                "The Miximage already exists and overwrite is disabled.");

        if (string.IsNullOrWhiteSpace(assets.ScreenshotPath) ||
            !File.Exists(assets.ScreenshotPath) || !IsReadableImage(assets.ScreenshotPath))
            return new(MiximageGenerationStatus.MissingScreenshot, outputPath,
                "A readable gameplay screenshot is required to generate a Miximage.");

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var screenshot = LoadBitmap(assets.ScreenshotPath);
            if (screenshot is null)
                return new(MiximageGenerationStatus.MissingScreenshot, outputPath,
                    "The gameplay screenshot could not be decoded.");

            using var marquee = options.IncludeMarquee ? LoadBitmap(assets.MarqueePath) : null;
            using var box3d = options.IncludeBox ? LoadBitmap(assets.Box3DPath) : null;
            using var cover = options.IncludeBox && options.UseCoverFallback && box3d is null
                ? LoadBitmap(assets.CoverPath)
                : null;
            var usingThreeDimensionalBox = box3d is not null;
            var box = box3d ?? cover;
            using var physical = options.IncludePhysicalMedia ? LoadBitmap(assets.PhysicalMediaPath) : null;

            // Layout proportions and marquee sizing are adapted from ES-DE's MIT-licensed
            // MiximageGenerator.cpp; see licenses/ES-DE-MiximageGenerator-MIT.txt.
            var scale = options.Width / 640f;
            var frameColor = SampleFrameColor(screenshot);
            using var canvas = new Bitmap(options.Width, options.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(canvas))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

                var screenshotWidth = (int)Math.Round(530 * scale);
                var screenshotHeight = (int)Math.Round(400 * scale);
                var screenshotOffset = (int)Math.Round(20 * scale);
                var screenshotRect = new Rectangle(
                    options.Width / 2 - screenshotWidth / 2 + screenshotOffset,
                    options.Height / 2 - screenshotHeight / 2,
                    screenshotWidth, screenshotHeight);
                var frameWidth = Math.Max(2, (int)Math.Round(6 * scale));
                var frameRadius = Math.Max(4, (int)Math.Round(8 * scale));
                using (var framePath = RoundedRectangle(
                    Rectangle.Inflate(screenshotRect, frameWidth, frameWidth),
                    frameRadius + frameWidth))
                using (var frameBrush = new SolidBrush(frameColor))
                    graphics.FillPath(frameBrush, framePath);

                DrawScreenshot(graphics, screenshot, screenshotRect, options, frameColor, cancellationToken);

                if (marquee is not null)
                {
                    using var trimmedMarquee = TrimTransparentPadding(marquee);
                    var marqueeSize = CalculateMarqueeSize(
                        trimmedMarquee.Size, (int)Math.Round(310 * scale), (int)Math.Round(230 * scale));
                    var shadowOffset = Math.Max(2, (int)Math.Round(6 * scale));
                    var marqueeTarget = new Rectangle(
                        options.Width - marqueeSize.Width - shadowOffset, 0,
                        marqueeSize.Width, marqueeSize.Height);
                    DrawOverlay(graphics, trimmedMarquee, marqueeTarget, scale);
                }

                Rectangle? boxDestination = null;
                if (box is not null)
                {
                    using var trimmedBox = TrimTransparentPadding(box);
                    if (options.RotateHorizontalBoxes && trimmedBox.Width / (float)trimmedBox.Height > 1.14f)
                        trimmedBox.RotateFlip(RotateFlipType.Rotate90FlipNone);

                    var (targetWidth, targetHeight, coverWidth) = GetBoxDimensions(options.BoxSize, scale);
                    var maxWidth = usingThreeDimensionalBox ? targetWidth : coverWidth;
                    var bounds = FitBounds(trimmedBox.Size,
                        new Size(maxWidth, targetHeight));
                    var shadowOffset = Math.Max(2, (int)Math.Round(6 * scale));
                    var boxRect = new Rectangle(
                        0, options.Height - bounds.Height - shadowOffset,
                        bounds.Width, bounds.Height);
                    DrawOverlay(graphics, trimmedBox, boxRect, scale);
                    boxDestination = boxRect;
                }

                if (physical is not null)
                {
                    var (targetWidth, targetHeight) = GetPhysicalDimensions(options.PhysicalMediaSize, scale);
                    var physicalBounds = FitBounds(physical.Size,
                        new Size(targetWidth, targetHeight));
                    var shadowOffset = Math.Max(2, (int)Math.Round(6 * scale));
                    var boxRight = boxDestination?.Right ?? 0;
                    var physicalRect = new Rectangle(
                        boxRight + (int)Math.Round(16 * scale) + (boxDestination is null ? 0 : shadowOffset),
                        options.Height - physicalBounds.Height - shadowOffset,
                        physicalBounds.Width, physicalBounds.Height);
                    DrawOverlay(graphics, physical, physicalRect, scale);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            var fullOutputPath = Path.GetFullPath(outputPath);
            var outputDirectory = Path.GetDirectoryName(fullOutputPath)!;
            Directory.CreateDirectory(outputDirectory);
            var temporaryPath = Path.Combine(outputDirectory, $".{Path.GetFileNameWithoutExtension(fullOutputPath)}.{Guid.NewGuid():N}.tmp.png");
            try
            {
                canvas.Save(temporaryPath, ImageFormat.Png);
                File.Move(temporaryPath, fullOutputPath, true);
            }
            finally
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }

            return new(MiximageGenerationStatus.Generated, fullOutputPath, "Miximage generated successfully.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return new(MiximageGenerationStatus.Failed, outputPath, ex.Message);
        }
    }

    private static void DrawScreenshot(
        Graphics graphics,
        Bitmap screenshot,
        Rectangle target,
        MiximageOptions options,
        Color frameColor,
        CancellationToken cancellationToken)
    {
        using var prepared = PrepareScreenshot(screenshot, options);
        var fit = prepared.Width >= prepared.Height
            ? options.HorizontalScreenshotFit : options.VerticalScreenshotFit;
        var ratio = prepared.Width / (float)prepared.Height;
        var maxAspect = options.UseHighAspectThreshold ? 1.6f : 1.375f;
        var minAspect = options.UseHighAspectThreshold ? 1.05f : 1.275f;
        var thresholdExceeded = ratio > maxAspect || ratio < minAspect;
        if (!thresholdExceeded) fit = MiximageScreenshotFit.Stretch;

        var destination = fit switch
        {
            MiximageScreenshotFit.Contain => FitBounds(prepared.Size, target.Size, allowUpscale: true),
            MiximageScreenshotFit.Crop => target.Size,
            _ => target.Size
        };

        var drawRect = fit == MiximageScreenshotFit.Contain
            ? new Rectangle(target.X + (target.Width - destination.Width) / 2,
                target.Y + (target.Height - destination.Height) / 2, destination.Width, destination.Height)
            : target;

        using var clip = graphics.SaveScope();
        using var clipPath = RoundedRectangle(target, Math.Max(4, options.Width / 80));
        graphics.SetClip(clipPath);
        if (fit == MiximageScreenshotFit.Crop)
        {
            var scale = Math.Max(target.Width / (float)prepared.Width, target.Height / (float)prepared.Height);
            var width = (int)Math.Ceiling(prepared.Width * scale);
            var height = (int)Math.Ceiling(prepared.Height * scale);
            drawRect = new Rectangle(target.X + (target.Width - width) / 2,
                target.Y + (target.Height - height) / 2, width, height);
        }
        if (fit == MiximageScreenshotFit.Contain && options.BlankAreaFill == MiximageBlankAreaFill.Black)
        {
            using var black = new SolidBrush(Color.Black);
            graphics.FillRectangle(black, target);
        }
        else if (fit == MiximageScreenshotFit.Contain)
        {
            using var fill = new SolidBrush(frameColor);
            graphics.FillRectangle(fill, target);
        }

        graphics.InterpolationMode = options.ScreenshotScaling == MiximageScaling.Sharp
            ? InterpolationMode.NearestNeighbor
            : InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(prepared, drawRect);
        cancellationToken.ThrowIfCancellationRequested();
    }

    private static Bitmap PrepareScreenshot(Bitmap source, MiximageOptions options)
    {
        var crop = GetContentBounds(source, options.RemoveLetterboxes, options.RemovePillarboxes);
        if (crop.Width <= 0 || crop.Height <= 0) return new Bitmap(source);
        return source.Clone(crop, PixelFormat.Format32bppArgb);
    }

    private static Rectangle GetContentBounds(Bitmap image, bool removeHorizontalBars, bool removeVerticalBars)
    {
        var left = 0;
        var top = 0;
        var right = image.Width - 1;
        var bottom = image.Height - 1;
        const int blackThreshold = 12;

        if (removeHorizontalBars)
        {
            while (top < bottom && IsDarkRow(image, top, blackThreshold)) top++;
            while (bottom > top && IsDarkRow(image, bottom, blackThreshold)) bottom--;
        }
        if (removeVerticalBars)
        {
            while (left < right && IsDarkColumn(image, left, top, bottom, blackThreshold)) left++;
            while (right > left && IsDarkColumn(image, right, top, bottom, blackThreshold)) right--;
        }
        return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
    }

    private static bool IsDarkRow(Bitmap image, int y, int threshold)
    {
        var step = Math.Max(1, image.Width / 64);
        var dark = 0;
        var samples = 0;
        for (var x = 0; x < image.Width; x += step)
        {
            var color = image.GetPixel(x, y);
            if (color.R <= threshold && color.G <= threshold && color.B <= threshold) dark++;
            samples++;
        }
        return samples > 0 && dark / (float)samples >= 0.98f;
    }

    private static bool IsDarkColumn(Bitmap image, int x, int top, int bottom, int threshold)
    {
        var step = Math.Max(1, (bottom - top + 1) / 64);
        var dark = 0;
        var samples = 0;
        for (var y = top; y <= bottom; y += step)
        {
            var color = image.GetPixel(x, y);
            if (color.R <= threshold && color.G <= threshold && color.B <= threshold) dark++;
            samples++;
        }
        return samples > 0 && dark / (float)samples >= 0.98f;
    }

    private static Color SampleFrameColor(Bitmap image)
    {
        long red = 0, green = 0, blue = 0, count = 0;
        var step = Math.Max(1, image.Width / 32);
        for (var y = step / 2; y < image.Height; y += step)
        for (var x = step / 2; x < image.Width; x += step)
        {
            var color = image.GetPixel(x, y);
            red += color.R;
            green += color.G;
            blue += color.B;
            count++;
        }
        if (count == 0) return Color.Black;
        var average = Color.FromArgb((int)(red / count), (int)(green / count), (int)(blue / count));
        var hsl = RgbToHsl(average);
        return HslToRgb(hsl.H, hsl.S * 0.9f, Math.Clamp(hsl.L * 1.25f, 0.10f, 1f));
    }

    private static (float H, float S, float L) RgbToHsl(Color color)
    {
        var r = color.R / 255f;
        var g = color.G / 255f;
        var b = color.B / 255f;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        var lightness = (max + min) / 2f;
        if (delta == 0) return (0, 0, lightness);
        var saturation = delta / (1f - Math.Abs(2f * lightness - 1f));
        var hue = max == r ? ((g - b) / delta) % 6f :
            max == g ? (b - r) / delta + 2f : (r - g) / delta + 4f;
        return ((hue * 60f + 360f) % 360f, saturation, lightness);
    }

    private static Color HslToRgb(float hue, float saturation, float lightness)
    {
        var chroma = (1f - Math.Abs(2f * lightness - 1f)) * saturation;
        var x = chroma * (1f - Math.Abs((hue / 60f) % 2f - 1f));
        var m = lightness - chroma / 2f;
        var (r, g, b) = hue switch
        {
            < 60 => (chroma, x, 0f), < 120 => (x, chroma, 0f),
            < 180 => (0f, chroma, x), < 240 => (0f, x, chroma),
            < 300 => (x, 0f, chroma), _ => (chroma, 0f, x)
        };
        return Color.FromArgb(
            (int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255),
            (int)Math.Round((b + m) * 255));
    }

    private static void DrawOverlay(Graphics graphics, Bitmap image, Rectangle target, float scale)
    {
        using var trimmed = TrimTransparentPadding(image);
        var bounds = FitBounds(trimmed.Size, target.Size);
        var destination = new Rectangle(target.X + (target.Width - bounds.Width) / 2,
            target.Y + (target.Height - bounds.Height) / 2, bounds.Width, bounds.Height);
        var shadowOffset = Math.Max(2, (int)Math.Round(6 * scale));
        using (var shadowAttributes = new ImageAttributes())
        {
            var matrix = new ColorMatrix
            {
                Matrix00 = 0, Matrix11 = 0, Matrix22 = 0, Matrix33 = 0.6f,
                Matrix44 = 1
            };
            shadowAttributes.SetColorMatrix(matrix);
            graphics.DrawImage(trimmed,
                new Rectangle(destination.X + shadowOffset, destination.Y + shadowOffset,
                    destination.Width, destination.Height),
                0, 0, trimmed.Width, trimmed.Height, GraphicsUnit.Pixel, shadowAttributes);
        }
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(trimmed, destination);
    }

    private static Bitmap TrimTransparentPadding(Bitmap source)
    {
        var left = source.Width;
        var top = source.Height;
        var right = -1;
        var bottom = -1;
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
        {
            if (source.GetPixel(x, y).A <= 8) continue;
            left = Math.Min(left, x);
            top = Math.Min(top, y);
            right = Math.Max(right, x);
            bottom = Math.Max(bottom, y);
        }
        return right < left || bottom < top
            ? new Bitmap(source)
            : source.Clone(Rectangle.FromLTRB(left, top, right + 1, bottom + 1), PixelFormat.Format32bppArgb);
    }

    private static Size CalculateMarqueeSize(Size source, int targetWidth, int targetHeight)
    {
        if (source.Width <= 0 || source.Height <= 0) return Size.Empty;
        var widthRatio = source.Width / (float)source.Height;
        var widthModifier = Math.Clamp(0.5f + widthRatio / 6.5f, 0f, 1f);
        if (widthRatio >= 4f)
            widthModifier += Math.Clamp(widthRatio / 40f, 0f, 0.3f);

        var scale = targetWidth * widthModifier / source.Width;
        if (scale * source.Height > targetHeight)
            scale = targetHeight / (float)source.Height;

        return new Size(
            Math.Max(1, (int)Math.Round(source.Width * scale)),
            Math.Max(1, (int)Math.Round(source.Height * scale)));
    }

    private static (int Width, int Height, int CoverWidth) GetBoxDimensions(MiximageAssetSize size, float scale) =>
        size switch
        {
            MiximageAssetSize.Small => ((int)(264 * scale), (int)(254 * scale), (int)(212 * scale)),
            MiximageAssetSize.Large => ((int)(372 * scale), (int)(360 * scale), (int)(300 * scale)),
            _ => ((int)(310 * scale), (int)(300 * scale), (int)(250 * scale))
        };

    private static (int Width, int Height) GetPhysicalDimensions(MiximageAssetSize size, float scale) =>
        size switch
        {
            MiximageAssetSize.Small => ((int)(120 * scale), (int)(96 * scale)),
            MiximageAssetSize.Large => ((int)(196 * scale), (int)(156 * scale)),
            _ => ((int)(150 * scale), (int)(120 * scale))
        };

    private static Size FitBounds(Size source, Size target, bool allowUpscale = true)
    {
        if (source.Width <= 0 || source.Height <= 0 || target.Width <= 0 || target.Height <= 0)
            return Size.Empty;
        var factor = Math.Min(target.Width / (float)source.Width, target.Height / (float)source.Height);
        if (!allowUpscale) factor = Math.Min(1f, factor);
        return new Size(Math.Max(1, (int)Math.Round(source.Width * factor)),
            Math.Max(1, (int)Math.Round(source.Height * factor)));
    }

    private static Bitmap? LoadBitmap(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        try
        {
            using var source = new Bitmap(path);
            return new Bitmap(source);
        }
        catch
        {
            // Optional artwork must not prevent a Miximage from being generated.
            return null;
        }
    }

    private static bool IsReadableImage(string path)
    {
        try { using var image = new Bitmap(path); return image.Width > 0 && image.Height > 0; }
        catch { return false; }
    }

    private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Max(1, radius * 2);
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void ValidateOptions(MiximageOptions options)
    {
        if (options.Width is not (640 or 1280 or 1920) ||
            options.Height != options.Width * 3 / 4)
            throw new ArgumentOutOfRangeException(nameof(options),
                "Miximage resolution must be 640x480, 1280x960, or 1920x1440.");
    }
}

internal static class MiximageGraphicsExtensions
{
    public static IDisposable SaveScope(this Graphics graphics)
    {
        var state = graphics.Save();
        return new GraphicsStateScope(graphics, state);
    }

    private sealed class GraphicsStateScope(Graphics graphics, GraphicsState state) : IDisposable
    {
        public void Dispose() => graphics.Restore(state);
    }
}
