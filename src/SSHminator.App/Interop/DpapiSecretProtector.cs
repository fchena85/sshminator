using System.Security.Cryptography;
using System.Text;
using SSHminator.Core.Security;

namespace SSHminator.App.Interop;

public sealed class DpapiSecretProtector : ISecretProtector
{
    public const string Prefix = "dpapi:";
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SSHminator.Portable.v1");
    private readonly PlainPortableSecretProtector _plainFallback = new();

    public bool UseDpapi { get; set; } = true;

    public string Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            return string.Empty;

        if (!UseDpapi)
            return _plainFallback.Protect(plainText);

        var raw = Encoding.UTF8.GetBytes(plainText);
        var encrypted = ProtectedData.Protect(raw, Entropy, DataProtectionScope.CurrentUser);
        return Prefix + Convert.ToBase64String(encrypted);
    }

    public bool TryUnprotect(string? protectedValue, out string plainText, out string? warning)
    {
        warning = null;
        if (string.IsNullOrEmpty(protectedValue))
        {
            plainText = string.Empty;
            return true;
        }

        if (protectedValue.StartsWith(Prefix, StringComparison.Ordinal))
        {
            try
            {
                var blob = Convert.FromBase64String(protectedValue[Prefix.Length..]);
                var raw = ProtectedData.Unprotect(blob, Entropy, DataProtectionScope.CurrentUser);
                plainText = Encoding.UTF8.GetString(raw);
                return true;
            }
            catch (CryptographicException)
            {
                plainText = string.Empty;
                warning = "La contraseña fue cifrada con otra cuenta o PC de Windows (DPAPI). Ingresala nuevamente para actualizarla.";
                return false;
            }
            catch (FormatException)
            {
                plainText = string.Empty;
                warning = "La contraseña almacenada tiene un formato corrupto. Ingresala nuevamente.";
                return false;
            }
        }

        return _plainFallback.TryUnprotect(protectedValue, out plainText, out warning);
    }
}
