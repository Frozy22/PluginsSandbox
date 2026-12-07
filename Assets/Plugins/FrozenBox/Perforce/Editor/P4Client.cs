using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FrozenBox.Perforce.Editor
{
    /// <summary>
    /// Perforce connection taken from Project Settings > Version Control. Read it on the main thread
    /// (<see cref="P4Client.TryGetConnection"/>), then pass it to background calls.
    /// </summary>
    internal readonly struct P4Connection
    {
        public readonly string Server;
        public readonly string User;
        public readonly string Workspace;
        public readonly string Host;

        public P4Connection(string server, string user, string workspace, string host)
        {
            Server = server;
            User = user;
            Workspace = workspace;
            Host = host;
        }

        /// <summary>Client syntax for the whole workspace, e.g. <c>//my_ws/...</c>.</summary>
        public string WorkspaceRoot => $"//{Workspace}/...";

        public override string ToString() => $"{User}@{Workspace} on {Server}";
    }

    internal enum P4FailureKind
    {
        None,
        NotConfigured,
        NotStarted,
        NotConnected,
        NeedsLogin,
        TimedOut,
        Failed,
    }

    /// <summary>One tagged record of <c>p4 -ztag -Mj</c> output.</summary>
    internal sealed class P4Record
    {
        private readonly Dictionary<string, string> _fields;

        public P4Record(Dictionary<string, string> fields) => _fields = fields;

        public string? this[string key] => _fields.TryGetValue(key, out var value) ? value : null;

        public int Severity => int.TryParse(this["severity"], out var severity) ? severity : 0;

        /// <summary>Severity 3+ is an error; 2 is a warning such as "file(s) up-to-date".</summary>
        public bool IsError => Severity >= 3;

        public bool IsMessage => _fields.ContainsKey("severity");

        public string Message => (this["data"] ?? string.Empty).Trim();

        /// <summary>Values of indexed fields: <c>otherOpen0</c>, <c>otherOpen1</c>, ...</summary>
        public IEnumerable<string> Indexed(string key)
        {
            for (var i = 0;; i++)
            {
                var value = this[key + i.ToString(CultureInfo.InvariantCulture)];
                if (value == null) yield break;
                yield return value;
            }
        }
    }

    internal sealed class P4Result
    {
        public readonly List<P4Record> Records = new();
        public string StdErr = string.Empty;
        public int ExitCode;
        public P4FailureKind Failure;
        public string FailureMessage = string.Empty;

        public bool Succeeded => Failure == P4FailureKind.None;

        /// <summary>Data records, without info, warning and error messages.</summary>
        public IEnumerable<P4Record> Data => Records.Where(record => !record.IsMessage);

        public IEnumerable<string> Errors =>
            Records.Where(record => record.IsError).Select(record => record.Message)
                .Concat(StdErr.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0));

        public static P4Result Fail(P4FailureKind kind, string message) =>
            new() { Failure = kind, FailureMessage = message, ExitCode = -1 };
    }

    /// <summary>
    /// Runs p4 and P4V with the connection configured in Unity. The password is never passed:
    /// p4 uses the ticket of the user (log in with P4V or <c>p4 login</c>).
    /// </summary>
    internal static class P4Client
    {
        public const int DefaultTimeoutMs = 60_000;

        private const string PerforceMode = "Perforce";
        private const string ServerKey = "vcPerforceServer";
        private const string UserKey = "vcPerforceUsername";
        private const string WorkspaceKey = "vcPerforceWorkspace";
        private const string HostKey = "vcPerforceHost";

        private static string? _p4Executable;
        private static string? _p4VExecutable;

        public static readonly string ProjectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        /// <summary>Multiplayer Play Mode virtual players run from a project copy under Library/VP.</summary>
        public static bool IsVirtualPlayer =>
            Application.dataPath.Replace('\\', '/').Contains("/Library/VP/", StringComparison.OrdinalIgnoreCase);

        public static string P4Executable => _p4Executable ??= FindExecutable("p4.exe", "p4");

        public static string P4VExecutable => _p4VExecutable ??= FindExecutable("p4v.exe", "p4v");

        /// <summary>Main thread only: reads the Version Control settings of the project.</summary>
        public static bool TryGetConnection(out P4Connection connection, out string problem)
        {
            connection = new P4Connection(
                EditorUserSettings.GetConfigValue(ServerKey) ?? string.Empty,
                EditorUserSettings.GetConfigValue(UserKey) ?? string.Empty,
                EditorUserSettings.GetConfigValue(WorkspaceKey) ?? string.Empty,
                EditorUserSettings.GetConfigValue(HostKey) ?? string.Empty);
            problem = string.Empty;

            if (VersionControlSettings.mode != PerforceMode)
            {
                problem = $"Version Control mode is \"{VersionControlSettings.mode}\", not Perforce. " +
                          "Set Mode to Perforce in Project Settings > Version Control.";
                return false;
            }

            if (string.IsNullOrEmpty(connection.Server) || string.IsNullOrEmpty(connection.User) ||
                string.IsNullOrEmpty(connection.Workspace))
            {
                problem = "Perforce Server, Username and Workspace must be set in Project Settings > Version Control.";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Runs <c>p4 -ztag -Mj &lt;args&gt;</c> and waits for it. Safe to call from any thread.
        /// <paramref name="onStarted"/> receives the process id (called on the calling thread).
        /// </summary>
        public static P4Result Run(P4Connection connection, int timeoutMs, string[] args, Action<int>? onStarted = null)
        {
            var arguments = new List<string> { "-ztag", "-Mj", "-p", connection.Server, "-u", connection.User, "-c", connection.Workspace };
            if (!string.IsNullOrEmpty(connection.Host))
                arguments.AddRange(new[] { "-H", connection.Host });
            arguments.AddRange(args);

            var startInfo = new ProcessStartInfo(P4Executable, JoinArguments(arguments))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = ProjectRoot,
            };

            var stdout = new List<string>();
            var stderr = new StringBuilder();
            using var process = new Process { StartInfo = startInfo };
            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (stdout) stdout.Add(e.Data);
            };
            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data == null) return;
                lock (stderr) stderr.AppendLine(e.Data);
            };

            try
            {
                process.Start();
            }
            catch (Exception exception) when (exception is Win32Exception or FileNotFoundException or InvalidOperationException)
            {
                return P4Result.Fail(P4FailureKind.NotStarted,
                    $"Could not start p4 ({P4Executable}). Install the Perforce command-line client or add p4 to PATH. {exception.Message}");
            }

            onStarted?.Invoke(process.Id);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit(timeoutMs))
            {
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException)
                {
                    // Already exited.
                }

                return P4Result.Fail(P4FailureKind.TimedOut, $"p4 {string.Join(" ", args)} timed out after {timeoutMs / 1000} s.");
            }

            // Flushes the asynchronous output readers.
            process.WaitForExit();

            var result = new P4Result { ExitCode = process.ExitCode };
            lock (stderr) result.StdErr = stderr.ToString();
            lock (stdout)
            {
                foreach (var line in stdout)
                {
                    var fields = FlatJson.TryParse(line);
                    if (fields != null) result.Records.Add(new P4Record(fields));
                }
            }

            Classify(result);
            return result;
        }

        /// <summary>Opens P4V for the project workspace, optionally selecting a local path.</summary>
        public static bool LaunchP4V(P4Connection connection, string? selectPath)
        {
            var arguments = new List<string> { "-p", connection.Server, "-u", connection.User, "-c", connection.Workspace };
            if (!string.IsNullOrEmpty(connection.Host))
                arguments.AddRange(new[] { "-H", connection.Host });
            if (!string.IsNullOrEmpty(selectPath))
                arguments.AddRange(new[] { "-s", selectPath! });
            return StartDetached(P4VExecutable, arguments);
        }

        /// <summary>Runs a P4V dialog through p4vc (<c>p4v -p4vc</c>), e.g. <c>change 123</c> or <c>history path</c>.</summary>
        public static bool LaunchP4Vc(P4Connection connection, params string[] command)
        {
            var arguments = new List<string> { "-p4vc", "-p", connection.Server, "-u", connection.User, "-c", connection.Workspace };
            arguments.AddRange(command);
            return StartDetached(P4VExecutable, arguments);
        }

        public static string Describe(P4FailureKind kind, string message) => kind switch
        {
            P4FailureKind.NeedsLogin => "Not logged in to Perforce. Log in with P4V (Open P4V) or run p4 login, then check again.",
            P4FailureKind.NotConnected => "Perforce server is not reachable. " + message,
            _ => message,
        };

        private static void Classify(P4Result result)
        {
            var errors = string.Join("\n", result.Errors);
            if (result.ExitCode == 0 && result.Records.All(record => !record.IsError))
                return;

            if (errors.Contains("P4PASSWD", StringComparison.Ordinal) ||
                errors.Contains("session has expired", StringComparison.OrdinalIgnoreCase) ||
                errors.Contains("please login", StringComparison.OrdinalIgnoreCase))
                result.Failure = P4FailureKind.NeedsLogin;
            else if (errors.Contains("Connect to server failed", StringComparison.OrdinalIgnoreCase) ||
                     errors.Contains("TCP connect", StringComparison.OrdinalIgnoreCase))
                result.Failure = P4FailureKind.NotConnected;
            else
                result.Failure = P4FailureKind.Failed;

            result.FailureMessage = errors.Length > 0 ? errors : $"p4 exited with code {result.ExitCode}.";
        }

        private static bool StartDetached(string executable, IEnumerable<string> arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo(executable, JoinArguments(arguments))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = ProjectRoot,
                };
                Process.Start(startInfo)?.Dispose();
                return true;
            }
            catch (Exception exception) when (exception is Win32Exception or FileNotFoundException or InvalidOperationException)
            {
                EditorUtility.DisplayDialog("Perforce",
                    $"Could not start P4V ({executable}).\n\nInstall the Perforce Visual Client or add p4v to PATH.\n\n{exception.Message}",
                    "OK");
                return false;
            }
        }

        private static string FindExecutable(string windowsName, string fallback)
        {
            foreach (var root in new[]
                     {
                         Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                         Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                     })
            {
                if (string.IsNullOrEmpty(root)) continue;
                var candidate = Path.Combine(root, "Perforce", windowsName);
                if (File.Exists(candidate)) return candidate;
            }

            // PATH lookup (also covers macOS/Linux installs).
            return fallback;
        }

        /// <summary>Joins arguments with Windows command-line quoting (CommandLineToArgvW rules).</summary>
        private static string JoinArguments(IEnumerable<string> arguments)
        {
            var builder = new StringBuilder();
            foreach (var argument in arguments)
            {
                if (builder.Length > 0) builder.Append(' ');
                if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
                {
                    builder.Append(argument);
                    continue;
                }

                builder.Append('"');
                var backslashes = 0;
                foreach (var character in argument)
                {
                    if (character == '\\')
                    {
                        backslashes++;
                        continue;
                    }

                    builder.Append('\\', character == '"' ? backslashes * 2 + 1 : backslashes);
                    backslashes = 0;
                    builder.Append(character);
                }

                builder.Append('\\', backslashes * 2);
                builder.Append('"');
            }

            return builder.ToString();
        }

        /// <summary>Parser for the flat JSON objects printed by <c>p4 -Mj</c> (one object per line).</summary>
        private static class FlatJson
        {
            public static Dictionary<string, string>? TryParse(string line)
            {
                var index = 0;
                SkipWhitespace(line, ref index);
                if (index >= line.Length || line[index] != '{') return null;
                index++;

                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                while (true)
                {
                    SkipWhitespace(line, ref index);
                    if (index >= line.Length) return null;
                    if (line[index] == '}') return fields;
                    if (line[index] == ',')
                    {
                        index++;
                        continue;
                    }

                    var key = ReadString(line, ref index);
                    if (key == null) return null;
                    SkipWhitespace(line, ref index);
                    if (index >= line.Length || line[index] != ':') return null;
                    index++;
                    SkipWhitespace(line, ref index);
                    var value = ReadValue(line, ref index);
                    if (value == null) return null;
                    fields[key] = value;
                }
            }

            private static string? ReadValue(string text, ref int index)
            {
                if (index >= text.Length) return null;
                if (text[index] == '"') return ReadString(text, ref index);

                // Numbers, literals and (unexpected) nested values are kept as raw text.
                var start = index;
                var depth = 0;
                var inString = false;
                for (; index < text.Length; index++)
                {
                    var character = text[index];
                    if (inString)
                    {
                        if (character == '\\') index++;
                        else if (character == '"') inString = false;
                        continue;
                    }

                    if (character == '"') inString = true;
                    else if (character is '{' or '[') depth++;
                    else if (character is '}' or ']')
                    {
                        if (depth == 0) break;
                        depth--;
                    }
                    else if (character == ',' && depth == 0) break;
                }

                return text.Substring(start, index - start).Trim();
            }

            private static string? ReadString(string text, ref int index)
            {
                if (index >= text.Length || text[index] != '"') return null;
                index++;
                var builder = new StringBuilder();
                while (index < text.Length)
                {
                    var character = text[index++];
                    if (character == '"') return builder.ToString();
                    if (character != '\\')
                    {
                        builder.Append(character);
                        continue;
                    }

                    if (index >= text.Length) return null;
                    var escape = text[index++];
                    switch (escape)
                    {
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'u' when index + 4 <= text.Length &&
                                      int.TryParse(text.Substring(index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code):
                            builder.Append((char)code);
                            index += 4;
                            break;
                        default: builder.Append(escape); break;
                    }
                }

                return null;
            }

            private static void SkipWhitespace(string text, ref int index)
            {
                while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
            }
        }
    }
}
