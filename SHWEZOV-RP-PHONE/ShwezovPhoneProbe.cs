using System;
using System.IO;
using GTA;
using GTA.Native;
using iFruitJailbreak;

namespace SHWEZOV.RP.Phone
{
    public sealed class ShwezovPhoneProbe : Script
    {
        private PhoneApp _app;
        private bool _initialized;
        private string _logPath;

        public ShwezovPhoneProbe()
        {
            _logPath = Path.Combine(BaseDirectory, "SHWEZOV-RP-PHONE.log");
            Tick += OnTick;
            Aborted += OnAborted;
            Log("BOOT: SHWEZOV RP phone probe loaded.");
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!_initialized)
            {
                _initialized = true;
                InitializePhone();
            }

            if (_app == null)
                return;

            appHome.Update();

            int selected;
            if (_app.Menu.JustSelected(out selected))
            {
                string[] messages =
                {
                    "SHWEZOV: phone UI is responding.",
                    "RP module slot: contacts / calls.",
                    "RP module slot: bank / transactions.",
                    "RP module slot: police / dispatch."
                };

                if (selected >= 0 && selected < messages.Length)
                    GTA.UI.Screen.ShowSubtitle(messages[selected], 2500);
            }
        }

        private void InitializePhone()
        {
            try
            {
                if (!appHome.Supported)
                {
                    Log("UNSUPPORTED: appHome has no global-index mapping for this game version.");
                    GTA.UI.Screen.ShowSubtitle("SHWEZOV PHONE: this game build is not mapped.", 5000);
                    return;
                }

                IntPtr globalPointer = GlobalVariable.Get(9509).MemoryAddress;
                if (globalPointer == IntPtr.Zero)
                {
                    Log("UNSUPPORTED: ScriptHook global pointer 9509 returned NULL; refusing to write phone globals.");
                    GTA.UI.Screen.ShowSubtitle("SHWEZOV PHONE: global memory API unavailable.", 5000);
                    return;
                }

                Log("GLOBAL-API: GlobalVariable.Get(9509) returned a non-null address.");
                _app = appHome.RegisterApp("SHWEZOV RP", PhoneIcon.Save);
                if (_app == null)
                {
                    Log("FAILED: appHome.RegisterApp returned NULL (no free app row/cell or unsupported build).");
                    return;
                }

                _app.Menu.AddItem("Phone status", PhoneIcon.Bawsaq);
                _app.Menu.AddItem("Contacts / calls", PhoneIcon.Michael);
                _app.Menu.AddItem("Bank / transactions", PhoneIcon.Save);
                _app.Menu.AddItem("Police / dispatch", PhoneIcon.Sniper);
                _app.Menu.SetSoftKey(3, SoftKey.Back);

                Log("REGISTERED: SHWEZOV RP app registered with four menu rows.");
                GTA.UI.Screen.ShowSubtitle("SHWEZOV RP phone app registered.", 3500);
            }
            catch (Exception ex)
            {
                Log("EXCEPTION: " + ex);
                GTA.UI.Screen.ShowSubtitle("SHWEZOV PHONE: see SHWEZOV-RP-PHONE.log", 5000);
            }
        }

        private void OnAborted(object sender, EventArgs e)
        {
            try
            {
                appHome.Shutdown();
                Log("SHUTDOWN: app rows released.");
            }
            catch (Exception ex)
            {
                Log("SHUTDOWN-EXCEPTION: " + ex);
            }
        }

        private void Log(string message)
        {
            try
            {
                File.AppendAllText(_logPath, DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine);
            }
            catch
            {
            }
        }
    }
}