using System;
using System.Security.Cryptography;
using System.Text;

namespace FrozenBox.SaveSystem
{
    public enum StorageCipherResult
    {
        Ok,

        /// <summary>Damaged, or encrypted for another user (the key does not match).</summary>
        Corrupt,

        /// <summary>A newer cipher format or key version: written by a newer game, left untouched.</summary>
        Unsupported
    }

    /// <summary>
    /// AES-256-CBC with HMAC-SHA256 over everything before the tag (encrypt-then-MAC). Layout:
    /// <c>"FBSE" | format | key version | IV (16) | ciphertext | HMAC (32)</c>. Keys are derived from a secret
    /// built into the game and the user id, so a file cannot be moved into another account's folder.
    /// This keeps players from editing saves by hand; the secret ships with the game, so it is not protection
    /// against a determined attacker.
    /// </summary>
    public sealed class StorageCipher
    {
        public const byte FormatVersion = 1;

        private const int MagicSize = 4;
        private const int HeaderSize = MagicSize + 2;
        private const int IvSize = 16;
        private const int MacSize = 32;
        private const int BlockSize = 16;

        private readonly string _scope;

        /// <param name="userId">Owner of user storages; null or empty for platform storages.</param>
        public StorageCipher(string? userId) => _scope = string.IsNullOrEmpty(userId) ? "platform" : "user:" + userId;

        public static bool IsEncrypted(byte[] bytes) =>
            bytes.Length >= MagicSize && bytes[0] == 'F' && bytes[1] == 'B' && bytes[2] == 'S' && bytes[3] == 'E';

        public byte[] Encrypt(byte[] plain)
        {
            var keyVersion = StorageSecrets.CurrentKeyVersion;
            DeriveKeys(keyVersion, out var encryptionKey, out var macKey);
            using var aes = CreateAes(encryptionKey);
            aes.GenerateIV();
            byte[] cipher;
            using (var encryptor = aes.CreateEncryptor()) cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);

            var result = new byte[HeaderSize + IvSize + cipher.Length + MacSize];
            result[0] = (byte)'F';
            result[1] = (byte)'B';
            result[2] = (byte)'S';
            result[3] = (byte)'E';
            result[4] = FormatVersion;
            result[5] = keyVersion;
            Buffer.BlockCopy(aes.IV, 0, result, HeaderSize, IvSize);
            Buffer.BlockCopy(cipher, 0, result, HeaderSize + IvSize, cipher.Length);
            using var hmac = new HMACSHA256(macKey);
            var tag = hmac.ComputeHash(result, 0, result.Length - MacSize);
            Buffer.BlockCopy(tag, 0, result, result.Length - MacSize, MacSize);
            return result;
        }

        public StorageCipherResult TryDecrypt(byte[] bytes, out byte[] plain)
        {
            plain = Array.Empty<byte>();
            if (!IsEncrypted(bytes) || bytes.Length < HeaderSize) return StorageCipherResult.Corrupt;
            if (bytes[4] > FormatVersion || !StorageSecrets.HasKey(bytes[5])) return StorageCipherResult.Unsupported;
            var cipherLength = bytes.Length - HeaderSize - IvSize - MacSize;
            if (bytes[4] != FormatVersion || cipherLength < BlockSize || cipherLength % BlockSize != 0)
                return StorageCipherResult.Corrupt;

            DeriveKeys(bytes[5], out var encryptionKey, out var macKey);
            using (var hmac = new HMACSHA256(macKey))
            {
                var expected = hmac.ComputeHash(bytes, 0, bytes.Length - MacSize);
                var difference = 0;
                for (var index = 0; index < MacSize; index++)
                    difference |= expected[index] ^ bytes[bytes.Length - MacSize + index];
                if (difference != 0) return StorageCipherResult.Corrupt;
            }

            try
            {
                using var aes = CreateAes(encryptionKey);
                var iv = new byte[IvSize];
                Buffer.BlockCopy(bytes, HeaderSize, iv, 0, IvSize);
                aes.IV = iv;
                using var decryptor = aes.CreateDecryptor();
                plain = decryptor.TransformFinalBlock(bytes, HeaderSize + IvSize, cipherLength);
                return StorageCipherResult.Ok;
            }
            catch (CryptographicException)
            {
                return StorageCipherResult.Corrupt;
            }
        }

        private static Aes CreateAes(byte[] key)
        {
            var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = key;
            return aes;
        }

        private void DeriveKeys(byte keyVersion, out byte[] encryptionKey, out byte[] macKey)
        {
            using var hmac = new HMACSHA256(StorageSecrets.GetKey(keyVersion));
            encryptionKey = hmac.ComputeHash(Encoding.UTF8.GetBytes("FrozenBox.Storage.Encryption|" + _scope));
            macKey = hmac.ComputeHash(Encoding.UTF8.GetBytes("FrozenBox.Storage.Authentication|" + _scope));
        }
    }

    /// <summary>
    /// Secrets of every key version this build can read. Never change or remove a released version: files
    /// encrypted with it would become unreadable. Add a new version and make it current instead.
    /// </summary>
    internal static class StorageSecrets
    {
        public const byte CurrentKeyVersion = 1;

        // Stored as two halves so the key does not appear as one constant in the binary.
        private static readonly byte[] Version1A =
        {
            0xE5, 0x1F, 0xA0, 0x8F, 0xE4, 0xF1, 0x15, 0x01, 0x24, 0x5D, 0x61, 0x21, 0x83, 0x96, 0xE7, 0x5D,
            0xC5, 0x87, 0x8D, 0x59, 0xB9, 0xB6, 0xD5, 0x6F, 0x24, 0x62, 0xDB, 0xAF, 0x91, 0x90, 0xA1, 0x8B
        };

        private static readonly byte[] Version1B =
        {
            0x9D, 0x93, 0x17, 0xEF, 0x0D, 0xBD, 0x29, 0x67, 0x7D, 0x11, 0xA0, 0xD8, 0xD1, 0xF4, 0xF0, 0x85,
            0x1C, 0xCF, 0x56, 0x51, 0xA7, 0xED, 0xA4, 0x3A, 0xD0, 0x12, 0x17, 0xB7, 0x74, 0xD8, 0xEA, 0x92
        };

        public static bool HasKey(byte version) => version == 1;

        public static byte[] GetKey(byte version)
        {
            if (version != 1) throw new ArgumentOutOfRangeException(nameof(version));
            var key = new byte[Version1A.Length];
            for (var index = 0; index < key.Length; index++) key[index] = (byte)(Version1A[index] ^ Version1B[index]);
            return key;
        }
    }
}
