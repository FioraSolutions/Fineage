using System;
using System.IO;
using NUnit.Framework;

public sealed class ClientPerfMetricsEditModeTests
{
    [Test]
    public void Ring_buffer_orders_oldest_to_newest_after_wrap()
    {
        var ring = new FineageMetricsRingBuffer(4);
        ring.Push(1);
        ring.Push(2);
        ring.Push(3);
        ring.Push(4);
        ring.Push(5);

        var scratch = new double[8];
        int n = ring.CopyOrdered(scratch);
        Assert.AreEqual(4, n);
        CollectionAssert.AreEqual(new[] { 2d, 3d, 4d, 5d }, new[] { scratch[0], scratch[1], scratch[2], scratch[3] });
    }

    [Test]
    public void Sliding_stats_avg_p99_and_max()
    {
        double[] scratch = { 10, 20, 30, 40, 100 };
        FineageSlidingFrameStats.Summary s = FineageSlidingFrameStats.Compute(scratch, scratch.Length);
        Assert.AreEqual(40d, s.AverageMs, 0.001d);
        Assert.AreEqual(100d, s.MaxMs, 0.001d);
        Assert.AreEqual(97.6d, s.P99Ms, 0.001d);
    }

    [Test]
    public void Hitch_detector_uses_threshold()
    {
        var detector = new FineageHitchDetector(50d);
        Assert.IsFalse(detector.IsHitch(50d));
        Assert.IsTrue(detector.IsHitch(50.01d));
    }

    [Test]
    public void Rotating_log_moves_file_when_over_limit()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fineage-perf-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "perf.txt");

        try
        {
            var log = new FineageRotatingTextLog(path, 32, 2);
            log.AppendLine(new string('x', 40));
            log.AppendLine("rotate");
            Assert.IsTrue(File.Exists(path + ".1"));
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                /* temp cleanup best-effort */
            }
        }
    }

    [Test]
    public void Overlay_toggle_flips_visible_flag()
    {
        var toggle = new FineagePerfOverlayToggle();
        Assert.IsFalse(toggle.Visible);
        toggle.Toggle();
        Assert.IsTrue(toggle.Visible);
        toggle.Toggle();
        Assert.IsFalse(toggle.Visible);
    }

    [Test]
    public void Hitch_logger_writes_summary_and_hitch_lines()
    {
        string dir = Path.Combine(Path.GetTempPath(), "fineage-perf-log-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "client-perf.txt");

        try
        {
            var log = new FineageRotatingTextLog(path, 1024 * 1024, 2);
            var hitch = new FineageHitchDetector(50d);
            var logger = new FineagePerfHitchLogger(hitch, log, summaryIntervalSeconds: 1d);

            var snapshot = new FineageClientPerfSnapshot(
                60,
                60,
                new FineageSlidingFrameStats.Summary(16, 20, 18, 10),
                FineageOptionalMetric.From(10),
                FineageOptionalMetric.Unavailable,
                FineageOptionalMetric.Unavailable,
                FineageOptionalMetric.From(100),
                FineageOptionalMetric.From(80),
                FineageOptionalMetric.From(40),
                FineageOptionalMetric.From(5000),
                FineageOptionalMetric.From(100),
                FineageOptionalMetric.From(120),
                FineageOptionalMetric.From(4),
                FineageOptionalMetric.From(256),
                FineageOptionalMetric.From(512),
                new FineagePerfWorldContext(true, 1, 2, 3, "Game", "16_10", 5, 4, FineageOptionalMetric.Unavailable));

            logger.Tick(1.1d, snapshot, 16d);
            logger.Tick(0.1d, snapshot, 75d);

            string text = File.ReadAllText(path);
            StringAssert.Contains("[PerfSummary]", text);
            StringAssert.Contains("[PerfHitch]", text);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                /* temp cleanup best-effort */
            }
        }
    }

    [Test]
    public void Zone_rtt_registry_reports_unavailable_until_publish()
    {
        FineageZoneRttRegistry.Clear();
        Assert.IsFalse(FineageZoneRttRegistry.Read().HasValue);
        FineageZoneRttRegistry.Publish(42d);
        Assert.IsTrue(FineageZoneRttRegistry.Read().HasValue);
        Assert.AreEqual(42d, FineageZoneRttRegistry.Read().Value, 0.001d);
        FineageZoneRttRegistry.Clear();
        Assert.IsFalse(FineageZoneRttRegistry.Read().HasValue);
    }
}