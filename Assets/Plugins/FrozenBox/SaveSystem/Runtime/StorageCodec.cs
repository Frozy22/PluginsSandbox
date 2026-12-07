namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// Turns envelopes into the bytes of one storage and back. Writes are encrypted only when asked to (the
    /// asset's Encrypt flag with the <c>FROZENBOX_SAVE_ENCRYPTION</c> define); reads accept plain and encrypted
    /// copies in any build, so switching the define never makes existing saves unreadable.
    /// </summary>
    public sealed class StorageCodec
    {
        private readonly StorageCipher _cipher;

        /// <param name="userId">Owner of a user storage; null for platform storages.</param>
        public StorageCodec(string? userId, bool encrypt)
        {
            _cipher = new StorageCipher(userId);
            Encrypts = encrypt;
        }

        /// <summary>Whether this build encrypts storages that ask for it.</summary>
        public static bool EncryptionEnabled =>
#if FROZENBOX_SAVE_ENCRYPTION
            true;
#else
            false;
#endif

        public bool Encrypts { get; }

        public byte[] Encode(StorageEnvelope envelope)
        {
            var plain = StorageFormat.Encode(envelope);
            return Encrypts ? _cipher.Encrypt(plain) : plain;
        }

        public StorageDecodeResult Decode(byte[] bytes)
        {
            if (!StorageCipher.IsEncrypted(bytes)) return StorageFormat.Decode(bytes);
            return _cipher.TryDecrypt(bytes, out var plain) switch
            {
                StorageCipherResult.Ok => StorageFormat.Decode(plain),
                StorageCipherResult.Unsupported => new StorageDecodeResult(StorageDecodeStatus.UnsupportedContainer,
                    null, "Encrypted with a newer cipher or key version."),
                _ => new StorageDecodeResult(StorageDecodeStatus.Corrupt, null,
                    "Encrypted data is damaged or belongs to another user.")
            };
        }
    }
}
