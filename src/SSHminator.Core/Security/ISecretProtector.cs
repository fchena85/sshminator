using System.Text;

namespace SSHminator.Core.Security;

public interface ISecretProtector
{
    string Protect(string plainText);
    bool TryUnprotect(string? protectedValue, out string plainText, out string? warning);
}

/// <summary>
/// Simple base64 wrapper used only when DPAPI is explicitly unavailable (e.g. Linux tests
/// or when the user opts out for cross-PC portability).
/// </summary>
public sealed class PlainPortableSecretProtector : ISecretProtector
{
    public const string Prefix = "plain:";

    public string Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            return string.Empty;

        return Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(plainText));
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
                var bytes = Convert.FromBase64String(protectedValue[Prefix.Length..]);
                plainText = Encoding.UTF8.GetString(bytes);
                return true;
            }
            catch (FormatException)
            {
                plainText = string.Empty;
                warning = "La contraseña guardada tiene un formato inválido. Volvé a ingresarla.";
                return false;
            }
        }

        // Unrecognized prefix (e.g. DPAPI blob loaded outside Windows)
        if (protectedValue.StartsWith("dpapi:", StringComparison.Ordinal))
        {
            plainText = string.Empty;
            warning = "La contraseña está protegida con Windows DPAPI y no puede leerse en este equipo/usuario.";
            return false;
        }

        plainText = protectedValue;
        return true;
    }
}
