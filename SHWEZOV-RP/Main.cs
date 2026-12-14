using System;
using System.Diagnostics;
using GTA;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP;

public sealed class Main : Script
{
    private readonly Runtime _runtime;
    private bool _tickFaultLogged;
    private long _tickCount;

    public Main()
    {
        FileLogger.Initialize(BaseDirectory);
        FileLogger.Info("BOOT", "Main script constructor entered");
        try
        {
            _runtime = new Runtime();
            Tick += OnTick;
            Aborted += OnAborted;
            FileLogger.Info("BOOT", "Main script initialized; Tick and Aborted handlers attached");
        }
        catch (Exception ex)
        {
            FileLogger.Error("FATAL", "Main script initialization failed", ex);
            throw;
        }
    }

    private void OnAborted(object? sender, EventArgs e)
    {
        try { _runtime.Shutdown(); }
        catch (Exception ex) { FileLogger.Error("SHUTDOWN", "Runtime shutdown failed", ex); }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_tickFaultLogged) return;

        long tick = ++_tickCount;
        bool diagnosticSample = tick == 1 || tick % 120 == 0;
        var timer = Stopwatch.StartNew();
        if (diagnosticSample)
            FileLogger.Info("TICK", "ENTER #" + tick);

        try
        {
            _runtime.Tick(diagnosticSample);
            timer.Stop();
            if (diagnosticSample)
                FileLogger.Info("TICK", "EXIT #" + tick + " elapsedMs=" + timer.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            timer.Stop();
            _tickFaultLogged = true;
            FileLogger.Error("FATAL", "Runtime.Tick failed at tick #" + tick +
                " after " + timer.ElapsedMilliseconds + "ms; further ticks are paused", ex);
        }
    }
}
