#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Globalization;
using UnityEngine;
using Covenant.Climate;
using Covenant.Integration;

namespace Covenant.UI
{
    // Uses the same authoritative state as world lighting, NPCs and saving.
    internal sealed class WorldDeveloperPanel
    {
        const double SecondsPerDay = 86400d;
        private QuestWorldClock clock;
        private ClimateDirector climate;
        private string hour = "", minute = "", multiplier = "", status = "";

        public void Open()
        {
            clock = UnityEngine.Object.FindFirstObjectByType<QuestWorldClock>();
            climate = UnityEngine.Object.FindFirstObjectByType<ClimateDirector>();
            status = "";
            if (clock != null)
            {
                var time = TimeSpan.FromSeconds(clock.WorldSeconds % SecondsPerDay);
                hour = time.Hours.ToString("00");
                minute = time.Minutes.ToString("00");
                multiplier = clock.Multiplier.ToString("G", CultureInfo.InvariantCulture);
            }
        }

        public void Draw()
        {
            GUILayout.Label("Developer panel", new GUIStyle(GUI.skin.label){fontSize=24});
            GUILayout.Space(8);
            DrawClock();
            GUILayout.Space(12);
            DrawWeather();
            GUILayout.Space(8);
            GUILayout.Label(status, new GUIStyle(GUI.skin.label){wordWrap=true});
        }

        private void DrawClock()
        {
            GUILayout.Label("Game clock");
            if (clock == null)
            {
                GUILayout.Label("World clock unavailable");
                return;
            }

            double now = clock.WorldSeconds;
            var time = TimeSpan.FromSeconds(now % SecondsPerDay);
            GUILayout.Label($"Day {Math.Floor(now / SecondsPerDay) + 1:0}  {time:hh\\:mm}");
            GUILayout.BeginHorizontal();
            hour = GUILayout.TextField(hour, 2, GUILayout.Width(45));
            GUILayout.Label(":");
            minute = GUILayout.TextField(minute, 2, GUILayout.Width(45));
            if (GUILayout.Button("Set time")) SetTime();
            GUILayout.EndHorizontal();
            GUILayout.Label("Moves forward to the next selected time.");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Clock speed: {clock.Multiplier:G}×");
            multiplier = GUILayout.TextField(multiplier, 12, GUILayout.Width(85));
            if (GUILayout.Button("Set speed")) SetMultiplier();
            GUILayout.EndHorizontal();
            GUILayout.Label("0× freezes automatic time; 1× is real time.");
        }

        private void SetMultiplier()
        {
            if (!float.TryParse(multiplier, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ||
                !clock.TrySetMultiplier(value))
            {
                status = $"Enter a multiplier from 0 to {QuestWorldClock.MaximumDeveloperMultiplier:0}.";
                return;
            }
            multiplier = clock.Multiplier.ToString("G", CultureInfo.InvariantCulture);
            status = $"Clock speed set to {clock.Multiplier:G}×.";
        }

        private void SetTime()
        {
            if (!int.TryParse(hour, out int h) || h < 0 || h > 23 ||
                !int.TryParse(minute, out int m) || m < 0 || m > 59)
            {
                status = "Enter a time from 00:00 to 23:59.";
                return;
            }

            double now = clock.WorldSeconds;
            double elapsedToday = now % SecondsPerDay;
            double requested = h * 3600d + m * 60d;
            // Setting the current minute must not unexpectedly advance an entire day.
            if (Math.Floor(elapsedToday / 60d) == h * 60 + m)
            {
                status = "Clock already at the selected minute.";
                return;
            }

            double delta = requested - elapsedToday;
            if (delta < 0) delta += SecondsPerDay;
            clock.AdvanceWorld(delta);
            status = $"Clock set to {h:00}:{m:00}.";
        }

        private void DrawWeather()
        {
            GUILayout.Label("Weather");
            if (climate == null || !climate.isActiveAndEnabled)
                climate = UnityEngine.Object.FindFirstObjectByType<ClimateDirector>();
            if (climate == null || !climate.isActiveAndEnabled)
            {
                GUILayout.Label("Climate controller unavailable");
                return;
            }

            WeatherState weather = climate.Current;
            bool manual = climate.TryGetOverride(out WeatherState forced);
            string selected = manual ? DescribeWeather(forced) : "Auto";

            GUILayout.Label($"Mode: {(manual ? "Manual" : "Automatic")} | Selected: {selected}");
            GUILayout.Label($"Active: {DescribeWeather(weather)} | {weather.Temperature:0.0} °C");
            GUILayout.Label($"Cloud {weather.CloudCover:P0} | Wind {weather.WindSpeed:0.0} | Intensity {weather.Intensity:P0}");
            GUILayout.BeginHorizontal();
            if (WeatherButton("Clear", selected)) SetWeather(Precipitation.None, .05f, 0, "Clear");
            if (WeatherButton("Overcast", selected)) SetWeather(Precipitation.None, .95f, 0, "Overcast");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (WeatherButton("Rain", selected)) SetWeather(Precipitation.Rain, .95f, .8f, "Rain");
            if (WeatherButton("Snow", selected)) SetWeather(Precipitation.Snow, .9f, .75f, "Snow");
            GUILayout.EndHorizontal();
            if (WeatherButton("Auto", selected))
            {
                climate.ClearOverride(true);
                status = "Automatic climate restored.";
            }
            GUILayout.Label("Manual weather stays active until Auto is selected.");
        }

        private static string DescribeWeather(WeatherState weather)
        {
            if (weather.Precipitation != Precipitation.None)
                return weather.Precipitation.ToString();
            if (weather.CloudCover >= .65f) return "Overcast";
            return weather.CloudCover <= .25f ? "Clear" : "Partly cloudy";
        }

        private static bool WeatherButton(string label, string selected)
        {
            bool active = label == selected;
            Color previous = GUI.backgroundColor;
            if (active) GUI.backgroundColor = new Color(.35f, .8f, 1f);
            bool clicked = GUILayout.Button(active ? "✓ " + label : label);
            GUI.backgroundColor = previous;
            return clicked;
        }

        private void SetWeather(Precipitation precipitation, float cloud, float intensity, string label)
        {
            var weather = climate.Current;
            weather.Precipitation = precipitation;
            weather.CloudCover = cloud;
            weather.Intensity = intensity;
            if (precipitation == Precipitation.Snow) weather.Temperature = Mathf.Min(weather.Temperature, -1f);
            if (precipitation == Precipitation.Rain) weather.Temperature = Mathf.Max(weather.Temperature, 1f);
            status = climate.Force(weather)
                ? label + " applied. Select Auto to restore automatic climate."
                : "Climate controller could not apply the override.";
        }
    }
}
#endif
