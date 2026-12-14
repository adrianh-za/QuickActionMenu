using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Infrastructure;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;
using ActionIconSource = QuickActionMenu.Core.Actions.IconSource;

namespace QuickActionMenu.App.Views;

public sealed partial class ShortcutPropertiesWindow : Window
{
    private readonly PopupConfiguration _configuration;
    private readonly ActionDefinition? _original;
    private readonly string _directory;
    private readonly nint _window;
    private readonly string _initialArguments;
    private readonly TaskCompletionSource _closed = new();
    private bool _focusTargetOnOpen;
    private int _previewVersion;
    private bool _opened;
    private bool _saving;

    /// <summary>Creates the editor for an existing action, or for a new one optionally prefilled from a dropped item.</summary>
    internal ShortcutPropertiesWindow(Window owner, string directory, PopupConfiguration configuration,
        ActionDefinition? action, ActionDraft? draft = null)
    {
        InitializeComponent();
        _window = WindowNative.GetWindowHandle(this);
        _directory = directory;
        _configuration = configuration;
        _original = action;
        Title = action is null ? "Add shortcut" : "Shortcut properties";
        SaveButton.Content = action is null ? "Add" : "Save";
        OwnedWindow.Configure(this, owner, Root, 520, 760, resizable: true);
        ShortcutDetails.IsExpanded = action is null;
        LaunchOptionsPanel.IsExpanded = action is null;
        OriginalName.Text = action?.OriginalName ?? draft?.OriginalName ?? "New shortcut";
        DisplayName.Text = action?.DisplayName ?? string.Empty;
        // A shortcut added by hand starts with its target, so lead the eye there: both sections start expanded (above)
        // and the target box takes focus once the window opens.
        _focusTargetOnOpen = action is null && draft is null;

        AddType(ActionType.File, "File");
        AddType(ActionType.Application, "Desktop application");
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
        ArgumentsBox.Text = action is null ? string.Empty : string.Join('\r', action.Arguments);
        _initialArguments = ArgumentsBox.Text;
        WorkingDirectory.Text = action?.WorkingDirectory ?? string.Empty;
        WindowState.SelectedIndex = (int)(action?.LaunchOptions.WindowState ?? LaunchWindowState.Normal);
        EnabledBox.IsChecked = action?.Enabled ?? true;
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
            if (args.Key == VirtualKey.Escape && !_saving)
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

    private ActionType SelectedType => (ActionType)((ComboBoxItem)TypeChoice.SelectedItem).Tag;

    private void AddType(ActionType type, string label) =>
        TypeChoice.Items.Add(new ComboBoxItem { Content = label, Tag = type });

    private bool SelectType(ActionType type)
    {
        foreach (ComboBoxItem item in TypeChoice.Items)
        {
            if (Equals(item.Tag, type))
            {
                TypeChoice.SelectedItem = item;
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

    private void OnTypeChanged(object sender, SelectionChangedEventArgs args)
    {
        var type = SelectedType;
        TargetBrowse.IsEnabled = type is ActionType.Application or ActionType.Shortcut or ActionType.File or ActionType.Folder;
        ArgumentsBox.IsEnabled = type is ActionType.Application or ActionType.Command or ActionType.PowerShellScript or ActionType.BatchScript;
    }

    private async void OnIconModeChanged(object sender, RoutedEventArgs args)
    {
        var custom = ReferenceEquals(sender, CustomIcon);
        RefreshIcon.IsEnabled = !custom;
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
        _closed.TrySetResult();
    }

    private void OnCancel(object sender, RoutedEventArgs args)
    {
        if (!_saving)
        {
            Close();
        }
    }

    private async void OnPreviewFieldChanged(object sender, RoutedEventArgs args) => await UpdatePreviewAsync();

    private async Task UpdatePreviewAsync()
    {
        if (!_opened)
        {
            return;
        }

        var version = ++_previewVersion;
        var custom = CustomIcon.IsChecked == true;
        var source = OptionalText(custom ? IconPath : TargetBox);
        var image = source is not null && (custom || SelectedType is ActionType.Application or ActionType.Shortcut or ActionType.File or ActionType.Folder)
            ? await ShortcutIconLoader.LoadAsync(_directory, source, 96, custom, isFolder: !custom && SelectedType == ActionType.Folder)
            : null;

        if (_opened && version == _previewVersion)
        {
            IconPreview.Source = image;
            PlaceholderIcon.Visibility = image is null ? Visibility.Visible : Visibility.Collapsed;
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
            if (_original is null && type == ActionType.File)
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

        var target = TargetBox.Text.Trim();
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

        var original = _original ?? new ActionDefinition
        {
            Id = Guid.NewGuid(), Type = type, Target = target, OriginalName = ActionInference.InferName(type, target),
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

        if (icon.Mode != original.Icon.Mode || (icon.Mode == IconMode.Default && original.Target != target))
        {
            icon = icon with { CachePath = null };
        }

        var arguments = original.Arguments;
        if (!ArgumentsBox.IsEnabled && type != original.Type)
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
            DisplayName = OptionalText(DisplayName),
            Target = target,
            Arguments = arguments,
            WorkingDirectory = OptionalText(WorkingDirectory),
            LaunchOptions = original.LaunchOptions with { WindowState = (LaunchWindowState)WindowState.SelectedIndex },
            Icon = icon,
            Enabled = EnabledBox.IsChecked == true,
        };
        SetSaving(true);
        ShowError(null);
        try
        {
            var (catalog, revision) = await Task.Run(() =>
                ConfigurationDocuments.SaveActionAsync(_directory, _configuration, action, CancellationToken.None));
            Saved = _configuration with { Catalog = catalog, ActionsRevision = revision };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            ShowError(exception is InvalidDataException
                ? exception.Message
                : "Could not save the shortcut. Check that actions.json is writable and try again.");
            return;
        }
        finally
        {
            SetSaving(false);
        }

        Close();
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
            ActionType.Website when !Uri.TryCreate(target, UriKind.Absolute, out var website)
                || website.Scheme is not ("http" or "https") => "Enter an absolute HTTP or HTTPS URL.",
            ActionType.Uri when !Uri.TryCreate(target, UriKind.Absolute, out var uri) || uri.IsFile
                || !target.StartsWith(uri.Scheme + ":", StringComparison.OrdinalIgnoreCase) => "Enter an absolute URI with a registered protocol.",
            _ => null,
        };
    }
}
