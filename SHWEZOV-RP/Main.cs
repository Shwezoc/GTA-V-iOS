using System;
using GTA;
using SHWEZOV.RP.Core;

namespace SHWEZOV.RP;

public sealed class Main : Script
{
    private readonly Runtime _runtime;
    private bool _tickFaultLogged;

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
        try
        {
            _runtime.Tick();
        }
        catch (Exception ex)
        {
            _tickFaultLogged = true;
            FileLogger.Error("FATAL", "Runtime.Tick failed; further ticks are paused to prevent log flooding", ex);
        }
    }
}