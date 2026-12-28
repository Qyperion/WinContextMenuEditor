using System.Buffers.Binary;
using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace WinContextMenuEditor.IntegrationTests.TestSupport;

/// <summary>Signs a program the way Windows wants it (Authenticode), with a certificate that nobody but the test vouches for. Nothing is put
/// into a store of certificates or of keys.</summary>
internal static class OwnSignature
{
    private const string SignedData = "1.2.840.113549.1.7.2";
    private const string ContentType = "1.2.840.113549.1.9.3";
    private const string Digest = "1.2.840.113549.1.9.4";
    private const string Sha256 = "2.16.840.1.101.3.4.2.1";
    private const string Rsa = "1.2.840.113549.1.1.1";
    private const string ProgramDigest = "1.3.6.1.4.1.311.2.1.4";
    private const string Program = "1.3.6.1.4.1.311.2.1.15";

    /// <param name="server">Where the certificate says that more about it is to be had: who issued it, and whether it was taken back.</param>
    public static void Sign(string file, string name, Uri server)
    {
        using var ownerKey = RSA.Create(2048);
        using var issuerKey = RSA.Create(2048);
        using var issuer = IssuerOf(issuerKey);
        using var certificate = CertificateFor(name, ownerKey, issuer, server);

        var bytes = File.ReadAllBytes(file);
        Array.Resize(ref bytes, (bytes.Length + 7) / 8 * 8);
        var optional = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3C)) + 24;
        var directory = optional + (BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(optional)) == 0x20B ? 112 : 96) + 4 * 8;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(bytes, 0, optional + 64);
        hash.AppendData(bytes, optional + 68, directory - optional - 68);
        hash.AppendData(bytes, directory + 8, bytes.Length - directory - 8);

        var signature = SignatureOf(hash.GetHashAndReset(), certificate, ownerKey);
        var entry = new byte[(8 + signature.Length + 7) / 8 * 8];
        BinaryPrimitives.WriteInt32LittleEndian(entry, entry.Length);
        BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(4), 0x0002_0200);
        signature.CopyTo(entry, 8);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(directory), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(directory + 4), entry.Length);
        File.WriteAllBytes(file, [.. bytes, .. entry]);
    }

    private static X509Certificate2 IssuerOf(RSA key)
    {
        var request = new CertificateRequest("CN=Nobody Windows knows", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(certificateAuthority: true, hasPathLengthConstraint: false, 0, critical: true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private static X509Certificate2 CertificateFor(string name, RSA key, X509Certificate2 issuer, Uri server)
    {
        var subject = new X500DistinguishedNameBuilder();
        subject.AddCommonName(name);
        var request = new CertificateRequest(subject.Build(), key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.3")], critical: false));
        request.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension([new Uri(server, "status").ToString()], [new Uri(server, "issuer.cer").ToString()]));
        request.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([new Uri(server, "taken-back.crl").ToString()]));
        return request.Create(issuer, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1), Guid.NewGuid().ToByteArray());
    }

    private static byte[] SignatureOf(byte[] hash, X509Certificate2 certificate, RSA key)
    {
        var content = ContentOf(hash);
        return Written(writer => In(writer, () =>
        {
            writer.WriteObjectIdentifier(SignedData);
            In(writer, 0, () => In(writer, () =>
            {
                writer.WriteInteger(1);
                InSet(writer, () => Algorithm(writer, Sha256));
                In(writer, () =>
                {
                    writer.WriteObjectIdentifier(ProgramDigest);
                    In(writer, 0, () => writer.WriteEncodedValue(content));
                });
                In(writer, 0, () => writer.WriteEncodedValue(certificate.RawData));
                InSet(writer, () => WriteSigner(writer, AttributesOf(content), certificate, key));
            }));
        }));
    }

    /// <summary>What is signed: the hash of the program, and that it is one of a program.</summary>
    private static byte[] ContentOf(byte[] hash) => Written(writer => In(writer, () =>
    {
        In(writer, () =>
        {
            writer.WriteObjectIdentifier(Program);
            In(writer, () =>
            {
                writer.WriteBitString([]);
                In(writer, 0, () => In(writer, 2, () => writer.WriteEncodedValue(Tagged(0x80, Encoding.BigEndianUnicode.GetBytes("<<<Obsolete>>>")))));
            });
        });
        In(writer, () =>
        {
            Algorithm(writer, Sha256);
            writer.WriteOctetString(hash);
        });
    }));

    private static byte[] AttributesOf(byte[] content)
    {
        AsnDecoder.ReadSequence(content, AsnEncodingRules.DER, out var start, out var length, out _);
        return Written(writer => InSet(writer, () =>
        {
            Attribute(ContentType, () => writer.WriteObjectIdentifier(ProgramDigest));
            Attribute(Digest, () => writer.WriteOctetString(SHA256.HashData(content.AsSpan(start, length))));

            void Attribute(string kind, Action write) => In(writer, () =>
            {
                writer.WriteObjectIdentifier(kind);
                InSet(writer, write);
            });
        }));
    }

    private static void WriteSigner(AsnWriter writer, byte[] attributes, X509Certificate2 certificate, RSA key) => In(writer, () =>
    {
        writer.WriteInteger(1);
        In(writer, () =>
        {
            writer.WriteEncodedValue(certificate.IssuerName.RawData);
            writer.WriteInteger(certificate.SerialNumberBytes.Span);
        });
        Algorithm(writer, Sha256);

        // What is signed is a set; here it stands under another tag.
        writer.WriteEncodedValue([0xA0, .. attributes[1..]]);
        Algorithm(writer, Rsa);
        writer.WriteOctetString(key.SignData(attributes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    });

    private static byte[] Written(Action<AsnWriter> write)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        write(writer);
        return writer.Encode();
    }

    private static void In(AsnWriter writer, Action write)
    {
        writer.PushSequence();
        write();
        writer.PopSequence();
    }

    private static void In(AsnWriter writer, int tag, Action write)
    {
        var context = new Asn1Tag(TagClass.ContextSpecific, tag);
        writer.PushSequence(context);
        write();
        writer.PopSequence(context);
    }

    private static void InSet(AsnWriter writer, Action write)
    {
        writer.PushSetOf();
        write();
        writer.PopSetOf();
    }

    private static void Algorithm(AsnWriter writer, string algorithm) => In(writer, () =>
    {
        writer.WriteObjectIdentifier(algorithm);
        writer.WriteNull();
    });

    private static byte[] Tagged(byte tag, byte[] content) => [tag, (byte)content.Length, .. content];
}
