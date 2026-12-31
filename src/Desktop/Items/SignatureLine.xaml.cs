using Microsoft.UI.Xaml;

using WinContextMenuEditor.Application.Browsing;
using WinContextMenuEditor.Application.SystemAccess;
using WinContextMenuEditor.Domain;

namespace WinContextMenuEditor.Desktop.Items;

/// <summary>Says who signed the program or the library of the item that is open.</summary>
internal sealed partial class SignatureLine
{
    /// <summary>Whoever goes through the list with the arrow keys passes by most of the items, and nothing need be read for these.</summary>
    public static readonly TimeSpan TimeToPassBy = TimeSpan.FromMilliseconds(200);

    private MenuItem? _item;

    public SignatureLine() => InitializeComponent();

    public async Task ShowAsync(MenuItem item, ISignatures signatures)
    {
        _item = item;
        if (item.SignedFile is not { } file)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        Say(UiText.ReadingSignature, isWarning: false);
        Visibility = Visibility.Visible;
        await Task.Delay(TimeToPassBy);
        if (_item != item)
            return;

        var signature = await Task.Run(() => signatures.Of(file));
        if (_item != item)
            return;

        if (signature is null)
            Visibility = Visibility.Collapsed;
        else
            Say(Wording.Of(signature), isWarning: signature.State is SignatureState.Invalid or SignatureState.Unconfirmed);
    }

    private void Say(string text, bool isWarning)
    {
        SignerText.Text = text;
        WarningIcon.Visibility = isWarning ? Visibility.Visible : Visibility.Collapsed;
    }
}
