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
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CrimsonOnion.Services;
using AS = CrimsonOnion.Localization.AppStrings;

namespace CrimsonOnion.Dialogs
{
    public partial class ConjureDoorDialog : Window
    {
        private readonly List<string> _keys;

        public ConjureDoorDialog()
            : this(new List<string>())
        {
        }

        public ConjureDoorDialog(List<string> keys)
        {
            _keys = keys ?? new List<string>();
            InitializeComponent();
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            FlowDirection = AS.IsPersian
                ? Avalonia.Media.FlowDirection.RightToLeft
                : Avalonia.Media.FlowDirection.LeftToRight;

            Title = AS.ConjureDoorTitle;
            AS.Apply(this.FindControl<TextBlock>("lblConjureTitle"), AS.ConjureDoorTitle);
            AS.Apply(this.FindControl<TextBlock>("lblConjureReason"), AS.ConjureDoorReason);
            AS.Apply(this.FindControl<TextBlock>("lblConjureEnabled"),
                     AS.ConjureDoorEnabledPrefix + string.Join(", ", _keys.Select(NameOf).Where(name => name.Length > 0)));
            AS.Apply(this.FindControl<TextBlock>("lblConjureAsk"), AS.ConjureDoorAsk);
            AS.ApplyBtn(this.FindControl<Button>("btnConjureTurnOff"), AS.ConjureDoorTurnOff);
            AS.ApplyBtn(this.FindControl<Button>("btnConjureCancel"), AS.BtnCancel);
        }

        private static string NameOf(string key)
        {
            switch (key)
            {
                case ConjureDoor.AdapterKey: return AS.AdapterBinding;
                case ConjureDoor.ProxyKey: return AS.OutboundProxy;
                case ConjureDoor.LoadBalanceKey: return AS.LoadBalanceAdapters;
                case ConjureDoor.DpiKey: return AS.DpiBypass;
                default: return "";
            }
        }

        private void TurnOff_Click(object? sender, RoutedEventArgs e) => Close(true);

        private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);

        private void Dialog_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                Close(true);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                Close(false);
                e.Handled = true;
            }
        }
    }
}
