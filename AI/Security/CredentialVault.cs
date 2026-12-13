using System.Security.Cryptography;
using System.Runtime.InteropServices;

namespace HeltonAgent.AI.Security;

public sealed class CredentialVault
{
    private readonly string _keyPath;
    private readonly byte[] _key;

    public CredentialVault()
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "Helia");

        Directory.CreateDirectory(folder);

        _keyPath = Path.Combine(folder, "credential.key");

        if (File.Exists(_keyPath))
        {
            _key = File.ReadAllBytes(_keyPath);

            if (_key.Length != 32)
                throw new CryptographicException(
                    "A chave mestra armazenada é inválida.");

            RestrictPermissions();
        }
        else
        {
            _key = RandomNumberGenerator.GetBytes(32);

            using var stream = new FileStream(
                _keyPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);

            stream.Write(_key);
            stream.Flush(true);

            RestrictPermissions();
        }
    }

    public string Encrypt(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        byte[] plaintext = System.Text.Encoding.UTF8.GetBytes(value);
        byte[] ciphertext = new byte[plaintext.Length];
        byte[] tag = new byte[16];

        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        byte[] result = new byte[
            nonce.Length + tag.Length + ciphertext.Length];

        Buffer.BlockCopy(nonce, 0, result, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, result, nonce.Length, tag.Length);
        Buffer.BlockCopy(
            ciphertext, 0, result,
            nonce.Length + tag.Length, ciphertext.Length);

        return Convert.ToBase64String(result);
    }

    public string Decrypt(string encryptedValue)
    {
        byte[] data = Convert.FromBase64String(encryptedValue);

        if (data.Length < 28)
            throw new CryptographicException(
                "Credencial criptografada inválida.");

        byte[] nonce = data[..12];
        byte[] tag = data[12..28];
        byte[] ciphertext = data[28..];
        byte[] plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);

        return System.Text.Encoding.UTF8.GetString(plaintext);
    }

    private void RestrictPermissions()
    {
        if (!OperatingSystem.IsLinux())
            return;

        File.SetUnixFileMode(
            _keyPath,
            UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
