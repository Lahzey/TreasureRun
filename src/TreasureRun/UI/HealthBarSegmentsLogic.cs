// Pure rule for monster health bar segments (no Unity engine calls), so the offline tests run it.
namespace TreasureRun.UI
{
    /// <summary>
    /// A vanilla health bar is drawn in segments: its fills (and the mask behind them) are tiled images, one tile per
    /// 10 × 10^scale of the monster's total health, the scale fixed per monster prefab. Custom waves multiply monster
    /// health (the wave's stat factor) without changing that scale, so late monsters got hundreds of hairline segments
    /// (wave 40-45: 190-490) and every bar change (each hit, slow, burn) rebuilt thousands of tiles. Capped here the way
    /// vanilla scales its bigger monsters: the scale goes up (each segment worth 10x more) until the bar has at most
    /// <see cref="MaxSegments"/> segments.
    /// </summary>
    public static class HealthBarSegmentsLogic
    {
        public const float MaxSegments = 50f;

        /// <summary>Segments of a bar for a total health at a scale (vanilla: max / (10 × 10^scale)).</summary>
        public static float Segments(int maxHealth, int scale) => maxHealth / (10f * (float)System.Math.Pow(10, scale));

        /// <summary>The smallest scale at or above <paramref name="scale"/> that draws at most <see cref="MaxSegments"/> segments.</summary>
        public static int Scale(int maxHealth, int scale)
        {
            while (scale < 12 && Segments(maxHealth, scale) > MaxSegments) scale++;
            return scale;
        }
    }
}
