using System;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace NineSolsAssist.Runtime
{
    public static class RuntimeConfig
    {
        private const float MinSpeed = 0.05f;
        private const float MaxSpeed = 3.0f;
        private const float UnityFixedDeltaTime = 0.02f;
        private const int DefaultJinAmount = 99999;
        private const int MaxJinAmount = 999999999;
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("NineSolsAssist.Runtime");

        private static bool _loaded;
        private static bool _speedEnabled = true;
        private static float _speedMultiplier = 0.5f;
        private static bool _infinitePipe = true;
        private static bool _jinEnabled = true;
        private static int _jinAmount = DefaultJinAmount;
        private static KeyCode _reloadKey = KeyCode.Backslash;
        private static float _nextStatusAt;

        public static bool InfinitePipe
        {
            get
            {
                EnsureLoaded();
                return _infinitePipe;
            }
        }

        public static float CurrentSpeedMultiplier
        {
            get
            {
                EnsureLoaded();
                return _speedEnabled ? _speedMultiplier : 1.0f;
            }
        }

        public static bool InfiniteJin
        {
            get
            {
                EnsureLoaded();
                return _jinEnabled;
            }
        }

        public static int JinAmount
        {
            get
            {
                EnsureLoaded();
                return _jinAmount;
            }
        }

        public static float ApplySpeed(float value)
        {
            return value * CurrentSpeedMultiplier;
        }

        public static bool OverrideCanDrink(bool original, int maxValue)
        {
            return InfinitePipe && maxValue > 0 ? true : original;
        }

        public static int OverrideDrinkTimesLeft(int original, int maxValue)
        {
            return InfinitePipe && maxValue > 0 ? maxValue : original;
        }

        public static int OverrideJinInt(int original)
        {
            return InfiniteJin ? JinAmount : original;
        }

        public static bool OverrideJinHasEnough(bool original)
        {
            return InfiniteJin ? true : original;
        }

        public static void Tick()
        {
            EnsureLoaded();
            if (Input.GetKeyDown(_reloadKey))
            {
                LoadSettings(log: true);
            }

            float speed = CurrentSpeedMultiplier;
            if (Time.timeScale > 0.001f || speed >= 0.999f)
            {
                Time.timeScale = speed;
            }

            Time.fixedDeltaTime = UnityFixedDeltaTime * Math.Max(speed, MinSpeed);
            LogStatusOccasionally();
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
            {
                return;
            }

            LoadSettings(log: true);
            _loaded = true;
        }

        private static void LoadSettings(bool log)
        {
            string path = Path.Combine(Paths.ConfigPath, "NineSolsAssist.json");
            if (!File.Exists(path))
            {
                if (log)
                {
                    Log.LogWarning($"Config file not found: {path}. Using defaults.");
                }

                return;
            }

            try
            {
                string text = File.ReadAllText(path);
                _speedEnabled = ReadBool(text, "SpeedEnabled", _speedEnabled);
                _speedMultiplier = Clamp(ReadFloat(text, "SpeedMultiplier", _speedMultiplier), MinSpeed, MaxSpeed);
                _infinitePipe = ReadBool(text, "InfinitePipe", _infinitePipe);
                _jinEnabled = ReadBool(text, "JinEnabled", _jinEnabled);
                _jinAmount = Clamp(ReadInt(text, "JinAmount", _jinAmount), 0, MaxJinAmount);
                _reloadKey = ParseKeyCode(ReadString(text, "ReloadKey", _reloadKey.ToString()), KeyCode.Backslash);

                if (log)
                {
                    Log.LogInfo($"Settings loaded: speedEnabled={_speedEnabled}, speedMultiplier={_speedMultiplier:0.###}, infinitePipe={_infinitePipe}, jinEnabled={_jinEnabled}, jinAmount={_jinAmount}, reloadKey={_reloadKey}");
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"Failed to reload NineSolsAssist.json. Keeping previous settings. {ex}");
            }
        }

        private static void LogStatusOccasionally()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextStatusAt)
            {
                return;
            }

            _nextStatusAt = now + 10f;
            Log.LogInfo($"Runtime tick: timeScale={Time.timeScale:0.###}, fixedDelta={Time.fixedDeltaTime:0.####}, speed={CurrentSpeedMultiplier:0.###}, infinitePipe={InfinitePipe}, jinEnabled={InfiniteJin}, jinAmount={JinAmount}");
        }

        private static bool ReadBool(string text, string key, bool fallback)
        {
            string raw = ReadRawValue(text, key);
            if (raw == null)
            {
                return fallback;
            }

            if (raw.StartsWith("true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (raw.StartsWith("false", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return fallback;
        }

        private static float ReadFloat(string text, string key, float fallback)
        {
            string raw = ReadRawValue(text, key);
            if (raw == null)
            {
                return fallback;
            }

            int end = 0;
            while (end < raw.Length && "0123456789+-.eE".IndexOf(raw[end]) >= 0)
            {
                end++;
            }

            if (end == 0 || !float.TryParse(raw.Substring(0, end), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            {
                return fallback;
            }

            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }

            return value;
        }

        private static int ReadInt(string text, string key, int fallback)
        {
            string raw = ReadRawValue(text, key);
            if (raw == null)
            {
                return fallback;
            }

            int end = 0;
            while (end < raw.Length && "0123456789+-".IndexOf(raw[end]) >= 0)
            {
                end++;
            }

            return end == 0 || !int.TryParse(raw.Substring(0, end), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? fallback
                : value;
        }

        private static string ReadString(string text, string key, string fallback)
        {
            string raw = ReadRawValue(text, key);
            if (raw == null || !raw.StartsWith("\"", StringComparison.Ordinal))
            {
                return fallback;
            }

            int end = raw.IndexOf('"', 1);
            return end <= 1 ? fallback : raw.Substring(1, end - 1);
        }

        private static string ReadRawValue(string text, string key)
        {
            int keyIndex = text.IndexOf("\"" + key + "\"", StringComparison.OrdinalIgnoreCase);
            if (keyIndex < 0)
            {
                return null;
            }

            int colon = text.IndexOf(':', keyIndex);
            if (colon < 0)
            {
                return null;
            }

            int start = colon + 1;
            while (start < text.Length && char.IsWhiteSpace(text[start]))
            {
                start++;
            }

            return start >= text.Length ? null : text.Substring(start);
        }

        private static KeyCode ParseKeyCode(string value, KeyCode fallback)
        {
            return Enum.TryParse(value, ignoreCase: true, out KeyCode keyCode) ? keyCode : fallback;
        }

        private static float Clamp(float value, float min, float max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }
    }
}
