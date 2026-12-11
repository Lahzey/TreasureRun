using NUnit.Framework;
using TreasureRun.UI;

namespace TreasureRun.Tests
{
    /// <summary>The health bar segment cap (UI/HealthBarSegmentsLogic).</summary>
    public class HealthBarSegmentsTests
    {
        [Test]
        public void SmallBarsKeepTheirScaleBigOnesGetCoarserSegments()
        {
            Assert.That(HealthBarSegmentsLogic.Scale(150, 1), Is.EqualTo(1), "1.5 segments: unchanged");
            Assert.That(HealthBarSegmentsLogic.Scale(5_000, 1), Is.EqualTo(1), "exactly 50: unchanged");
            Assert.That(HealthBarSegmentsLogic.Scale(30_000, 1), Is.EqualTo(2), "300 segments -> 30");
            Assert.That(HealthBarSegmentsLogic.Scale(1_000_000, 1), Is.EqualTo(4), "10,000 segments -> 10");
            Assert.That(HealthBarSegmentsLogic.Scale(800, 3), Is.EqualTo(3), "a scale is never lowered");
            for (int hp = 1; hp < 50_000_000; hp = hp * 3 + 7)
                Assert.That(HealthBarSegmentsLogic.Segments(hp, HealthBarSegmentsLogic.Scale(hp, 0)), Is.LessThanOrEqualTo(HealthBarSegmentsLogic.MaxSegments));
        }
    }
}
