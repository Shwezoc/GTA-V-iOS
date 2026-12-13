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
            FileLogger.Info("BOOT", "Main script initialized; Tick handler attached");
        }
        catch (Exception ex)
        {
            FileLogger.Error("FATAL", "Main script initialization failed", ex);
            throw;
        }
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