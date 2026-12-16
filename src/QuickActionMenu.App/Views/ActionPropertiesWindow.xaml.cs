using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Infrastructure;
using QuickActionMenu.Windows;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;
using ActionIconSource = QuickActionMenu.Core.Actions.IconSource;

namespace QuickActionMenu.App.Views;

public sealed partial class ActionPropertiesWindow : Window
{
    private readonly string _directory;
    private readonly Func<Task<PopupConfiguration?>> _reloadLatest;
    private PopupConfiguration _configuration;
    private ActionDefinition? _original;
    private readonly nint _window;
    private readonly string _initialArguments;
    private readonly TaskCompletionSource _closed = new();
    private bool _focusTargetOnOpen;
    private int _previewVersion;
    private CancellationTokenSource? _previewCancellation;
    private bool _opened;
    private bool _saving;
    private bool _iconRefreshed;
    private bool _selectingType;
    private string? _inferredFrom;
    private string _lastTarget;
    private InstalledApp? _pickedApp;
    private bool _choosingApp;

    /// <summary>Creates the editor for an existing action, or for a new one optionally prefilled from a dropped item.</summary>
    /// <param name="reloadLatest">Loads the latest configuration after a save found actions.json changed on disk.</param>
    internal ActionPropertiesWindow(Window owner, string directory, PopupConfiguration configuration,
        ActionDefinition? action, ActionDraft? draft, Func<Task<PopupConfiguration?>> reloadLatest)
    {
        InitializeComponent();
        _window = WindowNative.GetWindowHandle(this);
        _directory = directory;
        _configuration = configuration;
        _reloadLatest = reloadLatest;
        _original = action;
        Title = action is null ? "Add action" : "Action properties";
        SaveButton.Content = action is null ? "Add" : "Save";
        OwnedWindow.Configure(this, owner, Root, new DialogSize(520, 760, MinimumWidth: 440, MinimumHeight: 420, MaximumWidth: 900, MaximumHeight: 1200));
        ActionDetails.IsExpanded = action is null;
        LaunchOptionsPanel.IsExpanded = action is null;
        OriginalName.Text = action?.OriginalName ?? draft?.OriginalName ?? "New action";
        DisplayName.Text = action?.DisplayName ?? string.Empty;
        AliasesBox.Text = action is null ? string.Empty : ActionAliases.Format(action.Aliases);
        // An action added by hand starts with its target, so lead the eye there: both sections start expanded (above)
        // and the target box takes focus once the window opens.
        _focusTargetOnOpen = action is null && draft is null;

        AddType(ActionType.File, "File");
        AddType(ActionType.Application, "Desktop application");
        AddType(ActionType.PackagedApplication, "Windows app");
        AddType(ActionType.Shortcut, "Windows shortcut (.lnk)");
        AddType(ActionType.Folder, "Folder");
        AddType(ActionType.Website, "Website");
        AddType(ActionType.Uri, "URI");
        if (action is not null && !SelectType(action.Type))
        {
            AddType(action.Type, action.Type.ToString());
        }

        SelectType(action?.Type ?? draft?.Type ?? ActionType.File);
        TargetBox.Text = action?.Target ?? draft?.Target ?? string.Empty;
        _lastTarget = ActionInference.NormalizeTarget(TargetBox.Text);
        ArgumentsBox.Text = action is null ? string.Empty : string.Join('\r', action.Arguments);
        _initialArguments = ArgumentsBox.Text;
        WorkingDirectory.Text = action?.WorkingDirectory ?? string.Empty;
        WindowState.SelectedIndex = (int)(action?.LaunchOptions.WindowState ?? LaunchWindowState.Normal);
        RefreshIcon.IsChecked = action?.Icon.RefreshOnStartup ?? true;
        IconPath.Text = action?.Icon.CustomSource?.Path ?? string.Empty;
        if (action?.Icon.Mode == IconMode.Custom)
        {
            CustomIcon.IsChecked = true;
        }
        else
        {
            DefaultIcon.IsChecked = true;
        }

        Root.Loaded += OnOpened;
        Closed += OnClosed;
        AppWindow.Closing += (_, args) => args.Cancel = _saving;
        Root.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Escape && !_saving && !_choosingApp)
            {
                args.Handled = true;
                Close();
            }
        };
    }

    /// <summary>Shows the window and completes when it closes.</summary>
    internal Task ShowAsync()
    {
        OwnedWindow.Show(this);
        return _closed.Task;
    }

    internal PopupConfiguration? Saved { get; private set; }

    /// <summary>Whether the default icon was refreshed, so the launcher should drop its cached copy even without a save.</summary>
    internal bool IconRefreshed => _iconRefreshed;

    private ActionType SelectedType => (ActionType)((ComboBoxItem)TypeChoice.SelectedItem).Tag;

    private void AddType(ActionType type, string label) =>
        TypeChoice.Items.Add(new ComboBoxItem { Content = label, Tag = type });

    private bool SelectType(ActionType type)
    {
        foreach (ComboBoxItem item in TypeChoice.Items)
        {
            if (Equals(item.Tag, type))
            {
                _selectingType = true;
                try
                {
                    TypeChoice.SelectedItem = item;
                }
                finally
                {
                    _selectingType = false;
                }

                return true;
            }
        }

        return false;
    }

    private void OnRestoreName(object sender, RoutedEventArgs args) => DisplayName.Text = string.Empty;

    private void ShowError(string? message)
    {
        ErrorMessage.Message = message ?? string.Empty;
        ErrorMessage.IsOpen = message is not null;
    }

    private async void OnTypeChanged(object sender, SelectionChangedEventArgs args)
    {
        var type = SelectedType;
        TargetBrowse.IsEnabled = type is ActionType.Application or ActionType.Shortcut or ActionType.File or ActionType.Folder
            or ActionType.PackagedApplication;
        ArgumentsBox.IsEnabled = type is ActionType.Application or ActionType.Command or ActionType.PowerShellScript or ActionType.BatchScript;
        WorkingDirectory.IsEnabled = type != ActionType.PackagedApplication;
        PlaceholderIcon.Symbol = type switch
        {
            ActionType.Website => Symbol.World,
            ActionType.PackagedApplication => Symbol.AllApps,
            _ => Symbol.Link,
        };

        if (_opened && !_selectingType && DefaultIcon.IsChecked == true)
        {
            IconPreview.Source = null;
            PlaceholderIcon.Visibility = Visibility.Visible;
            await UpdatePreviewAsync();
        }
    }

    private async void OnIconModeChanged(object sender, RoutedEventArgs args)
    {
        var custom = ReferenceEquals(sender, CustomIcon);
        RefreshIcon.IsEnabled = !custom;
        RefreshIconButton.IsEnabled = !custom;
        IconPath.IsEnabled = custom;
        IconBrowse.IsEnabled = custom;
        await UpdatePreviewAsync();
    }

    private async void OnOpened(object sender, RoutedEventArgs args)
    {
        _opened = true;
        if (_focusTargetOnOpen)
        {
            // Wait for the expanders to lay out, then show the focus ring so the field stands out.
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                TargetBox.Focus(FocusState.Keyboard);
                TargetBox.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false, VerticalAlignmentRatio = 0.5 });
            });
        }

        await UpdatePreviewAsync();
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _opened = false;
        _previewCancellation?.Cancel();
        _closed.TrySetResult();
    }

    private void OnTargetChanged(object sender, TextChangedEventArgs args)
    {
        if (!_opened)
        {
            return;
        }

        var target = ActionInference.NormalizeTarget(TargetBox.Text);
        if (target == _lastTarget)
        {
            return;
        }

        _lastTarget = target;
        if (ActionInference.FromUri(target) is { Type: ActionType.Website })
        {
            SelectType(ActionType.Website);
        }
    }

    private void OnCancel(object sender, RoutedEventArgs args)
    {
        if (!_saving)
        {
            Close();
        }
    }

    /// <summary>Removes quotes from a pasted path, such as one copied with Explorer's "Copy as path".</summary>
    private async void OnPathFieldLostFocus(object sender, RoutedEventArgs args)
    {
        NormalizePath((TextBox)sender);
        if (ReferenceEquals(sender, IconPath))
        {
            await UpdatePreviewAsync();
        }
    }

    /// <summary>
    /// Removes quotes from a pasted target and, for a new file action, infers the type and name as browsing does.
    /// </summary>
    private async void OnTargetLostFocus(object sender, RoutedEventArgs args)
    {
        var target = NormalizePath(TargetBox);
        if (_original is null && target.Length > 0 && !string.Equals(target, _inferredFrom, StringComparison.Ordinal))
        {
            _inferredFrom = target;
            if (SelectedType == ActionType.File && ActionInference.FromUri(target) is null)
            {
                SelectType(ActionInference.TypeFromExtension(target));
            }

            OriginalName.Text = ActionInference.InferName(SelectedType, target);
        }

        await UpdatePreviewAsync();
    }

    private static string NormalizePath(TextBox box)
    {
        var normalized = ActionInference.NormalizeTarget(box.Text);
        if (!string.Equals(normalized, box.Text, StringComparison.Ordinal))
        {
            box.Text = normalized;
        }

        return normalized;
    }

    /// <summary>Reads the default icon from the target again; saving also drops any cached icon file.</summary>
    private async void OnRefreshIcon(object sender, RoutedEventArgs args)
    {
        _iconRefreshed = true;
        await UpdatePreviewAsync();
    }

    private async Task UpdatePreviewAsync()
    {
        if (!_opened)
        {
            return;
        }

        _previewCancellation?.Cancel();
        using var cancellation = new CancellationTokenSource();
        _previewCancellation = cancellation;
        var version = ++_previewVersion;
        try
        {
            var custom = CustomIcon.IsChecked == true;
            var field = custom ? IconPath : TargetBox;
            var source = OptionalText(field);
            var type = SelectedType;
            var image = source is null ? null : custom
                ? await ActionIconLoader.LoadAsync(_directory, source, 96, custom: true)
                : await ActionIconLoader.LoadDefaultAsync(_directory, source, 96, type, cancellation.Token);

            if (_opened && version == _previewVersion && type == SelectedType && source == OptionalText(field))
            {
                IconPreview.Source = image;
                PlaceholderIcon.Visibility = image is null ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        finally
        {
            if (version == _previewVersion)
            {
                _previewCancellation = null;
            }
        }
    }

    private async void OnBrowseApps(object sender, RoutedEventArgs args)
    {
        if (_choosingApp)
        {
            return;
        }

        _choosingApp = true;
        AppBrowse.IsEnabled = false;
        ShowError(null);
        try
        {
            var installed = await InstalledApps.ReadAsync();
            if (!_opened)
            {
                return;
            }

            if (installed.Count == 0)
            {
                ShowError("Windows did not return any installed apps.");
                return;
            }

            var apps = installed.Select(app => new InstalledAppItem(app)).ToArray();
            var search = new TextBox { PlaceholderText = "Search apps" };
            AutomationProperties.SetName(search, "Search installed apps");
            var list = new ListView
            {
                ItemsSource = apps,
                ItemTemplate = (DataTemplate)Root.Resources["InstalledAppRow"],
                ItemContainerStyle = (Style)Root.Resources["InstalledAppContainer"],
                Height = 280,
            };
            AutomationProperties.SetName(list, "Installed apps");
            var panel = new StackPanel { Spacing = 8, Width = Math.Min(400, Root.XamlRoot.Size.Width - 72) };
            panel.Children.Add(search);
            panel.Children.Add(list);
            var dialog = new ContentDialog
            {
                XamlRoot = Root.XamlRoot,
                RequestedTheme = Root.RequestedTheme,
                Title = "Choose a Windows app",
                Content = panel,
                PrimaryButtonText = "Select",
                CloseButtonText = "Cancel",
                IsPrimaryButtonEnabled = false,
                DefaultButton = ContentDialogButton.Primary,
            };
            list.ContainerContentChanging += async (_, change) =>
            {
                if (!change.InRecycleQueue && change.Item is InstalledAppItem item)
                {
                    AutomationProperties.SetName(change.ItemContainer, item.Name);
                    await item.LoadIconAsync(_directory, Root.XamlRoot.RasterizationScale);
                }
            };
            search.TextChanged += (_, _) =>
            {
                var query = search.Text.Trim();
                list.ItemsSource = apps.Where(app => app.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToArray();
            };
            list.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = list.SelectedItem is InstalledAppItem;
            InstalledAppItem? doubleClicked = null;
            list.AddHandler(UIElement.DoubleTappedEvent, new DoubleTappedEventHandler((_, tap) =>
            {
                var source = tap.OriginalSource as DependencyObject;
                while (source is not null && !ReferenceEquals(source, list) && source is not ListViewItem)
                {
                    source = VisualTreeHelper.GetParent(source);
                }

                if (source is ListViewItem row && list.ItemFromContainer(row) is InstalledAppItem app)
                {
                    doubleClicked = app;
                    tap.Handled = true;
                    dialog.Hide();
                }
            }), handledEventsToo: true);
            var result = await dialog.ShowAsync();
            var selected = doubleClicked ?? (result == ContentDialogResult.Primary ? list.SelectedItem as InstalledAppItem : null);
            if (_opened && selected is not null)
            {
                var app = selected.App;
                _pickedApp = app;
                TargetBox.Text = app.Id;
                _inferredFrom = app.Id;
                SelectType(ActionType.PackagedApplication);
                OriginalName.Text = app.Name;
                await UpdatePreviewAsync();
            }
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException
            or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            if (_opened)
            {
                ShowError("The Windows app list could not be opened.");
            }
        }
        finally
        {
            _choosingApp = false;
            AppBrowse.IsEnabled = true;
        }
    }

    private async void OnBrowseTarget(object sender, RoutedEventArgs args)
    {
        var type = SelectedType;
        if (type == ActionType.Folder)
        {
            try
            {
                var picker = new FolderPicker();
                picker.FileTypeFilter.Add("*");
                InitializeWithWindow.Initialize(picker, _window);
                var folder = await picker.PickSingleFolderAsync();
                if (folder is not null)
                {
                    TargetBox.Text = folder.Path;
                }
            }
            catch (COMException)
            {
                ShowError("The folder picker could not be opened.");
            }

            return;
        }

        var path = await PickFileAsync(type switch
        {
            ActionType.Application => [".exe"],
            ActionType.Shortcut => [".lnk"],
            _ => ["*"],
        });
        if (path is not null)
        {
            TargetBox.Text = path;
            _inferredFrom = path;
            if (type == ActionType.PackagedApplication || (_original is null && type == ActionType.File))
            {
                SelectType(ActionInference.TypeFromExtension(path));
            }

            if (_original is null)
            {
                OriginalName.Text = ActionInference.InferName(SelectedType, path);
            }

            await UpdatePreviewAsync();
        }
    }

    private async void OnBrowseIcon(object sender, RoutedEventArgs args)
    {
        var path = await PickFileAsync([".ico", ".png", ".jpg", ".jpeg", ".bmp", ".svg"]);
        if (path is not null)
        {
            IconPath.Text = path;
            await UpdatePreviewAsync();
        }
    }

    private async Task<string?> PickFileAsync(string[] extensions)
    {
        try
        {
            var picker = new FileOpenPicker();
            foreach (var extension in extensions)
            {
                picker.FileTypeFilter.Add(extension);
            }

            InitializeWithWindow.Initialize(picker, _window);
            return (await picker.PickSingleFileAsync())?.Path;
        }
        catch (COMException)
        {
            ShowError("The file picker could not be opened.");
            return null;
        }
    }

    private async void OnSave(object sender, RoutedEventArgs args)
    {
        if (_saving)
        {
            return;
        }

        var target = NormalizePath(TargetBox);
        _ = NormalizePath(IconPath);
        _ = NormalizePath(WorkingDirectory);
        var type = SelectedType;
        var iconPath = OptionalText(IconPath);
        var customIcon = CustomIcon.IsChecked == true;
        var error = ValidateTarget(type, target);
        if (error is not null || (customIcon && iconPath is null))
        {
            ShowError(error ?? "Enter a source path for the custom icon.");
            if (error is not null)
            {
                LaunchOptionsPanel.IsExpanded = true;
            }

            return;
        }

        var pickedName = type == ActionType.PackagedApplication && _pickedApp?.Id == target ? _pickedApp.Name : null;
        var original = _original ?? new ActionDefinition
        {
            Id = Guid.NewGuid(), Type = type, Target = target, OriginalName = pickedName ?? ActionInference.InferName(type, target),
        };
        var icon = original.Icon with
        {
            Mode = customIcon ? IconMode.Custom : IconMode.Default,
            RefreshOnStartup = RefreshIcon.IsChecked == true,
        };
        if (!string.Equals(iconPath, icon.CustomSource?.Path, StringComparison.Ordinal))
        {
            icon = icon with { CustomSource = iconPath is null ? null : new ActionIconSource(iconPath), AssetPath = null, CachePath = null };
        }

        if (icon.Mode != original.Icon.Mode
            || (icon.Mode == IconMode.Default && (original.Target != target || original.Type != type || _iconRefreshed)))
        {
            icon = icon with { CachePath = null };
        }

        var arguments = original.Arguments;
        if (!ArgumentsBox.IsEnabled && (_original is null || type != original.Type))
        {
            arguments = [];
        }
        else if (ArgumentsBox.Text != _initialArguments)
        {
            arguments = ArgumentsBox.Text.Length == 0 ? [] : [.. ArgumentsBox.Text.ReplaceLineEndings("\n").Split('\n')];
        }

        var action = original with
        {
            Type = type,
            OriginalName = pickedName ?? original.OriginalName,
            DisplayName = OptionalText(DisplayName),
            Aliases = ActionAliases.Parse(AliasesBox.Text),
            Target = target,
            Arguments = arguments,
            WorkingDirectory = type == ActionType.PackagedApplication ? null : OptionalText(WorkingDirectory),
            LaunchOptions = original.LaunchOptions with { WindowState = (LaunchWindowState)WindowState.SelectedIndex },
            Icon = icon,
        };
        SetSaving(true);
        ShowError(null);
        var conflict = false;
        try
        {
            var (catalog, revision) = await Task.Run(() =>
                ConfigurationDocuments.SaveActionAsync(_directory, _configuration, action, CancellationToken.None));
            Saved = _configuration with { Catalog = catalog, ActionsRevision = revision };
        }
        catch (ConfigurationChangedException)
        {
            conflict = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            ShowError(exception is InvalidDataException
                ? exception.Message
                : "Could not save the action. Check that actions.json is writable and try again.");
            return;
        }
        finally
        {
            if (!conflict)
            {
                SetSaving(false);
            }
        }

        if (conflict)
        {
            await RebaseAfterConflictAsync();
            return;
        }

        Close();
    }

    /// <summary>
    /// actions.json changed on disk since this window opened. The launcher loads the latest version, and this action is
    /// based on it from now on: the fields shown here are kept, so saving again applies them over the latest version of the
    /// action, while fields not shown here, such as its order, come from the latest version.
    /// </summary>
    private async Task RebaseAfterConflictAsync()
    {
        var latest = await _reloadLatest();
        SetSaving(false);
        if (!_opened)
        {
            return;
        }

        if (latest is null)
        {
            ShowError("actions.json was changed outside Quick Action Menu and now has an error. Close this window and check the file.");
            SaveButton.IsEnabled = false;
            return;
        }

        if (_original is not null)
        {
            var current = latest.Catalog.Actions.FirstOrDefault(candidate => candidate.Id == _original.Id);
            if (current is null)
            {
                ShowError("This action was deleted outside Quick Action Menu, so it cannot be saved.");
                SaveButton.IsEnabled = false;
                return;
            }

            _original = current;
        }

        _configuration = latest;
        ShowError("actions.json was changed outside Quick Action Menu. Save again to apply what is shown here to the latest "
            + "version, or Cancel to keep that version.");
    }

    private void SetSaving(bool saving)
    {
        _saving = saving;
        Root.IsHitTestVisible = !saving;
        SaveButton.IsEnabled = CancelButton.IsEnabled = !saving;
    }

    private static string? OptionalText(TextBox box) => string.IsNullOrWhiteSpace(box.Text) ? null : box.Text.Trim();

    private static string? ValidateTarget(ActionType type, string target)
    {
        if (target.Length == 0)
        {
            return "Enter a target.";
        }

        return type switch
        {
            ActionType.Application when !Environment.ExpandEnvironmentVariables(target).EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                => "Choose an .exe file.",
            ActionType.Shortcut when !Environment.ExpandEnvironmentVariables(target).EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                => "Choose a .lnk file.",
            ActionType.PackagedApplication when !InstalledApps.IsValidId(target) => "Choose an installed Windows app.",
            ActionType.Website when !Uri.TryCreate(target, UriKind.Absolute, out var website)
                || website.Scheme is not ("http" or "https") => "Enter an absolute HTTP or HTTPS URL.",
            ActionType.Uri when !Uri.TryCreate(target, UriKind.Absolute, out var uri) || uri.IsFile
                || !target.StartsWith(uri.Scheme + ":", StringComparison.OrdinalIgnoreCase) => "Enter an absolute URI with a registered protocol.",
            _ => null,
        };
    }
}
