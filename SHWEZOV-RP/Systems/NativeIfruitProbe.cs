using System;
using System.Text;
using SHWEZOV.RP.Core;
using GTA.Native;

namespace SHWEZOV.RP.Systems;

/// <summary>
/// Read-only VPORT diagnostics. The diagnostic build intentionally disables
/// the suspect native render-ID call and bulk global scans to isolate stalls.
/// </summary>
public sealed class NativeIfruitProbe
{
    private const int PhoneOwnerIndex = 21649;
    private const int PhoneStateGlobal = 21611;
    private const int SelectedAppGlobal = PhoneOwnerIndex + 3;
    private const int PhoneScaleformHandleGlobal = 21630;
    private const int CellphoneFlagsGlobal = 9502;
    private const int GridMapBase = 10050;
    private const int GridUsedBase = 10087;
    private const int GridPageGlobal = 10124;
    private const int GridSelectionGlobal = PhoneOwnerIndex - 20;
    private const int PhoneControl = 27;
    private const bool EnableNativeRenderIdProbe = false;
    private const bool EnableBulkGlobalScan = false;

    private int _lastState = int.MinValue;
    private int _lastSelected = int.MinValue;
    private int _lastScaleform = int.MinValue;
    private DateTime _lastReport = DateTime.MinValue;
    private bool _configurationLogged;

    public string? Poll()
    {
        try
        {
            if (!_configurationLogged)
            {
                _configurationLogged = true;
                FileLogger.Info("IFRUIT-PROBE", "Diagnostic safeguards: nativeRenderId=" +
                    EnableNativeRenderIdProbe + "; bulkGlobalScan=" + EnableBulkGlobalScan);
            }

            int owner = Read(PhoneOwnerIndex);
            int state = Read(PhoneStateGlobal);
            int selected = Read(SelectedAppGlobal);
            int scaleform = Read(PhoneScaleformHandleGlobal);
            int nativeRenderId = EnableNativeRenderIdProbe
                ? Function.Call<int>((Hash)0xB4A53E05F68B6FA1)
                : -1;

            bool phonePressed =
                Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, PhoneControl) ||
                Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, PhoneControl);

            bool changed = state != _lastState ||
                           selected != _lastSelected ||
                           scaleform != _lastScaleform;
            DateTime now = DateTime.UtcNow;
            bool refresh = now >= _lastReport.AddSeconds(2);
            _lastState = state;
            _lastSelected = selected;
            _lastScaleform = scaleform;

            if (!changed && !refresh && !phonePressed)
                return null;

            _lastReport = now;
            var report = new StringBuilder(800);
            report.Append("owner=").Append(owner)
                  .Append(" state=").Append(state)
                  .Append(" selected=").Append(selected)
                  .Append(" scaleformGlobal=").Append(scaleform)
                  .Append(" nativeRenderId=").Append(nativeRenderId)
                  .Append(" flags=").Append(Read(CellphoneFlagsGlobal))
                  .Append(" page=").Append(Read(GridPageGlobal))
                  .Append(" highlight=").Append(Read(GridSelectionGlobal))
                  .Append(" | PHONE_WINDOW");
            for (int index = 21600; index <= 21635; index++)
                report.Append(' ').Append(index).Append('=').Append(Read(index));

            report.Append(" | GRID");
            for (int cell = 0; cell < 9; cell++)
                report.Append(" c").Append(cell).Append('=')
                      .Append(Read(GridMapBase + 1 + cell)).Append('/')
                      .Append(Read(GridUsedBase + 1 + cell));

            FileLogger.Info("IFRUIT-SNAPSHOT", report.ToString());
            if (EnableBulkGlobalScan)
                FileLogger.Info("IFRUIT-PROBE", "Bulk global scan is enabled.");
            return null;
        }
        catch (Exception ex)
        {
            return "READ-ERROR " + ex.GetType().FullName + ": " + ex.Message;
        }
    }

    private static int Read(int index) => GlobalVariable.Get(index).Read<int>();
}
