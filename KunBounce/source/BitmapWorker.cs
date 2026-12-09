using System;
using System.Drawing;
using System.Threading;

namespace KunBounce
{
    internal sealed class BitmapWorker : IDisposable
    {
        private readonly object sync = new object();
        private readonly AutoResetEvent changed = new AutoResetEvent(false);
        private readonly Thread worker;
        private Func<Bitmap> pending;
        private Bitmap completed;
        private int version;
        private bool disposed;
        internal BitmapWorker()
        {
            worker = new Thread(Run) { IsBackground = true, Name = "KunBounce captions" };
            worker.Start();
        }
        internal void Request(Func<Bitmap> draw)
        {
            lock (sync)
            {
                if (disposed) return;
                version++; pending = draw;
                if (completed != null) { completed.Dispose(); completed = null; }
                changed.Set();
            }
        }
        internal bool Take(out Bitmap bitmap)
        {
            lock (sync) { bitmap = completed; completed = null; return bitmap != null; }
        }
        internal void Cancel()
        {
            lock (sync)
            {
                if (disposed) return;
                version++; pending = null;
                if (completed != null) { completed.Dispose(); completed = null; }
            }
        }
        private void Run()
        {
            try
            {
                while (true)
                {
                    changed.WaitOne();
                    Func<Bitmap> draw; int stamp;
                    lock (sync)
                    {
                        if (disposed) return;
                        draw = pending; pending = null; stamp = version;
                        changed.Reset();
                    }
                    if (draw == null) continue;
                    Bitmap image;
                    try { image = draw(); }
                    catch (ArgumentException) { continue; }
                    catch (System.Runtime.InteropServices.ExternalException) { continue; }
                    lock (sync)
                    {
                        if (disposed || stamp != version) { if (image != null) image.Dispose(); }
                        else { if (completed != null) completed.Dispose(); completed = image; }
                        if (disposed) return;
                    }
                }
            }
            finally { changed.Dispose(); }
        }
        internal bool WaitForExit(int milliseconds) { return worker.Join(milliseconds); }
        public void Dispose()
        {
            lock (sync)
            {
                if (disposed) return;
                disposed = true; pending = null; version++;
                if (completed != null) { completed.Dispose(); completed = null; }
                changed.Set();
            }
        }
    }
}
