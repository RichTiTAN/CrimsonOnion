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

using System.Net;
using System.Net.Sockets;
using CrimsonOnion.Models;

namespace CrimsonOnion.Services
{
    internal static class Door
    {
        internal const int PreferredPort = LoadBalanceAdapters.SingleAdapterProxyPort;

        internal const int PortScanCount = 40;

        internal static int Port { get; private set; } = PreferredPort;

        internal static bool Unavailable { get; set; }

        internal static bool Wanted(AppConfig? config)
        {
            if (config == null) return false;
            return config.EnableDpiBypass
                || AdapterConfigured(config)
                || ProxyConfigured(config)
                || LoadBalanceAdapters.IsUsable(config);
        }

        internal static bool Required(AppConfig? config)
        {
            if (config == null) return false;
            return AdapterConfigured(config)
                || ProxyConfigured(config)
                || LoadBalanceAdapters.IsUsable(config);
        }

        internal static bool AdapterConfigured(AppConfig? config)
            => config is { EnableAdapterBinding: true } && !string.IsNullOrWhiteSpace(config.SelectedAdapterIp);

        internal static bool ProxyConfigured(AppConfig? config)
            => config is { EnableOutboundProxy: true }
               && !string.IsNullOrEmpty(config.OutboundProxyAddress)
               && !string.IsNullOrEmpty(config.OutboundProxyPort);

        internal static int Allocate()
        {
            if (IsPortFree(PreferredPort))
            {
                Port = PreferredPort;
                return Port;
            }
            for (int candidate = PreferredPort + 1; candidate <= PreferredPort + PortScanCount; candidate++)
            {
                if (!IsPortFree(candidate)) continue;
                Port = candidate;
                SimpleLogger.Log($"[Door] Port {PreferredPort} is busy, so the door uses 127.0.0.1:{candidate}.");
                return Port;
            }
            Port = PreferredPort;
            SimpleLogger.Log($"[Door] No free port near {PreferredPort} was found; the door may not start.");
            return Port;
        }

        internal static void Reset()
        {
            Port = PreferredPort;
            Unavailable = false;
        }

        internal static bool WaitForListening(int port, int timeoutMs)
        {
            long deadline = Environment.TickCount64 + timeoutMs;
            while (true)
            {
                if (IsListening(port)) return true;
                if (Environment.TickCount64 >= deadline) return false;
                Thread.Sleep(50);
            }
        }

        internal static bool IsListening(int port)
        {
            try
            {
                using var client = new TcpClient();
                var connect = client.ConnectAsync(IPAddress.Loopback, port);
                if (!connect.Wait(200)) return false;
                return client.Connected;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsPortFree(int port)
        {
            TcpListener? listener = null;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { listener?.Stop(); } catch { }
            }
        }
    }
}
