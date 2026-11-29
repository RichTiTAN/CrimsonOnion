/*
 * CrimsonOnion - A GUI client that runs multiple Tor instances and load-balances them.
 * Copyright (C) 2026 RichTiTAN
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using CrimsonOnion.Models;
using Newtonsoft.Json.Linq;

namespace CrimsonOnion.Services
{
    public static class DpiBypass
    {
        public const string Light = "light";

        public const string Balanced = "balanced";

        public const string Strong = "strong";

        public static readonly string[] Presets = { Light, Balanced, Strong };

        public static string NormalizePreset(string? preset)
        {
            switch ((preset ?? "").Trim().ToLowerInvariant())
            {
                case Light: return Light;
                case Strong: return Strong;
                default: return Balanced;
            }
        }

        public static bool Enabled(AppConfig? config) => config != null && config.EnableDpiBypass;

        public static string Preset(AppConfig? config) => NormalizePreset(config?.DpiBypassPreset);

        public static bool ApplyToOutbound(JObject outbound, AppConfig? config)
        {
            if (outbound == null || !Enabled(config)) return false;
            if (outbound["streamSettings"] is JObject stream)
            {
                if (FinalMask.FromStream(stream) != null) return false;
            }
            else
            {
                if (FinalMask.FromStream(outbound) != null) return false;
                stream = new JObject();
                outbound["streamSettings"] = stream;
            }
            stream["finalmask"] = Mask(Preset(config));
            return true;
        }

        internal static JObject Mask(string preset)
        {
            string[] lengths;
            string[] delays;
            string maxSplit;
            switch (NormalizePreset(preset))
            {
                case Light:
                    lengths = new[] { "1-3" };
                    delays = new[] { "0-1" };
                    maxSplit = "2-4";
                    break;
                case Strong:
                    lengths = new[] { "1-3", "6-8", "10-20" };
                    delays = new[] { "2-5" };
                    maxSplit = "6-12";
                    break;
                default:
                    lengths = new[] { "1-3", "6-8" };
                    delays = new[] { "1-2" };
                    maxSplit = "4-8";
                    break;
            }
            return new JObject
            {
                ["tcp"] = new JArray(new JObject
                {
                    ["type"] = "fragment",
                    ["settings"] = new JObject
                    {
                        ["packets"] = "tlshello",
                        ["lengths"] = new JArray(lengths),
                        ["delays"] = new JArray(delays),
                        ["maxSplit"] = maxSplit
                    }
                })
            };
        }
    }
}
