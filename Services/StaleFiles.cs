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

using System;
using System.IO;

namespace CrimsonOnion.Services
{
    internal static class StaleFiles
    {
        internal static readonly string[] RetiredSymbols =
        {
            "CrimsonOnion.pdb",
            "libSkiaSharp.pdb",
            "libHarfBuzzSharp.pdb"
        };

        internal const string RetiredHaProxyFolder = @"Data\HAproxy";

        internal static readonly string[] RetiredHaProxyFiles =
        {
            "cygcrypto-1.0.0.dll",
            "cygcrypto-1.1.dll",
            "cygcrypto-3.dll",
            "cyggcc_s-seh-1.dll",
            "cyglua-5.3.dll",
            "cyglua-5.4.dll",
            "cygpcre2-8-0.dll",
            "cygssl-1.0.0.dll",
            "cygssl-1.1.dll",
            "cygssl-3.dll",
            "cygwin1.dll",
            "cygz.dll",
            "haproxy.cfg",
            "haproxy.exe",
            "README.MD"
        };

        internal static readonly string[] RetiredPayloads =
        {
            @"Data\xray\geoip.metadb"
        };

        internal static long Sweep(string? baseDir)
        {
            if (string.IsNullOrWhiteSpace(baseDir)) return 0;
            if (File.Exists(Path.Combine(baseDir, "CrimsonOnion.dll"))) return 0;

            long removed = 0;

            foreach (string name in RetiredSymbols)
                removed += RemoveFile(Path.Combine(baseDir, name));

            foreach (string relative in RetiredPayloads)
                removed += RemoveFile(Path.Combine(baseDir, relative));

            removed += SweepHaProxy(baseDir);

            return removed;
        }

        private static long SweepHaProxy(string baseDir)
        {
            string folder = Path.Combine(baseDir, RetiredHaProxyFolder);
            if (!Directory.Exists(folder)) return 0;

            long removed = 0;
            foreach (string name in RetiredHaProxyFiles)
                removed += RemoveFile(Path.Combine(folder, name));

            try
            {
                if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            }
            catch (Exception ex)
            {
                SimpleLogger.Log(ex);
            }

            return removed;
        }

        private static long RemoveFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return 0;

                long size = new FileInfo(path).Length;
                File.Delete(path);
                return size;
            }
            catch (Exception ex)
            {
                SimpleLogger.Log(ex);
                return 0;
            }
        }
    }
}
