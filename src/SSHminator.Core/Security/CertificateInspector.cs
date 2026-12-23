using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace SSHminator.Core.Security;

public sealed class CertificateFieldItem
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public List<CertificateFieldItem> Children { get; set; } = new();
}

public sealed class CertificateHierarchyNode
{
    public string DisplayName { get; set; } = string.Empty;
    public CertificateInfo Info { get; set; } = null!;
    public List<CertificateHierarchyNode> Children { get; set; } = new();
}

public sealed class CertificateInfo
{
    public string SubjectCommonName { get; set; } = "<No forma parte del certificado>";
    public string SubjectOrganization { get; set; } = "<No forma parte del certificado>";
    public string SubjectOrganizationalUnit { get; set; } = "<No forma parte del certificado>";

    public string IssuerCommonName { get; set; } = "<No forma parte del certificado>";
    public string IssuerOrganization { get; set; } = "<No forma parte del certificado>";
    public string IssuerOrganizationalUnit { get; set; } = "<No forma parte del certificado>";

    public DateTime NotBefore { get; set; }
    public DateTime NotAfter { get; set; }
    public bool IsCurrentlyValid { get; set; }

    public string Sha256Thumbprint { get; set; } = string.Empty;
    public string PublicKeySha256 { get; set; } = string.Empty;
    public string Sha1Thumbprint { get; set; } = string.Empty;
    public int Version { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public string SignatureAlgorithm { get; set; } = string.Empty;
    public string SubjectFull { get; set; } = string.Empty;
    public string IssuerFull { get; set; } = string.Empty;
    public string PublicKeySummary { get; set; } = string.Empty;

    public List<CertificateFieldItem> FieldTree { get; set; } = new();
    public List<CertificateHierarchyNode> HierarchyRoots { get; set; } = new();
}

public static class CertificateInspector
{
    private const string NotPresent = "<No forma parte del certificado>";

    public static bool IsCertificateFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return false;
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext is ".pem" or ".crt" or ".cer";
    }

    public static CertificateInfo Parse(byte[] rawBytes)
    {
        var collection = LoadCertificates(rawBytes);
        if (collection.Count == 0)
            throw new InvalidDataException("El archivo no contiene un certificado X.509 válido.");

        var primary = collection[0];
        var info = BuildInfo(primary);
        info.HierarchyRoots = BuildHierarchy(primary, collection);
        return info;
    }

    private static X509Certificate2Collection LoadCertificates(byte[] rawBytes)
    {
        var result = new X509Certificate2Collection();
        var text = Encoding.UTF8.GetString(rawBytes);

        if (text.Contains("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal))
        {
            const string begin = "-----BEGIN CERTIFICATE-----";
            const string end = "-----END CERTIFICATE-----";
            int idx = 0;
            while (true)
            {
                int start = text.IndexOf(begin, idx, StringComparison.Ordinal);
                if (start < 0) break;
                int finish = text.IndexOf(end, start, StringComparison.Ordinal);
                if (finish < 0) break;

                var b64 = text[(start + begin.Length)..finish]
                    .Replace("\r", string.Empty)
                    .Replace("\n", string.Empty)
                    .Trim();
                var der = Convert.FromBase64String(b64);
                result.Add(new X509Certificate2(der));
                idx = finish + end.Length;
            }
        }

        if (result.Count == 0)
        {
            result.Add(new X509Certificate2(rawBytes));
        }

        return result;
    }

    private static CertificateInfo BuildInfo(X509Certificate2 cert)
    {
        var subjectParts = ParseDistinguishedName(cert.Subject);
        var issuerParts = ParseDistinguishedName(cert.Issuer);

        var subjectCn = GetPart(subjectParts, "CN") ?? cert.GetNameInfo(X509NameType.SimpleName, false);
        var issuerCn = GetPart(issuerParts, "CN") ?? cert.GetNameInfo(X509NameType.SimpleName, true);

        var sha256Cert = Convert.ToHexString(SHA256.HashData(cert.RawData)).ToLowerInvariant();
        var pubBytes = cert.PublicKey.ExportSubjectPublicKeyInfo();
        var sha256Pub = Convert.ToHexString(SHA256.HashData(pubBytes)).ToLowerInvariant();

        var now = DateTime.Now;
        var info = new CertificateInfo
        {
            SubjectCommonName = string.IsNullOrWhiteSpace(subjectCn) ? NotPresent : subjectCn,
            SubjectOrganization = GetPart(subjectParts, "O") ?? NotPresent,
            SubjectOrganizationalUnit = GetPart(subjectParts, "OU") ?? NotPresent,

            IssuerCommonName = string.IsNullOrWhiteSpace(issuerCn) ? NotPresent : issuerCn,
            IssuerOrganization = GetPart(issuerParts, "O") ?? NotPresent,
            IssuerOrganizationalUnit = GetPart(issuerParts, "OU") ?? NotPresent,

            NotBefore = cert.NotBefore,
            NotAfter = cert.NotAfter,
            IsCurrentlyValid = now >= cert.NotBefore && now <= cert.NotAfter,

            Sha256Thumbprint = sha256Cert,
            PublicKeySha256 = sha256Pub,
            Sha1Thumbprint = cert.Thumbprint?.ToLowerInvariant() ?? string.Empty,
            Version = cert.Version,
            SerialNumber = cert.SerialNumber,
            SignatureAlgorithm = cert.SignatureAlgorithm.FriendlyName ?? cert.SignatureAlgorithm.Value ?? string.Empty,
            SubjectFull = cert.Subject,
            IssuerFull = cert.Issuer,
            PublicKeySummary = $"{cert.PublicKey.Oid.FriendlyName ?? cert.PublicKey.Oid.Value} ({pubBytes.Length * 8} bits SPKI)"
        };

        var certRoot = new CertificateFieldItem
        {
            Name = "Certificado",
            Value = info.SubjectCommonName,
            Children =
            {
                new() { Name = "Versión", Value = $"V{info.Version}" },
                new() { Name = "Número de serie", Value = info.SerialNumber },
                new() { Name = "Algoritmo de firma del certificado", Value = info.SignatureAlgorithm },
                new() { Name = "Emisor", Value = info.IssuerFull },
                new()
                {
                    Name = "Validez",
                    Value = $"{info.NotBefore:dd/MM/yyyy HH:mm:ss} — {info.NotAfter:dd/MM/yyyy HH:mm:ss}",
                    Children =
                    {
                        new() { Name = "A partir del", Value = info.NotBefore.ToString("dddd, d 'de' MMMM 'de' yyyy, H:mm:ss") },
                        new() { Name = "Válido hasta", Value = info.NotAfter.ToString("dddd, d 'de' MMMM 'de' yyyy, H:mm:ss") }
                    }
                },
                new() { Name = "Sujeto", Value = info.SubjectFull },
                new() { Name = "Clave pública", Value = info.PublicKeySummary },
                new() { Name = "Huella digital SHA-256", Value = info.Sha256Thumbprint },
                new() { Name = "Huella digital de clave pública SHA-256", Value = info.PublicKeySha256 },
                new() { Name = "Huella digital SHA-1", Value = info.Sha1Thumbprint }
            }
        };

        if (cert.Extensions.Count > 0)
        {
            var extNode = new CertificateFieldItem
            {
                Name = "Extensiones",
                Value = $"{cert.Extensions.Count} extensión(es)"
            };
            foreach (var ext in cert.Extensions)
            {
                var name = ext.Oid?.FriendlyName ?? ext.Oid?.Value ?? "Extensión";
                var formatted = new AsnEncodedData(ext.Oid, ext.RawData).Format(multiLine: true);
                extNode.Children.Add(new CertificateFieldItem
                {
                    Name = name,
                    Value = string.IsNullOrWhiteSpace(formatted) ? Convert.ToHexString(ext.RawData) : formatted.Trim()
                });
            }
            certRoot.Children.Add(extNode);
        }

        info.FieldTree = new List<CertificateFieldItem>
        {
            new()
            {
                Name = info.SubjectCommonName,
                Value = info.SubjectFull,
                Children = { certRoot }
            }
        };

        return info;
    }

    private static List<CertificateHierarchyNode> BuildHierarchy(X509Certificate2 primary, X509Certificate2Collection collection)
    {
        try
        {
            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority;
            foreach (var extra in collection)
            {
                if (!string.Equals(extra.Thumbprint, primary.Thumbprint, StringComparison.OrdinalIgnoreCase))
                    chain.ChainPolicy.ExtraStore.Add(extra);
            }

            if (chain.Build(primary) && chain.ChainElements.Count > 0)
            {
                // ChainElements[0] is leaf, last element is root
                CertificateHierarchyNode? child = null;
                for (int i = 0; i < chain.ChainElements.Count; i++)
                {
                    var elemInfo = BuildInfo(chain.ChainElements[i].Certificate);
                    var node = new CertificateHierarchyNode
                    {
                        DisplayName = elemInfo.SubjectCommonName,
                        Info = elemInfo
                    };
                    if (child != null) node.Children.Add(child);
                    child = node;
                }
                if (child != null) return new List<CertificateHierarchyNode> { child };
            }
        }
        catch
        {
            // Fallback to flat list from file
        }

        return collection
            .Cast<X509Certificate2>()
            .Select(c =>
            {
                var ci = BuildInfo(c);
                return new CertificateHierarchyNode { DisplayName = ci.SubjectCommonName, Info = ci };
            })
            .ToList();
    }

    private static Dictionary<string, string> ParseDistinguishedName(string dn)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(dn)) return dict;

        var parts = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < dn.Length; i++)
        {
            char c = dn[i];
            if (c == '"')
            {
                inQuotes = !inQuotes;
                sb.Append(c);
            }
            else if (c == ',' && !inQuotes)
            {
                parts.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }
        if (sb.Length > 0) parts.Add(sb.ToString());

        foreach (var raw in parts)
        {
            int eq = raw.IndexOf('=');
            if (eq <= 0) continue;
            var key = raw[..eq].Trim();
            var val = raw[(eq + 1)..].Trim().Trim('"');
            if (!dict.ContainsKey(key))
                dict[key] = val;
        }
        return dict;
    }

    private static string? GetPart(Dictionary<string, string> dict, string key) =>
        dict.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val) ? val : null;
}
