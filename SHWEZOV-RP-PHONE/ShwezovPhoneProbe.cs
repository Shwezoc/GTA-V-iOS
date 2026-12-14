using System;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Native;
using iFruitJailbreak;

namespace SHWEZOV.RP.Phone
{
    // NE RP: first playable offline RP core for the GTA V iFruit phone.
    // Data is stored locally in scripts/NE-RP.ini and survives game restarts.
    public sealed class ShwezovPhoneProbe : Script
    {
        private enum Screen
        {
            Home,
            Character,
            Bank,
            Work,
            Services
        }

        private PhoneApp _app;
        private bool _initialized;
        private string _logPath;
        private string _dataPath;
        private Screen _screen = Screen.Home;

        private string _characterName = "Los Santos Citizen";
        private int _level = 1;
        private int _experience = 0;
        private int _bankBalance = 2500;
        private string _job = "Unemployed";
        private string _lastTransaction = "Account created";
        private bool _shiftActive;
        private int _shiftStartedAt;

        public ShwezovPhoneProbe()
        {
            _logPath = Path.Combine(BaseDirectory, "NE-RP.log");
            _dataPath = Path.Combine(BaseDirectory, "NE-RP.ini");
            LoadData();
            Tick += OnTick;
            Aborted += OnAborted;
            Log("BOOT: NE RP core loaded.");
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

            if (!_app.IsOpen)
                return;

            int selected;
            if (_app.Menu.JustSelected(out selected))
                HandleSelection(selected);

            if (_app.Menu.JustBackedOut())
                HandleBack();
        }

        private void InitializePhone()
        {
            try
            {
                if (!appHome.Supported)
                {
                    Log("UNSUPPORTED: iFruit app table is unavailable for this game build.");
                    GTA.UI.Screen.ShowSubtitle("NE RP: unsupported GTA build.");
                    return;
                }

                IntPtr globalPointer = GlobalVariable.Get(9509).MemoryAddress;
                if (globalPointer == IntPtr.Zero)
                {
                    Log("UNSUPPORTED: global memory API returned NULL; no phone globals were written.");
                    GTA.UI.Screen.ShowSubtitle("NE RP: phone API unavailable.");
                    return;
                }

                // Bawsaq is a native GTA phone icon; custom RP artwork is a separate texture task.
                _app = appHome.RegisterApp("NE RP", PhoneIcon.Bawsaq);
                if (_app == null)
                {
                    Log("FAILED: appHome.RegisterApp returned NULL.");
                    return;
                }

                _app.Menu.CloseOnBack = false;
                _app.Menu.SetSoftKey(3, SoftKey.Back);
                ShowHome();
                Log("REGISTERED: NE RP app registered.");
                GTA.UI.Screen.ShowSubtitle("NE RP loaded.");
            }
            catch (Exception ex)
            {
                Log("INIT-EXCEPTION: " + ex);
                GTA.UI.Screen.ShowSubtitle("NE RP: check NE-RP.log");
            }
        }

        private void HandleSelection(int index)
        {
            switch (_screen)
            {
                case Screen.Home:
                    switch (index)
                    {
                        case 0: ShowCharacter(); break;
                        case 1: ShowBank(); break;
                        case 2: ShowWork(); break;
                        case 3: ShowServices(); break;
                    }
                    break;
                case Screen.Character:
                    if (index == 0) Notify("Identity: " + _characterName);
                    else if (index == 1) Notify("Level " + _level + " | XP " + _experience);
                    else if (index == 2) Notify("Current job: " + _job);
                    break;
                case Screen.Bank:
                    HandleBank(index);
                    break;
                case Screen.Work:
                    HandleWork(index);
                    break;
                case Screen.Services:
                    HandleService(index);
                    break;
            }
        }

        private void HandleBack()
        {
            if (_screen == Screen.Home)
            {
                _app.RequestClose();
                return;
            }
            ShowHome();
        }

        private void ShowHome()
        {
            _screen = Screen.Home;
            _app.Menu.Clear();
            _app.Menu.Header = "NE RP";
            _app.Menu.AddItem("Character", PhoneIcon.Call);
            _app.Menu.AddItem("Bank", PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Work", PhoneIcon.Checklist);
            _app.Menu.AddItem("City services", PhoneIcon.Location);
            _app.Menu.SelectedIndex = 0;
            _app.Menu.Refresh();
        }

        private void ShowCharacter()
        {
            _screen = Screen.Character;
            _app.Menu.Clear();
            _app.Menu.Header = "CHARACTER";
            _app.Menu.AddItem("Name: " + _characterName, PhoneIcon.Call);
            _app.Menu.AddItem("Level " + _level + " | XP " + _experience, PhoneIcon.Checklist);
            _app.Menu.AddItem("Job: " + _job, PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Cash: $" + Game.Player.Money.ToString("N0", CultureInfo.InvariantCulture), PhoneIcon.Save);
            _app.Menu.AddItem("Bank: $" + _bankBalance.ToString("N0", CultureInfo.InvariantCulture), PhoneIcon.Bawsaq);
            _app.Menu.SetSoftKey(3, SoftKey.Back);
            _app.Menu.SelectedIndex = 0;
            _app.Menu.Refresh();
        }

        private void ShowBank()
        {
            _screen = Screen.Bank;
            _app.Menu.Clear();
            _app.Menu.Header = "NE BANK";
            _app.Menu.AddItem("Balance: $" + _bankBalance.ToString("N0", CultureInfo.InvariantCulture), PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Deposit $500", PhoneIcon.Save);
            _app.Menu.AddItem("Withdraw $500", PhoneIcon.Attachment);
            _app.Menu.AddItem("Deposit $5,000", PhoneIcon.Save);
            _app.Menu.AddItem("Withdraw $5,000", PhoneIcon.Attachment);
            _app.Menu.AddItem("Last: " + _lastTransaction, PhoneIcon.Checklist);
            _app.Menu.SetSoftKey(3, SoftKey.Back);
            _app.Menu.SelectedIndex = 0;
            _app.Menu.Refresh();
        }

        private void HandleBank(int index)
        {
            if (index == 0)
            {
                Notify("NE Bank balance: $" + _bankBalance.ToString("N0", CultureInfo.InvariantCulture));
                return;
            }
            if (index == 5)
            {
                Notify("Last transaction: " + _lastTransaction);
                return;
            }

            int amount = (index == 1 || index == 2) ? 500 : 5000;
            if (index == 1 || index == 3)
            {
                if (Game.Player.Money < amount)
                {
                    Notify("Not enough cash.");
                    return;
                }
                Game.Player.Money -= amount;
                _bankBalance += amount;
                _lastTransaction = "Deposit $" + amount;
            }
            else if (index == 2 || index == 4)
            {
                if (_bankBalance < amount)
                {
                    Notify("Insufficient bank funds.");
                    return;
                }
                _bankBalance -= amount;
                Game.Player.Money += amount;
                _lastTransaction = "Withdraw $" + amount;
            }
            SaveData();
            ShowBank();
            Notify(_lastTransaction + " completed.");
        }

        private void ShowWork()
        {
            _screen = Screen.Work;
            _app.Menu.Clear();
            _app.Menu.Header = "EMPLOYMENT";
            _app.Menu.AddItem("Job: " + _job, PhoneIcon.Checklist);
            _app.Menu.AddItem("Delivery driver", PhoneIcon.Location);
            _app.Menu.AddItem("Taxi driver", PhoneIcon.Call);
            _app.Menu.AddItem("Mechanic", PhoneIcon.Bennys);
            _app.Menu.AddItem(_shiftActive ? "Finish shift" : "Start shift", PhoneIcon.Save);
            _app.Menu.AddItem("Shift pay: $350 / 2 min", PhoneIcon.Bawsaq);
            _app.Menu.SetSoftKey(3, SoftKey.Back);
            _app.Menu.SelectedIndex = 0;
            _app.Menu.Refresh();
        }

        private void HandleWork(int index)
        {
            if (index == 1) _job = "Delivery driver";
            else if (index == 2) _job = "Taxi driver";
            else if (index == 3) _job = "Mechanic";
            else if (index == 4)
            {
                if (!_shiftActive)
                {
                    if (_job == "Unemployed")
                    {
                        Notify("Choose a job first.");
                        return;
                    }
                    _shiftActive = true;
                    _shiftStartedAt = Game.GameTime;
                    SaveData();
                    Notify("Shift started. Complete 2 minutes to get paid.");
                }
                else
                {
                    int elapsed = Game.GameTime - _shiftStartedAt;
                    if (elapsed < 120000)
                    {
                        Notify("Shift in progress. " + Math.Max(0, (120000 - elapsed) / 1000) + " sec remaining.");
                        return;
                    }
                    Game.Player.Money += 350;
                    _experience += 25;
                    if (_experience >= 100)
                    {
                        _experience -= 100;
                        _level++;
                    }
                    _shiftActive = false;
                    SaveData();
                    Notify("Shift complete: +$350, +25 XP.");
                }
            }
            else
            {
                Notify("Choose a job, then start a shift.");
                return;
            }

            SaveData();
            ShowWork();
        }

        private void ShowServices()
        {
            _screen = Screen.Services;
            _app.Menu.Clear();
            _app.Menu.Header = "CITY SERVICES";
            _app.Menu.AddItem("Request taxi", PhoneIcon.Call);
            _app.Menu.AddItem("Request mechanic", PhoneIcon.Bennys);
            _app.Menu.AddItem("Request medical aid", PhoneIcon.Location);
            _app.Menu.AddItem("Contact police", PhoneIcon.Sniper);
            _app.Menu.AddItem("City information", PhoneIcon.Checklist);
            _app.Menu.SetSoftKey(3, SoftKey.Back);
            _app.Menu.SelectedIndex = 0;
            _app.Menu.Refresh();
        }

        private void HandleService(int index)
        {
            string[] requests =
            {
                "Taxi request recorded.",
                "Mechanic request recorded.",
                "Medical assistance request recorded.",
                "Police contact request recorded.",
                "Los Santos city services directory."
            };
            if (index >= 0 && index < requests.Length)
                Notify(requests[index] + " Dispatch backend is not connected yet.");
        }

        private void Notify(string message)
        {
            GTA.UI.Screen.ShowSubtitle("~b~NE RP~s~: " + message);
            Log(message);
        }

        private void LoadData()
        {
            try
            {
                if (!File.Exists(_dataPath))
                    return;

                foreach (string line in File.ReadAllLines(_dataPath))
                {
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    string key = line.Substring(0, split);
                    string value = line.Substring(split + 1);
                    int number;
                    bool flag;
                    if (key == "Name") _characterName = value;
                    else if (key == "Level" && int.TryParse(value, out number)) _level = Math.Max(1, number);
                    else if (key == "XP" && int.TryParse(value, out number)) _experience = Math.Max(0, number);
                    else if (key == "Bank" && int.TryParse(value, out number)) _bankBalance = Math.Max(0, number);
                    else if (key == "Job") _job = value;
                    else if (key == "LastTransaction") _lastTransaction = value;
                    else if (key == "ShiftActive" && bool.TryParse(value, out flag)) _shiftActive = flag;
                }
                // A shift cannot safely survive a game restart because GameTime resets.
                _shiftActive = false;
            }
            catch (Exception ex)
            {
                Log("LOAD-ERROR: " + ex.Message);
            }
        }

        private void SaveData()
        {
            try
            {
                string[] lines =
                {
                    "Name=" + _characterName,
                    "Level=" + _level,
                    "XP=" + _experience,
                    "Bank=" + _bankBalance,
                    "Job=" + _job,
                    "LastTransaction=" + _lastTransaction,
                    "ShiftActive=False"
                };
                File.WriteAllLines(_dataPath, lines);
            }
            catch (Exception ex)
            {
                Log("SAVE-ERROR: " + ex.Message);
            }
        }

        private void OnAborted(object sender, EventArgs e)
        {
            try
            {
                SaveData();
                appHome.Shutdown();
                Log("SHUTDOWN: NE RP saved and phone app released.");
            }
            catch (Exception ex)
            {
                Log("SHUTDOWN-ERROR: " + ex);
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