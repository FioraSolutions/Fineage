using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// SHA-256 SubjectPublicKeyInfo (SPKI) pin computation matching Fineage-Backend
/// <c>NetTlsSpki.ComputeSha256Pin</c> and <c>scripts/ensure-dev-net-tls.sh</c>.
/// </summary>
public static class NetTlsSpki
{
    const byte TagSequence = 0x30;
    const byte TagExplicitVersion = 0xA0;

    /// <summary>
    /// Computes <c>base64(SHA-256(DER(SubjectPublicKeyInfo)))</c> from an X.509 certificate.
    /// </summary>
    public static string ComputeSha256Pin(X509Certificate certificate)
    {
        if (certificate == null)
            throw new ArgumentNullException(nameof(certificate));

        byte[] rawDer = certificate.GetRawCertData();
        if (rawDer == null || rawDer.Length == 0)
            throw new FormatException("X.509 certificate has empty raw DER data.");

        return ComputeSha256PinFromCertificateDer(rawDer);
    }

    /// <summary>
    /// Computes <c>base64(SHA-256(DER(SubjectPublicKeyInfo)))</c> directly from a DER-encoded X.509 certificate.
    /// </summary>
    public static string ComputeSha256PinFromCertificateDer(byte[] certDer)
    {
        if (certDer == null)
            throw new ArgumentNullException(nameof(certDer));
        if (certDer.Length == 0)
            throw new FormatException("X.509 DER certificate is empty.");

        int spkiOffset;
        int spkiLength;
        ExtractSubjectPublicKeyInfoRange(certDer, out spkiOffset, out spkiLength);

        using (SHA256 sha256 = SHA256.Create())
        {
            byte[] hash = sha256.ComputeHash(certDer, spkiOffset, spkiLength);
            return Convert.ToBase64String(hash);
        }
    }

    /// <summary>
    /// Extracts the exact DER TLV slice of <c>TBSCertificate.subjectPublicKeyInfo</c> per RFC 5280 §4.1.
    /// </summary>
    public static void ExtractSubjectPublicKeyInfoRange(byte[] certDer, out int offset, out int length)
    {
        int pos = 0;
        int certContentOffset;
        int certContentLength;
        ReadTlv(certDer, certDer.Length, ref pos, TagSequence, out certContentOffset, out certContentLength);
        int certEnd = certContentOffset + certContentLength;

        int tbsPos = certContentOffset;
        int tbsContentOffset;
        int tbsContentLength;
        ReadTlv(certDer, certEnd, ref tbsPos, TagSequence, out tbsContentOffset, out tbsContentLength);
        int tbsEnd = tbsContentOffset + tbsContentLength;

        int cursor = tbsContentOffset;
        if (cursor >= tbsEnd)
            throw new FormatException("TBSCertificate is empty.");

        // Optional [0] EXPLICIT version (present in v2/v3 certificates).
        if (certDer[cursor] == TagExplicitVersion)
            SkipTlv(certDer, tbsEnd, ref cursor);

        // Skip: serialNumber, signature, issuer, validity, subject.
        for (int i = 0; i < 5; i++)
            SkipTlv(certDer, tbsEnd, ref cursor);

        if (cursor >= tbsEnd)
            throw new FormatException("TBSCertificate ended before subjectPublicKeyInfo.");

        int spkiStart = cursor;
        int spkiContentOffset;
        int spkiContentLength;
        ReadTlv(certDer, tbsEnd, ref cursor, TagSequence, out spkiContentOffset, out spkiContentLength);

        offset = spkiStart;
        length = cursor - spkiStart;
    }

    static void SkipTlv(byte[] data, int limit, ref int pos)
    {
        int contentOffset;
        int contentLength;
        ReadTlv(data, limit, ref pos, null, out contentOffset, out contentLength);
    }

    static void ReadTlv(
        byte[] data,
        int limit,
        ref int pos,
        byte? expectedTag,
        out int contentOffset,
        out int contentLength)
    {
        if (pos >= limit)
            throw new FormatException("Unexpected end of DER structure while reading tag.");

        byte tag = data[pos++];
        if (expectedTag.HasValue && tag != expectedTag.Value)
        {
            throw new FormatException(
                "Expected DER tag 0x" + expectedTag.Value.ToString("X2") + ", got 0x" + tag.ToString("X2") + ".");
        }

        if (pos >= limit)
            throw new FormatException("Unexpected end of DER structure while reading length.");

        byte firstLen = data[pos++];
        int len;
        if ((firstLen & 0x80) == 0)
        {
            len = firstLen;
        }
        else
        {
            int numBytes = firstLen & 0x7F;
            if (numBytes == 0 || numBytes > 4)
                throw new FormatException("Unsupported DER length encoding (indefinite or > 4 bytes).");
            if (pos + numBytes > limit)
                throw new FormatException("Truncated DER length field.");

            len = 0;
            for (int i = 0; i < numBytes; i++)
                len = (len << 8) | data[pos++];
            if (len < 0)
                throw new FormatException("Negative DER length.");
        }

        if (pos + len > limit)
            throw new FormatException("DER element length exceeds container bounds.");

        contentOffset = pos;
        contentLength = len;
        pos += len;
    }
}
