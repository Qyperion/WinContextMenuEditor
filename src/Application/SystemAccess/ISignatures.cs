namespace WinContextMenuEditor.Application.SystemAccess;

public enum SignatureState
{
    /// <summary>Nobody has signed the file.</summary>
    None,
    Valid,

    /// <summary>The file is as it was when it was signed, but Windows knows nobody who vouches for the name: anyone can write any name into
    /// a certificate of their own.</summary>
    Unconfirmed,

    /// <summary>The file was changed after it was signed, or Windows was told not to trust whoever signed it.</summary>
    Invalid,
}

/// <param name="Signer">The name in the certificate, made readable; null when the file has none.</param>
public sealed record FileSignature(SignatureState State, string? Signer)
{
    /// <summary>True for an app from the Store, which signs all of them itself, with the number of their maker in the place of the name.</summary>
    public bool IsOfStore => State is SignatureState.Valid && Guid.TryParse(Signer, out _);
}

public interface ISignatures
{
    /// <summary>Tells who signed a file, without asking anything of the network. The whole file is read: not for the thread of a
    /// window.</summary>
    /// <param name="path">A full path.</param>
    /// <returns>Null when that cannot be told: there is no such file, this user may not read it, or it is on another computer.</returns>
    FileSignature? Of(string path);
}
