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

using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using CrimsonOnion.Models;
using CrimsonOnion.Services;

namespace CrimsonOnion.Views.Overlays
{
    public partial class SettingsOverlay : UserControl
    {
        private MainWindow? _main;
        private bool _lanPassVisible = false;

        public SettingsOverlay()
        {
            AvaloniaXamlLoader.Load(this);
        }

    internal void TriggerScanAdapters() => btnScanAdapters_Click(null, null);
    internal void TriggerUpdateAdapterBindingMutualExclusivity() => UpdateAdapterBindingMutualExclusivity();

        public void Initialize(MainWindow main)
        {
            _main = main;
            UpdateSettingsUI();
        }

private void BtnLanguage_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e) => _main?.TriggerBtnLanguage_Click(sender, e);

private async void SettingTog_CheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;

        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        if (tog == null) return;

        bool val = tog.IsChecked ?? false;

        switch (tog.Name)
        {
            case "btnBootTog":
                try {
                    string exe = System.Environment.ProcessPath ?? "";
                    await CrimsonOnion.Services.ProcessService.UpdateBootScheduledTask(val, exe);
                    _main!.Cfg.LaunchOnBoot = val;
                } catch (System.Exception ex) {
                    _main!.Cfg.LaunchOnBoot = false;
                    tog.IsChecked = false;
                    _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastTaskFailed + ex.Message);
                }
                break;
            case "btnAutoTog":
                _main!.Cfg.AutoStart = val;
                break;
            case "btnStartMinTog":
                _main!.Cfg.StartMinimized = val;
                break;
            case "btnTrayTog":
                _main!.Cfg.MinimizeToTray = val;
                break;
            case "btnAdBlockTog":
                _main!.Cfg.EnableAdBlock = val;
                if (_main!.State.IsEngineRunning) _main!.TriggerSmartRestartXray();
                break;
            case "btnLanTog":
                _main!.Cfg.AllowLanConnections = val;

                _main!.TriggerSmartRestartXray();
                break;
            case "btnDebugTog":
                _main!.Cfg.DebugMode = val;
                CrimsonOnion.Services.SimpleLogger.EnableLogging = val;
                break;
        }

        _main!.TriggerRequestConfigSave();
    }

private void SettingsLightDismiss_PointerPressed(object? sender, global::Avalonia.Input.PointerPressedEventArgs e) => _main?.TriggerSettingsLightDismiss_PointerPressed(sender, e);

private void Shortcut_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var btn = sender as global::Avalonia.Controls.Button;
        if (btn == null) return;

        try
        {
            Type? wshType = Type.GetTypeFromProgID("WScript.Shell");
            if (wshType == null) return;
            var ws = (dynamic)Activator.CreateInstance(wshType)!;

            string destPath = "";
            if (btn.Name == "btnDesktopShortcut")
            {
                destPath = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "CrimsonOnion.lnk");
            }
            else if (btn.Name == "btnStartMenuShortcut")
            {
                string programsPath = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.StartMenu), "Programs");
                if (!System.IO.Directory.Exists(programsPath)) System.IO.Directory.CreateDirectory(programsPath);
                destPath = System.IO.Path.Combine(programsPath, "CrimsonOnion.lnk");
            }

            dynamic sc = ws.CreateShortcut(destPath);
            sc.TargetPath = System.Environment.ProcessPath ?? "";
            sc.WorkingDirectory = _main!.Cfg.BaseDir;
            sc.Save();

            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastShortcutCreated, success: true);
        }
        catch
        {
            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastShortcutFailed);
        }
    }

private void btnAdapterBindingToggle_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var src = e.Source as global::Avalonia.Controls.Control;
        while (src != null)
        {
            if (src.Name == "togAdapterBinding") return;
            src = src.Parent as global::Avalonia.Controls.Control;
        }

        var pan = this.FindControl<global::Avalonia.Controls.Border>("panAdapterBinding");
        var ico = this.FindControl<global::Avalonia.Controls.PathIcon>("icoAdapterBindingExpander");
        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panAdapterBindingToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnAdapterBindingToggle");
        if (pan != null)
        {
            if (pan.MaxHeight == 0)
            {
                AnimateExpander(pan, ico, true, 200, panToggle, btnToggle);

                var cmb = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbAdapters");
                if (cmb != null && cmb.Items.Count == 0)
                {
                    btnScanAdapters_Click(null, null);
                }
            }
            else
            {
                AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
            }
        }
    }

private const int LbAdapterMinSlots = 2;
private const int LbAdapterMaxSlots = 4;
private const double LbPanelOpenHeight = 200;
private const double LbPanelPairHeight = 72;
private bool _lbToggleResetByCode;
private double _lbSecondPairHeight;

internal void TriggerScanLoadBalanceAdapters()
{
    var available = SplitTunnelService.ListUsableAdapters(includeDefault: false);
    PruneLbAdapterConfig(available);
    RefreshLbAdapterCombos(available);
}

private global::Avalonia.Controls.ComboBox? LbCombo(int slot)
    => this.FindControl<global::Avalonia.Controls.ComboBox>("cmbLbAdapter" + slot);

private global::Avalonia.Controls.Grid? LbRow(int slot)
    => this.FindControl<global::Avalonia.Controls.Grid>("rowLbAdapter" + slot);

private int LbVisibleSlots()
{
    int stored = _main?.Cfg.LoadBalanceAdapters?.Count ?? 0;
    return Math.Max(LbAdapterMinSlots, Math.Min(LbAdapterMaxSlots, stored));
}

private void btnLoadBalanceAdaptersToggle_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
{
    var src = e.Source as global::Avalonia.Controls.Control;
    while (src != null)
    {
        if (src.Name == "togLoadBalanceAdapters") return;
        src = src.Parent as global::Avalonia.Controls.Control;
    }

    var pan = this.FindControl<global::Avalonia.Controls.Border>("panLoadBalanceAdapters");
    if (pan == null) return;

    if (pan.MaxHeight == 0)
    {
        ExpandLoadBalanceAdaptersPanel(true);
        global::Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshLbAdapterCombos(), global::Avalonia.Threading.DispatcherPriority.Background);
    }
    else
    {
        ExpandLoadBalanceAdaptersPanel(false);
    }
}

private void ExpandLoadBalanceAdaptersPanel(bool open)
{
    var pan       = this.FindControl<global::Avalonia.Controls.Border>("panLoadBalanceAdapters");
    var ico       = this.FindControl<global::Avalonia.Controls.PathIcon>("icoLoadBalanceAdaptersExpander");
    var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panLoadBalanceAdaptersToggle");
    var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnLoadBalanceAdaptersToggle");
    if (pan == null) return;

    bool withPair = SyncLbSecondPairHeight();
    double openHeight = open ? (withPair ? LbPanelOpenHeight + LbPanelPairHeight : LbPanelOpenHeight) : 0;

    AnimateExpander(pan, ico, open, openHeight, panToggle, btnToggle);
}

private bool SyncLbSecondPairHeight()
{
    bool showSecondRow = LbVisibleSlots() >= 3;
    var secondRowPan = this.FindControl<global::Avalonia.Controls.Border>("panLbAdapterRow2");
    if (secondRowPan == null) return showSecondRow;

    double wantedPair = showSecondRow ? LbPanelPairHeight : 0;
    if (Math.Abs(_lbSecondPairHeight - wantedPair) > 0.5)
    {
        var panel = this.FindControl<global::Avalonia.Controls.Border>("panLoadBalanceAdapters");
        if (panel is { MaxHeight: > 0 })
        {
            panel.MaxHeight = Math.Max(0, panel.MaxHeight + (wantedPair - _lbSecondPairHeight));
        }

        _lbSecondPairHeight = wantedPair;
        secondRowPan.MaxHeight = wantedPair;
    }

    secondRowPan.Opacity = showSecondRow ? 1 : 0;
    return showSecondRow;
}

private static HashSet<string> LbLiveIps(List<string> available)
{
    var live = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (string entry in available)
    {
        string ip = LoadBalanceAdapters.IpOf(entry);
        if (ip.Length > 0) live.Add(ip);
    }
    return live;
}

private void CollapseAdapterBindingPanel()
{
    var pan       = this.FindControl<global::Avalonia.Controls.Border>("panAdapterBinding");
    var ico       = this.FindControl<global::Avalonia.Controls.PathIcon>("icoAdapterBindingExpander");
    var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panAdapterBindingToggle");
    var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnAdapterBindingToggle");
    if (pan == null || pan.MaxHeight == 0) return;

    AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
}

private void RefreshLbAdapterCombos()
    => RefreshLbAdapterCombos(null);

private void RefreshLbAdapterCombos(List<string>? available)
{
    if (_main == null) return;

    bool wasInit = _isInitializingSettings;
    _isInitializingSettings = true;
    try
    {
        int visible = LbVisibleSlots();
        SyncLbSecondPairHeight();

        var stored  = _main.Cfg.LoadBalanceAdapters ?? new List<string>();
        var all     = available ?? SplitTunnelService.ListUsableAdapters(includeDefault: false);

        for (int slot = 1; slot <= LbAdapterMaxSlots; slot++)
        {
            var cmb = LbCombo(slot);
            var row = LbRow(slot);
            if (cmb == null || row == null) continue;

            row.IsVisible = true;
            row.Opacity = slot == 4 && visible < 4 ? 0 : 1;
            row.IsHitTestVisible = slot != 4 || visible >= 4;
            if (slot == 4) row.IsEnabled = visible >= 4;
            if (slot > visible)
            {
                if (cmb.ItemsSource != null) cmb.ItemsSource = null;
                if (cmb.SelectedItem != null) cmb.SelectedItem = null;
                continue;
            }

            string keep  = slot <= stored.Count ? stored[slot - 1] ?? "" : "";
            var taken    = new List<string>();
            for (int other = 1; other <= visible; other++)
            {
                if (other == slot) continue;
                string value = other <= stored.Count ? stored[other - 1] ?? "" : "";
                if (!string.IsNullOrWhiteSpace(value)) taken.Add(value);
            }

            var items = all.Where(a => !taken.Contains(a)).ToList();
            if (!(cmb.ItemsSource is List<string> current) || !current.SequenceEqual(items, StringComparer.Ordinal))
                cmb.ItemsSource = items;
            string? wanted = items.Contains(keep) ? keep : null;
            if (!Equals(cmb.SelectedItem, wanted)) cmb.SelectedItem = wanted;
        }

        var add = this.FindControl<global::Avalonia.Controls.Button>("btnLbAddAdapter");
        if (add != null) add.IsVisible = visible < LbAdapterMaxSlots;

        RefreshLbAdapterHint(visible, stored, all);
    }
    finally
    {
        _isInitializingSettings = wasInit;
    }
}

private void RefreshLbAdapterHint(int visible, List<string> stored, List<string> available)
{
    var hint = this.FindControl<global::Avalonia.Controls.TextBlock>("lblLbAdapterHint");
    if (hint == null) return;

    var picks = new List<string>();
    for (int i = 0; i < stored.Count && i < visible; i++)
    {
        string entry = (stored[i] ?? "").Trim();
        if (entry.Length == 0 || !available.Contains(entry) || picks.Contains(entry)) continue;
        picks.Add(entry);
    }

    int engines = 1;
    if (_main != null && !int.TryParse(_main.Cfg.LastCount, out engines)) engines = 1;

    hint.Text = picks.Count < LoadBalanceAdapters.MinSlots
        ? ""
        : LoadBalanceAdapters.Describe(picks, Math.Max(1, engines));
    hint.IsVisible = hint.Text.Length > 0;
}

private void PruneLbAdapterConfig()
    => PruneLbAdapterConfig(null);

private void PruneLbAdapterConfig(List<string>? known)
{
    if (_main == null) return;

    var list = _main.Cfg.LoadBalanceAdapters;
    if (list == null || list.Count == 0) return;

    var available = known ?? SplitTunnelService.ListUsableAdapters(includeDefault: false);
    bool changed  = false;
    for (int i = 0; i < list.Count; i++)
    {
        string entry = (list[i] ?? "").Trim();
        if (list[i] != entry)
        {
            list[i] = entry;
            changed = true;
        }
        if (entry.Length == 0 || available.Contains(entry)) continue;
        list[i] = "";
        changed = true;
    }

    if (changed) _main.TriggerRequestConfigSave();
}

private void StoreLbSlot(int slot, string picked)
{
    if (_main == null) return;

    var cfg  = _main.Cfg;
    var list = cfg.LoadBalanceAdapters ??= new List<string>();
    while (list.Count < LbVisibleSlots()) list.Add("");
    if (slot < 1 || slot > list.Count) return;
    if (list[slot - 1] == picked) return;

    list[slot - 1] = picked;
    _main.TriggerRequestConfigSave();
}

private void btnLbScanAdapters_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    => TriggerScanLoadBalanceAdapters();

private void btnLbAdapterAdd_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
{
    if (_main == null) return;

    var list = _main.Cfg.LoadBalanceAdapters ??= new List<string>();
    while (list.Count < LbVisibleSlots()) list.Add("");
    if (list.Count >= LbAdapterMaxSlots) return;

    list.Add("");
    _main.TriggerRequestConfigSave();
    RefreshLbAdapterCombos();
}

private void btnLbAdapterRemove_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
{
    if (_main == null) return;
    if (sender is not global::Avalonia.Controls.Button btn || btn.Tag is not string slotText) return;
    if (!int.TryParse(slotText, out int slot) || slot <= LbAdapterMinSlots) return;

    var list = _main.Cfg.LoadBalanceAdapters ??= new List<string>();
    if (slot > list.Count) return;

    bool hadPick = !string.IsNullOrWhiteSpace(list[slot - 1]);
    list.RemoveAt(slot - 1);
    _main.TriggerRequestConfigSave();
    RefreshLbAdapterCombos();

    if (hadPick && _main.State.IsEngineRunning)
        _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
}

private void cmbLbAdapter_SelectionChanged(object? sender, global::Avalonia.Controls.SelectionChangedEventArgs e)
{
    if (_isInitializingSettings || _main == null) return;
    if (sender is not global::Avalonia.Controls.ComboBox cmb) return;

    string name = cmb.Name ?? "";
    if (!int.TryParse(name.Replace("cmbLbAdapter", ""), out int slot)) return;

    string picked = cmb.SelectedItem as string ?? "";
    StoreLbSlot(slot, picked);
    RefreshLbAdapterCombos();

    if (!string.IsNullOrWhiteSpace(picked) && _main.State.IsEngineRunning)
        _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
}

private void togLoadBalanceAdapters_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
{
    if (_isInitializingSettings || _main == null) return;
    if (sender is not global::Avalonia.Controls.ToggleSwitch tog) return;

    var cfg = _main.Cfg;

    if (tog.IsChecked == true)
    {
        var available = SplitTunnelService.ListUsableAdapters(includeDefault: false);
        PruneLbAdapterConfig(available);
        RefreshLbAdapterCombos(available);

        if (LoadBalanceAdapters.ActiveIps(cfg, LbLiveIps(available)).Count < LoadBalanceAdapters.MinSlots)
        {
            _lbToggleResetByCode = true;
            global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { tog.IsChecked = false; });
            ExpandLoadBalanceAdaptersPanel(true);
            _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastLoadBalanceNeedsTwoAdapters);
            return;
        }

        if (cfg.EnableAdapterBinding)
        {
            cfg.EnableAdapterBinding = false;
            var bindTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togAdapterBinding");
            if (bindTog != null)
                global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { bindTog.IsChecked = false; });
            CollapseAdapterBindingPanel();
        }

        if (!cfg.EnableLoadBalanceAdapters)
        {
            cfg.EnableLoadBalanceAdapters = true;
            _main.TriggerRequestConfigSave();
            if (_main.State.IsEngineRunning)
                _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
        }
    }
    else
    {
        if (_lbToggleResetByCode)
        {
            _lbToggleResetByCode = false;
            return;
        }

        if (cfg.EnableLoadBalanceAdapters)
        {
            cfg.EnableLoadBalanceAdapters = false;
            _main.TriggerRequestConfigSave();
            if (_main.State.IsEngineRunning)
                _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
        }

        ExpandLoadBalanceAdaptersPanel(false);
    }

    UpdateAdapterBindingMutualExclusivity();
}

private void btnDpiBypassToggle_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var src = e.Source as global::Avalonia.Controls.Control;
        while (src != null)
        {
            if (src.Name == "togDpiBypass") return;
            src = src.Parent as global::Avalonia.Controls.Control;
        }

        var pan       = this.FindControl<global::Avalonia.Controls.Border>("panDpiBypass");
        var ico       = this.FindControl<global::Avalonia.Controls.PathIcon>("icoDpiBypassExpander");
        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panDpiBypassToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnDpiBypassToggle");

        if (pan != null)
        {
            if (pan.MaxHeight == 0) AnimateExpander(pan, ico, true, 110, panToggle, btnToggle);
            else AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
        }
    }

private void togDpiBypass_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        if (tog == null) return;

        bool on = tog.IsChecked ?? false;
        if (_main!.Cfg.EnableDpiBypass == on) return;

        _main.Cfg.EnableDpiBypass = on;
        _main.TriggerRequestConfigSave();

        if (_main.State.IsEngineRunning)
            _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
    }

private void cmbDpiPreset_SelectionChanged(object? sender, global::Avalonia.Controls.SelectionChangedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var cmb = sender as global::Avalonia.Controls.ComboBox;
        if (cmb?.SelectedItem is not global::Avalonia.Controls.ComboBoxItem item) return;

        string preset = DpiBypass.NormalizePreset((string?)item.Content);
        if (string.Equals(DpiBypass.NormalizePreset(_main!.Cfg.DpiBypassPreset), preset, StringComparison.Ordinal)) return;

        _main.Cfg.DpiBypassPreset = preset;
        _main.TriggerRequestConfigSave();

        if (_main.State.IsEngineRunning)
            _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
    }

private void btnDnsToggle_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var src = e.Source as global::Avalonia.Controls.Control;
        while (src != null)
        {
            if (src.Name == "togDnsSettings" || src.Name == "togSysDns")
                return;
            src = src.Parent as global::Avalonia.Controls.Control;
        }

        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panDnsToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnDnsToggle");
        var pan       = this.FindControl<global::Avalonia.Controls.Border>("panDnsSettings");
        var ico       = this.FindControl<global::Avalonia.Controls.PathIcon>("icoDnsExpander");
        var cmbDohUrl = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbDohUrl");

        if (pan != null && ico != null && cmbDohUrl != null)
        {
            if (pan.MaxHeight == 0)
            {
                cmbDohUrl.Text = _main!.Cfg.UpstreamDohUrl;

                var txtPrimary   = this.FindControl<global::Avalonia.Controls.TextBox>("txtSysDnsPrimary");
                var txtSecondary = this.FindControl<global::Avalonia.Controls.TextBox>("txtSysDnsSecondary");
                if (txtPrimary   != null) txtPrimary.Text   = _main!.Cfg.SystemDnsPrimary;
                if (txtSecondary != null) txtSecondary.Text = _main!.Cfg.SystemDnsSecondary;

                AnimateExpander(pan, ico, true, 340, panToggle, btnToggle);
            }
            else
            {
                CloseDnsPanel();
            }
        }
    }

private void btnDohSave_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var cmbDohUrl = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbDohUrl");
        var tog       = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togDnsSettings");

        if (cmbDohUrl != null && tog != null)
        {
            var url = cmbDohUrl.Text?.Trim() ?? "";
            _main!.Cfg.UpstreamDohUrl    = url;
            _main!.Cfg.EnableUpstreamDoh = true;

            global::Avalonia.Threading.Dispatcher.UIThread.Post(() => {
                tog.IsChecked = true;
            });

            _main!.TriggerRequestConfigSave();
            if (_main!.State.IsEngineRunning) _main!.TriggerSmartRestartXray();
        }
    }

private void btnLanAuthSave_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var txtUser = this.FindControl<global::Avalonia.Controls.TextBox>("txtLanUser");
        var txtPass = this.FindControl<global::Avalonia.Controls.TextBox>("txtLanPass");
        var tog     = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togLanAuth");

        var user = txtUser?.Text?.Trim() ?? "";
        var pass = txtPass?.Text?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(user))
        {
            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastEnterUsername);
            return;
        }

        _main!.Cfg.LanAuthUsername = user;
        _main!.Cfg.LanAuthPassword = pass;
        _main!.Cfg.EnableLanAuth   = true;

        global::Avalonia.Threading.Dispatcher.UIThread.Post(() => {
            if (tog != null) tog.IsChecked = true;
        });

        _main!.TriggerRequestConfigSave();

        if (_main!.State.IsEngineRunning)
        {
            if (_main!.Cfg.LastXrayMode == XrayModes.VpnMode)
                _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
            else
                _main!.TriggerSmartRestartXray();
        }
        else
        {
            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastCredentialsSaved, success: true);
        }
    }

private void btnLanPassEye_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var txtPass = this.FindControl<global::Avalonia.Controls.TextBox>("txtLanPass");
        var ico     = this.FindControl<global::Avalonia.Controls.PathIcon>("icoLanPassEye");
        if (txtPass == null) return;

        _lanPassVisible = !_lanPassVisible;
        txtPass.PasswordChar = _lanPassVisible ? '\0' : '\u2022';

        if (ico != null)
            ico.Data = _lanPassVisible
                ? global::Avalonia.Media.Geometry.Parse("M12 7c2.76 0 5 2.24 5 5 0 .65-.13 1.26-.36 1.83l2.92 2.92c1.51-1.26 2.7-2.89 3.43-4.75-1.73-4.39-6-7.5-11-7.5-1.4 0-2.74.25-3.98.7l2.16 2.16C10.74 7.13 11.35 7 12 7zM2 4.27l2.28 2.28.46.46C3.08 8.3 1.78 10.02 1 12c1.73 4.39 6 7.5 11 7.5 1.55 0 3.03-.3 4.38-.84l.42.42L19.73 22 21 20.73 3.27 3 2 4.27zM7.53 9.8l1.55 1.55c-.05.21-.08.43-.08.65 0 1.66 1.34 3 3 3 .22 0 .44-.03.65-.08l1.55 1.55c-.67.33-1.41.53-2.2.53-2.76 0-5-2.24-5-5 0-.79.2-1.53.53-2.2zm4.31-.78l3.15 3.15.02-.16c0-1.66-1.34-3-3-3l-.17.01z")
                : global::Avalonia.Media.Geometry.Parse("M12 4.5C7 4.5 2.73 7.61 1 12c1.73 4.39 6 7.5 11 7.5s9.27-3.11 11-7.5c-1.73-4.39-6-7.5-11-7.5zM12 17c-2.76 0-5-2.24-5-5s2.24-5 5-5 5 2.24 5 5-2.24 5-5 5zm0-8c-1.66 0-3 1.34-3 3s1.34 3 3 3 3-1.34 3-3-1.34-3-3-3z");
    }

private void btnLanToggle_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var src = e.Source as global::Avalonia.Controls.Control;
        while (src != null)
        {
            if (src.Name == "btnLanTog" || src.Name == "togLanAuth") return;
            src = src.Parent as global::Avalonia.Controls.Control;
        }

        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panLanToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnLanToggle");
        var pan       = this.FindControl<global::Avalonia.Controls.Border>("panLanSettings");
        var ico       = this.FindControl<global::Avalonia.Controls.PathIcon>("icoLanExpander");

        if (pan == null || ico == null) return;

        if (pan.MaxHeight == 0)
        {
            var txtUser = this.FindControl<global::Avalonia.Controls.TextBox>("txtLanUser");
            var txtPass = this.FindControl<global::Avalonia.Controls.TextBox>("txtLanPass");
            var tog     = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togLanAuth");
            if (txtUser != null) txtUser.Text = _main!.Cfg.LanAuthUsername;
            if (txtPass != null) txtPass.Text = _main!.Cfg.LanAuthPassword;
            if (tog     != null) tog.IsChecked = _main!.Cfg.EnableLanAuth;

            AnimateExpander(pan, ico, true, 160, panToggle, btnToggle);
        }
        else
        {
            AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
        }
    }

private void btnOutboundCancel_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var pan = this.FindControl<global::Avalonia.Controls.Border>("panOutboundProxy");
        var ico = this.FindControl<global::Avalonia.Controls.PathIcon>("icoOutboundExpander");
        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panOutboundToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnOutboundToggle");
        if (pan != null && ico != null)
        {
            AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
        }
    }

private void btnOutboundSave_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var txtAddr = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundAddr");
        var txtPort = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundPort");
        var cmbType = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbOutboundType");
        var togAuth = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togOutboundAuth");
        var txtUser = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundUser");
        var txtPass = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundPass");
        var tog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togOutboundProxy");

        if (txtAddr != null && tog != null)
        {
            var addr = txtAddr.Text?.Trim() ?? "";
            var port = txtPort?.Text?.Trim() ?? "";
            bool enable = tog.IsChecked ?? false;

            if (string.IsNullOrWhiteSpace(addr))
            {
                _main!.Cfg.OutboundProxyAddress = "";
                _main!.Cfg.OutboundProxyPort = "";
                _main!.Cfg.EnableOutboundProxy = enable;
                _main!.TriggerRequestConfigSave();
                btnOutboundCancel_Click(sender, e);
                if (_main!.State.IsEngineRunning) _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
                return;
            }

            _main!.Cfg.OutboundProxyAddress = addr;
            _main!.Cfg.OutboundProxyPort = port;
            _main!.Cfg.OutboundProxyType = cmbType?.SelectedItem is global::Avalonia.Controls.ComboBoxItem pt ? (string?)pt.Content ?? "SOCKS5" : "SOCKS5";
            _main!.Cfg.EnableOutboundAuth = togAuth?.IsChecked ?? false;
            _main!.Cfg.OutboundProxyUser = txtUser?.Text?.Trim() ?? "";
            _main!.Cfg.OutboundProxyPass = txtPass?.Text?.Trim() ?? "";

            _main!.Cfg.EnableOutboundProxy = true;
            global::Avalonia.Threading.Dispatcher.UIThread.Post(() => {
                tog.IsChecked = true;
            });

            _main!.TriggerRequestConfigSave();
            btnOutboundCancel_Click(sender, e);
            if (_main!.State.IsEngineRunning) _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
        }
    }

private void btnOutboundToggle_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var src = e.Source as global::Avalonia.Controls.Control;
        while (src != null)
        {
            if (src.Name == "togOutboundProxy")
                return;
            src = src.Parent as global::Avalonia.Controls.Control;
        }

        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panOutboundToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnOutboundToggle");
        var pan = this.FindControl<global::Avalonia.Controls.Border>("panOutboundProxy");
        var ico = this.FindControl<global::Avalonia.Controls.PathIcon>("icoOutboundExpander");

        var txtAddr = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundAddr");
        var txtPort = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundPort");
        var cmbType = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbOutboundType");
        var togAuth = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togOutboundAuth");
        var txtUser = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundUser");
        var txtPass = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundPass");
        var tog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togOutboundProxy");
        var panAuth = this.FindControl<global::Avalonia.Controls.Border>("panOutboundAuth");

        if (pan != null && ico != null && txtAddr != null && tog != null && txtPort != null)
        {
            if (pan.MaxHeight == 0)
            {
                txtAddr.Text = _main!.Cfg.OutboundProxyAddress;
                txtPort.Text = _main!.Cfg.OutboundProxyPort;
                SelectComboItem(cmbType, string.IsNullOrEmpty(_main!.Cfg.OutboundProxyType) ? "SOCKS5" : _main!.Cfg.OutboundProxyType);
                if (togAuth != null) togAuth.IsChecked = _main!.Cfg.EnableOutboundAuth;
                if (txtUser != null) txtUser.Text = _main!.Cfg.OutboundProxyUser;
                if (txtPass != null) txtPass.Text = _main!.Cfg.OutboundProxyPass;
                tog.IsChecked = _main!.Cfg.EnableOutboundProxy;

                if (panAuth != null)
                {
                    if (_main!.Cfg.EnableOutboundAuth)
                    {
                        AnimateSubPanel(panAuth, true, 150);
                    }
                    else
                    {
                        AnimateSubPanel(panAuth, false, 0);
                    }
                }

                AnimateExpander(pan, ico, true, 350, panToggle, btnToggle);
            }
            else
            {
                AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
            }
        }
    }

private void btnScanAdapters_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs? e = null)
    {
        var cmb = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbAdapters");
        if (cmb == null) return;

        cmb.Items.Clear();
        foreach (var entry in SplitTunnelService.ListUsableAdapters(includeDefault: false)) cmb.Items.Add(entry);

        if (!string.IsNullOrWhiteSpace(_main!.Cfg.SelectedAdapterName) && !string.IsNullOrWhiteSpace(_main!.Cfg.SelectedAdapterIp))
        {
            var index = SplitTunnelService.FindAdapterIndex(cmb.Items.Cast<string>(), _main!.Cfg.SelectedAdapterName, _main!.Cfg.SelectedAdapterIp);
            if (index >= 0)
            {
                cmb.SelectedIndex = index;
            }
            else
            {
                _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastSelectedAdapterLost);
                _main!.Cfg.SelectedAdapterName = "";
                _main!.Cfg.SelectedAdapterIp = "";
                _main!.TriggerRequestConfigSave();

                if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
            }
        }
        else if (cmb.Items.Count > 0)
        {
            cmb.SelectedIndex = 0;
        }
    }

private void btnSettingsClose_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        _main?.TriggerCloseAllOverlays();
    }

private void btnSysDnsSave_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var txtPrimary   = this.FindControl<global::Avalonia.Controls.TextBox>("txtSysDnsPrimary");
        var txtSecondary = this.FindControl<global::Avalonia.Controls.TextBox>("txtSysDnsSecondary");
        var tog          = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togSysDns");

        var primary   = txtPrimary?.Text?.Trim()   ?? "";
        var secondary = txtSecondary?.Text?.Trim() ?? "";

        if (!DnsService.IsValidIpv4(primary))
        {
            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastInvalidPrimaryDns);
            return;
        }
        if (!string.IsNullOrWhiteSpace(secondary) && !DnsService.IsValidIpv4(secondary))
        {
            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastInvalidSecondaryDns);
            return;
        }

        _main!.Cfg.SystemDnsPrimary   = primary;
        _main!.Cfg.SystemDnsSecondary = secondary;
        _main!.Cfg.EnableSystemDns    = true;

        global::Avalonia.Threading.Dispatcher.UIThread.Post(() => {
            if (tog != null) tog.IsChecked = true;
        });

        _main!.TriggerRequestConfigSave();
        if (_main!.State.IsEngineRunning)
            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectDns);
    }

private void cmbAdapters_SelectionChanged(object? sender, global::Avalonia.Controls.SelectionChangedEventArgs e)
    {
        var cmb = sender as global::Avalonia.Controls.ComboBox;
        if (cmb != null && cmb.SelectedItem is string selectedText && !string.IsNullOrWhiteSpace(selectedText))
        {
            if (SplitTunnelService.TryParseAdapterEntry(selectedText, out var newName, out var newIp))
            {
                bool changed = newIp != _main!.Cfg.SelectedAdapterIp;

                _main!.Cfg.SelectedAdapterName = newName;
                _main!.Cfg.SelectedAdapterIp = newIp;
                _main!.TriggerRequestConfigSave();

                if (changed && _main!.Cfg.EnableAdapterBinding && _main!.State.IsEngineRunning)
                {
                    _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
                }
            }
        }
    }

private void togAdapterBinding_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        if (tog != null)
        {
            if (tog.IsChecked == true)
            {
                if (string.IsNullOrWhiteSpace(_main!.Cfg.SelectedAdapterIp))
                {
                    global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { tog.IsChecked = false; });
                    var pan = this.FindControl<global::Avalonia.Controls.Border>("panAdapterBinding");
                    if (pan != null && pan.MaxHeight == 0)
                    {
                        var ico = this.FindControl<global::Avalonia.Controls.PathIcon>("icoAdapterBindingExpander");
                        AnimateExpander(pan, ico, true, 200);

                        var cmb = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbAdapters");
                        if (cmb != null && cmb.Items.Count == 0)
                        {
                            btnScanAdapters_Click(null, null);
                        }
                    }
                    return;
                }
                else if (!_main!.Cfg.EnableAdapterBinding)
                {
                    _main!.Cfg.EnableAdapterBinding = true;
                    ClearLoadBalanceAdaptersMode();
                    _main!.TriggerRequestConfigSave();
                    if (_main!.State.IsEngineRunning)
                        _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
                }
            }
            else
            {
                if (_main!.Cfg.EnableAdapterBinding)
                {
                    _main!.Cfg.EnableAdapterBinding = false;
                    _main!.TriggerRequestConfigSave();
                    if (_main!.State.IsEngineRunning) _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
                }
            }
            UpdateAdapterBindingMutualExclusivity();
        }
    }

private void togDnsSettings_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        if (tog == null) return;

        if (tog.IsChecked == true)
        {
            var cmbDohUrl = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbDohUrl");
            var liveUrl   = cmbDohUrl?.Text?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(liveUrl))
                _main!.Cfg.UpstreamDohUrl = liveUrl;

            if (string.IsNullOrWhiteSpace(_main!.Cfg.UpstreamDohUrl))
            {
                global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { tog.IsChecked = false; });
                return;
            }

            _main!.Cfg.EnableUpstreamDoh = true;
            _main!.TriggerRequestConfigSave();
            if (_main!.State.IsEngineRunning) _main!.TriggerSmartRestartXray();
        }
        else
        {
            if (_main!.Cfg.EnableUpstreamDoh)
            {
                _main!.Cfg.EnableUpstreamDoh = false;
                _main!.TriggerRequestConfigSave();
                if (_main!.State.IsEngineRunning) _main!.TriggerSmartRestartXray();
            }
        }
    }

private void togLanAuth_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        if (tog == null) return;

        if (tog.IsChecked == true)
        {
            var txtUser = this.FindControl<global::Avalonia.Controls.TextBox>("txtLanUser");
            var txtPass = this.FindControl<global::Avalonia.Controls.TextBox>("txtLanPass");
            var liveUser = txtUser?.Text?.Trim() ?? "";
            var livePass = txtPass?.Text?.Trim() ?? "";

            if (!string.IsNullOrWhiteSpace(liveUser))
            {
                _main!.Cfg.LanAuthUsername = liveUser;
                _main!.Cfg.LanAuthPassword = livePass;
            }

            if (string.IsNullOrWhiteSpace(_main!.Cfg.LanAuthUsername))
            {
                global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { tog.IsChecked = false; });
                return;
            }

            _main!.Cfg.EnableLanAuth = true;
            _main!.TriggerRequestConfigSave();

            if (_main!.State.IsEngineRunning)
            {
                if (_main!.Cfg.LastXrayMode == XrayModes.VpnMode)
                    _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
                else
                    _main!.TriggerSmartRestartXray();
            }
        }
        else
        {
            if (_main!.Cfg.EnableLanAuth)
            {
                _main!.Cfg.EnableLanAuth = false;
                _main!.TriggerRequestConfigSave();

                if (_main!.State.IsEngineRunning)
                {
                    if (_main!.Cfg.LastXrayMode == XrayModes.VpnMode)
                        _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
                    else
                        _main!.TriggerSmartRestartXray();
                }
            }
        }
    }

private void togOutboundAuth_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        var panAuth = this.FindControl<global::Avalonia.Controls.Border>("panOutboundAuth");
        if (tog != null && panAuth != null)
        {
            if (tog.IsChecked == true)
            {
                AnimateSubPanel(panAuth, true, 150);
            }
            else
            {
                AnimateSubPanel(panAuth, false, 0);
            }
        }
    }

private void togOutboundProxy_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        if (tog != null)
        {
            if (tog.IsChecked == true)
            {
                if (string.IsNullOrWhiteSpace(_main!.Cfg.OutboundProxyAddress))
                {
                    global::Avalonia.Threading.Dispatcher.UIThread.Post(() => {
                        tog.IsChecked = false;
                    });

                    var pan = this.FindControl<global::Avalonia.Controls.Border>("panOutboundProxy");
                    var ico = this.FindControl<global::Avalonia.Controls.PathIcon>("icoOutboundExpander");

                    if (pan != null && pan.MaxHeight == 0)
                    {
                        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panOutboundToggle");
                        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnOutboundToggle");
                        AnimateExpander(pan, ico, true, 350, panToggle, btnToggle);
                    }
                    return;
                }
                else if (!_main!.Cfg.EnableOutboundProxy)
                {
                    _main!.Cfg.EnableOutboundProxy = true;
                    _main!.TriggerRequestConfigSave();
                    if (_main!.State.IsEngineRunning) _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
                }
            }
            else
            {
                if (_main!.Cfg.EnableOutboundProxy)
                {
                    _main!.Cfg.EnableOutboundProxy = false;
                    _main!.TriggerRequestConfigSave();
                    if (_main!.State.IsEngineRunning) _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectChanges);
                }
            }
            UpdateAdapterBindingMutualExclusivity();
        }
    }

private void togSysDns_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        if (tog == null) return;

        if (tog.IsChecked == true)
        {
            var txtPrimary   = this.FindControl<global::Avalonia.Controls.TextBox>("txtSysDnsPrimary");
            var txtSecondary = this.FindControl<global::Avalonia.Controls.TextBox>("txtSysDnsSecondary");
            var livePrimary   = txtPrimary?.Text?.Trim()   ?? "";
            var liveSecondary = txtSecondary?.Text?.Trim() ?? "";

            if (!string.IsNullOrWhiteSpace(livePrimary))
            {
                if (!DnsService.IsValidIpv4(livePrimary))
                {
                    _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastInvalidPrimaryDns);
                    global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { tog.IsChecked = false; });
                    return;
                }
                if (!string.IsNullOrWhiteSpace(liveSecondary) && !DnsService.IsValidIpv4(liveSecondary))
                {
                    _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastInvalidSecondaryDns);
                    global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { tog.IsChecked = false; });
                    return;
                }
                _main!.Cfg.SystemDnsPrimary   = livePrimary;
                _main!.Cfg.SystemDnsSecondary = liveSecondary;
            }

            if (string.IsNullOrWhiteSpace(_main!.Cfg.SystemDnsPrimary))
            {
                global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { tog.IsChecked = false; });
                return;
            }

            _main!.Cfg.EnableSystemDns = true;
            _main!.TriggerRequestConfigSave();
            if (_main!.State.IsEngineRunning)
                _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectDns);
        }
        else
        {
            if (_main!.Cfg.EnableSystemDns)
            {
                _main!.Cfg.EnableSystemDns = false;
                _main!.TriggerRequestConfigSave();
                if (_main!.State.IsEngineRunning)
                    _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastReconnectDns);
            }
        }
    }

private void UpdateAdapterBindingMutualExclusivity()
    {
        var cfg = _main?.Cfg;
        if (cfg == null) return;

        bool changed = false;
        if (cfg.EnableLoadBalanceAdapters && cfg.EnableAdapterBinding)
        {
            cfg.EnableAdapterBinding = false;
            changed = true;
        }
        if (changed) _main!.TriggerRequestConfigSave();

        var lbTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togLoadBalanceAdapters");
        if (lbTog == null) return;
        if ((lbTog.IsChecked ?? false) == cfg.EnableLoadBalanceAdapters) return;

        bool wasInit = _isInitializingSettings;
        _isInitializingSettings = true;
        try
        {
            lbTog.IsChecked = cfg.EnableLoadBalanceAdapters;
        }
        finally
        {
            _isInitializingSettings = wasInit;
        }
    }

private void ClearLoadBalanceAdaptersMode()
    {
        if (_main == null || !_main.Cfg.EnableLoadBalanceAdapters) return;

        _main.Cfg.EnableLoadBalanceAdapters = false;

        var lbTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togLoadBalanceAdapters");
        if (lbTog != null)
        {
            _lbToggleResetByCode = true;
            global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { lbTog.IsChecked = false; });
        }

        ExpandLoadBalanceAdaptersPanel(false);
    }

    private bool _isInitializingSettings = false;

    public void UpdateSettingsUI()
    {
        if (_main == null) return;

        _isInitializingSettings = true;

        var btnBootTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("btnBootTog");
        if (btnBootTog != null) btnBootTog.IsChecked = _main.Cfg.LaunchOnBoot;

        var btnAutoTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("btnAutoTog");
        if (btnAutoTog != null) btnAutoTog.IsChecked = _main.Cfg.AutoStart;

        var btnStartMinTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("btnStartMinTog");
        if (btnStartMinTog != null) btnStartMinTog.IsChecked = _main.Cfg.StartMinimized;

        var btnTrayTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("btnTrayTog");
        if (btnTrayTog != null) btnTrayTog.IsChecked = _main.Cfg.MinimizeToTray;

        var togDnsSettings = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togDnsSettings");
        if (togDnsSettings != null) togDnsSettings.IsChecked = _main.Cfg.EnableUpstreamDoh;

        var cmbDohUrl = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbDohUrl");
        if (cmbDohUrl != null) cmbDohUrl.Text = _main.Cfg.UpstreamDohUrl;

        var togSysDns = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togSysDns");
        if (togSysDns != null) togSysDns.IsChecked = _main.Cfg.EnableSystemDns;

        var txtSysDnsPrimary = this.FindControl<global::Avalonia.Controls.TextBox>("txtSysDnsPrimary");
        if (txtSysDnsPrimary != null) txtSysDnsPrimary.Text = _main.Cfg.SystemDnsPrimary;

        var txtSysDnsSecondary = this.FindControl<global::Avalonia.Controls.TextBox>("txtSysDnsSecondary");
        if (txtSysDnsSecondary != null) txtSysDnsSecondary.Text = _main.Cfg.SystemDnsSecondary;

        var btnAdBlockTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("btnAdBlockTog");
        if (btnAdBlockTog != null) btnAdBlockTog.IsChecked = _main.Cfg.EnableAdBlock;

        var btnLanTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("btnLanTog");
        if (btnLanTog != null) btnLanTog.IsChecked = _main.Cfg.AllowLanConnections;

        var togLanAuth = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togLanAuth");
        if (togLanAuth != null) togLanAuth.IsChecked = _main.Cfg.EnableLanAuth;

        var btnDebugTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("btnDebugTog");
        if (btnDebugTog != null) btnDebugTog.IsChecked = _main.Cfg.DebugMode;

        var togOutboundProxy = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togOutboundProxy");
        if (togOutboundProxy != null) togOutboundProxy.IsChecked = _main.Cfg.EnableOutboundProxy;

        var togXrayExitNode = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togXrayExitNode");
        if (togXrayExitNode != null) togXrayExitNode.IsChecked = _main.Cfg.EnableV2rayChain;

        var panOutboundProxy = this.FindControl<global::Avalonia.Controls.Border>("panOutboundProxy");
        var icoOutboundExpander = this.FindControl<global::Avalonia.Controls.PathIcon>("icoOutboundExpander");
        var cmbOutboundType = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbOutboundType");
        var txtOutboundAddr = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundAddr");
        var txtOutboundPort = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundPort");
        var togOutboundAuth = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togOutboundAuth");
        var panOutboundAuth = this.FindControl<global::Avalonia.Controls.Border>("panOutboundAuth");
        var txtOutboundUser = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundUser");
        var txtOutboundPass = this.FindControl<global::Avalonia.Controls.TextBox>("txtOutboundPass");
        var togAdapterBinding = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togAdapterBinding");
        var panAdapterBinding = this.FindControl<global::Avalonia.Controls.Border>("panAdapterBinding");
        var icoAdapterBindingExpander = this.FindControl<global::Avalonia.Controls.PathIcon>("icoAdapterBindingExpander");

        if (togOutboundProxy != null)
        {
            togOutboundProxy.IsChecked = _main.Cfg.EnableOutboundProxy;
            if (_main.Cfg.EnableOutboundProxy && panOutboundProxy != null && icoOutboundExpander != null)
            {
            }
            if (cmbOutboundType != null) cmbOutboundType.SelectedIndex = _main.Cfg.OutboundProxyType == "HTTPS" ? 1 : 0;
            if (txtOutboundAddr != null) txtOutboundAddr.Text = _main.Cfg.OutboundProxyAddress;
            if (txtOutboundPort != null) txtOutboundPort.Text = _main.Cfg.OutboundProxyPort;
            if (togOutboundAuth != null)
            {
                togOutboundAuth.IsChecked = _main.Cfg.EnableOutboundAuth;
                if (_main.Cfg.EnableOutboundAuth && panOutboundAuth != null)
                {
                }
            }
            if (txtOutboundUser != null) txtOutboundUser.Text = _main.Cfg.OutboundProxyUser;
            if (txtOutboundPass != null) txtOutboundPass.Text = _main.Cfg.OutboundProxyPass;
        }

        if (togAdapterBinding != null)
        {
            togAdapterBinding.IsChecked = _main.Cfg.EnableAdapterBinding;
            UpdateAdapterBindingMutualExclusivity();
        }

        var lbAvailable = SplitTunnelService.ListUsableAdapters(includeDefault: false);
        if (_main.Cfg.EnableLoadBalanceAdapters
            && LoadBalanceAdapters.ActiveIps(_main.Cfg, LbLiveIps(lbAvailable)).Count < LoadBalanceAdapters.MinSlots)
        {
            _main.Cfg.EnableLoadBalanceAdapters = false;
            _main.TriggerRequestConfigSave();
        }

        PruneLbAdapterConfig(lbAvailable);
        RefreshLbAdapterCombos(lbAvailable);

        var lbAdapterTog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togLoadBalanceAdapters");
        if (lbAdapterTog != null) lbAdapterTog.IsChecked = _main.Cfg.EnableLoadBalanceAdapters;

        ExpandLoadBalanceAdaptersPanel(false);
        UpdateAdapterBindingMutualExclusivity();

        var togDpiBypass = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togDpiBypass");
        if (togDpiBypass != null) togDpiBypass.IsChecked = _main.Cfg.EnableDpiBypass;

        var cmbDpiPreset = this.FindControl<global::Avalonia.Controls.ComboBox>("cmbDpiPreset");
        if (cmbDpiPreset != null)
        {
            int index = Array.IndexOf(DpiBypass.Presets, DpiBypass.Preset(_main.Cfg));
            cmbDpiPreset.SelectedIndex = index < 0 ? 1 : index;
        }

        _isInitializingSettings = false;
    }

private static void AnimateExpander(
    global::Avalonia.Controls.Border? pan,
    global::Avalonia.Controls.PathIcon? ico,
    bool expand,
    double expandedHeight,
    global::Avalonia.Controls.Border? panToggle = null,
    global::Avalonia.Controls.Button? btnToggle = null)
{
    if (pan == null) return;

    pan.MaxHeight = expand ? expandedHeight : 0;
    pan.Opacity   = expand ? 1 : 0;

    if (ico != null)
        ico.RenderTransform = new global::Avalonia.Media.RotateTransform(expand ? 180 : 0);

    var toggleCorner = expand
        ? new global::Avalonia.CornerRadius(8, 8, 0, 0)
        : new global::Avalonia.CornerRadius(8);
    if (panToggle != null) panToggle.CornerRadius = toggleCorner;
    if (btnToggle != null) btnToggle.CornerRadius = toggleCorner;
}

private static void AnimateSubPanel(global::Avalonia.Controls.Border? pan, bool expand, double expandedHeight)
{
    if (pan == null) return;

    pan.MaxHeight = expand ? expandedHeight : 0;
    pan.Opacity   = expand ? 1 : 0;
}

private void CloseDnsPanel()
    {
        var pan       = this.FindControl<global::Avalonia.Controls.Border>("panDnsSettings");
        var ico       = this.FindControl<global::Avalonia.Controls.PathIcon>("icoDnsExpander");
        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panDnsToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnDnsToggle");
        if (pan != null && ico != null)
        {
            AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
        }
    }

private void SelectComboItem(global::Avalonia.Controls.ComboBox? combo, string content)
    {
        if (combo == null) return;
        foreach (var itemObj in combo.Items)
        {
            if (itemObj is global::Avalonia.Controls.ComboBoxItem item)
            {
                if ((string?)item.Content == content) { combo.SelectedItem = item; return; }
            }
        }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private void BtnLbPolicy_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e) => _main?.TriggerBtnLbPolicy_Click(sender, e);

private void btnXrayExitNodeToggle_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var src = e.Source as global::Avalonia.Controls.Control;
        while (src != null)
        {
            if (src.Name == "togXrayExitNode")
                return;
            src = src.Parent as global::Avalonia.Controls.Control;
        }
        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panXrayExitNodeToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnXrayExitNodeToggle");
        var pan = this.FindControl<global::Avalonia.Controls.Border>("panXrayExitNode");
        var ico = this.FindControl<global::Avalonia.Controls.PathIcon>("icoXrayExitNodeExpander");
        var txt = this.FindControl<global::Avalonia.Controls.TextBox>("txtXrayJson");
        var tog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togXrayExitNode");

        if (pan != null && ico != null && txt != null && tog != null)
        {
            if (pan.MaxHeight == 0)
            {
                txt.Text = _main!.Cfg.V2rayChainJson;
                tog.IsChecked = _main!.Cfg.EnableV2rayChain;

                AnimateExpander(pan, ico, true, 350, panToggle, btnToggle);
            }
            else
            {
                AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
            }
        }
    }

private void txtXrayJson_TextChanged(object? sender, global::Avalonia.Controls.TextChangedEventArgs e)
    {
        var txt = sender as global::Avalonia.Controls.TextBox;
        if (txt == null || string.IsNullOrWhiteSpace(txt.Text)) return;

        string text = txt.Text.Trim();

        if (text.StartsWith("vless://") || text.StartsWith("vmess://") || text.StartsWith("trojan://") || text.StartsWith("ss://") || text.StartsWith("socks://"))
        {
            if (text.Contains("type=kcp", StringComparison.OrdinalIgnoreCase) || text.Contains("net=kcp", StringComparison.OrdinalIgnoreCase) || text.Contains("type=quic", StringComparison.OrdinalIgnoreCase) || text.Contains("net=quic", StringComparison.OrdinalIgnoreCase))
            {
                _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastKcpQuicNotSupported);
                return;
            }
        }

        if (CrimsonOnion.Services.XrayLinkParser.TryParseLink(text, out string json))
        {
            txt.Text = json;
            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastLinkConverted, success: true);
        }
    }

private async void btnXrayImport_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var topLevel = global::Avalonia.Controls.TopLevel.GetTopLevel(this);
            if (topLevel == null) return;

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new global::Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = "Select Config File",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new global::Avalonia.Platform.Storage.FilePickerFileType("Config Files") { Patterns = new[] { "*.json", "*.ovpn", "*.conf", "*.txt" } },
                    new global::Avalonia.Platform.Storage.FilePickerFileType("OpenVPN Profiles") { Patterns = new[] { "*.ovpn", "*.conf" } },
                    new global::Avalonia.Platform.Storage.FilePickerFileType("All Files") { Patterns = new[] { "*.*" } }
                }
            });

            if (files != null && files.Count > 0)
            {
                var file = files[0];
                var path = file.Path.LocalPath;
                if (System.IO.File.Exists(path))
                {
                    var txt = this.FindControl<global::Avalonia.Controls.TextBox>("txtXrayJson");
                    if (txt != null)
                        txt.Text = System.IO.File.ReadAllText(path);
                }
            }
        }
        catch
        {
            _main!.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastFailedImport);
        }
    }

private async void btnXraySave_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var txt = this.FindControl<global::Avalonia.Controls.TextBox>("txtXrayJson");
        var tog = this.FindControl<global::Avalonia.Controls.ToggleSwitch>("togXrayExitNode");
        if (txt == null || tog == null || _main == null) return;

        string text = (txt.Text ?? "").Trim();
        bool enable = tog.IsChecked ?? false;

        if (text.Length == 0)
        {
            string cleared = _main.Cfg.V2rayChainJson;
            _main.Cfg.V2rayChainJson = "";
            _main.Cfg.EnableV2rayChain = enable;
            TunnelCredentialResolver.ForgetAllBut(cleared, _main.Cfg.V2rayChainJson);
            SaveExitNode();
            return;
        }

        try
        {
            if (TunnelConfigParser.TryParse(text, out var tunnel))
            {
                if (tunnel.Endpoint != null && tunnel.Success)
                {
                    if (!await TunnelCredentialResolver.ApplyAsync(tunnel))
                    {
                        _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastTunnelNeedsCredentials);
                        return;
                    }
                    CommitExitNode(text, tog);
                    if (ExitNodeChain.OpenVpnTorCountTooHigh(tunnel.Kind, _main.ActiveTorEngines))
                        _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastOpenVpnTorAdvice, durationMs: 5000);
                    return;
                }
                if (tunnel.Kind != TunnelKind.None && tunnel.Error.Length > 0)
                {
                    _main.TriggerShowToast(tunnel.Error);
                    return;
                }
            }

            var target = ExitNodeChain.IsPlainTcpVless(text) ? ConfigTarget.Singbox : ConfigTarget.Xray;
            var verdict = await ConfigIntake.AcceptAsync(text, _main.Cfg, target, "EXIT NODE");
            if (!verdict.Accepted)
            {
                _main.TriggerShowToast(verdict.NeedsCredentials
                    ? CrimsonOnion.Localization.AppStrings.ToastTunnelNeedsCredentials
                    : verdict.Toast);
                return;
            }
            if (verdict.Toast.Length > 0) _main.TriggerShowToast(verdict.Toast);

            CommitExitNode(verdict.Raw, tog);
        }
        catch (Exception ex)
        {
            CrimsonOnion.Services.SimpleLogger.Log(ex);
            _main.TriggerShowToast(CrimsonOnion.Localization.AppStrings.ToastInvalidJson + " " + ex.Message);
        }
    }

    private void CommitExitNode(string raw, global::Avalonia.Controls.ToggleSwitch tog)
    {
        string replaced = _main!.Cfg.V2rayChainJson;
        _main!.Cfg.V2rayChainJson = (raw ?? "").Trim();
        _main!.Cfg.EnableV2rayChain = true;
        TunnelCredentialResolver.ForgetAllBut(replaced, _main!.Cfg.V2rayChainJson);
        var txt = this.FindControl<global::Avalonia.Controls.TextBox>("txtXrayJson");
        if (txt != null) txt.Text = _main!.Cfg.V2rayChainJson;
        global::Avalonia.Threading.Dispatcher.UIThread.Post(() => { tog.IsChecked = true; });
        SaveExitNode();
    }

    private void SaveExitNode()
    {
        ConfigService.Save(_main!.Cfg, _main!.State, _main!.Cfg.CfgFile, _main!.Cfg.LastConfig, _main!.Cfg.LastBridge, _main!.Cfg.LastCount);
        if (_main!.State.IsEngineRunning) _main!.TriggerSmartRestartXray();
        var pan = this.FindControl<global::Avalonia.Controls.Border>("panXrayExitNode");
        var ico = this.FindControl<global::Avalonia.Controls.PathIcon>("icoXrayExitNodeExpander");
        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panXrayExitNodeToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnXrayExitNodeToggle");
        if (pan != null && ico != null) AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
    }

private void btnXrayCancel_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        var pan = this.FindControl<global::Avalonia.Controls.Border>("panXrayExitNode");
        var ico = this.FindControl<global::Avalonia.Controls.PathIcon>("icoXrayExitNodeExpander");
        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panXrayExitNodeToggle");
        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnXrayExitNodeToggle");
        if (pan != null && ico != null)
        {
            AnimateExpander(pan, ico, false, 0, panToggle, btnToggle);
        }
    }

private void togXrayExitNode_IsCheckedChanged(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_isInitializingSettings) return;
        var tog = sender as global::Avalonia.Controls.ToggleSwitch;
        if (tog != null)
        {
            if (tog.IsChecked == true)
            {
                if (string.IsNullOrWhiteSpace(_main!.Cfg.V2rayChainJson))
                {
                    global::Avalonia.Threading.Dispatcher.UIThread.Post(() => tog.IsChecked = false);

                    var panXrayExitNode = this.FindControl<global::Avalonia.Controls.Border>("panXrayExitNode");
                    var icoXrayExitNodeExpander = this.FindControl<global::Avalonia.Controls.PathIcon>("icoXrayExitNodeExpander");

                    if (panXrayExitNode != null && panXrayExitNode.MaxHeight == 0)
                    {
                        var panToggle = this.FindControl<global::Avalonia.Controls.Border>("panXrayExitNodeToggle");
                        var btnToggle = this.FindControl<global::Avalonia.Controls.Button>("btnXrayExitNodeToggle");
                        AnimateExpander(panXrayExitNode, icoXrayExitNodeExpander, true, 500, panToggle, btnToggle);
                    }
                    return;
                }
                else if (!_main!.Cfg.EnableV2rayChain)
                {
                    _main!.Cfg.EnableV2rayChain = true;
                    _main!.TriggerRequestConfigSave();
                    if (_main!.State.IsEngineRunning) _main!.TriggerSmartRestartXray();
                }
            }
            else
            {
                if (_main!.Cfg.EnableV2rayChain)
                {
                    _main!.Cfg.EnableV2rayChain = false;
                    _main!.TriggerRequestConfigSave();
                    if (_main!.State.IsEngineRunning) _main!.TriggerSmartRestartXray();
                }
            }
        }
    }
    }
}




