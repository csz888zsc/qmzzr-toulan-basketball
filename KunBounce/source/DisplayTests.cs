using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace KunBounce
{
    internal static class DisplayTests
    {
        internal static void Run(Action<string, Action> check)
        {
            check("Slow caption drawing does not block request, poll or cancellation", delegate
            {
                BitmapWorker painter = new BitmapWorker();
                using (ManualResetEvent entered = new ManualResetEvent(false))
                using (ManualResetEvent release = new ManualResetEvent(false))
                {
                    try
                    {
                        Stopwatch clock = Stopwatch.StartNew();
                        painter.Request(delegate { entered.Set(); release.WaitOne(3000); return new Bitmap(4, 4); });
                        Tests.Assert(clock.ElapsedMilliseconds < 100 && entered.WaitOne(1000), "Request waited for text layout");
                        clock.Restart(); Bitmap ready;
                        Tests.Assert(!painter.Take(out ready), "Unfinished image exposed");
                        painter.Cancel(); painter.Dispose();
                        Tests.Assert(clock.ElapsedMilliseconds < 100, "UI cancellation waited for text layout");
                        release.Set();
                        Tests.Assert(painter.WaitForExit(1000) && !painter.Take(out ready), "Canceled caption returned after exit");
                    }
                    finally { painter.Dispose(); release.Set(); painter.WaitForExit(2000); }
                }
            });
            check("Caption renderer discards old work and publishes only newest image", delegate
            {
                BitmapWorker painter = new BitmapWorker();
                using (ManualResetEvent entered = new ManualResetEvent(false))
                using (ManualResetEvent release = new ManualResetEvent(false))
                {
                    try
                    {
                        painter.Request(delegate { entered.Set(); release.WaitOne(3000); return new Bitmap(2, 2); });
                        Tests.Assert(entered.WaitOne(1000), "Old draw did not begin");
                        for (int index = 3; index <= 50; index++)
                        {
                            int width = index;
                            painter.Request(delegate { return new Bitmap(width, 2); });
                        }
                        release.Set();
                        Bitmap ready = null; Stopwatch clock = Stopwatch.StartNew();
                        while (!painter.Take(out ready) && clock.ElapsedMilliseconds < 1000) Thread.Sleep(5);
                        using (ready) Tests.Assert(ready != null && ready.Width == 50, "Stale caption or unbounded queue");
                    }
                    finally { painter.Dispose(); release.Set(); painter.WaitForExit(2000); }
                }
            });
            check("Drawing failure does not stop subsequent caption updates", delegate
            {
                using (BitmapWorker painter = new BitmapWorker())
                using (ManualResetEvent failed = new ManualResetEvent(false))
                {
                    painter.Request(delegate { failed.Set(); throw new ArgumentException("Invalid caption"); });
                    Tests.Assert(failed.WaitOne(1000), "Failure was not exercised");
                    painter.Request(delegate { return new Bitmap(8, 8); });
                    Bitmap ready = null; Stopwatch clock = Stopwatch.StartNew();
                    while (!painter.Take(out ready) && clock.ElapsedMilliseconds < 1000) Thread.Sleep(5);
                    using (ready) Tests.Assert(ready != null && ready.Width == 8, "Renderer failed to recover");
                    painter.Dispose(); Tests.Assert(painter.WaitForExit(1000), "Renderer did not exit");
                }
            });
        }
    }
}
