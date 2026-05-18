using System;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace NineSolsAssist
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [DefaultExecutionOrder(10000)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.abhik.ninesols.assist";
        public const string PluginName = "Nine Sols Assist";
        public const string PluginVersion = "0.1.0";

        private const float MinSpeed = 0.05f;
        private const float MaxSpeed = 3.0f;
        private const KeyCode DefaultReloadKey = KeyCode.Backslash;
        private const float UnityFixedDeltaTime = 0.02f;

        private static Plugin _instance;
        private static readonly FieldInfo PotionCurrentValueField =
            typeof(PotionContainer).GetField("_currentValue", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly ModSettings _defaults = ModSettings.Default();
        private ModSettings _settings;
        private Harmony _harmony;
        private bool _harmonyPatchesApplied;
        private string _settingsPath;
        private DateTime _settingsLastWriteUtc;
        private KeyCode _reloadKey = DefaultReloadKey;
        private float _statusLogAt;
        private int _timeScalePatchCalls;
        private int _drinkTimesPatchCalls;
        private int _consumePatchCalls;
        private int _canDrinkPatchCalls;

        internal static bool InfinitePipeEnabled
        {
            get { return _instance != null && _instance._settings.InfinitePipe; }
        }

        internal static float CurrentSpeedMultiplier
        {
            get
            {
                if (_instance == null || !_instance._settings.SpeedEnabled)
                {
                    return 1.0f;
                }

                return Mathf.Clamp(_instance._settings.SpeedMultiplier, MinSpeed, MaxSpeed);
            }
        }

        private void Awake()
        {
            _instance = this;
            _settings = _defaults.Clone();
            _settingsPath = Path.Combine(Paths.ConfigPath, "NineSolsAssist.json");

            EnsureSettingsFile();
            LoadSettings();
            ApplyHarmonyPatches();

            Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
            Logger.LogInfo($"JSON config: {_settingsPath}");
        }

        private void OnDestroy()
        {
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
                _harmony = null;
            }

            TimePauseManager.GlobalSimulationSpeed = 1.0f;
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = UnityFixedDeltaTime;

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            TickFromGameLoop("Plugin.Update");

            if (Input.GetKeyDown(_reloadKey))
            {
                LoadSettings();
            }
        }

        private void LateUpdate()
        {
            TickFromGameLoop("Plugin.LateUpdate");
        }

        internal static void TickFromGameLoop(string source)
        {
            if (_instance == null)
            {
                return;
            }

            _instance.ApplySpeed();
            _instance.RefillPipeIfEnabled();
            _instance.LogStatusOccasionally(source);
        }

        private void ApplyHarmonyPatches()
        {
            try
            {
                _harmony = new Harmony(PluginGuid);
                _harmony.PatchAll(typeof(Plugin).Assembly);
                _harmonyPatchesApplied = true;
                Logger.LogInfo("Harmony patches applied.");
            }
            catch (Exception ex)
            {
                _harmonyPatchesApplied = false;
                Logger.LogError($"Harmony patches failed; using fallback logic only. {ex}");
            }
        }

        private void ApplySpeed()
        {
            float speed = CurrentSpeedMultiplier;
            TimePauseManager.GlobalSimulationSpeed = speed;

            if (Time.timeScale > 0.001f || speed >= 0.999f)
            {
                Time.timeScale = speed;
            }

            Time.fixedDeltaTime = UnityFixedDeltaTime * Mathf.Max(speed, MinSpeed);
        }

        private void RefillPipeIfEnabled()
        {
            if (!_settings.InfinitePipe)
            {
                return;
            }

            PotionContainer[] potions = FindObjectsOfType<PotionContainer>();
            for (int i = 0; i < potions.Length; i++)
            {
                ForceRefillPotion(potions[i]);
            }
        }

        internal static void ForceRefillPotion(PotionContainer potion)
        {
            if (potion == null)
            {
                return;
            }

            int maxValue = potion.maxValue;
            if (maxValue <= 0)
            {
                return;
            }

            potion.GainFull();
            PotionCurrentValueField?.SetValue(potion, (float)maxValue);
        }

        internal static PotionContainer CurrentPotion
        {
            get
            {
                try
                {
                    return Player.i?.potion;
                }
                catch
                {
                    return null;
                }
            }
        }

        internal static bool PipeIsUnlocked(PotionContainer container)
        {
            try
            {
                return container != null
                    && container.SmokeAbility.IsActivated;
            }
            catch (Exception ex)
            {
                _instance?.Logger.LogDebug($"Could not check pipe unlock state: {ex}");
                return false;
            }
        }

        internal static void CountTimeScalePatch()
        {
            if (_instance != null)
            {
                _instance._timeScalePatchCalls++;
            }
        }

        internal static void CountDrinkTimesPatch()
        {
            if (_instance != null)
            {
                _instance._drinkTimesPatchCalls++;
            }
        }

        internal static void CountConsumePatch()
        {
            if (_instance != null)
            {
                _instance._consumePatchCalls++;
            }
        }

        internal static void CountCanDrinkPatch()
        {
            if (_instance != null)
            {
                _instance._canDrinkPatchCalls++;
            }
        }

        private void LogStatusOccasionally(string source)
        {
            float now = Time.realtimeSinceStartup;
            if (now < _statusLogAt)
            {
                return;
            }

            _statusLogAt = now + 5f;
            PotionContainer potion = CurrentPotion;
            string potionStatus = potion == null
                ? "potion=null"
                : $"potion={potion.DrinkTimesLeft}/{potion.maxValue}";

            Logger.LogInfo(
                $"Runtime status from {source}: timeScale={Time.timeScale:0.###}, fixedDelta={Time.fixedDeltaTime:0.####}, speed={CurrentSpeedMultiplier:0.###}, {potionStatus}, harmony={_harmonyPatchesApplied}, patches=time:{_timeScalePatchCalls}/drink:{_drinkTimesPatchCalls}/consume:{_consumePatchCalls}/can:{_canDrinkPatchCalls}");
        }

        private void EnsureSettingsFile()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath));
            if (File.Exists(_settingsPath))
            {
                return;
            }

            File.WriteAllText(_settingsPath, JsonConvert.SerializeObject(_defaults, Formatting.Indented));
            _settingsLastWriteUtc = File.GetLastWriteTimeUtc(_settingsPath);
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(_settingsPath))
                {
                    Logger.LogWarning("JSON config was deleted; recreating defaults.");
                    EnsureSettingsFile();
                }

                string json = File.ReadAllText(_settingsPath);
                ModSettings loaded = JsonConvert.DeserializeObject<ModSettings>(json) ?? _defaults.Clone();
                _settings = Sanitize(loaded);
                _reloadKey = ParseKeyCode(_settings.ReloadKey, DefaultReloadKey);
                _settingsLastWriteUtc = File.GetLastWriteTimeUtc(_settingsPath);

                Logger.LogInfo(
                    $"Settings loaded: speedEnabled={_settings.SpeedEnabled}, speedMultiplier={_settings.SpeedMultiplier:0.###}, infinitePipe={_settings.InfinitePipe}, reloadKey={_reloadKey}");
            }
            catch (Exception ex)
            {
                Logger.LogError($"Failed to read JSON config; keeping previous settings. {ex}");
            }
        }

        private ModSettings Sanitize(ModSettings loaded)
        {
            if (float.IsNaN(loaded.SpeedMultiplier) || float.IsInfinity(loaded.SpeedMultiplier))
            {
                loaded.SpeedMultiplier = _defaults.SpeedMultiplier;
            }

            loaded.SpeedMultiplier = Mathf.Clamp(loaded.SpeedMultiplier, MinSpeed, MaxSpeed);
            if (string.IsNullOrWhiteSpace(loaded.ReloadKey))
            {
                loaded.ReloadKey = _defaults.ReloadKey;
            }

            return loaded;
        }

        private static KeyCode ParseKeyCode(string value, KeyCode fallback)
        {
            if (Enum.TryParse(value, ignoreCase: true, out KeyCode keyCode))
            {
                return keyCode;
            }

            return fallback;
        }
    }

    public sealed class ModSettings
    {
        public bool SpeedEnabled { get; set; }

        public float SpeedMultiplier { get; set; }

        public bool InfinitePipe { get; set; }

        public string ReloadKey { get; set; }

        public static ModSettings Default()
        {
            return new ModSettings
            {
                SpeedEnabled = true,
                SpeedMultiplier = 0.5f,
                InfinitePipe = true,
                ReloadKey = "Backslash"
            };
        }

        public ModSettings Clone()
        {
            return new ModSettings
            {
                SpeedEnabled = SpeedEnabled,
                SpeedMultiplier = SpeedMultiplier,
                InfinitePipe = InfinitePipe,
                ReloadKey = ReloadKey
            };
        }
    }

    [HarmonyPatch(typeof(RCGTime), nameof(RCGTime.SetTimeScaleUnsafe))]
    internal static class RcgTimeSetTimeScaleUnsafePatch
    {
        private static void Prefix(ref float value)
        {
            Plugin.CountTimeScalePatch();
            value *= Plugin.CurrentSpeedMultiplier;
        }
    }

    [HarmonyPatch(typeof(TimePauseManager), "Update")]
    internal static class TimePauseManagerUpdatePatch
    {
        private static void Postfix()
        {
            Plugin.TickFromGameLoop("TimePauseManager.Update");
        }
    }

    [HarmonyPatch(typeof(GameCore), "Update")]
    internal static class GameCoreUpdatePatch
    {
        private static void Postfix()
        {
            Plugin.TickFromGameLoop("GameCore.Update");
        }
    }

    [HarmonyPatch(typeof(PotionContainer), "get_CanDrink")]
    internal static class PotionContainerCanDrinkPatch
    {
        private static void Postfix(PotionContainer __instance, ref bool __result)
        {
            Plugin.CountCanDrinkPatch();
            if (__result || !Plugin.InfinitePipeEnabled)
            {
                return;
            }

            if (__instance != null && __instance.maxValue > 0)
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(PotionContainer), nameof(PotionContainer.ConsumeAndGetHealAmount))]
    internal static class PotionContainerConsumePatch
    {
        private static void Postfix(PotionContainer __instance)
        {
            Plugin.CountConsumePatch();
            if (Plugin.InfinitePipeEnabled)
            {
                Plugin.ForceRefillPotion(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(PotionContainer), "get_DrinkTimesLeft")]
    internal static class PotionContainerDrinkTimesLeftPatch
    {
        private static void Postfix(PotionContainer __instance, ref int __result)
        {
            Plugin.CountDrinkTimesPatch();
            if (Plugin.InfinitePipeEnabled && __instance != null && __instance.maxValue > 0)
            {
                __result = __instance.maxValue;
            }
        }
    }

}
