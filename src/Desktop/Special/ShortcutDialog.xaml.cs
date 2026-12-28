using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.FileMenus;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Special;

/// <summary>A group of the menu under Win+X to put an item into; the folder is null for a new one.</summary>
internal sealed partial record GroupChoice(string? Folder, string Name)
{
    /// <summary>What the box shows, and what a screen reader says.</summary>
    public override string ToString() => Name;
}

/// <summary>Asks for the settings of an item that is a shortcut, in "Send to" or under Win+X.</summary>
internal sealed partial class ShortcutDialog
{
    private static readonly string[] Programs = [".exe", ".com", ".bat", ".cmd", ".msc", ".lnk"];

    private readonly CommandTools _tools;
    private readonly FileItem? _item;
    private readonly bool _isOfWinX;

    private string _suggestedName = "";

    /// <param name="item">The one to change; null for a new one.</param>
    /// <param name="groups">Those of the menu under Win+X, from its top; null for "Send to".</param>
    public ShortcutDialog(CommandTools tools, FileItem? item, IReadOnlyList<string>? groups)
    {
        (_tools, _item, _isOfWinX) = (tools, item, groups is not null || item is WinXItem);
        InitializeComponent();

        Title = item is not null ? UiText.EditTitle(item.Name) : _isOfWinX ? UiText.AddWinX : UiText.AddSendTo;
        PrimaryButtonText = item is null ? UiText.Add : UiText.Save;
        CloseButtonText = UiText.Cancel;
        FolderButton.Visibility = ArgumentsHint.Visibility = _isOfWinX ? Visibility.Collapsed : Visibility.Visible;

        // A file that is no shortcut has nothing but its name.
        TargetFields.Visibility = item is null or { IsShortcutToFile: true } ? Visibility.Visible : Visibility.Collapsed;
        if (item is not null)
        {
            (NameBox.Text, FileBox.Text, ArgumentsBox.Text, IconBox.Text) = (item.Name, item.Target, item.Arguments, item.StoredIcon);
            AdministratorBox.IsChecked = item.AsAdministrator;

            // Of a text that is there from the start the box tells nothing.
            OfferAdministrator(item.Target);
        }
        else if (groups is not null)
        {
            foreach (var group in groups)
                GroupBox.Items.Add(new GroupChoice(group, group));
            GroupBox.Items.Add(new GroupChoice(Folder: null, UiText.NewGroupAtTop));
            GroupBox.SelectedIndex = 0;
            GroupBox.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Null until the user has saved.</summary>
    public ShortcutSettings? Settings { get; private set; }

    /// <summary>Where a new item goes; null for a group of its own.</summary>
    public string? Group => (GroupBox.SelectedItem as GroupChoice)?.Folder;

    private bool HasTarget => TargetFields.Visibility is Visibility.Visible;

    /// <summary>The path without the quotation marks Explorer copies it in, or null when nothing is there.</summary>
    private string? FoundFile()
    {
        var file = CommandRules.ProgramFrom(FileBox.Text);
        return _tools.Files.Find(file) ?? (!_isOfWinX && _tools.Files.IsFolder(file) ? file : null);
    }

    private bool Check()
    {
        var name = NameBox.Text.Trim();
        return FieldProblems.Tell(
            (NameBox, NameProblem, name.Length == 0 ? UiText.ProblemNameMissing : name.StartsWith('@') && name != _item?.Name ? UiText.ProblemNameIsReference : ""),
            (FileBox, FileProblem, HasTarget && FileBox.Text != _item?.Target && FoundFile() is null ? UiText.ProblemFileNotFound : ""),
            (IconBox, IconProblem, HasTarget && IconBox.Text.Trim().Length > 0 && IconBox.Text != _item?.StoredIcon && _tools.Reader.FindIcon(IconBox.Text) is null ? UiText.ProblemIconNotFound : ""));
    }

    /// <summary>A new item is called like its file until the user names it.</summary>
    private void SuggestName()
    {
        if (_item is null && NameBox.Text == _suggestedName && FoundFile() is { } file)
            NameBox.Text = _suggestedName = _tools.Files.Describe(file)?.Description ?? Path.GetFileNameWithoutExtension(file);
    }

    /// <summary>What was ticked for a program is still so when the user comes back to it from something that starts without these rights.</summary>
    private void OfferAdministrator(string file)
    {
        AdministratorFields.Visibility = _isOfWinX ? ShortcutSettings.CanStartAsAdministrator(file) ? Visibility.Visible : Visibility.Collapsed
            : ShortcutSettings.CanSendAsAdministrator(file, _item) ? Visibility.Visible : Visibility.Collapsed;
        BatchFileHint.Visibility = !_isOfWinX && ShortcutSettings.RunsPartsOfNames(file) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!Check())
        {
            args.Cancel = true;
            return;
        }

        Settings = HasTarget
            ? new ShortcutSettings(NameBox.Text.Trim(), FileBox.Text == _item?.Target ? _item.Target : FoundFile() ?? FileBox.Text, ArgumentsBox.Text.Trim(), IconBox.Text.Trim()) { AsAdministrator = AdministratorBox.IsChecked is true }
            : ShortcutSettings.Of(_item!) with { Name = NameBox.Text.Trim() };
    }

    private void OnFileTextChanged(object sender, TextChangedEventArgs e) => OfferAdministrator(CommandRules.ProgramFrom(FileBox.Text));

    private void OnFileLostFocus(object sender, RoutedEventArgs e)
    {
        // By its name alone nobody sees that it is a program.
        OfferAdministrator(FoundFile() ?? CommandRules.ProgramFrom(FileBox.Text));
        SuggestName();
    }

    private async void OnChooseFileClick(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker(_tools.Window);
        foreach (var type in _isOfWinX ? Programs : ["*"])
            picker.FileTypeFilter.Add(type);
        if (await picker.PickSingleFileAsync() is not { Path: var path })
            return;

        FileBox.Text = path;
        SuggestName();
    }

    private async void OnChooseFolderClick(object sender, RoutedEventArgs e)
    {
        if (await new FolderPicker(_tools.Window).PickSingleFolderAsync() is not { Path: var path })
            return;

        FileBox.Text = path;
        SuggestName();
    }

    private void OnChooseIconClick(object sender, RoutedEventArgs e)
    {
        if (_tools.Shell.PickIcon(Win32Interop.GetWindowFromWindowId(_tools.Window), IconBox.Text.Length > 0 ? IconBox.Text : FileBox.Text) is { } icon)
            IconBox.Text = icon;
    }
}
