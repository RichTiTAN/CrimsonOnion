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

namespace CrimsonOnion.Services
{
    internal static class ConjureDoor
    {
        internal const string AdapterKey = "adapter";

        internal const string ProxyKey = "proxy";

        internal const string LoadBalanceKey = "loadbalance";

        internal const string DpiKey = "dpi";

        internal static bool Selected(AppConfig? config)
            => config != null && string.Equals(config.LastBridge, BridgeNames.Conjure, StringComparison.Ordinal);

        internal static bool Blocks(AppConfig? config) => Selected(config) && Door.Wanted(config);

        internal static List<string> EnabledKeys(AppConfig? config)
        {
            var keys = new List<string>();
            if (config == null) return keys;

            if (Door.AdapterConfigured(config)) keys.Add(AdapterKey);
            if (Door.ProxyConfigured(config)) keys.Add(ProxyKey);
            if (LoadBalanceAdapters.IsUsable(config)) keys.Add(LoadBalanceKey);
            if (DpiBypass.Enabled(config)) keys.Add(DpiKey);

            return keys;
        }

        internal static bool Clear(AppConfig? config)
        {
            if (config == null) return false;

            bool cleared = false;
            if (config.EnableAdapterBinding)
            {
                config.EnableAdapterBinding = false;
                cleared = true;
            }
            if (config.EnableOutboundProxy)
            {
                config.EnableOutboundProxy = false;
                cleared = true;
            }
            if (config.EnableLoadBalanceAdapters)
            {
                config.EnableLoadBalanceAdapters = false;
                cleared = true;
            }
            if (config.EnableDpiBypass)
            {
                config.EnableDpiBypass = false;
                cleared = true;
            }

            return cleared;
        }
    }
}
