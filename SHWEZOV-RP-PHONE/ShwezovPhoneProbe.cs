using System;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Native;
using iFruitJailbreak;

namespace SHWEZOV.RP.Phone
{
    public sealed class ShwezovPhoneProbe : Script
    {
        private enum Screen
        {
            Welcome, Creator, Passport, Home, Character, Wallet, Documents, Work, Housing,
            Garage, Inventory, Stores, Shop, Contacts, Services, Settings, Crime, Relationships, RelationshipDetail
        }

        private PhoneApp _app;
        private bool _initialized;
        private string _logPath;
        private string _dataPath;
        private Screen _screen = Screen.Home;

        private string _characterName = "Los Santos Citizen";
        private string _firstName = "New", _lastName = "Citizen";
        private int _age = 21, _citizenId, _cashBalance = 1000, _appearancePreset, _hairStyle, _hairColor, _eyeColor, _outfitPreset;
        private bool _appearanceApplied;
        private string _gender = "Male", _nationality = "American";
        private bool _characterCreated, _keyboardPending, _modelRequested, _modelApplied, _spawnPending, _cashRestorePending;
        private int _keyboardField, _lastStorySweep, _selectedRelationship = -1, _relationshipCount, _lastModelAttempt, _savedHealth = 200, _savedArmor, _savedWanted;
        private readonly string[] _relationshipNames = new string[5];
        private readonly int[] _relationshipScores = new int[5];
        private float _savedX = 1854f, _savedY = 3686f, _savedZ = 34f;
        private int _level = 1, _experience, _bankBalance = 500, _dirtyMoney;
        private string _job = "Безработный", _lastTransaction = "Счёт открыт";
        private int _hunger = 100, _thirst = 100, _energy = 100, _stress = 0;
        private int _lastNeedsTick, _lastSaveTick;
        private bool _shiftActive, _hasHome, _hasRoom, _hasVehicle, _driversLicense;
        private int _shiftStartedAt, _shiftX, _shiftY, _shiftZ, _shiftPayout = 350;
        private int _rentPaidDay = -1;
        private bool _insideHome, _homeIplRequested, _homeVehicleStored, _homeVehicleSpawnPending, _modelFallback;
        private int _lastHomePromptAt, _homeVehicleModel, _homeVehicleHealth = 1000, _homeVehicleRequestedAt;
        private float _homeVehicleHeading;
        private string _vehicleName = "Нет";
        private string _gang = "Без банды";
        private int _gangReputation;
        private bool _crimeRunActive;
        private int _crimeX, _crimeY, _crimeZ;
        private string _lastService = "Обращений нет";
        private int _dispatchRequestCount;
        private bool _jobBlipsCreated, _storeBlipsCreated;
        private readonly int[] _jobBlips = new int[7];
        private readonly int[] _storeBlips = new int[24];
        private int _selectedStore = -1;
        private int _soda, _chips, _sandwich, _coffee;
        private bool _recoveryActive, _recoveryPreparing;
        private int _recoveryVehicle, _recoveryModel, _recoverySearchBlip, _recoveryPrepareStarted;
        private int _recoveryPhase, _recoveryPayout;
        private string _recoveryModelName = "", _recoveryDisplayName = "";
        private float _recoverySearchX, _recoverySearchY, _recoverySearchZ, _recoveryHeading;
        private float _recoveryDropX, _recoveryDropY, _recoveryDropZ;
        private readonly float[] _faceFeatures = new float[20];
        private static readonly string[] FaceFeatureNames = { "Ширина носа", "Высота переносицы", "Длина носа", "Высота кончика носа", "Длина кончика носа", "Поворот носа", "Высота бровей", "Глубина бровей", "Высота скул", "Ширина скул", "Ширина щёк", "Разрез глаз", "Объём губ", "Ширина челюсти", "Высота челюсти", "Длина подбородка", "Положение подбородка", "Ширина подбородка", "Форма подбородка", "Ширина шеи" };

        private static readonly int[,] Destinations = new int[,]
        {
            { -1204, -1565, 4 }, { 425, -979, 30 }, { 116, -1305, 29 },
            { -546, -204, 38 }, { 824, -1028, 26 }, { -314, -1355, 31 },
            { 1692, 3757, 34 }, { -102, 6345, 31 }, { 1854, 3686, 34 }
        };

        public ShwezovPhoneProbe()
        {
            _logPath = Path.Combine(BaseDirectory, "NE-RP.log");
            _dataPath = Path.Combine(BaseDirectory, "NE-RP.ini");
            LoadData();
            _lastNeedsTick = Game.GameTime;
            Tick += OnTick;
            Aborted += OnAborted;
            Log("BOOT: NE RP systems initialized.");
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!_initialized)
            {
                _initialized = true;
                InitializePhone();
            }

            UpdateKeyboard();
            UpdateCharacterModel();
            RestoreCharacterSpawn();
            UpdateHousingInteraction();
            UpdateHomeVehicleSpawn();
            UpdateStoryMarkers();
            if (_characterCreated && !_jobBlipsCreated) CreateJobBlips();
            if (_characterCreated && !_storeBlipsCreated) CreateStoreBlips();
            UpdateNeeds();
            UpdateShift();
            UpdateVehicleRecovery();
            UpdateCrime();
            UpdateHud();

            if (_app != null)
            {
                // Capture the phone's Back control before the native phone controller
                // handles it. PhoneMenu still reads the disabled press and routes it
                // through HandleBack(), keeping navigation inside NE RP.
                if (_app.IsOpen)
                    Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)Control.PhoneCancel, true);

                appHome.Update();
                appContacts.Update();
                if (_app.IsOpen && !_keyboardPending)
                {
                    int selected;
                    if (_app.Menu.JustSelected(out selected))
                        HandleSelection(selected);
                    if (_app.Menu.JustBackedOut())
                        HandleBack();
                }
            }

            if (Game.GameTime - _lastSaveTick > 60000)
            {
                SaveData();
                _lastSaveTick = Game.GameTime;
            }
        }

        private void InitializePhone()
        {
            try
            {
                if (!appHome.Supported)
                {
                    Log("UNSUPPORTED: iFruit app table unavailable.");
                    GTA.UI.Screen.ShowSubtitle("NE RP: unsupported phone build.");
                    return;
                }

                IntPtr globalPointer = GlobalVariable.Get(9509).MemoryAddress;
                if (globalPointer == IntPtr.Zero)
                {
                    Log("UNSUPPORTED: phone global pointer is NULL.");
                    GTA.UI.Screen.ShowSubtitle("NE RP: phone API unavailable.");
                    return;
                }

                // Multiplayer is a supported native home-screen tile and replaces the old Save tile.
                _app = appHome.RegisterApp("ШВЕЦОВ RP", PhoneIcon.Multiplayer);
                if (_app == null)
                {
                    Log("FAILED: RegisterApp returned NULL.");
                    return;
                }

                _app.Menu.CloseOnBack = false;
                _app.Menu.SetSoftKey(3, SoftKey.Back);
                RemoveLegacyRpContacts();
                ShowHome();
                Log("REGISTERED: SHWEZOV RP app. No native contacts, SMS or calls are injected.");
                GTA.UI.Screen.ShowSubtitle("Швецов RP загружен.");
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
                        case 1: ShowWallet(); break;
                        case 2: ShowDocuments(); break;
                        case 3: ShowWork(); break;
                        case 4: ShowHousing(); break;
                        case 5: ShowGarage(); break;
                        case 6: ShowInventory(); break;
                        case 7: ShowContacts(); break;
                        case 8: ShowServices(); break;
                        case 9: ShowSettings(); break;
                        case 10: ShowCrime(); break;
                        case 11: ShowRelationships(); break;
                        case 12: ShowStores(); break;
                    }
                    break;
                case Screen.Welcome: HandleWelcome(index); break;
                case Screen.Creator: HandleCreator(index); break;
                case Screen.Passport: HandlePassport(index); break;
                case Screen.Character: HandleCharacter(index); break;
                case Screen.Wallet: HandleWallet(index); break;
                case Screen.Documents: HandleDocuments(index); break;
                case Screen.Work: HandleWork(index); break;
                case Screen.Housing: HandleHousing(index); break;
                case Screen.Garage: HandleGarage(index); break;
                case Screen.Inventory: HandleInventory(index); break;
                case Screen.Stores: HandleStores(index); break;
                case Screen.Shop: HandleShop(index); break;
                case Screen.Contacts: HandleContacts(index); break;
                case Screen.Services: HandleServices(index); break;
                case Screen.Settings: HandleSettings(index); break;
                case Screen.Crime: HandleCrime(index); break;
                case Screen.Relationships: HandleRelationships(index); break;
                case Screen.RelationshipDetail: HandleRelationshipDetail(index); break;
            }
        }

        private void HandleBack()
        {
            // Back is navigation inside NE RP, never an implicit exit to iFruit.
            // Exiting the app is an explicit action in Settings.
            if (_screen == Screen.Home) { ShowHome(); return; }
            if (_screen == Screen.Welcome) { ShowWelcome(); return; }
            if (_screen == Screen.Creator) { ShowWelcome(); return; }
            if (_screen == Screen.Passport) { ShowHome(); return; }
            if (_screen == Screen.RelationshipDetail) { ShowRelationships(); return; }
            if (_screen == Screen.Shop) { ShowStores(); return; }
            ShowHome();
        }

        private void ResetMenu(Screen screen, string title)
        {
            _screen = screen;
            _app.Menu.Clear();
            _app.Menu.Header = title;
            _app.Menu.SetSoftKey(1, SoftKey.Select);
            _app.Menu.SetSoftKey(3, SoftKey.Back);
        }

        private void FinishMenu()
        {
            _app.Menu.SelectedIndex = 0;
            _app.Menu.Refresh();
        }

        private void RemoveLegacyRpContacts()
        {
            try
            {
                for (int slot = 162; slot <= 220; slot++)
                {
                    string name = appContacts.GetContactName(slot);
                    if (name == "NE RP Dispatch" || name == "NE RP Bank" ||
                        name == "NE RP Medical" || name == "NE RP Mechanic")
                        appContacts.RemoveContact(slot);
                }
                Log("PHONE: removed legacy NE RP phonebook entries; no new native contacts are added.");
            }
            catch (Exception ex) { Log("PHONE-CLEANUP: " + ex.Message); }
        }

        private void ShowHome()
        {
            if (!_characterCreated) { ShowWelcome(); return; }
            ResetMenu(Screen.Home, "ШВЕЦОВ RP");
            _app.Menu.AddItem("Профиль персонажа", PhoneIcon.Profile);
            _app.Menu.AddItem("Кошелёк и банк", PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Документы", PhoneIcon.Checklist);
            _app.Menu.AddItem("Работа", PhoneIcon.SideTasks);
            _app.Menu.AddItem("Жильё", PhoneIcon.Location);
            _app.Menu.AddItem("Гараж и транспорт", PhoneIcon.Gang);
            _app.Menu.AddItem("Инвентарь и потребности", PhoneIcon.Attachment);
            _app.Menu.AddItem("Связь и контакты", PhoneIcon.TextMessage);
            _app.Menu.AddItem("Городские службы", PhoneIcon.Call);
            _app.Menu.AddItem("Настройки", PhoneIcon.Settings2);
            _app.Menu.AddItem("Преступность и банды", PhoneIcon.Gang);
            _app.Menu.AddItem("Отношения", PhoneIcon.Profile);
            _app.Menu.AddItem("Магазины 24/7", PhoneIcon.Bawsaq);
            FinishMenu();
        }

        private void ShowWelcome()
        {
            ResetMenu(Screen.Welcome, "ШВЕЦОВ RP");
            _app.Menu.AddItem("Создать персонажа", PhoneIcon.Profile);
            _app.Menu.AddItem("Ролевой мир / офлайн", PhoneIcon.Multiplayer);
            _app.Menu.AddItem("Персонаж сохраняется на устройстве", PhoneIcon.Save);
            FinishMenu();
        }

        private void HandleWelcome(int index)
        {
            if (index == 0) ShowCreator();
            else Notify("Сначала создай персонажа. Прогресс будет храниться на этом устройстве.");
        }

        private void ShowCreator()
        {
            ResetMenu(Screen.Creator, "СОЗДАНИЕ ПЕРСОНАЖА");
            _app.Menu.AddItem("Имя: " + _firstName, PhoneIcon.Profile);
            _app.Menu.AddItem("Фамилия: " + _lastName, PhoneIcon.Profile);
            _app.Menu.AddItem("Возраст: " + _age, PhoneIcon.Calendar);
            _app.Menu.AddItem("Пол: " + (_gender == "Male" ? "Мужчина" : "Женщина"), PhoneIcon.Profile);
            _app.Menu.AddItem("Гражданство: " + (_nationality == "American" ? "США" : (_nationality == "Canadian" ? "Канада" : (_nationality == "Mexican" ? "Мексика" : "Великобритания"))), PhoneIcon.Checklist);
            _app.Menu.AddItem("Стиль одежды: " + (_appearancePreset + 1) + " / 5", PhoneIcon.Attachment);
            _app.Menu.AddItem("Причёска: " + (_hairStyle + 1), PhoneIcon.Profile);
            _app.Menu.AddItem("Цвет волос: " + (_hairColor + 1), PhoneIcon.Profile);
            _app.Menu.AddItem("Цвет глаз: " + (_eyeColor + 1), PhoneIcon.Profile);
            _app.Menu.AddItem("Комплект одежды: " + (_outfitPreset + 1), PhoneIcon.Attachment);
            for (int i = 0; i < _faceFeatures.Length; i++)
                _app.Menu.AddItem(FaceFeatureNames[i] + ": " + _faceFeatures[i].ToString("0.0", CultureInfo.InvariantCulture), PhoneIcon.Profile);
            _app.Menu.AddItem("СОЗДАТЬ ПЕРСОНАЖА И ВЫДАТЬ ДОКУМЕНТЫ", PhoneIcon.Ticked);
            FinishMenu();
        }

        private void HandleCreator(int index)
        {
            if (index == 0) { BeginKeyboard(1); return; }
            if (index == 1) { BeginKeyboard(2); return; }
            if (index == 2) { _age++; if (_age > 65) _age = 18; ShowCreator(); return; }
            if (index == 3) { _gender = _gender == "Male" ? "Female" : "Male"; ShowCreator(); return; }
            if (index == 4)
            {
                string[] nationalities = { "American", "Canadian", "Mexican", "British" };
                int current = Array.IndexOf(nationalities, _nationality);
                _nationality = nationalities[(current + 1 + nationalities.Length) % nationalities.Length];
                ShowCreator();
                return;
            }
            if (index == 5) { _appearancePreset = (_appearancePreset + 1) % 5; ShowCreator(); return; }
            if (index == 6) { _hairStyle++; if (_hairStyle > 35) _hairStyle = 0; ShowCreator(); return; }
            if (index == 7) { _hairColor = (_hairColor + 1) % 64; ShowCreator(); return; }
            if (index == 8) { _eyeColor = (_eyeColor + 1) % 32; ShowCreator(); return; }
            if (index == 9) { _outfitPreset = (_outfitPreset + 1) % 12; ShowCreator(); return; }
            if (index >= 10 && index < 30)
            {
                int feature = index - 10;
                _faceFeatures[feature] += 0.1f;
                if (_faceFeatures[feature] > 1.0f) _faceFeatures[feature] = -1.0f;
                if (_modelApplied) { _appearanceApplied = false; ApplyCharacterAppearance(); }
                ShowCreator();
                return;
            }
            if (index == 30) CreateCharacter();
        }

        private void BeginKeyboard(int field)
        {
            _keyboardField = field;
            Function.Call((Hash)0x00DC833F2568DBF6, 1, "FMMC_KEY_TIP8", "", "", "", "", "", 24);
            _keyboardPending = true;
        }

        private void UpdateKeyboard()
        {
            if (!_keyboardPending) return;
            int state = Function.Call<int>((Hash)0x0CF2B696BBF945AE);
            if (state == 0) return;
            _keyboardPending = false;
            if (state != 1) { ShowCreator(); return; }
            string value = Function.Call<string>((Hash)0x8362B09B91893647);
            if (string.IsNullOrEmpty(value)) { ShowCreator(); return; }
            value = value.Trim();
            if (_keyboardField == 1) { _firstName = value.Length > 20 ? value.Substring(0, 20) : value; ShowCreator(); }
            else if (_keyboardField == 2) { _lastName = value.Length > 20 ? value.Substring(0, 20) : value; ShowCreator(); }
            else if (_keyboardField == 3)
            {
                if (_relationshipCount < _relationshipNames.Length)
                {
                    _relationshipNames[_relationshipCount] = value.Length > 24 ? value.Substring(0, 24) : value;
                    _relationshipScores[_relationshipCount] = 0;
                    _relationshipCount++;
                    SaveData();
                }
                ShowRelationships();
            }
        }

        private void CreateCharacter()
        {
            if (string.IsNullOrWhiteSpace(_firstName) || string.IsNullOrWhiteSpace(_lastName))
            {
                Notify("Укажи имя и фамилию перед созданием персонажа.");
                return;
            }

            _characterName = _firstName + " " + _lastName;
            _citizenId = StableCitizenId();
            _characterCreated = true;
            _level = 1; _experience = 0; _job = "Безработный";
            _bankBalance = 500; _dirtyMoney = 0; _cashBalance = 1000;
            Game.Player.Money = 1000;
            _hunger = 100; _thirst = 100; _energy = 100; _stress = 0;
            _water = 2; _food = 2;
            _hasHome = false; _hasRoom = true; _hasVehicle = false; _driversLicense = false;
            _vehicleName = "Нет"; _gang = "Без банды"; _gangReputation = 0;
            _shiftActive = false; _crimeRunActive = false;
            _rentPaidDay = Function.Call<int>(Hash.GET_CLOCK_DAY_OF_MONTH);
            _savedX = 1854f; _savedY = 3686f; _savedZ = 34f;
            _modelRequested = false; _modelApplied = false; _appearanceApplied = false;
            _spawnPending = true; _cashRestorePending = true;
            _lastTransaction = "Новый счёт гражданина: $1 000 наличными / $500 в банке";
            _lastService = "Новый житель Сэнди-Шорс, округ Блейн";
            SaveData();
            ShowPassport();
            Notify("Персонаж создан. Паспорт Сан-Андреас выдан. На руках $1 000, на банковском счёте $500.");
        }

        private void UpdateCharacterModel()
        {
            if (!_characterCreated || Game.GameTime - _lastModelAttempt < 2500) return;
            int model = Function.Call<int>((Hash)0xD24D37CC275948CC,
                _gender == "Female" ? "mp_f_freemode_01" : "mp_m_freemode_01");
            _modelFallback = false;
            if (!Function.Call<bool>((Hash)0x35B9E0803292B641, model) ||
                !Function.Call<bool>((Hash)0xC0296A2EDF545E92, model))
            {
                model = Function.Call<int>((Hash)0xD24D37CC275948CC,
                    _gender == "Female" ? "a_f_y_business_02" : "a_m_y_business_01");
                _modelFallback = true;
                if (!Function.Call<bool>((Hash)0x35B9E0803292B641, model) ||
                    !Function.Call<bool>((Hash)0xC0296A2EDF545E92, model))
                {
                    Log("CHARACTER: no supported custom citizen model is present in this game build.");
                    return;
                }
                if (!_modelRequested) Log("CHARACTER: freemode unavailable; using civilian model fallback.");
            }

            int currentModel = 0;
            if (Game.Player.Character != null && Game.Player.Character.Exists())
                currentModel = Function.Call<int>(Hash.GET_ENTITY_MODEL, Game.Player.Character.Handle);
            if (currentModel == model)
            {
                _modelApplied = true;
                return;
            }

            _lastModelAttempt = Game.GameTime;
            _modelApplied = false;
            _appearanceApplied = false;
            if (!Function.Call<bool>((Hash)0x98A4EB5D89A0C952, model))
            {
                Function.Call((Hash)0x963D27A58DF860AC, model);
                if (!_modelRequested) Log("CHARACTER: requesting freemode model " + _gender);
                _modelRequested = true;
                return;
            }

            Function.Call((Hash)0x00A1CADD00108836, Game.Player.Handle, model);
            int ped = Function.Call<int>((Hash)0xD80958FC74E988A6);
            if (ped == 0) ped = Game.Player.Character.Handle;
            Function.Call((Hash)0x45EEE61580806D63, ped);
            int appliedModel = Function.Call<int>(Hash.GET_ENTITY_MODEL, ped);
            if (appliedModel != model)
            {
                _modelApplied = false;
                Log("CHARACTER: model switch did not stick; will retry. Actual model=" + appliedModel);
                return;
            }
            Function.Call((Hash)0xE532F5D78798DAAB, model);
            _modelApplied = true;
            _appearanceApplied = false;
            _spawnPending = true;
            Log("CHARACTER: freemode model verified and applied.");
        }

        private void ApplyCharacterAppearance()
        {
            if (_appearanceApplied || Game.Player.Character == null || !Game.Player.Character.Exists()) return;
            int ped = Game.Player.Character.Handle;
            int[] components = { 4, 6, 8, 11 };
            for (int i = 0; i < components.Length; i++)
            {
                int count = Function.Call<int>((Hash)0x27561561732A7842, ped, components[i]);
                if (count > 0)
                {
                    int drawable = (_outfitPreset * 3 + components[i] + _appearancePreset) % count;
                    Function.Call((Hash)0x262B14F48D29DE80, ped, components[i], drawable, 0, 0);
                }
            }
            int hairCount = Function.Call<int>((Hash)0x27561561732A7842, ped, 2);
            if (hairCount > 0)
                Function.Call((Hash)0x262B14F48D29DE80, ped, 2, _hairStyle % hairCount, 0, 0);
            Function.Call((Hash)0x4CFFC65454C93A49, ped, _hairColor, (_hairColor + 1) % 64);
            Function.Call((Hash)0x50B56988B170AFDF, ped, _eyeColor % 32);
            if (!_modelFallback)
            {
                for (int i = 0; i < _faceFeatures.Length; i++)
                    Function.Call((Hash)0xDAE61414743C8D1D, ped, i, _faceFeatures[i]);
            }
            _appearanceApplied = true;
            Log("CHARACTER: appearance preset " + (_appearancePreset + 1) + " applied.");
        }

        private void RestoreCharacterSpawn()
        {
            if (!_characterCreated || !_modelApplied) return;
            ApplyCharacterAppearance();
            if (!_spawnPending) return;
            if (Game.Player.Character == null || !Game.Player.Character.Exists()) return;
            if (_insideHome && !_homeIplRequested)
            {
                Function.Call(Hash.REQUEST_IPL, "apa_v_mp_h_01_a");
                _homeIplRequested = true;
            }
            Function.Call((Hash)0x239A3351AC1DA385, Game.Player.Character.Handle,
                _savedX, _savedY, _savedZ, false, false, false);
            if (_cashRestorePending)
            {
                Game.Player.Money = _cashBalance;
                _cashRestorePending = false;
            }
            Game.Player.Character.Health = Math.Max(100, Math.Min(Game.Player.Character.MaxHealth, _savedHealth));
            Function.Call((Hash)0xCEA04D83135264CC, Game.Player.Character.Handle, _savedArmor);
            Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, Game.Player.Handle, _savedWanted, false);
            Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, Game.Player.Handle, false);
            _spawnPending = false;
            Function.Call(Hash.SET_NEW_WAYPOINT, _savedX, _savedY);
            Log("CHARACTER: spawned at saved RP location.");
        }

        private void ShowPassport()
        {
            ResetMenu(Screen.Passport, "ПАСПОРТ САН-АНДРЕАС");
            _app.Menu.AddItem("ШТАТ САН-АНДРЕАС", PhoneIcon.Profile);
            _app.Menu.AddItem("ФИО: " + _characterName, PhoneIcon.Profile);
            _app.Menu.AddItem("Возраст: " + _age + "  |  " + (_gender == "Male" ? "Мужчина" : "Женщина"), PhoneIcon.Calendar);
            _app.Menu.AddItem("Гражданство: " + (_nationality == "American" ? "США" : (_nationality == "Canadian" ? "Канада" : (_nationality == "Mexican" ? "Мексика" : "Великобритания"))), PhoneIcon.Checklist);
            _app.Menu.AddItem("Номер гражданина: NE-" + _citizenId.ToString("000000"), PhoneIcon.Checklist);
            _app.Menu.AddItem("Адрес: Сэнди-Шорс, округ Блейн", PhoneIcon.Location);
            _app.Menu.AddItem("Водительское удостоверение: не выдано", PhoneIcon.Gang);
            _app.Menu.AddItem("Зарегистрированный автомобиль: отсутствует", PhoneIcon.Gang);
            _app.Menu.AddItem("ПЕРЕЙТИ В ГЛАВНОЕ МЕНЮ", PhoneIcon.Multiplayer);
            FinishMenu();
        }

        private void HandlePassport(int index)
        {
            if (index == 8) ShowHome();
            else Notify("Данные паспорта сохранены в профиле персонажа.");
        }

        private void ShowCharacter()
        {
            ResetMenu(Screen.Character, "ПЕРСОНАЖ");
            _app.Menu.AddItem("Личность: " + _characterName, PhoneIcon.Profile);
            _app.Menu.AddItem("Уровень " + _level + "  |  XP " + _experience + "/100", PhoneIcon.Checklist);
            _app.Menu.AddItem("Профессия: " + _job, PhoneIcon.SideTasks);
            _app.Menu.AddItem("Здоровье: " + Game.Player.Character.Health, PhoneIcon.Call);
            _app.Menu.AddItem("Голод " + _hunger + "  Жажда " + _thirst, PhoneIcon.Attachment);
            _app.Menu.AddItem("Энергия " + _energy + "  Стресс " + _stress, PhoneIcon.Settings1);
            _app.Menu.AddItem("Уровень розыска: " + Game.Player.WantedLevel, PhoneIcon.Sniper);
            _app.Menu.AddItem("Открыть паспорт", PhoneIcon.Checklist);
            FinishMenu();
        }

        private void HandleCharacter(int index)
        {
            if (index == 0) Notify("Личность сохранена на устройстве: " + _characterName + ".");
            else if (index == 1) Notify("Прогресс: уровень " + _level + ", " + _experience + " XP.");
            else if (index == 2) Notify("Текущая профессия: " + _job + ".");
            else if (index == 3) Notify("Здоровье: " + Game.Player.Character.Health + ".");
            else if (index == 4) Notify("Голод " + _hunger + ", thirst " + _thirst + ".");
            else if (index == 5) Notify("Энергия " + _energy + ", stress " + _stress + ".");
            else if (index == 6) Notify("Уровень розыска: " + Game.Player.WantedLevel + ".");
            else if (index == 7) ShowPassport();
        }

        private void ShowWallet()
        {
            ResetMenu(Screen.Wallet, "КОШЕЛЁК / БАНК");
            _app.Menu.AddItem("Наличные: $" + Game.Player.Money.ToString("N0", CultureInfo.InvariantCulture), PhoneIcon.Save);
            _app.Menu.AddItem("На счёте: $" + _bankBalance.ToString("N0", CultureInfo.InvariantCulture), PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Грязные деньги: $" + _dirtyMoney.ToString("N0", CultureInfo.InvariantCulture), PhoneIcon.Gang);
            _app.Menu.AddItem("Внести $500", PhoneIcon.Save);
            _app.Menu.AddItem("Снять $500", PhoneIcon.Attachment);
            _app.Menu.AddItem("Внести $5 000", PhoneIcon.Save);
            _app.Menu.AddItem("Снять $5 000", PhoneIcon.Attachment);
            _app.Menu.AddItem("Последняя операция: " + _lastTransaction, PhoneIcon.Checklist);
            FinishMenu();
        }

        private void HandleWallet(int index)
        {
            if (index == 0) { Notify("Наличные: $" + Game.Player.Money); return; }
            if (index == 1) { Notify("Баланс банка: $" + _bankBalance); return; }
            if (index == 2) { Notify("Грязные деньги: $" + _dirtyMoney); return; }
            if (index == 7) { Notify("Последняя: " + _lastTransaction); return; }

            int amount = (index == 3 || index == 4) ? 500 : 5000;
            if (index == 3 || index == 5)
            {
                if (Game.Player.Money < amount) { Notify("Недостаточно наличных."); return; }
                Game.Player.Money -= amount;
                _bankBalance += amount;
                _lastTransaction = "Внести $" + amount;
            }
            else if (index == 4 || index == 6)
            {
                if (_bankBalance < amount) { Notify("Недостаточно средств."); return; }
                _bankBalance -= amount;
                Game.Player.Money += amount;
                _lastTransaction = "Снятие $" + amount;
            }
            SaveData();
            ShowWallet();
            Notify(_lastTransaction + " выполнено.");
        }

        private void ShowDocuments()
        {
            ResetMenu(Screen.Documents, "ДОКУМЕНТЫ");
            _app.Menu.AddItem("Номер гражданина: NE-" + StableCitizenId().ToString("000000"), PhoneIcon.Profile);
            _app.Menu.AddItem("Водительское удостоверение: " + (_driversLicense ? "ДЕЙСТВУЕТ" : "НЕ ВЫДАНО"), PhoneIcon.Gang);
            _app.Menu.AddItem("Регистрация автомобиля: " + (_hasVehicle ? _vehicleName : "НЕТ"), PhoneIcon.Checklist);
            _app.Menu.AddItem("Место жительства: " + (_hasHome ? "ВЛАДЕЛЕЦ НЕДВИЖИМОСТИ" : (_hasRoom ? "Сэнди-Шорс, округ Блейн" : "АДРЕС НЕ УКАЗАН")), PhoneIcon.Location);
            _app.Menu.AddItem("Открыть паспорт", PhoneIcon.Profile);
            _app.Menu.AddItem("Оформить права — $750", PhoneIcon.Ticked);
            FinishMenu();
        }

        private void HandleDocuments(int index)
        {
            if (index == 4) { ShowPassport(); return; }
            if (index == 5)
            {
                if (_driversLicense) { Notify("Водительское удостоверение уже выдано."); return; }
                if (Game.Player.Money < 750) { Notify("Оформление прав стоит $750."); return; }
                Game.Player.Money -= 750;
                _driversLicense = true;
                _lastTransaction = "Оплата водительского удостоверения $750";
                SaveData();
                ShowDocuments();
                Notify("Водительское удостоверение оформлено.");
            }
            else Notify("Документы сохранены в профиле Швецов RP.");
        }

        private void ShowWork()
        {
            ResetMenu(Screen.Work, "РАБОТА");
            _app.Menu.AddItem("Профессия: " + _job, PhoneIcon.SideTasks);
            _app.Menu.AddItem("Курьер / доставка", PhoneIcon.Location);
            _app.Menu.AddItem("Водитель такси", PhoneIcon.GangTaxi);
            _app.Menu.AddItem("Механик", PhoneIcon.Bennys);
            _app.Menu.AddItem("Водитель грузовика", PhoneIcon.Gang);
            _app.Menu.AddItem("Водитель автобуса", PhoneIcon.Call);
            _app.Menu.AddItem("Эвакуаторщик", PhoneIcon.Gps);
            _app.Menu.AddItem("GPS: место работы отмечено", PhoneIcon.Gps);
            _app.Menu.AddItem(_shiftActive ? "Завершить текущее задание" : "Начать рабочую смену", PhoneIcon.Ticked);
            _app.Menu.AddItem("Текущее задание: " + (_shiftActive ? "Добраться до точки GPS" : "Нет активного задания"), PhoneIcon.Gps);
            _app.Menu.AddItem("Оплата за задание: $" + _shiftPayout, PhoneIcon.Bawsaq);
            _app.Menu.AddItem(_recoveryActive || _recoveryPreparing ? "Перегон автомобиля: контракт активен" : "Перегон автомобиля: найти припаркованную машину", PhoneIcon.Gang);
            _app.Menu.AddItem("Статус и условия перегона", PhoneIcon.Checklist);
            _app.Menu.AddItem("Отменить контракт на перегон", PhoneIcon.Call);
            FinishMenu();
        }

        private void HandleWork(int index)
        {
            if (index == 11) { StartVehicleRecoveryContract(); return; }
            if (index == 12) { ShowRecoveryStatus(); return; }
            if (index == 13) { CancelVehicleRecoveryContract("Контракт отменён."); ShowWork(); return; }
            if (index >= 1 && index <= 6)
            {
                string[] jobs = { "Курьер", "Водитель такси", "Механик", "Водитель грузовика", "Водитель автобуса", "Эвакуаторщик" };
                _job = jobs[index - 1];
                _shiftPayout = index == 3 ? 450 : (index == 2 ? 400 : (index == 4 || index == 5 ? 500 : 350));
                SaveData(); ShowWork(); Notify("Профессия изменена: " + _job + ". Место работы отмечено на карте.");
                return;
            }
            if (index == 7)
            {
                float x, y;
                GetEmployerLocation(out x, out y);
                Function.Call(Hash.SET_NEW_WAYPOINT, x, y);
                Notify("GPS проложен к месту работы: " + _job + "");
                return;
            }
            if (index != 8) { Notify(_shiftActive ? "Следуй по маршруту GPS до точки назначения." : "Сначала выбери профессию."); return; }

            if (!_shiftActive)
            {
                if (_job == "Безработный") { Notify("Сначала выбери профессию."); return; }
                int slot = (Math.Abs(Game.GameTime / 1000) % Destinations.GetLength(0));
                _shiftX = Destinations[slot, 0];
                _shiftY = Destinations[slot, 1];
                _shiftZ = Destinations[slot, 2];
                _shiftPayout = _job == "Механик" ? 450 : (_job == "Водитель такси" ? 400 : (_job == "Водитель грузовика" || _job == "Водитель автобуса" ? 500 : (_job == "Эвакуаторщик" ? 425 : 350)));
                _shiftActive = true;
                Function.Call(Hash.SET_NEW_WAYPOINT, (float)_shiftX, (float)_shiftY);
                SaveData();
                ShowWork();
                Notify(_job + "Смена началась. Следуй к отметке GPS.");
                return;
            }

            float distance = Function.Call<float>(Hash.GET_DISTANCE_BETWEEN_COORDS,
                Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z,
                (float)_shiftX, (float)_shiftY, (float)_shiftZ, true);
            if (distance > 35f) { Notify("До точки назначения " + (int)distance + " метров."); return; }

            Game.Player.Money += _shiftPayout;
            _experience += 25;
            if (_experience >= 100) { _experience -= 100; _level++; }
            _shiftActive = false;
            _lastTransaction = _job + " оплата $" + _shiftPayout;
            SaveData();
            ShowWork();
            Notify("Задание выполнено: +$" + _shiftPayout + " и +25 опыта.");
        }

        private void StartVehicleRecoveryContract()
        {
            if (_recoveryActive || _recoveryPreparing)
            {
                Notify("Контракт на перегон уже активен. Сначала заверши или отмени его.");
                return;
            }

            // Each contract creates one unoccupied, parked target vehicle in a search area.
            // No NPC is removed from a vehicle and no occupied vehicle is ever selected.
            string[] models = { "blista", "primo", "asea", "stanier", "oracle", "sultan", "buffalo", "intruder", "sentinel", "jackal" };
            string[] labels = { "Dinka Blista", "Albany Primo", "Declasse Asea", "Vapid Stanier", "Ubermacht Oracle", "Karin Sultan", "Bravado Buffalo", "Karin Intruder", "Ubermacht Sentinel", "Ocelot Jackal" };
            float[,] search = {
                { 215f, -810f, 30f, 158f }, { -45f, -1097f, 26f, 70f },
                { 1156f, -330f, 69f, 10f }, { -1530f, -430f, 35f, 230f },
                { 1692f, 3757f, 34f, 210f }, { -255f, -2023f, 30f, 250f },
                { 824f, -1028f, 26f, 90f }, { 1200f, -1270f, 35f, 180f }
            };
            float[,] drop = {
                { 1208f, -3115f, 5f }, { 1180f, -3110f, 5f },
                { -1155f, -2005f, 13f }, { 1690f, 3760f, 34f }
            };
            int pick = Math.Abs(Game.GameTime / 1000) % models.Length;
            int place = Math.Abs(Game.GameTime / 1700 + 3) % search.GetLength(0);
            int finish = Math.Abs(Game.GameTime / 2300 + 1) % drop.GetLength(0);

            _recoveryModelName = models[pick];
            _recoveryDisplayName = labels[pick];
            _recoveryModel = Function.Call<int>((Hash)0xD24D37CC275948CC, _recoveryModelName);
            _recoverySearchX = search[place, 0]; _recoverySearchY = search[place, 1];
            _recoverySearchZ = search[place, 2]; _recoveryHeading = search[place, 3];
            _recoveryDropX = drop[finish, 0]; _recoveryDropY = drop[finish, 1]; _recoveryDropZ = drop[finish, 2];
            _recoveryPayout = 1200 + (pick * 175);
            _recoveryVehicle = 0; _recoveryPhase = 0;
            _recoveryPreparing = true; _recoveryActive = false;
            _recoveryPrepareStarted = Game.GameTime;
            Function.Call((Hash)0x963D27A58DF860AC, _recoveryModel);
            ShowWork();
            Notify("Контракт принят: найди припаркованный автомобиль " + _recoveryDisplayName + ". Район поиска отмечен на GPS. Не используй другую машину.");
        }

        private void UpdateVehicleRecovery()
        {
            if (!_recoveryPreparing && !_recoveryActive) return;

            if (_recoveryPreparing)
            {
                if (!Function.Call<bool>((Hash)0x98A4EB5D89A0C952, _recoveryModel))
                {
                    if (Game.GameTime - _recoveryPrepareStarted > 15000)
                        CancelVehicleRecoveryContract("Не удалось загрузить модель целевого автомобиля. Контракт отменён.");
                    return;
                }

                _recoveryVehicle = Function.Call<int>((Hash)0xAF35D0D2583051B0,
                    _recoveryModel, _recoverySearchX, _recoverySearchY, _recoverySearchZ,
                    _recoveryHeading, false, true);
                if (_recoveryVehicle == 0)
                {
                    CancelVehicleRecoveryContract("Не удалось разместить припаркованный автомобиль. Контракт отменён.");
                    return;
                }

                Function.Call((Hash)0xAD738C3085FE7E11, _recoveryVehicle, true, true);
                Function.Call((Hash)0x49733E92263139D1, _recoveryVehicle);
                Function.Call((Hash)0x8E2530AA8ADA980E, _recoveryVehicle, _recoveryHeading);
                Function.Call((Hash)0x2497C4717C8B881E, _recoveryVehicle, false, true, false);
                Function.Call((Hash)0x684785568EF26A22, _recoveryVehicle, true);

                _recoverySearchBlip = Function.Call<int>((Hash)0x46818D79B1F7499A,
                    _recoverySearchX, _recoverySearchY, _recoverySearchZ, 105f);
                if (_recoverySearchBlip != 0)
                    Function.Call((Hash)0x03D7FB09E75D6B7E, _recoverySearchBlip, 5);
                Function.Call(Hash.SET_NEW_WAYPOINT, _recoverySearchX, _recoverySearchY);
                _recoveryPreparing = false; _recoveryActive = true; _recoveryPhase = 1;
                Log("ПЕРЕГОН: целевой автомобиль размещён: " + _recoveryModelName + " в районе поиска.");
                Notify("Целевой автомобиль припаркован и пуст. Найди " + _recoveryDisplayName + " в отмеченном районе поиска.");
                return;
            }

            if (_recoveryVehicle == 0 || !Function.Call<bool>((Hash)0x7239B21A38F536BA, _recoveryVehicle))
            {
                CancelVehicleRecoveryContract("Целевой автомобиль пропал или уничтожен. Выплата отменена.");
                return;
            }

            int playerVehicle = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, Game.Player.Character.Handle, false);
            if (_recoveryPhase == 1 && playerVehicle == _recoveryVehicle)
            {
                _recoveryPhase = 2;
                if (_recoverySearchBlip != 0)
                {
                    Function.Call((Hash)0x86A652570E5F25DD, _recoverySearchBlip);
                    _recoverySearchBlip = 0;
                }
                Function.Call(Hash.SET_NEW_WAYPOINT, _recoveryDropX, _recoveryDropY);
                Notify("Ты нашёл нужный автомобиль. Доставь " + _recoveryDisplayName + " к отмеченной точке сдачи.");
                SaveData();
                return;
            }

            if (_recoveryPhase == 2 && playerVehicle == _recoveryVehicle)
            {
                float distance = Function.Call<float>(Hash.GET_DISTANCE_BETWEEN_COORDS,
                    Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z,
                    _recoveryDropX, _recoveryDropY, _recoveryDropZ, true);
                if (distance <= 28f)
                {
                    Game.Player.Money += _recoveryPayout;
                    _experience += 40;
                    if (_experience >= 100) { _experience -= 100; _level++; }
                    _lastTransaction = "Перегон автомобиля: " + _recoveryDisplayName + " +$" + _recoveryPayout;
                    _recoveryActive = false; _recoveryPhase = 0;
                    SaveData();
                    Notify("Автомобиль доставлен. Выплата: +$" + _recoveryPayout + " и +40 опыта.");
                }
            }
        }

        private void ShowRecoveryStatus()
        {
            if (_recoveryPreparing) Notify("Подготовка автомобиля: " + _recoveryDisplayName + ". Не закрывай игру.");
            else if (!_recoveryActive) Notify("Нет активного контракта на перегон. Выбери его в разделе «Работа».");
            else if (_recoveryPhase == 1) Notify("ПОИСК: найди пустой припаркованный автомобиль " + _recoveryDisplayName + " в районе GPS. Точная позиция не отмечена.");
            else Notify("ДОСТАВКА: доставь именно " + _recoveryDisplayName + " к точке сдачи. Награда: $" + _recoveryPayout + ".");
        }

        private void CancelVehicleRecoveryContract(string reason)
        {
            if (_recoverySearchBlip != 0)
            {
                Function.Call((Hash)0x86A652570E5F25DD, _recoverySearchBlip);
                _recoverySearchBlip = 0;
            }
            if (_recoveryVehicle != 0 && Function.Call<bool>((Hash)0x7239B21A38F536BA, _recoveryVehicle))
                Function.Call((Hash)0xB736A491E64A32CF, _recoveryVehicle);
            _recoveryVehicle = 0; _recoveryPreparing = false; _recoveryActive = false; _recoveryPhase = 0;
            Notify(reason);
        }

        private void GetEmployerLocation(out float x, out float y)
        {
            x = -421f; y = -2789f;
            if (_job == "Водитель такси") { x = 895f; y = -179f; }
            else if (_job == "Механик") { x = -356f; y = -134f; }
            else if (_job == "Водитель грузовика") { x = 1200f; y = -3110f; }
            else if (_job == "Водитель автобуса") { x = 454f; y = -600f; }
            else if (_job == "Эвакуаторщик") { x = -192f; y = -1162f; }
        }

        private void CreateJobBlips()
        {
            try
            {
                string[] names = { "Курьерский центр", "Таксопарк — работа водителем", "Los Santos Customs — работа механиком", "Грузовой терминал — дальнобойщик", "Автобусный парк — водитель", "Автобаза — эвакуаторщик", "Контракты на перегон автомобилей" };
                float[] xs = { -421f, 895f, -356f, 1200f, 454f, -192f, 1210f };
                float[] ys = { -2789f, -179f, -134f, -3110f, -600f, -1162f, -3000f };
                float[] zs = { 6f, 74f, 39f, 5f, 28f, 23f, 5f };
                int[] colors = { 3, 5, 47, 17, 38, 46, 5 };
                for (int i = 0; i < names.Length; i++)
                {
                    int blip = Function.Call<int>((Hash)0x5A039BB0BCA604B6, xs[i], ys[i], zs[i]);
                    if (blip == 0) continue;
                    Function.Call((Hash)0xDF735600A4696DAF, blip, 1);
                    Function.Call((Hash)0x03D7FB09E75D6B7E, blip, colors[i]);
                    Function.Call((Hash)0xBE8BE4FE60E27B72, blip, false);
                    Function.Call((Hash)0xF9113A30DE5C6670, "STRING");
                    Function.Call((Hash)0x6C188BE134E074AA, names[i]);
                    Function.Call((Hash)0xBC38B49BCB83BC9B, blip);
                    _jobBlips[i] = blip;
                }
                _jobBlipsCreated = true;
                Log("JOBS: seven employer map markers created, including vehicle recovery contracts.");
            }
            catch (Exception ex) { Log("JOBS-BLIPS-ERROR: " + ex.Message); }
        }

        private void UpdateShift()
        {
            if (!_shiftActive) return;
            if (Game.Player.Character == null || !Game.Player.Character.Exists()) return;
            // Keep the waypoint active while the player is on the job.
            if (!Function.Call<bool>(Hash.IS_WAYPOINT_ACTIVE))
                Function.Call(Hash.SET_NEW_WAYPOINT, (float)_shiftX, (float)_shiftY);
        }

        private void ShowHousing()
        {
            ResetMenu(Screen.Housing, "ЖИЛЬЁ");
            _app.Menu.AddItem("Статус: " + (_hasHome ? "Владелец" : (_hasRoom ? "Арендатор" : "Без жилья")), PhoneIcon.Location);
            _app.Menu.AddItem("Арендовать комнату — $250 в день", PhoneIcon.Save);
            _app.Menu.AddItem("Купить стартовый дом — $25 000", PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Отметить жильё на GPS", PhoneIcon.Gps);
            _app.Menu.AddItem("День последней оплаты: " + (_rentPaidDay < 0 ? "не оплачен" : _rentPaidDay.ToString()), PhoneIcon.Calendar);
            _app.Menu.AddItem(_insideHome ? "Выйти из жилья" : "Войти в жильё (маркер у дома)", PhoneIcon.Location);
            _app.Menu.AddItem("Поставить текущую машину на парковку дома", PhoneIcon.Gang);
            _app.Menu.AddItem("Забрать машину с парковки: " + (_homeVehicleStored ? "есть машина" : "пусто"), PhoneIcon.Gang);
            FinishMenu();
        }

        private void HandleHousing(int index)
        {
            if (index == 1)
            {
                if (Game.Player.Money < 250) { Notify("Аренда комнаты стоит $250."); return; }
                Game.Player.Money -= 250;
                _hasRoom = true;
                _hasHome = false;
                _rentPaidDay = Function.Call<int>(Hash.GET_CLOCK_DAY_OF_MONTH);
                _lastTransaction = "Аренда комнаты $250";
                SaveData();
                ShowHousing();
                Notify("Комната арендована на один игровой день.");
            }
            else if (index == 2)
            {
                if (_hasHome) { Notify("У тебя уже есть собственное жильё."); return; }
                if (Game.Player.Money < 25000) { Notify("Покупка стартового дома стоит $25 000."); return; }
                Game.Player.Money -= 25000;
                _hasHome = true;
                _hasRoom = false;
                _lastTransaction = "Покупка стартового дома $25 000";
                SaveData();
                ShowHousing();
                Notify("Стартовый дом куплен. Адрес доступен на GPS.");
            }
            else if (index == 3)
            {
                if (!_hasHome && !_hasRoom) { Notify("Сначала арендуй или купи жильё."); return; }
                Function.Call(Hash.SET_NEW_WAYPOINT, 1854.0f, 3686.0f);
                Notify("Метка жилья отмечена на GPS.");
            }
            else if (index == 5)
            {
                if (!_hasHome && !_hasRoom) { Notify("У тебя нет жилья."); return; }
                if (_insideHome) ExitHome();
                else
                {
                    float d = Function.Call<float>(Hash.GET_DISTANCE_BETWEEN_COORDS,
                        Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z,
                        1854.0f, 3686.0f, 34.0f, true);
                    if (d <= 5.0f) EnterHome();
                    else { Function.Call(Hash.SET_NEW_WAYPOINT, 1854.0f, 3686.0f); Notify("Подойди к маркеру у дома, чтобы войти."); }
                }
                ShowHousing();
            }
            else if (index == 6) StoreHomeVehicle();
            else if (index == 7) RetrieveHomeVehicle();
            else Notify("Статус жилья и аренда сохраняются в профиле.");
        }

        private void UpdateHousingInteraction()
        {
            if (!_characterCreated || (!_hasRoom && !_hasHome) || Game.Player.Character == null || !Game.Player.Character.Exists()) return;
            if (!_homeIplRequested)
            {
                Function.Call(Hash.REQUEST_IPL, "apa_v_mp_h_01_a");
                _homeIplRequested = true;
            }
            float x = _insideHome ? 266.0f : 1854.0f;
            float y = _insideHome ? -1007.4f : 3686.0f;
            float z = _insideHome ? -101.0f : 34.0f;
            Function.Call(Hash.DRAW_MARKER, 1, x, y, z - 1.0f, 0.0f, 0.0f, 0.0f,
                0.0f, 0.0f, 0.0f, 1.1f, 1.1f, 0.65f, 35, 155, 255, 155,
                false, true, 2, false, null, null, false);
            float d = Function.Call<float>(Hash.GET_DISTANCE_BETWEEN_COORDS,
                Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z,
                x, y, z, true);
            if (d <= 2.2f)
            {
                if (Game.GameTime - _lastHomePromptAt > 2500)
                {
                    GTA.UI.Screen.ShowSubtitle(_insideHome ? "Нажми действие: выйти из дома" : "Нажми действие: войти в арендованное жильё");
                    _lastHomePromptAt = Game.GameTime;
                }
                if (Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, 51))
                {
                    if (_insideHome) ExitHome(); else EnterHome();
                }
            }
        }

        private void EnterHome()
        {
            if (!_hasRoom && !_hasHome) { Notify("У тебя нет жилья."); return; }
            Function.Call(Hash.REQUEST_IPL, "apa_v_mp_h_01_a");
            Function.Call((Hash)0x239A3351AC1DA385, Game.Player.Character.Handle,
                266.0f, -1007.4f, -101.0f, false, false, false);
            Function.Call(Hash.SET_ENTITY_HEADING, Game.Player.Character.Handle, 180.0f);
            _insideHome = true;
            SaveData();
            Notify("Ты вошёл в своё жильё.");
        }

        private void ExitHome()
        {
            Function.Call((Hash)0x239A3351AC1DA385, Game.Player.Character.Handle,
                1854.0f, 3686.0f, 34.0f, false, false, false);
            Function.Call(Hash.SET_ENTITY_HEADING, Game.Player.Character.Handle, 90.0f);
            _insideHome = false;
            SaveData();
            Notify("Ты вышел из дома.");
        }

        private void StoreHomeVehicle()
        {
            if (!_hasRoom && !_hasHome) { Notify("Сначала нужно жильё."); return; }
            float d = Function.Call<float>(Hash.GET_DISTANCE_BETWEEN_COORDS,
                Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z,
                1854.0f, 3686.0f, 34.0f, true);
            if (d > 25.0f) { Function.Call(Hash.SET_NEW_WAYPOINT, 1854.0f, 3686.0f); Notify("Подъедь к дому и повтори действие."); return; }
            int vehicle = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, Game.Player.Character.Handle, false);
            if (vehicle == 0) { Notify("Чтобы поставить машину на парковку, сядь за руль."); return; }
            _homeVehicleModel = Function.Call<int>(Hash.GET_ENTITY_MODEL, vehicle);
            _homeVehicleHealth = Function.Call<int>(Hash.GET_ENTITY_HEALTH, vehicle);
            _homeVehicleHeading = Function.Call<float>(Hash.GET_ENTITY_HEADING, vehicle);
            _homeVehicleStored = true;
            Function.Call((Hash)0x239A3351AC1DA385, Game.Player.Character.Handle,
                1854.0f, 3686.0f, 34.0f, false, false, false);
            Function.Call((Hash)0xEA386986E786A54F, vehicle);
            SaveData();
            ShowHousing();
            Notify("Машина сохранена на парковке дома.");
        }

        private void RetrieveHomeVehicle()
        {
            if (!_homeVehicleStored) { Notify("На парковке нет сохранённой машины."); return; }
            if (_insideHome) { Notify("Сначала выйди из дома."); return; }
            _homeVehicleSpawnPending = true;
            _homeVehicleRequestedAt = Game.GameTime;
            ShowHousing();
            Notify("Готовим твою машину к выдаче.");
        }

        private void UpdateHomeVehicleSpawn()
        {
            if (!_homeVehicleSpawnPending || Game.Player.Character == null || !Game.Player.Character.Exists()) return;
            if (Game.GameTime - _homeVehicleRequestedAt > 15000)
            {
                _homeVehicleSpawnPending = false;
                Notify("Не удалось загрузить модель машины. Она осталась на парковке в сохранении.");
                return;
            }
            if (!Function.Call<bool>((Hash)0x35B9E0803292B641, _homeVehicleModel) ||
                !Function.Call<bool>((Hash)0xC0296A2EDF545E92, _homeVehicleModel))
            {
                _homeVehicleSpawnPending = false;
                Notify("Модель сохранённой машины недоступна в этой сборке.");
                return;
            }
            Function.Call((Hash)0x963D27A58DF860AC, _homeVehicleModel);
            if (!Function.Call<bool>((Hash)0x98A4EB5D89A0C952, _homeVehicleModel)) return;
            int vehicle = Function.Call<int>((Hash)0xAF35D0D2583051B0, _homeVehicleModel,
                1858.0f, 3684.0f, 34.0f, _homeVehicleHeading, false, false);
            if (vehicle != 0)
            {
                Function.Call((Hash)0xAD738C3085FE7E11, vehicle, true, true);
                Function.Call(Hash.SET_VEHICLE_ON_GROUND_PROPERLY, vehicle);
                Function.Call(Hash.SET_VEHICLE_ENGINE_HEALTH, vehicle, (float)_homeVehicleHealth);
                Function.Call((Hash)0xE532F5D78798DAAB, _homeVehicleModel);
                _homeVehicleStored = false;
                _homeVehicleSpawnPending = false;
                SaveData();
                Notify("Машина выдана с домашней парковки.");
            }
        }

        private void ShowGarage()
        {
            ResetMenu(Screen.Garage, "ГАРАЖ И ТРАНСПОРТ");
            _app.Menu.AddItem("Зарегистрированный автомобиль: " + _vehicleName, PhoneIcon.Gang);
            _app.Menu.AddItem("Зарегистрировать текущий автомобиль — $500", PhoneIcon.Ticked);
            _app.Menu.AddItem("Починить автомобиль — $500", PhoneIcon.Bennys);
            _app.Menu.AddItem("Заправить автомобиль — $250", PhoneIcon.Save);
            _app.Menu.AddItem("Отметить автомобиль на GPS", PhoneIcon.Gps);
            _app.Menu.AddItem("Водительское удостоверение: " + (_driversLicense ? "ДЕЙСТВУЕТ" : "ТРЕБУЕТСЯ"), PhoneIcon.Checklist);
            FinishMenu();
        }

        private void HandleGarage(int index)
        {
            int vehicle = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, Game.Player.Character.Handle, false);
            if (index == 1)
            {
                if (vehicle == 0) { Notify("Сначала сядь в автомобиль."); return; }
                if (Game.Player.Money < 500) { Notify("Регистрация стоит $500."); return; }
                int model = Function.Call<int>(Hash.GET_ENTITY_MODEL, vehicle);
                _vehicleName = Function.Call<string>(Hash.GET_DISPLAY_NAME_FROM_VEHICLE_MODEL, model);
                Game.Player.Money -= 500;
                _hasVehicle = true;
                _driversLicense = true;
                _lastTransaction = "Регистрация автомобиля $500";
                SaveData();
                ShowGarage();
                Notify("Автомобиль зарегистрирован: " + _vehicleName);
            }
            else if (index == 2)
            {
                if (vehicle == 0) { Notify("Сначала сядь в автомобиль."); return; }
                if (Game.Player.Money < 500) { Notify("Ремонт стоит $500."); return; }
                Game.Player.Money -= 500;
                Function.Call(Hash.SET_VEHICLE_FIXED, vehicle);
                Function.Call(Hash.SET_VEHICLE_DIRT_LEVEL, vehicle, 0.0f);
                _lastTransaction = "Ремонт автомобиля $500";
                SaveData();
                Notify("Автомобиль отремонтирован.");
            }
            else if (index == 3)
            {
                if (vehicle == 0) { Notify("Сначала сядь в автомобиль."); return; }
                if (Game.Player.Money < 250) { Notify("Заправка стоит $250."); return; }
                Game.Player.Money -= 250;
                Function.Call((Hash)0xBA970511, vehicle, 100.0f);
                _lastTransaction = "Оплата заправки $250";
                SaveData();
                Notify("Автомобиль заправлен.");
            }
            else if (index == 4)
            {
                if (vehicle == 0) { Notify("Рядом нет автомобиля."); return; }
                Function.Call(Hash.SET_NEW_WAYPOINT, Game.Player.Character.Position.X, Game.Player.Character.Position.Y);
                Notify("Местоположение автомобиля отмечено.");
            }
            else Notify(_hasVehicle ? "Автомобиль зарегистрирован на твоё имя." : "В профиле нет зарегистрированного автомобиля.");
        }

        private void ShowInventory()
        {
            ResetMenu(Screen.Inventory, "ИНВЕНТАРЬ И ПОТРЕБНОСТИ");
            _app.Menu.AddItem("Бутылки воды: " + _water, PhoneIcon.Attachment);
            _app.Menu.AddItem("Порции еды: " + _food, PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Выпить воду", PhoneIcon.Ticked);
            _app.Menu.AddItem("Поесть", PhoneIcon.Ticked);
            _app.Menu.AddItem("Голод " + _hunger + "  Жажда " + _thirst + "  Энергия " + _energy, PhoneIcon.Profile);
            _app.Menu.AddItem("Найти ближайший магазин 24/7", PhoneIcon.Bawsaq);
            FinishMenu();
        }

        private int _water = 2, _food = 2;

        private void HandleInventory(int index)
        {
            if (index == 2)
            {
                if (_water <= 0) { Notify("В инвентаре нет воды."); return; }
                _water--;
                _thirst = Math.Min(100, _thirst + 40);
                SaveData(); ShowInventory(); Notify("Ты выпил воду.");
            }
            else if (index == 3)
            {
                if (_food <= 0) { Notify("В инвентаре нет еды."); return; }
                _food--;
                _hunger = Math.Min(100, _hunger + 35);
                _energy = Math.Min(100, _energy + 5);
                SaveData(); ShowInventory(); Notify("Ты поел.");
            }
            else if (index == 4)
                Notify("Голод " + _hunger + ", thirst " + _thirst + ", energy " + _energy + ".");
            else if (index == 5)
            {
                int nearest = FindNearestStore();
                if (nearest >= 0)
                {
                    _selectedStore = nearest;
                    Function.Call(Hash.SET_NEW_WAYPOINT, StoreX[nearest], StoreY[nearest]);
                    Notify("Ближайший магазин отмечен на GPS: " + StoreNames[nearest] + ". Подойди к нему и открой магазин через телефон.");
                }
            }
        }

        private static readonly string[] StoreNames = {
            "24/7 — Инносенс-бульвар", "24/7 — Строберри", "24/7 — Дэвис", "24/7 — Гроув-стрит",
            "24/7 — каналы Веспуччи", "24/7 — бульвар Веспуччи", "24/7 — Маленький Сеул",
            "24/7 — Рокфорд-Хиллз", "24/7 — Морнингвуд", "24/7 — Дель-Перро",
            "24/7 — Вайнвуд", "24/7 — Миррор-Парк", "24/7 — Восточный Вайнвуд",
            "24/7 — Татавиам", "24/7 — Эль-Ранчо", "24/7 — Сайпресс-Флэтс",
            "24/7 — Ла-Меса", "24/7 — Сэнди-Шорс", "24/7 — Хармони", "24/7 — Грейпсид",
            "24/7 — Палето-Бэй", "24/7 — Чумаш", "24/7 — каньон Банхам", "24/7 — трасса 68"
        };
        private static readonly float[] StoreX = {
            29f,  -47f,  -48f,   -6f, -1222f, -1487f, -706f, -148f,
            -1820f, -3039f, 373f, 1160f, 1135f, 2565f, 1165f, 815f,
            821f, 1961f, 547f, 1702f, 1729f, -3243f, -3041f, 1166f
        };
        private static readonly float[] StoreY = {
            -1347f, -1757f, -1456f, -1823f, -907f, -379f, -915f, -1034f,
            -711f, 585f, 325f, -323f, -982f, 2592f, -326f, -1028f,
            -214f, 3748f, 2663f, 4926f, 6414f, 1001f, 588f, 2715f
        };

        private void CreateStoreBlips()
        {
            try
            {
                for (int i = 0; i < StoreNames.Length; i++)
                {
                    int blip = Function.Call<int>((Hash)0x5A039BB0BCA604B6, StoreX[i], StoreY[i], 30f);
                    if (blip == 0) continue;
                    Function.Call((Hash)0xDF735600A4696DAF, blip, 52);
                    Function.Call((Hash)0x03D7FB09E75D6B7E, blip, 2);
                    Function.Call((Hash)0xBE8BE4FE60E27B72, blip, false);
                    Function.Call((Hash)0xF9113A30DE5C6670, "STRING");
                    Function.Call((Hash)0x6C188BE134E074AA, StoreNames[i]);
                    Function.Call((Hash)0xBC38B49BCB83BC9B, blip);
                    _storeBlips[i] = blip;
                }
                _storeBlipsCreated = true;
                Log("STORES: 24 convenience store map markers created.");
            }
            catch (Exception ex) { Log("STORES-BLIPS-ERROR: " + ex.Message); }
        }

        private int FindNearestStore()
        {
            if (Game.Player.Character == null || !Game.Player.Character.Exists()) return -1;
            int nearest = -1;
            float best = 999999f;
            for (int i = 0; i < StoreNames.Length; i++)
            {
                float d = Function.Call<float>(Hash.GET_DISTANCE_BETWEEN_COORDS,
                    Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z,
                    StoreX[i], StoreY[i], 30f, true);
                if (d < best) { best = d; nearest = i; }
            }
            return nearest;
        }

        private void ShowStores()
        {
            ResetMenu(Screen.Stores, "МАГАЗИНЫ 24/7");
            for (int i = 0; i < StoreNames.Length; i++)
                _app.Menu.AddItem(StoreNames[i] + " — GPS", PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Открыть ближайший магазин", PhoneIcon.Bawsaq);
            FinishMenu();
        }

        private void HandleStores(int index)
        {
            if (index >= 0 && index < StoreNames.Length)
            {
                _selectedStore = index;
                Function.Call(Hash.SET_NEW_WAYPOINT, StoreX[index], StoreY[index]);
                Notify(StoreNames[index] + " отмечен на GPS.");
                return;
            }
            if (index == StoreNames.Length)
            {
                int nearest = FindNearestStore();
                if (nearest < 0) { Notify("Не удалось определить магазин."); return; }
                float d = Function.Call<float>(Hash.GET_DISTANCE_BETWEEN_COORDS,
                    Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z,
                    StoreX[nearest], StoreY[nearest], 30f, true);
                if (d > 45f)
                {
                    _selectedStore = nearest;
                    Function.Call(Hash.SET_NEW_WAYPOINT, StoreX[nearest], StoreY[nearest]);
                    Notify("Ты далеко от магазина. Маршрут построен к " + StoreNames[nearest] + ".");
                    return;
                }
                _selectedStore = nearest;
                ShowShop();
            }
        }

        private void ShowShop()
        {
            if (_selectedStore < 0 || _selectedStore >= StoreNames.Length) { ShowStores(); return; }
            ResetMenu(Screen.Shop, StoreNames[_selectedStore]);
            _app.Menu.AddItem("Вода — $15", PhoneIcon.Attachment);
            _app.Menu.AddItem("Сэндвич — $45", PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Чипсы — $25", PhoneIcon.Attachment);
            _app.Menu.AddItem("Газировка — $20", PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Кофе — $30", PhoneIcon.Attachment);
            _app.Menu.AddItem("Съесть сэндвич или чипсы", PhoneIcon.Ticked);
            _app.Menu.AddItem("Выпить воду, газировку или кофе", PhoneIcon.Ticked);
            _app.Menu.AddItem("В инвентаре: вода " + _water + " S " + _sandwich + " C " + _chips + " D " + _soda + " CF " + _coffee,
                PhoneIcon.Profile);
            FinishMenu();
        }

        private void HandleShop(int index)
        {
            int[] prices = { 15, 45, 25, 20, 30 };
            if (index >= 0 && index <= 4)
            {
                if (Game.Player.Money < prices[index]) { Notify("Недостаточно наличных."); return; }
                Game.Player.Money -= prices[index];
                if (index == 0) _water++;
                else if (index == 1) _sandwich++;
                else if (index == 2) _chips++;
                else if (index == 3) _soda++;
                else _coffee++;
                _lastTransaction = "Покупка в магазине 24/7 — $" + prices[index];
                SaveData();
                ShowShop();
                Notify("Покупка завершена. Товар добавлен в инвентарь.");
            }
            else if (index == 5)
            {
                if (_sandwich + _chips + _food <= 0) { Notify("В инвентаре нет еды."); return; }
                if (_sandwich > 0) _sandwich--;
                else if (_chips > 0) _chips--;
                else _food--;
                _hunger = Math.Min(100, _hunger + 35);
                _energy = Math.Min(100, _energy + 5);
                SaveData(); ShowShop(); Notify("Ты поел. Уровень голода восстановлен.");
            }
            else if (index == 6)
            {
                if (_water + _soda + _coffee <= 0) { Notify("В инвентаре нет напитков."); return; }
                if (_water > 0) { _water--; _thirst = Math.Min(100, _thirst + 40); }
                else if (_soda > 0) { _soda--; _thirst = Math.Min(100, _thirst + 35); _energy = Math.Min(100, _energy + 5); }
                else { _coffee--; _thirst = Math.Min(100, _thirst + 15); _energy = Math.Min(100, _energy + 20); }
                SaveData(); ShowShop(); Notify("Напиток использован. Потребности восстановлены.");
            }
        }

        private void ShowContacts()
        {
            ResetMenu(Screen.Contacts, "СВЯЗЬ И КОНТАКТЫ");
            _app.Menu.AddItem("Такси Лос-Сантоса — штатная служба GTA", PhoneIcon.GangTaxi);
            _app.Menu.AddItem("Последнее обращение: " + _lastService, PhoneIcon.Call);
            _app.Menu.AddItem("Обращений в городские службы: " + _dispatchRequestCount, PhoneIcon.Checklist);
            _app.Menu.AddItem("NE RP не создаёт SMS и письма в системной почте", PhoneIcon.TextMessage);
            FinishMenu();
        }

        private void HandleContacts(int index)
        {
            if (index == 0)
                Notify("Такси вызывается через штатный контакт GTA. Швецов RP не подменяет службу такси.");
            else if (index == 1)
                Notify(_lastService);
            else if (index == 2)
                Notify("Всего зарегистрировано обращений: " + _dispatchRequestCount + ".");
            else
                Notify("Швецов RP больше не добавляет сообщения в системные SMS и почту телефона.");
        }

        private void ShowServices()
        {
            ResetMenu(Screen.Services, "ГОРОДСКИЕ СЛУЖБЫ");
            _app.Menu.AddItem("Вызвать экстренные службы", PhoneIcon.Call);
            _app.Menu.AddItem("Вызвать механика", PhoneIcon.Bennys);
            _app.Menu.AddItem("Вызвать медика — $1 000", PhoneIcon.Location);
            _app.Menu.AddItem("Оплатить штраф полиции — $500", PhoneIcon.Sniper);
            _app.Menu.AddItem("Информация о городе", PhoneIcon.Checklist);
            _app.Menu.AddItem("Такси — штатная служба GTA", PhoneIcon.GangTaxi);
            _app.Menu.AddItem("Последнее обращение: " + _lastService, PhoneIcon.TextMessage);
            FinishMenu();
        }

        private void HandleServices(int index)
        {
            if (index == 0)
            {
                CallDispatch("Экстренный вызов зарегистрирован в диспетчерской Швецов RP.");
                Notify("Запрос экстренной помощи зарегистрирован.");
            }
            else if (index == 1)
            {
                CallDispatch("Запрошен механик. Ожидай ответа диспетчерской.");
                Notify(_lastService + ". Запрос передан диспетчерской.");
            }
            else if (index == 2)
            {
                if (Game.Player.Money < 1000) { Notify("Медицинская помощь стоит $1 000."); return; }
                Game.Player.Money -= 1000;
                Game.Player.Character.Health = Game.Player.Character.MaxHealth;
                _lastService = "Медицинская помощь оказана";
                CallDispatch("Медицинская помощь оказана.");
                _lastTransaction = "Медицинская помощь $1 000";
                SaveData();
                Notify("Медицинская помощь оказана.");
            }
            else if (index == 3)
            {
                if (Game.Player.WantedLevel <= 0) { Notify("У тебя нет неоплаченных штрафов."); return; }
                if (Game.Player.Money < 500) { Notify("Штраф составляет $500."); return; }
                Game.Player.Money -= 500;
                _lastTransaction = "Оплата штрафа полиции $500";
                _lastService = "Штраф оплачен";
                SaveData();
                Notify("Штраф оплачен. Уровень розыска снизится, когда полиция потеряет тебя из виду.");
            }
            else if (index == 4) Notify("Лос-Сантос: городские службы, транспорт, медицина и полиция.");
            else if (index == 5) Notify("Последнее обращение: " + _lastService);
            else Notify("Такси вызывается через штатный контакт GTA.");
        }

        private void ShowSettings()
        {
            ResetMenu(Screen.Settings, "НАСТРОЙКИ ШВЕЦОВ RP");
            _app.Menu.AddItem("Интерфейс: " + (_hudEnabled ? "ВКЛ" : "ВЫКЛ"), PhoneIcon.Settings1);
            _app.Menu.AddItem("Имя персонажа: " + _characterName, PhoneIcon.Profile);
            _app.Menu.AddItem("Сохранить профиль", PhoneIcon.Save);
            _app.Menu.AddItem("Восстановить потребности до 100", PhoneIcon.Ticked);
            _app.Menu.AddItem("Выйти из Швецов RP на главный экран телефона", PhoneIcon.Save);
            FinishMenu();
        }

        private bool _hudEnabled = true;

        private void ShowRelationships()
        {
            ResetMenu(Screen.Relationships, "ОТНОШЕНИЯ");
            _app.Menu.AddItem("Добавить знакомого", PhoneIcon.Profile);
            for (int i = 0; i < _relationshipCount; i++)
                _app.Menu.AddItem(_relationshipNames[i] + "  |  Доверие " + _relationshipScores[i] + "/100", PhoneIcon.TextMessage);
            _app.Menu.AddItem("Социальный профиль: " + _characterName, PhoneIcon.Checklist);
            FinishMenu();
        }

        private void HandleRelationships(int index)
        {
            if (index == 0)
            {
                if (_relationshipCount >= _relationshipNames.Length) { Notify("Список знакомых заполнен."); return; }
                BeginKeyboard(3);
                return;
            }
            if (index > 0 && index <= _relationshipCount)
            {
                _selectedRelationship = index - 1;
                ShowRelationshipDetail();
                return;
            }
            Notify("Знакомые и уровень доверия сохраняются в профиле.");
        }

        private void ShowRelationshipDetail()
        {
            if (_selectedRelationship < 0 || _selectedRelationship >= _relationshipCount) { ShowRelationships(); return; }
            ResetMenu(Screen.RelationshipDetail, "ОТНОШЕНИЕ");
            _app.Menu.AddItem("Контакт: " + _relationshipNames[_selectedRelationship], PhoneIcon.Profile);
            _app.Menu.AddItem("Доверие: " + _relationshipScores[_selectedRelationship] + "/100", PhoneIcon.Checklist);
            _app.Menu.AddItem("Провести время вместе (+5)", PhoneIcon.Multiplayer);
            _app.Menu.AddItem("Подарить подарок ($100, +10)", PhoneIcon.Save);
            _app.Menu.AddItem("Завершить отношения", PhoneIcon.Gang);
            FinishMenu();
        }

        private void HandleRelationshipDetail(int index)
        {
            if (_selectedRelationship < 0 || _selectedRelationship >= _relationshipCount) { ShowRelationships(); return; }
            if (index == 2)
            {
                _relationshipScores[_selectedRelationship] = Math.Min(100, _relationshipScores[_selectedRelationship] + 5);
                SaveData(); ShowRelationshipDetail(); Notify("Вы провели время вместе. Доверие выросло.");
            }
            else if (index == 3)
            {
                if (Game.Player.Money < 100) { Notify("Подарок стоит $100."); return; }
                Game.Player.Money -= 100;
                _relationshipScores[_selectedRelationship] = Math.Min(100, _relationshipScores[_selectedRelationship] + 10);
                _lastTransaction = "Подарок для " + _relationshipNames[_selectedRelationship] + " $100";
                SaveData(); ShowRelationshipDetail(); Notify("Подарок вручён. Доверие выросло.");
            }
            else if (index == 4)
            {
                for (int i = _selectedRelationship; i < _relationshipCount - 1; i++)
                {
                    _relationshipNames[i] = _relationshipNames[i + 1];
                    _relationshipScores[i] = _relationshipScores[i + 1];
                }
                _relationshipCount--;
                _relationshipNames[_relationshipCount] = null;
                _relationshipScores[_relationshipCount] = 0;
                _selectedRelationship = -1;
                SaveData(); ShowRelationships(); Notify("Контакт удалён.");
            }
            else Notify("Данные об отношениях сохранены.");
        }

        private void ShowCrime()
        {
            ResetMenu(Screen.Crime, "ПРЕСТУПНОСТЬ И БАНДЫ");
            _app.Menu.AddItem("Принадлежность: " + (_gang == "Grove Street Families" ? "Семья Гроув-стрит" : (_gang == "Ballas" ? "Баллас" : (_gang == "Los Santos Vagos" ? "Вагос" : "Без банды"))), PhoneIcon.Gang);
            _app.Menu.AddItem("Вступить в Семью Гроув-стрит", PhoneIcon.Multiplayer);
            _app.Menu.AddItem("Вступить в Баллас", PhoneIcon.Gang);
            _app.Menu.AddItem("Вступить в Вагос", PhoneIcon.Gang);
            _app.Menu.AddItem("Уличная доставка: " + (_crimeRunActive ? "GPS АКТИВЕН" : "Начать нелегальную доставку"), PhoneIcon.Gps);
            _app.Menu.AddItem("Грязные деньги: $" + _dirtyMoney, PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Отмыть $500 грязных денег → $350 на счёт", PhoneIcon.Bawsaq);
            _app.Menu.AddItem("Репутация банды: " + _gangReputation, PhoneIcon.Profile);
            FinishMenu();
        }

        private void HandleCrime(int index)
        {
            if (index >= 1 && index <= 3)
            {
                _gang = index == 1 ? "Семья Гроув-стрит" : (index == 2 ? "Баллас" : "Вагос");
                SaveData();
                ShowCrime();
                Notify("Ты вступил в банду: " + _gang + ".");
            }
            else if (index == 4)
            {
                if (_crimeRunActive) { Notify("Следуй по активному маршруту GPS."); return; }
                int slot = Math.Abs(Game.GameTime / 1000 + 3) % Destinations.GetLength(0);
                _crimeX = Destinations[slot, 0];
                _crimeY = Destinations[slot, 1];
                _crimeZ = Destinations[slot, 2];
                _crimeRunActive = true;
                Function.Call(Hash.SET_NEW_WAYPOINT, (float)_crimeX, (float)_crimeY);
                SaveData();
                ShowCrime();
                Notify("Нелегальная доставка началась. Доберись до точки GPS.");
            }
            else if (index == 6)
            {
                if (_dirtyMoney < 500) { Notify("Нужно $500 грязных денег."); return; }
                _dirtyMoney -= 500;
                _bankBalance += 350;
                _lastTransaction = "Отмыто $500 грязных денег. На счёт зачислено $350.";
                SaveData();
                ShowCrime();
                Notify("Деньги отмыты. Комиссия составила 30%.");
            }
            else if (index == 7) Notify("Репутация банды: " + _gangReputation + ".");
            else Notify("Выбери банду, начни нелегальную доставку или отмой грязные деньги.");
        }

        private void UpdateCrime()
        {
            if (!_crimeRunActive || Game.Player.Character == null || !Game.Player.Character.Exists()) return;
            float distance = Function.Call<float>(Hash.GET_DISTANCE_BETWEEN_COORDS,
                Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z,
                (float)_crimeX, (float)_crimeY, (float)_crimeZ, true);
            if (distance > 30f) return;

            _crimeRunActive = false;
            _dirtyMoney += 600;
            _gangReputation += 5;
            _experience += 15;
            if (_experience >= 100) { _experience -= 100; _level++; }
            if ((Game.GameTime / 1000) % 3 == 0)
            {
                Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, Game.Player.Handle, 1, false);
                Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, Game.Player.Handle, false);
                _stress = Math.Min(100, _stress + 15);
            }
            _lastTransaction = "Нелегальная доставка: +$600 грязными деньгами";
            SaveData();
            Notify("Доставка завершена: +$600 грязными деньгами, +15 опыта.");
        }

        private void HandleSettings(int index)
        {
            if (index == 0) { _hudEnabled = !_hudEnabled; ShowSettings(); Notify("Интерфейс " + (_hudEnabled ? "включён." : "выключен.")); }
            else if (index == 1) Notify("Редактор имени будет доступен в редакторе личности.");
            else if (index == 2) { SaveData(); Notify("Профиль Швецов RP сохранён."); }
            else if (index == 3) { _hunger = 100; _thirst = 100; _energy = 100; _stress = 0; SaveData(); ShowSettings(); Notify("Потребности восстановлены."); }
            else if (index == 4) { SaveData(); _app.RequestClose(); }
        }

        private void UpdateStoryMarkers()
        {
            if (Game.GameTime - _lastStorySweep < 3000) return;
            _lastStorySweep = Game.GameTime;
            // Hide story-character, stranger and mission-only map icons. This does not terminate Rockstar mission scripts.
            int[] sprites = { 76, 78, 79, 86, 88, 89, 112, 120, 123, 124, 149, 205, 206,
                281, 282, 283, 284, 293, 294, 295, 352, 355, 381, 382, 383, 384, 385,
                386, 387, 388, 389, 400 };
            for (int i = 0; i < sprites.Length; i++)
            {
                int blip = Function.Call<int>((Hash)0x1BEDE233E6CD2A1F, sprites[i]);
                while (blip != 0)
                {
                    Function.Call((Hash)0x9029B2F3DA924928, blip, 0);
                    blip = Function.Call<int>((Hash)0x14F96AA50D6FBEA7, sprites[i]);
                }
            }
        }

        private void UpdateNeeds()
        {
            if (_hasRoom)
            {
                int today = Function.Call<int>(Hash.GET_CLOCK_DAY_OF_MONTH);
                if (today != _rentPaidDay)
                {
                    if (Game.Player.Money >= 250)
                    {
                        Game.Player.Money -= 250;
                        _rentPaidDay = today;
                        _lastTransaction = "Ежедневная аренда комнаты $250";
                        SaveData();
                        Notify("Ежедневная аренда оплачена: $250.");
                    }
                    else
                    {
                        _hasRoom = false;
                        Notify("Срок аренды истёк: недостаточно средств.");
                        SaveData();
                    }
                }
            }

            if (Game.GameTime - _lastNeedsTick < 180000) return;
            _lastNeedsTick = Game.GameTime;
            _hunger = Math.Max(0, _hunger - 1);
            _thirst = Math.Max(0, _thirst - 2);
            _energy = Math.Max(0, _energy - 1);
            if (Game.Player.WantedLevel > 0) _stress = Math.Min(100, _stress + 3);
            else _stress = Math.Max(0, _stress - 1);
            if (_hunger == 0 || _thirst == 0) _stress = Math.Min(100, _stress + 2);
        }

        private void UpdateHud()
        {
            if (!_hudEnabled || Game.Player.Character == null || !Game.Player.Character.Exists()) return;
            if (Function.Call<bool>(Hash.IS_PAUSE_MENU_ACTIVE) || Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT)) return;

            int hour = Function.Call<int>(Hash.GET_CLOCK_HOURS);
            int minute = Function.Call<int>(Hash.GET_CLOCK_MINUTES);
            int day = Function.Call<int>(Hash.GET_CLOCK_DAY_OF_MONTH);
            int month = Function.Call<int>(Hash.GET_CLOCK_MONTH);
            string zone = Function.Call<string>(Hash.GET_NAME_OF_ZONE,
                Game.Player.Character.Position.X, Game.Player.Character.Position.Y, Game.Player.Character.Position.Z);
            string area = Game.GetLocalizedString(zone);
            if (string.IsNullOrEmpty(area) || area == "NULL") area = "ЛОС-САНТОС";
            string hud = "ШВЕЦОВ RP  •  " + day.ToString("00") + "/" + month.ToString("00") + "  " +
                hour.ToString("00") + ":" + minute.ToString("00") + "  •  " + area +
                "  •  НАЛИЧНЫЕ $" + Game.Player.Money.ToString("N0", CultureInfo.InvariantCulture) +
                "  •  БАНК $" + _bankBalance.ToString("N0", CultureInfo.InvariantCulture) +
                "  •  ЗДОРОВЬЕ " + Game.Player.Character.Health +
                "  •  УРОВЕНЬ " + _level + "  •  РОЗЫСК " + Game.Player.WantedLevel;

            Function.Call(Hash.DRAW_RECT, 0.5f, 0.947f, 0.94f, 0.092f, 8, 10, 15, 185);
            DrawHudText(hud, 0.5f, 0.912f, 0.245f, 235, 240, 248);
            DrawHudBar(0.285f, 0.963f, _hunger, 245, 165, 65, "ГОЛОД");
            DrawHudBar(0.500f, 0.963f, _thirst, 75, 170, 245, "ЖАЖДА");
            DrawHudBar(0.715f, 0.963f, _energy, 100, 210, 135, "ЭНЕРГИЯ");
        }

        private void DrawHudText(string value, float x, float y, float scale, int r, int g, int b)
        {
            Function.Call(Hash.SET_TEXT_FONT, 0);
            Function.Call(Hash.SET_TEXT_SCALE, 0.0f, scale);
            Function.Call(Hash.SET_TEXT_COLOUR, r, g, b, 240);
            Function.Call(Hash.SET_TEXT_CENTRE, true);
            Function.Call(Hash.SET_TEXT_OUTLINE);
            Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, value);
            Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
        }

        private void DrawHudBar(float x, float y, int value, int r, int g, int b, string label)
        {
            float width = 0.145f;
            float ratio = Math.Max(0.0f, Math.Min(100.0f, value)) / 100.0f;
            Function.Call(Hash.DRAW_RECT, x, y, width, 0.009f, 65, 72, 82, 220);
            if (ratio > 0.0f)
                Function.Call(Hash.DRAW_RECT, x - (width * (1.0f - ratio) / 2.0f), y,
                    width * ratio, 0.009f, r, g, b, 245);
            DrawHudText(label + "  " + value + "%", x, y - 0.019f, 0.19f, 230, 235, 242);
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
                if (!File.Exists(_dataPath)) return;
                foreach (string line in File.ReadAllLines(_dataPath))
                {
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    string key = line.Substring(0, split);
                    string value = line.Substring(split + 1);
                    int n; bool b;
                    if (key == "Name") _characterName = value;
                    else if (key == "FirstName") _firstName = value;
                    else if (key == "LastName") _lastName = value;
                    else if (key == "Age" && int.TryParse(value, out n)) _age = Math.Max(18, Math.Min(65, n));
                    else if (key == "AppearancePreset" && int.TryParse(value, out n)) _appearancePreset = Math.Max(0, Math.Min(4, n));
                    else if (key == "HairStyle" && int.TryParse(value, out n)) _hairStyle = Math.Max(0, n);
                    else if (key == "HairColor" && int.TryParse(value, out n)) _hairColor = Math.Max(0, Math.Min(63, n));
                    else if (key == "EyeColor" && int.TryParse(value, out n)) _eyeColor = Math.Max(0, Math.Min(31, n));
                    else if (key == "OutfitPreset" && int.TryParse(value, out n)) _outfitPreset = Math.Max(0, n);
                    else if (key.StartsWith("Face") && int.TryParse(key.Substring(4), out n) && n >= 0 && n < 20)
                    { float f; if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) _faceFeatures[n] = Math.Max(-1.0f, Math.Min(1.0f, f)); }
                    else if (key == "Health" && int.TryParse(value, out n)) _savedHealth = Math.Max(100, n);
                    else if (key == "Armor" && int.TryParse(value, out n)) _savedArmor = Math.Max(0, Math.Min(100, n));
                    else if (key == "Wanted" && int.TryParse(value, out n)) _savedWanted = Math.Max(0, Math.Min(5, n));
                    else if (key == "InsideHome" && bool.TryParse(value, out b)) _insideHome = b;
                    else if (key == "HomeVehicleStored" && bool.TryParse(value, out b)) _homeVehicleStored = b;
                    else if (key == "HomeVehicleModel" && int.TryParse(value, out n)) _homeVehicleModel = n;
                    else if (key == "HomeVehicleHealth" && int.TryParse(value, out n)) _homeVehicleHealth = n;
                    else if (key == "HomeVehicleHeading") { float f; if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) _homeVehicleHeading = f; }
                    else if (key == "DispatchCount" && int.TryParse(value, out n)) _dispatchRequestCount = Math.Max(0, n);
                    else if (key == "Gender") _gender = value;
                    else if (key == "Nationality") _nationality = value;
                    else if (key == "CharacterCreated" && bool.TryParse(value, out b)) _characterCreated = b;
                    else if (key == "CitizenId" && int.TryParse(value, out n)) _citizenId = Math.Max(0, n);
                    else if (key == "Cash" && int.TryParse(value, out n)) { _cashBalance = Math.Max(0, n); _cashRestorePending = true; }
                    else if (key == "RelationshipCount" && int.TryParse(value, out n)) _relationshipCount = Math.Max(0, Math.Min(_relationshipNames.Length, n));
                    else if (key.StartsWith("RelName") && int.TryParse(key.Substring(7), out n) && n >= 0 && n < _relationshipNames.Length) _relationshipNames[n] = value;
                    else if (key.StartsWith("RelScore") && int.TryParse(key.Substring(8), out n) && n >= 0 && n < _relationshipScores.Length && int.TryParse(value, out _relationshipScores[n])) _relationshipScores[n] = Clamp(_relationshipScores[n]);
                    else if (key == "SavedX" && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _savedX)) { }
                    else if (key == "SavedY" && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _savedY)) { }
                    else if (key == "SavedZ" && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _savedZ)) { }
                    else if (key == "Level" && int.TryParse(value, out n)) _level = Math.Max(1, n);
                    else if (key == "XP" && int.TryParse(value, out n)) _experience = Math.Max(0, n);
                    else if (key == "Bank" && int.TryParse(value, out n)) _bankBalance = Math.Max(0, n);
                    else if (key == "Dirty" && int.TryParse(value, out n)) _dirtyMoney = Math.Max(0, n);
                    else if (key == "Job") _job = value;
                    else if (key == "LastTransaction") _lastTransaction = value;
                    else if (key == "Hunger" && int.TryParse(value, out n)) _hunger = Clamp(n);
                    else if (key == "Thirst" && int.TryParse(value, out n)) _thirst = Clamp(n);
                    else if (key == "Energy" && int.TryParse(value, out n)) _energy = Clamp(n);
                    else if (key == "Stress" && int.TryParse(value, out n)) _stress = Clamp(n);
                    else if (key == "Water" && int.TryParse(value, out n)) _water = Math.Max(0, n);
                    else if (key == "Food" && int.TryParse(value, out n)) _food = Math.Max(0, n);
                    else if (key == "Soda" && int.TryParse(value, out n)) _soda = Math.Max(0, n);
                    else if (key == "Chips" && int.TryParse(value, out n)) _chips = Math.Max(0, n);
                    else if (key == "Sandwich" && int.TryParse(value, out n)) _sandwich = Math.Max(0, n);
                    else if (key == "Coffee" && int.TryParse(value, out n)) _coffee = Math.Max(0, n);
                    else if (key == "HasHome" && bool.TryParse(value, out b)) _hasHome = b;
                    else if (key == "HasRoom" && bool.TryParse(value, out b)) _hasRoom = b;
                    else if (key == "HasVehicle" && bool.TryParse(value, out b)) _hasVehicle = b;
                    else if (key == "License" && bool.TryParse(value, out b)) _driversLicense = b;
                    else if (key == "Vehicle") _vehicleName = value;
                    else if (key == "Gang") _gang = value;
                    else if (key == "GangRep" && int.TryParse(value, out n)) _gangReputation = Math.Max(0, n);
                    else if (key == "CrimeActive" && bool.TryParse(value, out b)) _crimeRunActive = b;
                    else if (key == "CrimeX" && int.TryParse(value, out n)) _crimeX = n;
                    else if (key == "CrimeY" && int.TryParse(value, out n)) _crimeY = n;
                    else if (key == "CrimeZ" && int.TryParse(value, out n)) _crimeZ = n;
                    else if (key == "RentDay" && int.TryParse(value, out n)) _rentPaidDay = n;
                    else if (key == "Hud" && bool.TryParse(value, out b)) _hudEnabled = b;
                }
                _shiftActive = false;
                // Restore saved identity even when VPORT already loaded the same model.
                _spawnPending = _characterCreated;
                if (_characterCreated) _cashRestorePending = true;
            }
            catch (Exception ex) { Log("LOAD-ERROR: " + ex.Message); }
        }

        private static int Clamp(int value) { return Math.Max(0, Math.Min(100, value)); }

        private int StableCitizenId()
        {
            unchecked
            {
                string identity = (_firstName ?? "") + "|" + (_lastName ?? "") + "|" + _age + "|" + _gender;
                int hash = 17;
                for (int i = 0; i < identity.Length; i++)
                    hash = hash * 31 + identity[i];
                return Math.Abs(hash % 1000000);
            }
        }

        private void CallDispatch(string message)
        {
            _lastService = message;
            _dispatchRequestCount++;
            SaveData();
            Log("LOCAL DISPATCH REQUEST: " + message);
        }

        private void SaveData()
        {
            try
            {
                if (_characterCreated && !_spawnPending && Game.Player.Character != null && Game.Player.Character.Exists())
                {
                    _savedX = Game.Player.Character.Position.X;
                    _savedY = Game.Player.Character.Position.Y;
                    _savedZ = Game.Player.Character.Position.Z;
                    _cashBalance = Game.Player.Money;
                    _savedHealth = Game.Player.Character.Health;
                    _savedArmor = Function.Call<int>((Hash)0x9483AF821605B1D8, Game.Player.Character.Handle);
                    _savedWanted = Game.Player.WantedLevel;
                }
                string[] lines =
                {
                    "Name=" + _characterName, "FirstName=" + _firstName, "LastName=" + _lastName,
                    "Age=" + _age, "Gender=" + _gender, "Nationality=" + _nationality,
                    "AppearancePreset=" + _appearancePreset,
                    "HairStyle=" + _hairStyle, "HairColor=" + _hairColor, "EyeColor=" + _eyeColor,
                    "OutfitPreset=" + _outfitPreset,
                    "Face0=" + _faceFeatures[0].ToString(CultureInfo.InvariantCulture),
                    "Face1=" + _faceFeatures[1].ToString(CultureInfo.InvariantCulture),
                    "Face2=" + _faceFeatures[2].ToString(CultureInfo.InvariantCulture),
                    "Face3=" + _faceFeatures[3].ToString(CultureInfo.InvariantCulture),
                    "Face4=" + _faceFeatures[4].ToString(CultureInfo.InvariantCulture),
                    "Face5=" + _faceFeatures[5].ToString(CultureInfo.InvariantCulture),
                    "Face6=" + _faceFeatures[6].ToString(CultureInfo.InvariantCulture),
                    "Face7=" + _faceFeatures[7].ToString(CultureInfo.InvariantCulture),
                    "Face8=" + _faceFeatures[8].ToString(CultureInfo.InvariantCulture),
                    "Face9=" + _faceFeatures[9].ToString(CultureInfo.InvariantCulture),
                    "Face10=" + _faceFeatures[10].ToString(CultureInfo.InvariantCulture),
                    "Face11=" + _faceFeatures[11].ToString(CultureInfo.InvariantCulture),
                    "Face12=" + _faceFeatures[12].ToString(CultureInfo.InvariantCulture),
                    "Face13=" + _faceFeatures[13].ToString(CultureInfo.InvariantCulture),
                    "Face14=" + _faceFeatures[14].ToString(CultureInfo.InvariantCulture),
                    "Face15=" + _faceFeatures[15].ToString(CultureInfo.InvariantCulture),
                    "Face16=" + _faceFeatures[16].ToString(CultureInfo.InvariantCulture),
                    "Face17=" + _faceFeatures[17].ToString(CultureInfo.InvariantCulture),
                    "Face18=" + _faceFeatures[18].ToString(CultureInfo.InvariantCulture),
                    "Face19=" + _faceFeatures[19].ToString(CultureInfo.InvariantCulture),
                    "Health=" + _savedHealth, "Armor=" + _savedArmor, "Wanted=" + _savedWanted,
                    "InsideHome=" + _insideHome, "HomeVehicleStored=" + _homeVehicleStored,
                    "HomeVehicleModel=" + _homeVehicleModel, "HomeVehicleHealth=" + _homeVehicleHealth,
                    "HomeVehicleHeading=" + _homeVehicleHeading.ToString(CultureInfo.InvariantCulture),
                    "DispatchCount=" + _dispatchRequestCount,
                    "CharacterCreated=" + _characterCreated, "CitizenId=" + _citizenId,
                    "Cash=" + _cashBalance,
                    "SavedX=" + _savedX.ToString(CultureInfo.InvariantCulture),
                    "SavedY=" + _savedY.ToString(CultureInfo.InvariantCulture),
                    "SavedZ=" + _savedZ.ToString(CultureInfo.InvariantCulture),
                    "RelationshipCount=" + _relationshipCount,
                    "RelName0=" + (_relationshipNames[0] ?? ""), "RelScore0=" + _relationshipScores[0],
                    "RelName1=" + (_relationshipNames[1] ?? ""), "RelScore1=" + _relationshipScores[1],
                    "RelName2=" + (_relationshipNames[2] ?? ""), "RelScore2=" + _relationshipScores[2],
                    "RelName3=" + (_relationshipNames[3] ?? ""), "RelScore3=" + _relationshipScores[3],
                    "RelName4=" + (_relationshipNames[4] ?? ""), "RelScore4=" + _relationshipScores[4],
                    "Level=" + _level, "XP=" + _experience,
                    "Bank=" + _bankBalance, "Dirty=" + _dirtyMoney, "Job=" + _job,
                    "LastTransaction=" + _lastTransaction, "Hunger=" + _hunger,
                    "Thirst=" + _thirst, "Energy=" + _energy, "Stress=" + _stress,
                    "Water=" + _water, "Food=" + _food, "Soda=" + _soda,
                    "Chips=" + _chips, "Sandwich=" + _sandwich, "Coffee=" + _coffee, "HasHome=" + _hasHome,
                    "HasRoom=" + _hasRoom, "HasVehicle=" + _hasVehicle,
                    "License=" + _driversLicense, "Vehicle=" + _vehicleName,
                    "RentDay=" + _rentPaidDay, "Hud=" + _hudEnabled, "Gang=" + _gang,
                    "GangRep=" + _gangReputation, "CrimeActive=" + _crimeRunActive,
                    "CrimeX=" + _crimeX, "CrimeY=" + _crimeY, "CrimeZ=" + _crimeZ
                };
                File.WriteAllLines(_dataPath, lines);
            }
            catch (Exception ex) { Log("SAVE-ERROR: " + ex.Message); }
        }

        private void OnAborted(object sender, EventArgs e)
        {
            try
            {
                SaveData();
                appHome.Shutdown();
                Log("SHUTDOWN: NE RP profile saved.");
            }
            catch (Exception ex) { Log("SHUTDOWN-ERROR: " + ex); }
        }

        private void Log(string message)
        {
            try { File.AppendAllText(_logPath, DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine); }
            catch { }
        }
    }
}