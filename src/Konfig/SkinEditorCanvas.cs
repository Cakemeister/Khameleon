/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___\   \___/  |_| |_|
*
*
*   Khameleon (c) 2006-2026  - Universal Arcade Cabinet Front End
*
*   Written by Cakemeister: cakemeister1467@gmail.com
*
*   Licensed under the GNU General Public License, version 3 or
*   (at your option) any later version.
*
*   See README.md and LICENSE for more information
*
* --------------------------------------------------------------------------
*/
namespace Konfig;

internal static class SkinEditorCanvas
{
    public const double DefaultAspectWidth = 1920.0;
    public const double DefaultAspectHeight = 1080.0;

    public static SkinEditorCanvasTransform Fit(double availableWidth, double availableHeight)
        => Fit(availableWidth, availableHeight, DefaultAspectWidth, DefaultAspectHeight);

    public static SkinEditorCanvasTransform Fit(double availableWidth, double availableHeight, double aspectWidth, double aspectHeight)
    {
        double width = Math.Max(1.0, availableWidth);
        double height = Math.Max(1.0, availableHeight);
        double targetAspectWidth = Math.Max(1.0, aspectWidth);
        double targetAspectHeight = Math.Max(1.0, aspectHeight);
        double scale = Math.Min(width / targetAspectWidth, height / targetAspectHeight);
        double canvasWidth = targetAspectWidth * scale;
        double canvasHeight = targetAspectHeight * scale;
        return new SkinEditorCanvasTransform(
            targetAspectWidth,
            targetAspectHeight,
            canvasWidth,
            canvasHeight,
            (width - canvasWidth) / 2.0,
            (height - canvasHeight) / 2.0);
    }
}

internal readonly record struct SkinEditorCanvasTransform(
    double SourceWidth,
    double SourceHeight,
    double Width,
    double Height,
    double OffsetX,
    double OffsetY)
{
    public double ToCanvasX(float value) => value / SourceWidth * Width;

    public double ToCanvasY(float value) => value / SourceHeight * Height;

    public float ToEditorDeltaX(double value) => (float)(value / Math.Max(1.0, Width) * SourceWidth);

    public float ToEditorDeltaY(double value) => (float)(value / Math.Max(1.0, Height) * SourceHeight);
}
