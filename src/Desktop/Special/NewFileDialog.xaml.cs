using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

using WinContextMenuEditor.Application.Commands;
using WinContextMenuEditor.Application.NewFiles;
using WinContextMenuEditor.Desktop.Commands;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Special;

/// <summary>What a new file can have in it, as a line of the list. Null for what only an app can make, and what stays as it is.</summary>
internal sealed partial record ContentChoice(NewFileContent? Content, string Name)
{
    /// <summary>What the box shows, and what a screen reader says.</summary>
    public override string ToString() => Name;
}

/// <summary>Asks for the settings of an item of the submenu "New".</summary>
internal sealed partial class NewFileDialog
{
    private const int MostSuggestions = 8;

    private readonly CommandTools _tools;
    private readonly NewFileItem? _item;
    private readonly IReadOnlyList<string> _taken;
    private readonly IReadOnlyList<string> _extensions;

    private string _suggestedName = "";

    /// <param name="item">The one to change; null for a new one.</param>
    /// <param name="taken">The extensions that have an item.</param>
    /// <param name="extensions">Those that are registered.</param>
    public NewFileDialog(CommandTools tools, NewFileItem? item, IReadOnlyList<string> taken, IReadOnlyList<string> extensions)
    {
        (_tools, _item, _taken, _extensions) = (tools, item, taken, extensions);
        InitializeComponent();

        Title = item is null ? UiText.AddNewFile : UiText.EditTitle(item.Name);
        PrimaryButtonText = item is null ? UiText.Add : UiText.Save;
        CloseButtonText = UiText.Cancel;

        var isMadeByApp = item?.Template.Content is NewFileContent.Bytes or NewFileContent.Folder or NewFileContent.Program;
        if (isMadeByApp)
            ContentBox.Items.Add(new ContentChoice(Content: null, UiText.ContentOfApp));
        ContentBox.Items.Add(new ContentChoice(NewFileContent.Empty, UiText.ContentEmpty));
        ContentBox.Items.Add(new ContentChoice(NewFileContent.Text, UiText.ContentText));
        ContentBox.Items.Add(new ContentChoice(NewFileContent.Copy, UiText.ContentCopy));
        ContentBox.SelectedItem = ContentBox.Items.OfType<ContentChoice>().First(choice => choice.Content == (isMadeByApp ? null : item?.Template.Content ?? NewFileContent.Empty));
        if (item is null)
            return;

        ExtensionBox.Text = item.Extension;
        ExtensionBox.IsEnabled = false;
        (NameBox.Text, IconBox.Text, AboveLineBox.IsChecked) = (item.Name, item.StoredIcon, item.IsAboveLine);
        AboveLineBox.IsEnabled = !NewFilePlanner.IsAlwaysAboveLine(item);
        if (item.Template is { Content: NewFileContent.Text, Detail: var text })
            TextOfFileBox.Text = text;
        if (item.Template is { Content: NewFileContent.Copy, Detail: var file })
            CopyBox.Text = file;
    }

    /// <summary>Null until the user has saved.</summary>
    public NewFileSettings? Settings { get; private set; }

    /// <summary>What Windows calls the type now; null when it has no name.</summary>
    public string? TypeName { get; private set; }

    private string Extension => new FileFilter(FileFilterKind.Extensions, ExtensionBox.Text).Extensions is [var extension, ..] ? extension : "";

    private NewFileContent? Chosen => (ContentBox.SelectedItem as ContentChoice)?.Content;

    /// <summary>Shows what is wrong.</summary>
    /// <returns>True when nothing is.</returns>
    private bool Check()
    {
        var extension = Extension;
        return FieldProblems.Tell(
            (ExtensionBox, ExtensionProblem, _item is not null ? "" : !FileFilter.IsExtension(extension) ? UiText.ProblemNoExtension : _taken.Contains(extension, StringComparer.OrdinalIgnoreCase) ? UiText.ExtensionTaken : ""),
            (NameBox, NameProblem, NameBox.Text.Trim().Length == 0 ? UiText.ProblemNameMissing : NameBox.Text.TrimStart().StartsWith('@') && NameBox.Text != _item?.Name ? UiText.ProblemNameIsReference : ""),
            (CopyBox, ContentProblem, Chosen is NewFileContent.Copy && _tools.Files.Find(CopyBox.Text) is null ? UiText.ProblemFileNotFound : ""),
            (IconBox, IconProblem, IconBox.Text.Trim().Length > 0 && IconBox.Text != _item?.StoredIcon && _tools.Reader.FindIcon(IconBox.Text) is null ? UiText.ProblemIconNotFound : ""));
    }

    /// <summary>The type may have a name already. It takes the place of the last one of these, but of nothing the user wrote.</summary>
    private void SuggestName()
    {
        if (_item is not null || !FileFilter.IsExtension(Extension))
            return;

        TypeName = _tools.Reader.TypeNameOf(Extension);
        if (NameBox.Text != _suggestedName)
            return;

        NameBox.Text = _suggestedName = TypeName ?? "";
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!Check())
        {
            args.Cancel = true;
            return;
        }

        SuggestName();
        Settings = new NewFileSettings(
            Extension, NameBox.Text.Trim(), IconBox.Text.Trim(),
            Chosen switch
            {
                NewFileContent.Text => new NewFileTemplate(NewFileContent.Text, TextOfFileBox.Text.ReplaceLineEndings("\r\n")),
                NewFileContent.Copy => new NewFileTemplate(NewFileContent.Copy, _tools.Files.Find(CopyBox.Text) ?? CopyBox.Text),
                NewFileContent.Empty => new NewFileTemplate(NewFileContent.Empty, ""),
                _ => null,
            },
            AboveLineBox.IsChecked is true);
    }

    private void OnExtensionTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason is AutoSuggestionBoxTextChangeReason.UserInput)
            sender.ItemsSource = _extensions.Where(extension => sender.Text.Trim().Length > 0 && extension.StartsWith(Extension, StringComparison.OrdinalIgnoreCase)).Take(MostSuggestions).ToList();
    }

    private void OnExtensionSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) => SuggestName();

    private void OnExtensionLostFocus(object sender, RoutedEventArgs e) => SuggestName();

    private void OnContentSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        TextOfFileBox.Visibility = Chosen is NewFileContent.Text ? Visibility.Visible : Visibility.Collapsed;
        CopyRow.Visibility = Chosen is NewFileContent.Copy ? Visibility.Visible : Visibility.Collapsed;
        FieldProblems.Tell((CopyBox, ContentProblem, ""));
    }

    private async void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker(_tools.Window);
        picker.FileTypeFilter.Add("*");
        if (await picker.PickSingleFileAsync() is { Path: var path })
            CopyBox.Text = path;
    }

    private void OnChooseIconClick(object sender, RoutedEventArgs e)
    {
        if (_tools.Shell.PickIcon(Win32Interop.GetWindowFromWindowId(_tools.Window), IconBox.Text) is { } icon)
            IconBox.Text = icon;
    }
}
