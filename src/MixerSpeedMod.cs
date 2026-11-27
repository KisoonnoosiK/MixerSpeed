// MixerSpeed - configurable mixing time for Schedule I mixing stations
// Copyright (C) 2026 Kisoon
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

// MixerSpeed — configurable mixing time for Mixing Station (Mk1) and Mixing Station Mk2.
// Schedule I (IL2CPP). Settings are MelonLoader preferences (category "MixerSpeed"), so they appear as
// proper controls in Mod Manager & Phone App, and are stored in UserData\MelonPreferences.cfg.
//
// How it works: the game stores mix time as whole in-game minutes per item, so fractions can't be set there.
// Instead MixerSpeed leaves the game's numbers alone and advances each running batch's progress counter
// faster (or slower). 1 = normal, 0.5 = half the time, 0 = done on the next in-game minute.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using MelonLoader;
using MelonLoader.Preferences;
using MelonLoader.Utils;
using UnityEngine;
using Il2CppScheduleOne.ObjectScripts;

[assembly: MelonInfo(typeof(MixerSpeed.MixerSpeedMod), "MixerSpeed", "2.0.0", "Kisoon")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace MixerSpeed
{
    public sealed class MixerSpeedMod : MelonMod
    {
        private const double MaxScale = 10.0;

        // Per-mixer tracking of the batch in progress.
        private sealed class Track
        {
            public IntPtr Operation;   // which batch we're tracking
            public int LastWritten;    // CurrentMixTime as we last left it
            public double Elapsed;     // real in-game minutes this batch has been running (scaled start)
        }

        private MelonPreferences_Entry<bool> enabledPref;
        private MelonPreferences_Entry<float> mixTimePref;
        private bool enabled = true;
        private double scale = 1.0;

        private readonly List<MixingStation> stations = new List<MixingStation>();
        private readonly Dictionary<IntPtr, Track> tracks = new Dictionary<IntPtr, Track>();
        private float nextScan, nextTick;

        public override void OnInitializeMelon()
        {
            var cat = MelonPreferences.CreateCategory("MixerSpeed", "MixerSpeed");
            enabledPref = cat.CreateEntry("Enabled", true, "Enabled",
                "Turn MixerSpeed on or off. Off = normal mixing speed.", false, false, null);
            mixTimePref = cat.CreateEntry("MixTime", 1.0f, "Mix time",
                "Fraction of the normal mixing time, for both Mixing Station and Mk2. " +
                "1 = normal, 0.5 = half the time, 0.25 = a quarter, 0 = instant (next in-game minute). Max 10 (slower).",
                false, false, new ValueRange<float>(0f, (float)MaxScale));

            ImportOldJson();
            ReadPrefs(true);
        }

        // ---------- settings ----------

        private void ReadPrefs(bool log)
        {
            bool e = enabledPref.Value;
            double sc = Clamp(mixTimePref.Value);
            if (e == enabled && Math.Abs(sc - scale) < 1e-6 && !log) return;
            enabled = e; scale = sc;
            tracks.Clear();   // re-anchor running batches so the change applies smoothly from now on
            MelonLogger.Msg(enabled
                ? "Mix time x" + scale.ToString("0.###", CultureInfo.InvariantCulture) + " (Mk1 and Mk2)."
                : "Disabled (normal mixing speed).");
        }

        private static double Clamp(double v) => double.IsNaN(v) ? 1.0 : Math.Max(0.0, Math.Min(MaxScale, v));

        // One-time carry-over from the old MixerSpeed.json (v1.x). The file is renamed afterwards.
        private void ImportOldJson()
        {
            try
            {
                string path = Path.Combine(MelonEnvironment.UserDataDirectory, "MixerSpeed.json");
                if (!File.Exists(path)) return;
                string json = File.ReadAllText(path);
                var m = Regex.Match(json, "\"Mk1MixTime\"\\s*:\\s*([0-9]*\\.?[0-9]+)");
                if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                    && Math.Abs(mixTimePref.Value - 1.0f) < 1e-6)
                    mixTimePref.Value = (float)Clamp(v);
                var en = Regex.Match(json, "\"Enabled\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
                if (en.Success && en.Groups[1].Value.Equals("false", StringComparison.OrdinalIgnoreCase)) enabledPref.Value = false;
                MelonPreferences.Save();
                File.Move(path, path + ".imported", true);
                MelonLogger.Msg("Moved settings from MixerSpeed.json into MelonPreferences (old file kept as MixerSpeed.json.imported).");
            }
            catch (Exception e) { MelonLogger.Warning("Couldn't import old MixerSpeed.json: " + e.Message); }
        }

        // ---------- main loop ----------

        public override void OnUpdate()
        {
            float now = Time.realtimeSinceStartup;
            ReadPrefs(false);   // picks up changes from Mod Manager / the phone app immediately
            if (!enabled) return;

            try
            {
                if (now >= nextScan) { nextScan = now + 3f; FindStations(); }
                if (now >= nextTick) { nextTick = now + 0.1f; Tick(); }
            }
            catch (Exception e) { MelonLogger.Error("MixerSpeed error: " + e); nextScan = nextTick = now + 30f; }
        }

        private void FindStations()
        {
            stations.Clear();
            var live = new HashSet<IntPtr>();
            foreach (var s in UnityEngine.Object.FindObjectsOfType<MixingStation>(true))
            {
                if (s == null) continue;
                stations.Add(s);
                live.Add(s.Pointer);
            }
            var gone = new List<IntPtr>();
            foreach (var k in tracks.Keys) if (!live.Contains(k)) gone.Add(k);
            foreach (var k in gone) tracks.Remove(k);
        }

        private void Tick()
        {
            for (int i = 0; i < stations.Count; i++)
            {
                var s = stations[i];
                if (s == null || s.WasCollected) continue;

                var op = s.CurrentMixOperation;
                if (op == null) { tracks.Remove(s.Pointer); continue; }

                int total = s.GetMixTimeForCurrentOperation();
                int current = s.CurrentMixTime;

                // Once a batch has reached (or passed) its end time, it's finished: never touch it again,
                // so a completed batch can't be pushed back and completed a second time.
                if (total <= 0 || current >= total || s.IsMixingDone) { tracks.Remove(s.Pointer); continue; }
                if (Math.Abs(scale - 1.0) < 1e-6) { tracks.Remove(s.Pointer); continue; }   // normal speed: hands off

                // Never move the counter onto the end time ourselves: stop one short and let the game
                // take the final step, so its normal completion runs.
                int cap = total - 1;
                if (current >= cap) continue;

                if (!tracks.TryGetValue(s.Pointer, out var t) || t.Operation != op.Pointer || current < t.LastWritten)
                {
                    // New batch, or first time we see this one: continue from where it is now.
                    t = new Track { Operation = op.Pointer, LastWritten = current, Elapsed = current * scale };
                    tracks[s.Pointer] = t;
                }

                // The game adds 1 to CurrentMixTime per in-game minute; count those real minutes.
                t.Elapsed += current - t.LastWritten;

                int target = scale <= 0 ? cap : (int)Math.Floor(t.Elapsed / scale + 1e-9);
                if (target > cap) target = cap;
                if (target != current) s.CurrentMixTime = target;
                t.LastWritten = target;
            }
        }
    }
}
