using NUnit.Framework;
using TreasureRun.Recording;

namespace TreasureRun.Tests
{
    /// <summary>The run recording's JSON writer (docs/run-recording.md).</summary>
    public class RecordingTests
    {
        [Test]
        public void WritesOneObjectPerLine()
        {
            string line = new Json().Str("event", "wave_end").Num("wave", 12).Num("seconds", 41.23456).Bool("ok", true)
                .Obj("damage", j => j.Num("Crossbow", 1200L).Num("Morter", 800L))
                .Arr("towers", new[] { "a", "b" }, (j, t) => j.Str("type", t))
                .Strs("offered", new[] { "card:Ricochet", null })
                .Nums("xz", new[] { 1.5, -2.0 })
                .Line();
            Assert.That(line, Is.EqualTo("{\"event\":\"wave_end\",\"wave\":12,\"seconds\":41.235,\"ok\":true," +
                "\"damage\":{\"Crossbow\":1200,\"Morter\":800},\"towers\":[{\"type\":\"a\"},{\"type\":\"b\"}]," +
                "\"offered\":[\"card:Ricochet\",null],\"xz\":[1.5,-2]}"));
        }

        [Test]
        public void EscapesAndNonNumbers()
        {
            Assert.That(new Json().Str("s", "a \"q\" \\ \n\t\u0001").Line(), Is.EqualTo("{\"s\":\"a \\\"q\\\" \\\\ \\n\\t\\u0001\"}"));
            Assert.That(new Json().Num("x", double.NaN).Num("y", double.PositiveInfinity).Str("n", null).Line(), Is.EqualTo("{\"x\":null,\"y\":null,\"n\":null}"));
            Assert.That(new Json().Line(), Is.EqualTo("{}"));
            using (new CultureScope("de-DE")) Assert.That(new Json().Num("x", 0.5).Line(), Is.EqualTo("{\"x\":0.5}"), "invariant culture");
        }

        private sealed class CultureScope : System.IDisposable
        {
            private readonly System.Globalization.CultureInfo old = System.Threading.Thread.CurrentThread.CurrentCulture;
            public CultureScope(string name) => System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo(name);
            public void Dispose() => System.Threading.Thread.CurrentThread.CurrentCulture = old;
        }
    }
}
