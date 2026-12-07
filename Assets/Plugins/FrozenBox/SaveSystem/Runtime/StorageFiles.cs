using System;
using System.Globalization;
using System.IO;
using System.Threading;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// Crash-safe file operations of storages. A write goes to <c>file.tmp</c> and then replaces the file, keeping
    /// the previous copy as <c>file.bak</c>. A file that cannot be read is moved aside to <c>file.corrupt-*</c>
    /// and never written again, so the data can still be recovered by hand.
    /// </summary>
    public static class StorageFiles
    {
        public const string BackupSuffix = ".bak";
        public const string TempSuffix = ".tmp";
        public const string CorruptSuffix = ".corrupt-";

        private const int Attempts = 4;

        public static string BackupPath(string path) => path + BackupSuffix;

        public static byte[]? TryRead(string path) =>
            Retry(() => File.Exists(path) ? File.ReadAllBytes(path) : null);

        public static void Write(string path, byte[] bytes)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var temp = path + TempSuffix;
            Retry(() =>
            {
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (!File.Exists(path))
                {
                    File.Move(temp, path);
                    return true;
                }

                var backup = BackupPath(path);
                try
                {
                    File.Replace(temp, path, backup, true);
                }
                catch (PlatformNotSupportedException)
                {
                    // File systems without an atomic replace: keep the backup first, then move the new copy in.
                    File.Copy(path, backup, true);
                    File.Delete(path);
                    File.Move(temp, path);
                }

                return true;
            });
        }

        /// <summary>Moves an unreadable file aside and returns where it went.</summary>
        public static string Quarantine(string path)
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var target = path + CorruptSuffix + stamp;
            for (var index = 1; File.Exists(target); index++) target = $"{path}{CorruptSuffix}{stamp}-{index}";
            Retry(() =>
            {
                File.Move(path, target);
                return true;
            });
            return target;
        }

        /// <summary>Deletes the file and its backup; quarantined copies are kept.</summary>
        public static void Delete(string path)
        {
            Retry(() =>
            {
                if (File.Exists(path)) File.Delete(path);
                var backup = BackupPath(path);
                if (File.Exists(backup)) File.Delete(backup);
                return true;
            });
        }

        // Antivirus scanners and cloud clients briefly lock freshly written files.
        private static T Retry<T>(Func<T> action)
        {
            for (var attempt = 1;; attempt++)
            {
                try
                {
                    return action();
                }
                catch (IOException) when (attempt < Attempts)
                {
                }
                catch (UnauthorizedAccessException) when (attempt < Attempts)
                {
                }

                Thread.Sleep(25 * attempt);
            }
        }
    }
}
