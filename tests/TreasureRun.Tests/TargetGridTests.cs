using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TreasureRun.Targeting;
using UnityEngine;

namespace TreasureRun.Tests
{
    /// <summary>The targeting grid (Targeting/TargetGridLogic) against a brute-force sphere/box test.</summary>
    public class TargetGridTests
    {
        private static bool Touches(Vector3 mn, Vector3 mx, Vector3 c, float r)
        {
            float dx = Math.Max(0f, Math.Max(mn.x - c.x, c.x - mx.x));
            float dy = Math.Max(0f, Math.Max(mn.y - c.y, c.y - mx.y));
            float dz = Math.Max(0f, Math.Max(mn.z - c.z, c.z - mx.z));
            return dx * dx + dy * dy + dz * dz <= r * r;
        }

        [Test]
        public void QueriesMatchBruteForce()
        {
            var rng = new System.Random(7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var grid = new TargetGrid();
            var results = new List<int>();
            for (int step = 0; step < 40; step++)
            {
                int n = rng.Next(0, 400);
                var boxes = new List<(Vector3 mn, Vector3 mx, int layer)>();
                grid.Begin(n);
                for (int i = 0; i < n; i++)
                {
                    var c = new Vector3(R(-60f, 60f), R(0f, 1.5f), R(-60f, 60f));
                    var h = new Vector3(R(0.1f, 0.7f), R(0.1f, 0.6f), R(0.1f, 0.7f));
                    int layer = rng.Next(0, 3) == 0 ? 11 : 10;
                    boxes.Add((c - h, c + h, layer));
                    Assert.That(grid.Add(c - h, c + h, layer), Is.EqualTo(i));
                }
                grid.Build();
                for (int q = 0; q < 60; q++)
                {
                    var centre = new Vector3(R(-70f, 70f), R(0f, 1.6f), R(-70f, 70f));
                    float radius = q == 0 ? 500f : R(0f, 12f);
                    int mask = q % 3 == 0 ? (1 << 10) : (1 << 10) | (1 << 11);
                    var expected = Enumerable.Range(0, n).Where(i => (mask & (1 << boxes[i].layer)) != 0 && Touches(boxes[i].mn, boxes[i].mx, centre, radius)).ToList();
                    grid.Query(centre, radius, mask, results);
                    Assert.That(results.OrderBy(i => i), Is.EqualTo(expected), $"step {step}, query {q}");
                    Assert.That(results.Distinct().Count(), Is.EqualTo(results.Count), "no monster twice");
                    foreach (int i in expected) Assert.That(grid.Touches(i, centre, radius, mask));
                }
            }
        }

        [Test]
        public void ABoxReachingIntoRangeCounts()
        {
            // Like OverlapSphere: the collider's edge counts, not its centre. A wide box centred 5.4 away touches range 5.
            var grid = new TargetGrid();
            grid.Begin(1);
            grid.Add(new Vector3(4.9f, 0f, -0.5f), new Vector3(5.9f, 1f, 0.5f), 10);
            grid.Build();
            var r = new List<int>();
            Assert.That(grid.Query(Vector3.zero, 5f, 1 << 10, r), Is.EqualTo(1));
            Assert.That(grid.Query(Vector3.zero, 4.8f, 1 << 10, r), Is.EqualTo(0));
            Assert.That(grid.Query(Vector3.zero, 5f, 1 << 9, r), Is.EqualTo(0), "other layer");
        }

        [Test]
        public void TowersSearchAtOnceWithoutATargetAndStartWavesReady()
        {
            Assert.That(TargetingRules.Search(false, 1f, 99f), "no target: every step");
            Assert.That(TargetingRules.Search(true, 1f, 1.1f), Is.False, "a target: until the next ranking");
            Assert.That(TargetingRules.Search(true, 1.2f, 1.1f));
            Assert.That(TargetingRules.Stagger(12345), Is.InRange(0f, TargetingRules.Reselect));
            Assert.That(TargetingRules.Ready(1.5f, 0.2f), Is.GreaterThan(1.5f));
            Assert.That(TargetingRules.Ready(1.5f, 9f), Is.EqualTo(9f));
        }
    }
}
