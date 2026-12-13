using System;
using GTA;

namespace SHWEZOV.RP;

public sealed class Main : Script
{
    private readonly Runtime _runtime;
    public Main() { _runtime = new Runtime(); Tick += OnTick; }
    private void OnTick(object? sender, EventArgs e) { _runtime.Tick(); }
}