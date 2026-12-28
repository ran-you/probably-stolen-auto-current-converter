// Auto Current Converter - a Probably Stolen mod.
// Before the end-of-day panel opens (after clicking the bedroll / sleeping from the map),
// turn every current converter ON or OFF depending on whether its host machine will
// actually do work tonight, so the nightly "current converter" service only charges for
// machines that need power.
//
// Written in C# 5 so it can be compiled with the .NET Framework csc.exe.

using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;

namespace AutoCurrentConverter
{
    public enum Decision { Leave, On, Off }

    public class AutoCurrentConverterMod : IMod
    {
        public const string MOD_ID = "auto_current_converter";
        public const string LOG = "[AutoCurrentConverter] ";

        // Dropdown choices are shown in the game's language. The config file stores the displayed
        // text, so every known spelling (Chinese, English, and the bilingual text of earlier
        // builds) maps back to one language-neutral id, and the stored text is rewritten in the
        // current language whenever the entries are (re)defined.
        public const string ID_IF_LOADED = "if_loaded";
        public const string ID_LEAVE = "leave";
        public const string ID_OFF = "off";
        public const string ID_ON = "on";
        private static readonly string[] ChoiceIds = new string[] { ID_IF_LOADED, ID_LEAVE, ID_OFF, ID_ON };
        private static readonly string[] ChoiceZh = new string[] { "有内容就开", "不动", "关", "开" };
        private static readonly string[] ChoiceEn = new string[] { "On when loaded", "Leave as is", "Off", "On" };
        private static readonly string[] ChoiceOldBilingual = new string[] { "有内容就开 / On when loaded", "不动 / Leave as is", "关 / Off", "开 / On" };

        private static bool definedOnce;
        private static bool definedChinese;

        // F4: free in the game and among popular Workshop mods (survey 2026-11-16: F5 Client Demand
        // Highlight, F6 Smart Inventory Arrange, F7 Storage Appearance / Vanilla Machine Animations,
        // F1/F3/F10/F11 used by a few others; F8/F9 are the game's dev console/menu, F12 Steam screenshots).
        public const KeyCode DEFAULT_HOTKEY = KeyCode.F4;
        public const string HOTKEY_PREF = "auto_current_converter.hotkey_v2";
        public static KeyCode Hotkey = DEFAULT_HOTKEY;

        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<bool> CountPendingJobs;
        public static ConfigEntry<string> UpkeepMode;
        public static ConfigEntry<string> DealMakerMode;
        public static ConfigEntry<string> ProjectorMode;
        public static ConfigEntry<string> AlarmMode;
        public static ConfigEntry<string> PerennialMode;
        public static ConfigEntry<string> HypertechTurboMode;
        public static ConfigEntry<bool> MisplacedOff;
        public static ConfigEntry<bool> BrokenOff;

        private GameObject hotkeyObject;

        public static bool IsChinese()
        {
            try
            {
                string code = LocHelper.GetCurrentLocaleCode();
                return code != null && code.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static Func<string> T(string zh, string en)
        {
            return delegate { return IsChinese() ? zh : en; };
        }

        public static string Display(string id, bool zh)
        {
            int i = Array.IndexOf(ChoiceIds, id);
            if (i < 0) i = 1;
            return zh ? ChoiceZh[i] : ChoiceEn[i];
        }

        public static string ToId(string text)
        {
            if (text == null) return null;
            string t = text.Trim();
            for (int i = 0; i < ChoiceIds.Length; i++)
            {
                if (string.Equals(t, ChoiceZh[i], StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, ChoiceEn[i], StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, ChoiceOldBilingual[i], StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, ChoiceIds[i], StringComparison.OrdinalIgnoreCase))
                {
                    return ChoiceIds[i];
                }
            }
            return null;
        }

        public static string ChoiceId(ConfigEntry<string> entry, string fallback)
        {
            string id = entry == null ? null : ToId(entry.Value);
            return id ?? fallback;
        }

        // Must not read the game language: mods load before the main menu applies the player's saved
        // language, and reading it that early starts the localization system ahead of the game.
        public void Init(ModManifest manifest)
        {
        }

        private static bool languageReady;
        private static int readyFrames;

        // Called every frame until the game itself has finished setting up its language.
        // Only then are the settings defined and language changes followed.
        public static void TryFinishSetup()
        {
            if (languageReady)
            {
                return;
            }
            if (MainMenuUIController.Instance == null && EmporiumEntry.Instance == null)
            {
                return;
            }
            if (!LocalizationSettings.HasSettings || !LocalizationSettings.InitializationOperation.IsDone || !LocalizationSettings.SelectedLocaleAsync.IsDone)
            {
                readyFrames = 0;
                return;
            }
            // The main menu switches to the saved language right after initialization; let it go first.
            if (++readyFrames < 30)
            {
                return;
            }
            FinishSetup();
        }

        public static void FinishSetup()
        {
            if (languageReady)
            {
                return;
            }
            languageReady = true;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            EnsureLanguage();
            Debug.Log(LOG + "settings ready, language " + LocHelper.GetCurrentLocaleCode());
        }

        // Re-defines the entries when the game language differs from the one they were built in,
        // so section headers and dropdown options follow the game language. Call before the panel opens.
        public static void EnsureLanguage()
        {
            bool zh = IsChinese();
            if (!definedOnce || zh != definedChinese)
            {
                DefineAll(zh);
            }
        }

        private static ConfigEntry<string> DefineChoice(ModConfig cfg, string key, string defaultId, string[] ids, string section, bool zh, Func<string> label, Func<string> tooltip)
        {
            string[] shown = new string[ids.Length];
            for (int i = 0; i < ids.Length; i++) shown[i] = Display(ids[i], zh);
            ConfigEntry<string> entry = cfg.Define(key, Display(defaultId, zh), section, label, shown, tooltip);
            // Rewrite a value saved in another language (or by an earlier build) in this language,
            // otherwise the dropdown would show the first option and Apply would overwrite the setting.
            string id = ToId(entry.Value);
            if (id == null || Array.IndexOf(ids, id) < 0) id = defaultId;
            string want = Display(id, zh);
            if (entry.Value != want) entry.Set(want);
            return entry;
        }

        private static void DefineAll(bool zh)
        {
            definedOnce = true;
            definedChinese = zh;
            ModConfig cfg = ModConfig.For(MOD_ID);
            string general = zh ? "常规" : "General";
            string production = zh ? "加工类机器" : "Production machines";
            string upkeep = zh ? "维持型机器" : "Upkeep machines";
            string other = zh ? "其他机器" : "Other machines";
            string[] offLeave = new string[] { ID_OFF, ID_LEAVE };
            string[] leaveOffOn = new string[] { ID_LEAVE, ID_OFF, ID_ON };

            Enabled = cfg.Define("enabled", true, general,
                T("启用：睡前自动开关电流转换器", "Enabled: auto-switch Current Converters before sleeping"),
                T("点击睡袋后、营业结束界面弹出前检查所有电流转换器。", "Runs after you click the Sleeping Bag, before the End of Day panel opens."));
            MisplacedOff = cfg.Define("misplaced_off", true, general,
                T("关闭放错格子或多余的电流转换器", "Turn off misplaced or extra Current Converters"),
                T("电流转换器不在机器的电源格里时只收费不供电。", "A Current Converter outside the machine's power slot is billed but never supplies power."));
            BrokenOff = cfg.Define("broken_off", true, general,
                T("关闭损坏机器上的电流转换器", "Turn off Current Converters on broken machines"),
                T("损坏的机器不工作，但仍会被收电费。", "Broken machines do nothing but are still billed."));

            CountPendingJobs = cfg.Define("count_pending_jobs", true, production,
                T("材料已备好、今晚会自动开工的也算“需要工作”", "Count jobs that will auto-start tonight as work"),
                T("3D打印机、密码解序器、DNA编辑器、水培系统（一年生作物）空闲但条件齐全时，游戏会在当晚开工。",
                  "The 3D Printer, Cryptographic Desequencer, DNA Manipulator and Hydroponic System (annual crops) start a new job tonight when everything is loaded."));

            UpkeepMode = DefineChoice(cfg, "upkeep_mode", ID_IF_LOADED, new string[] { ID_IF_LOADED, ID_LEAVE, ID_OFF }, upkeep, zh,
                T("冰箱、循环水养殖系统、自动售货机、自动售水机、催陈器", "Fridge, RAS, Vending Machine, Vending Fountain, AgeWell"),
                T("“有内容就开”：冰箱有可冷藏物、循环水养殖系统有活的养殖物、售货机有货、售水机有水、催陈器有可陈化的酒时开，否则关。注意：循环水养殖系统断电约3晚养殖物会死亡。",
                  "\"On when loaded\": on if the Fridge has chillables, the RAS has livestock, the Vending Machine / Fountain has stock, or the AgeWell has ageable wine. Warning: unpowered aquaculture livestock die in about 3 nights."));

            DealMakerMode = DefineChoice(cfg, "deal_maker_mode", ID_OFF, offLeave, other, zh,
                T("谈判专家（夜里从不用电）", "Deal Maker (never uses power at night)"),
                T("谈判专家（Deal Maker）只在白天接待顾客时用电，夜里开着只会白交电费。白天要用时需手动打开。",
                  "Only draws power during the day; leaving it on at night just costs money. Turn it back on to use it."));
            ProjectorMode = DefineChoice(cfg, "projector_mode", ID_LEAVE, leaveOffOn, other, zh,
                T("幻影投影仪（次日吸引力加成）", "Mirage Projector (next-day attractiveness)"), null);
            AlarmMode = DefineChoice(cfg, "alarm_mode", ID_LEAVE, leaveOffOn, other, zh,
                T("警报系统（当晚防盗）", "Alarm System (burglary protection tonight)"), null);
            PerennialMode = DefineChoice(cfg, "perennial_mode", ID_LEAVE, leaveOffOn, other, zh,
                T("水培系统：多年生作物", "Hydroponic System: perennial crops"), null);
            HypertechTurboMode = DefineChoice(cfg, "hypertech_turbo_mode", ID_LEAVE, leaveOffOn, other, zh,
                T("超科技涡轮增压器（无上限充能）", "Hypertech Turbo Booster (charges without a cap)"), null);
        }

        private static void OnLocaleChanged(UnityEngine.Localization.Locale locale)
        {
            try
            {
                EnsureLanguage();
            }
            catch (Exception e)
            {
                Debug.LogWarning(LOG + "language refresh failed: " + e.Message);
            }
        }

        private static void OnGameLoaded()
        {
            FinishSetup();
            OnLocaleChanged(null);
        }

        public void OnEnable()
        {
            ModHook.OnModConfigApplied += OnConfigApplied;
            ModHook.OnGameLoadedInit += OnGameLoaded;

            // The hotkey lives in the game's own Options > key bindings, which refuses keys that
            // another bind already uses.
            Hotkey = (KeyCode)PlayerPrefs.GetInt(HOTKEY_PREF, (int)DEFAULT_HOTKEY);
            ModHelper.AddGameOptionKeyBind(MOD_ID, ModHelper.OPTION_SECTION_KEYBIND, "open_menu",
                T("打开自动电流转换器设置", "Open Auto Current Converter settings"),
                // (Options > Key Binds / 选项 > 按键绑定)
                delegate { return Hotkey; },
                delegate(KeyCode k) { Hotkey = k; PlayerPrefs.SetInt(HOTKEY_PREF, (int)k); PlayerPrefs.Save(); });

            hotkeyObject = new GameObject("AutoCurrentConverterHotkey");
            UnityEngine.Object.DontDestroyOnLoad(hotkeyObject);
            hotkeyObject.AddComponent<HotkeyListener>();
            Debug.Log(LOG + "enabled, menu hotkey " + Hotkey);
        }

        public void OnDisable()
        {
            ModHook.OnModConfigApplied -= OnConfigApplied;
            ModHook.OnGameLoadedInit -= OnGameLoaded;
            if (languageReady)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                languageReady = false;
                readyFrames = 0;
            }
            ModHelper.RemoveGameOptions(MOD_ID);
            if (hotkeyObject != null)
            {
                UnityEngine.Object.Destroy(hotkeyObject);
                hotkeyObject = null;
            }
        }

        private static void OnConfigApplied(string modId)
        {
            if (modId != MOD_ID)
            {
                return;
            }
            // If the end-of-day panel is open while settings change, re-run the check and rebuild
            // the panel so the displayed converter cost matches the new switches.
            EndOfDayUIManager panel = EndOfDayUIManager.Instance;
            if (panel != null && panel.IsOpen)
            {
                ConverterSwitcher.Run();
                panel.InitUI();
            }
        }
    }

    // Runs right before the end-of-day panel opens. Both the bedroll (StoreBedroll.OnClick) and
    // sleeping from the map (MapUIManager.Sleep) go through EndOfDayUIManager.OpenUI, whose
    // InitUI() then recomputes the converter service cost from the converters' ON state.
    [HarmonyPatch(typeof(EndOfDayUIManager), "OpenUI")]
    public static class EndOfDayOpenPatch
    {
        public static void Prefix()
        {
            ConverterSwitcher.Run();
        }
    }

    public static class ConverterSwitcher
    {
        public static void Run()
        {
            AutoCurrentConverterMod.FinishSetup();
            if (AutoCurrentConverterMod.Enabled != null && !AutoCurrentConverterMod.Enabled.Value)
            {
                return;
            }
            try
            {
                if (PlayerStore.Instance == null)
                {
                    return;
                }
                int turnedOn = 0;
                int turnedOff = 0;
                List<string> lines = new List<string>();
                foreach (GameItem item in PlayerStore.Instance.FindAllItem())
                {
                    if (!CurrentConverterHelper.IsCurrentConverter(item) || item.IsTag("ITEM_BEHIND_LOCK_TAG"))
                    {
                        continue;
                    }
                    GameItem host = CurrentConverterHelper.GetHostMachine(item);
                    if (host == null)
                    {
                        continue; // not inside a billed machine: costs nothing tonight
                    }
                    string reason;
                    Decision d;
                    try
                    {
                        d = Decide(item, host, out reason);
                    }
                    catch (Exception e)
                    {
                        d = Decision.Leave;
                        reason = "error: " + e.Message;
                    }
                    bool wasOn = CurrentConverterHelper.IsOn(item);
                    if (d == Decision.On && !wasOn)
                    {
                        CurrentConverterHelper.SetOn(item, true);
                        host.Validate();
                        turnedOn++;
                    }
                    else if (d == Decision.Off && wasOn)
                    {
                        CurrentConverterHelper.SetOn(item, false);
                        host.Validate();
                        turnedOff++;
                    }
                    lines.Add(host.identifier + ": " + d + (wasOn ? " (was on)" : " (was off)") + " - " + reason);
                }
                Debug.Log(AutoCurrentConverterMod.LOG + "checked " + lines.Count + " converter(s), turned on " + turnedOn + ", turned off " + turnedOff + "\n  " + string.Join("\n  ", lines.ToArray()));
            }
            catch (Exception e)
            {
                Debug.LogError(AutoCurrentConverterMod.LOG + "check failed: " + e);
            }
        }

        private static Decision FromChoice(ConfigEntry<string> entry, Decision whenOn)
        {
            string v = AutoCurrentConverterMod.ChoiceId(entry, AutoCurrentConverterMod.ID_LEAVE);
            if (v == AutoCurrentConverterMod.ID_OFF) return Decision.Off;
            if (v == AutoCurrentConverterMod.ID_ON) return whenOn;
            return Decision.Leave;
        }

        private static bool Pending()
        {
            return AutoCurrentConverterMod.CountPendingJobs == null || AutoCurrentConverterMod.CountPendingJobs.Value;
        }

        private static Decision Bool(bool needsPower)
        {
            return needsPower ? Decision.On : Decision.Off;
        }

        private static GameItem SlotItem(GameItem machine, int index)
        {
            GameSlotInventory slot = MachineHelper.GetBodyStorage(machine, index) as GameSlotInventory;
            return slot == null ? null : slot.childItem;
        }

        private static GameInventory Inv(GameItem machine, int index)
        {
            return MachineHelper.GetBodyStorage(machine, index) as GameInventory;
        }

        public static Decision Decide(GameItem converter, GameItem host, out string reason)
        {
            // A converter only powers the machine from the power slot (body storage 0).
            GameSlotInventory batterySlot = MachineHelper.GetBatterySlot(host);
            if (batterySlot != null && batterySlot.childItem != converter)
            {
                reason = "not in the power slot (billed, never used)";
                return (AutoCurrentConverterMod.MisplacedOff == null || AutoCurrentConverterMod.MisplacedOff.Value) ? Decision.Off : Decision.Leave;
            }
            if (host.IsTag("BROKEN_MACHINE_TAG"))
            {
                reason = "machine is broken";
                return (AutoCurrentConverterMod.BrokenOff == null || AutoCurrentConverterMod.BrokenOff.Value) ? Decision.Off : Decision.Leave;
            }

            string id = host.identifier ?? "";
            switch (id)
            {
                case "printer": return Printer(host, out reason);
                case "desequencer": return Desequencer(host, out reason);
                case "plant_dna_manipulator": return DnaManipulator(host, out reason);
                case "hydroponic": return Hydroponic(host, out reason);
                case "furnace": return Furnace(host, out reason);
                case "evaporator":
                    {
                        bool can = MachineEvaporator.CanEvaporateContainer(SlotItem(host, 2));
                        reason = can ? "container has liquid to evaporate" : "nothing to evaporate";
                        return Bool(can);
                    }
                case "water_purifier": return Purifier(host, out reason);
                case "moisture_farm":
                    {
                        GameItem bottle = SlotItem(host, 2);
                        bool can = bottle != null && WaterHelper.GetFreeCapacity(bottle) > 0;
                        reason = can ? "bottle not full" : (bottle == null ? "no bottle" : "bottle full");
                        return Bool(can);
                    }
                case "turbo_booster_adv":
                    {
                        int charge = host.GetTagReadonly("CURRENT_CHARGE_TAG").GetInt();
                        reason = "charge " + charge + "/15";
                        return Bool(charge < 15);
                    }
                case "turbo_booster_hypertech":
                    reason = "hypertech turbo setting";
                    return FromChoice(AutoCurrentConverterMod.HypertechTurboMode, Decision.On);
                case "fridge":
                case "ras":
                case "vending_machine":
                case "vending_fountain":
                case "wine_rack":
                    return Upkeep(id, host, out reason);
                case "deal_maker":
                    reason = "deal maker never draws power at night";
                    return FromChoice(AutoCurrentConverterMod.DealMakerMode, Decision.On);
                case "mirage_projector":
                    reason = "projector setting";
                    return FromChoice(AutoCurrentConverterMod.ProjectorMode, Decision.On);
                case "security_alarm":
                    reason = "alarm setting";
                    return FromChoice(AutoCurrentConverterMod.AlarmMode, Decision.On);
                default:
                    reason = "unknown machine, left as is";
                    return Decision.Leave;
            }
        }

        // MachinePrinter: 0 power, 1 module, 2 input, 3 chip, 4 output.
        private static Decision Printer(GameItem m, out string reason)
        {
            string state = MachineProgressHelper.GetMachineState(m);
            if (state == "STATE_WORKING")
            {
                reason = "printing in progress";
                return Decision.On;
            }
            GameItem chip = SlotItem(m, 3);
            GameInventory input = Inv(m, 2);
            if (chip == null || input == null)
            {
                reason = "idle, no chip";
                return Decision.Off;
            }
            MachinePrinter.SyncModuleTags(m, MachineHelper.GetModuleInv(m));
            bool ready = chip.IsTag("PROGRESS_ITEM_TAG") && MachineProgressHelper.HasRequiredAdditionalItems(chip, input.childItems) && MachineProgressHelper.CanStart(chip, m);
            if (!ready)
            {
                reason = "idle, materials incomplete";
                return Decision.Off;
            }
            reason = "idle, will auto-start tonight";
            return Bool(Pending());
        }

        // MachineDesequencer: 2 chip, 3 input card, 4 output.
        private static Decision Desequencer(GameItem m, out string reason)
        {
            string state = m.GetTagReadonly("DESEQUENCER_STATE_TAG").GetString();
            GameItem output = SlotItem(m, 4);
            if (state == "STATE_DESEQUENCING")
            {
                if (output != null)
                {
                    reason = "in progress but output slot occupied (stalled)";
                    return Decision.Off;
                }
                reason = "desequencing in progress";
                return Decision.On;
            }
            GameItem chip = SlotItem(m, 2);
            GameItem card = SlotItem(m, 3);
            if (card != null && chip != null && CanWriteOn(card, chip) && output == null)
            {
                reason = "idle, will auto-start tonight";
                return Bool(Pending());
            }
            reason = "idle";
            return Decision.Off;
        }

        // Mirrors MachineDesequencer.CanWriteOn: a hacked keycard only takes chips that open a known lock.
        private static bool CanWriteOn(GameItem card, GameItem chip)
        {
            if (HackedKeycardHelper.IsHackedKeycard(card))
            {
                return HackedKeycardHelper.GetKeycardLockId(chip.GetTagReadonly("DESEQUENCER_TARGET_ID_TAG").GetString()) != null;
            }
            return card.IsGameItemType("ACCESS_CARD");
        }

        private static Decision DnaManipulator(GameItem m, out string reason)
        {
            string state = MachineProgressHelper.GetMachineState(m);
            if (state == "STATE_WORKING")
            {
                reason = "operation in progress";
                return Decision.On;
            }
            MachineDnaManipulator.OperationPlan plan = MachineDnaManipulator.PlanOperation(m);
            if (plan != null && string.IsNullOrEmpty(plan.blockedReason))
            {
                reason = "idle, will auto-start tonight";
                return Bool(Pending());
            }
            reason = "idle";
            return Decision.Off;
        }

        // MachineHydroponic: 2 water, 3 seed, 4 output.
        private static Decision Hydroponic(GameItem m, out string reason)
        {
            GameItem seed = SlotItem(m, 3);
            if (seed == null)
            {
                reason = "no seed";
                return Decision.Off;
            }
            GameItem water = SlotItem(m, 2);
            bool canWater = water != null && WaterHelper.GetCurrentCapacityML(water) >= HydroponicHelper.GetWaterUsePerCycle(seed);
            if (!canWater)
            {
                reason = "not enough water, cannot grow";
                return Decision.Off;
            }
            if (HydroponicHelper.IsPerennial(seed))
            {
                reason = "perennial crop setting";
                return FromChoice(AutoCurrentConverterMod.PerennialMode, Decision.On);
            }
            if (MachineProgressHelper.GetMachineState(m) == "STATE_WORKING")
            {
                reason = "growing";
                return Decision.On;
            }
            reason = "seed planted, will start growing tonight";
            return Bool(Pending());
        }

        // MachineFurnace: 1 module, 2 input, 3 output. One batch per night.
        private static Decision Furnace(GameItem m, out string reason)
        {
            GameInventory input = Inv(m, 2);
            GameInventory module = Inv(m, 1);
            if (input == null)
            {
                reason = "no input";
                return Decision.Off;
            }
            // Packed material (Scrap Compactor) counts by the units it holds, as in MachineFurnace.
            List<GameItem> items = GraphUtils.FindAllChildrenType<GameItem>(input, delegate(GameItem i) { return true; });
            int ores = MaterialCompactorHelper.CountUnits(items, "scrap_metal") + MaterialCompactorHelper.CountUnits(items, "common_ore");
            bool blast = module != null && GraphUtils.FindChildType<GameItem>(module, delegate(GameItem i) { return i.identifier == "furnace_module_blast"; }) != null;
            bool junkModule = module != null && GraphUtils.FindChildType<GameItem>(module, delegate(GameItem i) { return i.identifier == "furnace_module_junk"; }) != null;
            int need = blast ? 3 : 2;
            if (ores >= need)
            {
                reason = "enough ore/scrap for a batch";
                return Decision.On;
            }
            if (junkModule)
            {
                if (MaterialCompactorHelper.CountUnits(items, "junk") >= 6)
                {
                    reason = "enough junk for a batch";
                    return Decision.On;
                }
            }
            reason = "not enough material";
            return Decision.Off;
        }

        // MachinePurifier: 2 container. Mirrors PurifyContainer / RemoveLargestFirst: power is only
        // drawn when something is actually removed.
        private static Decision Purifier(GameItem m, out string reason)
        {
            GameItem c = SlotItem(m, 2);
            if (c == null || WaterHelper.IsEmpty(c) || !c.IsTag("LIQUID_CONTAINER_TAG"))
            {
                reason = "no water to purify";
                return Decision.Off;
            }
            int total = WaterHelper.GetTotalVolume(c);
            int water = c.GetTagReadonly(Liquid.GetCurrentPartFromId("water")).GetInt();
            if (total <= 0 || water <= 0)
            {
                reason = "no water to purify";
                return Decision.Off;
            }
            int cap = MachinePurifier.GetMaxPurityCap(MachineryHelper.GetCurrentQualityBonus(m));
            long removable = (long)total - water - (long)total * (10000 - cap) / 10000;
            bool hasContaminant = false;
            foreach (Liquid l in Liquid.Liquids)
            {
                if (l.identifier != "water" && l.canBeRemovedByPurifier && c.GetTagReadonly(l.currentPart).GetInt() > 0)
                {
                    hasContaminant = true;
                    break;
                }
            }
            bool can = removable > 0 && hasContaminant;
            reason = can ? "water can still be purified" : "already at max purity";
            return Bool(can);
        }

        private static Decision Upkeep(string id, GameItem m, out string reason)
        {
            string mode = AutoCurrentConverterMod.ChoiceId(AutoCurrentConverterMod.UpkeepMode, AutoCurrentConverterMod.ID_IF_LOADED);
            if (mode == AutoCurrentConverterMod.ID_LEAVE)
            {
                reason = "upkeep setting: leave";
                return Decision.Leave;
            }
            if (mode == AutoCurrentConverterMod.ID_OFF)
            {
                reason = "upkeep setting: off";
                return Decision.Off;
            }
            bool loaded = false;
            switch (id)
            {
                case "fridge":
                    {
                        GameInventory chill = MachineFridge.GetChillZone(m);
                        GameInventory freeze = MachineFridge.GetFreezeZone(m);
                        if (chill != null)
                        {
                            foreach (GameItem i in chill.childItems)
                            {
                                if (MachineFridge.IsChillable(i) || MachineFridge.IsSpirit(i)) { loaded = true; break; }
                            }
                        }
                        if (!loaded && freeze != null)
                        {
                            foreach (GameItem i in freeze.childItems)
                            {
                                if (MachineFridge.IsChillable(i) || MachineFridge.IsSpirit(i) || MachineFridge.IsFreezable(i)) { loaded = true; break; }
                            }
                        }
                        reason = loaded ? "has items to keep cold" : "nothing to keep cold";
                        break;
                    }
                case "ras":
                    loaded = MachineRAS.IsWorthRunning(m);
                    reason = loaded ? "has water and livestock" : "no livestock";
                    break;
                case "vending_machine":
                    {
                        GameInventory stock = VendingMachineHelper.GetVendingInventory(m);
                        loaded = stock != null && stock.childItems.Count != 0;
                        reason = loaded ? "has stock to sell" : "empty";
                        break;
                    }
                case "vending_fountain":
                    {
                        for (int idx = 1; idx <= 3 && !loaded; idx++)
                        {
                            GameSlotInventory slot = MachineHelper.GetBodyStorage(m, idx) as GameSlotInventory;
                            if (slot == null) continue;
                            GameItem src = slot.childItem;
                            // A moisture farm / purifier used as a source may be refilled tonight
                            // before the fountain sells, so count it while it holds a bottle.
                            if (src != null && (src.identifier == "moisture_farm" || src.identifier == "water_purifier") && SlotItem(src, 2) != null)
                            {
                                loaded = true;
                            }
                            else if (!VendingFountainHelper.IsSourceEmpty(slot))
                            {
                                loaded = true;
                            }
                        }
                        reason = loaded ? "has water to sell" : "all sources empty";
                        break;
                    }
                case "wine_rack":
                    {
                        GameInventory rack = Inv(m, 2);
                        loaded = rack != null && GraphUtils.FindAllChildrenType<GameItem>(rack, delegate(GameItem w) { return MachineWineRack.CanAgeWine(w); }).Count > 0;
                        reason = loaded ? "has wine to age" : "no ageable wine";
                        break;
                    }
                default:
                    reason = "";
                    break;
            }
            return Bool(loaded);
        }
    }

    // Opens / closes the game's own mod-configuration window with a hotkey, anywhere in game.
    public class HotkeyListener : MonoBehaviour
    {
        private void Update()
        {
            try
            {
                AutoCurrentConverterMod.TryFinishSetup();
                KeyCode key = AutoCurrentConverterMod.Hotkey;
                if (key == KeyCode.None || !Input.GetKeyDown(key) || KeyBindHelper.SuppressHotkeys || IsTyping())
                {
                    return;
                }
                // Plain key only, so Ctrl/Alt/Shift + key combos of other mods are not stolen.
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                    Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) ||
                    Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                {
                    return;
                }
                Toggle();
            }
            catch (Exception e)
            {
                Debug.LogWarning(AutoCurrentConverterMod.LOG + "hotkey error: " + e.Message);
            }
        }

        private static bool IsTyping()
        {
            EventSystem es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null)
            {
                return false;
            }
            GameObject go = es.currentSelectedGameObject;
            return go.GetComponent<TMPro.TMP_InputField>() != null || go.GetComponent<UnityEngine.UI.InputField>() != null;
        }

        private static void Toggle()
        {
            CustomUIManager ui = CustomUIManager.Instance;
            if (ui == null)
            {
                return;
            }
            string windowId = ModConfigWindow.WINDOW_ID_PREFIX + AutoCurrentConverterMod.MOD_ID;
            if (ui.IsOpen(windowId))
            {
                ui.CloseWindow(windowId);
                return;
            }
            LoadedMod self = null;
            foreach (LoadedMod m in ModLoader.Mods)
            {
                if (m.Manifest != null && m.Manifest.ID == AutoCurrentConverterMod.MOD_ID)
                {
                    self = m;
                    break;
                }
            }
            if (self != null)
            {
                AutoCurrentConverterMod.EnsureLanguage();
                ModConfigWindow.Open(self);
            }
        }
    }
}
