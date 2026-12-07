using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace FrozenBox.Perforce.Editor
{
    /// <summary>A submitted changelist that is not synced to the workspace yet.</summary>
    [Serializable]
    internal sealed class P4Change
    {
        public int Number;
        public string User = string.Empty;
        public string Client = string.Empty;
        public long UnixTime;
        public string Description = string.Empty;

        public DateTime LocalTime => DateTimeOffset.FromUnixTimeSeconds(UnixTime).LocalDateTime;

        public string Summary
        {
            get
            {
                var text = Description.Trim();
                var newLine = text.IndexOf('\n');
                return newLine < 0 ? text : text.Substring(0, newLine).TrimEnd();
            }
        }
    }

    /// <summary>
    /// Cached "is the workspace behind the server" state of the main Editor: incoming changelists and the number
    /// of files <c>p4 sync</c> would update. Polls in the background and survives domain reloads (SessionState).
    /// Not active in Multiplayer Play Mode virtual players and batch mode.
    /// </summary>
    [InitializeOnLoad]
    internal static class PerforceStatus
    {
        private const string PrefsPrefix = "FrozenBox.Perforce.";
        private const string SnapshotKey = PrefsPrefix + "Snapshot";
        private const string CheckPendingKey = PrefsPrefix + "CheckPending";
        private const int MaxIncomingChanges = 200;
        private const int DefaultPollMinutes = 5;
        private const double TickIntervalSeconds = 1.0;
        private const double FirstCheckDelaySeconds = 3.0;

        [Serializable]
        private sealed class Snapshot
        {
            public List<P4Change> Incoming = new();
            public int FilesBehind;
            public long CheckedAtUtcTicks;
            public P4FailureKind Failure;
            public string FailureMessage = string.Empty;
        }

        private static Snapshot _state;
        private static double _nextTickTime;

        public static event Action? Changed;

        public static bool IsEnabled { get; }
        public static IReadOnlyList<P4Change> Incoming => _state.Incoming;
        public static int FilesBehind => _state.FilesBehind;
        public static bool IsChecking { get; private set; }
        public static bool HasResult => _state.CheckedAtUtcTicks > 0;
        public static bool IsBehind => _state.Failure == P4FailureKind.None && (_state.FilesBehind > 0 || _state.Incoming.Count > 0);
        public static P4FailureKind Failure => _state.Failure;
        public static string FailureMessage => P4Client.Describe(_state.Failure, _state.FailureMessage);

        public static DateTime? LastCheckLocal =>
            HasResult ? new DateTime(_state.CheckedAtUtcTicks, DateTimeKind.Utc).ToLocalTime() : null;

        /// <summary>Automatic check interval in minutes; 0 turns polling off.</summary>
        public static int PollMinutes
        {
            get => EditorPrefs.GetInt(PrefsPrefix + "PollMinutes", DefaultPollMinutes);
            set => EditorPrefs.SetInt(PrefsPrefix + "PollMinutes", Mathf.Max(0, value));
        }

        /// <summary>Non-blocking warning (console + Game view notification) when Play starts behind the server.</summary>
        public static bool WarnOnPlay
        {
            get => EditorPrefs.GetBool(PrefsPrefix + "WarnOnPlay", true);
            set => EditorPrefs.SetBool(PrefsPrefix + "WarnOnPlay", value);
        }

        /// <summary>Ask before checking out a file that other workspaces have opened (see PerforceCheckoutGuard).</summary>
        public static bool WarnOnCheckout
        {
            get => EditorPrefs.GetBool(PrefsPrefix + "WarnOnCheckout", true);
            set => EditorPrefs.SetBool(PrefsPrefix + "WarnOnCheckout", value);
        }

        public static string StatusText
        {
            get
            {
                if (PerforceGetLatest.IsSyncing) return PerforceGetLatest.Progress;
                if (IsChecking && !HasResult) return "Checking...";
                if (!HasResult) return "Not checked yet.";
                if (_state.Failure != P4FailureKind.None) return FailureMessage;
                if (!IsBehind) return "Up to date.";
                return $"Behind the server: {_state.Incoming.Count} changelist(s), {_state.FilesBehind} file(s) to update.";
            }
        }

        static PerforceStatus()
        {
            _state = Load();
            IsEnabled = !P4Client.IsVirtualPlayer && !Application.isBatchMode;
            if (!IsEnabled) return;

            _nextTickTime = EditorApplication.timeSinceStartup + FirstCheckDelaySeconds;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        /// <summary>Checks the server now (no-op while a check or Get Latest is running).</summary>
        public static async void CheckNow()
        {
            if (!IsEnabled || IsChecking || PerforceGetLatest.IsSyncing) return;

            SessionState.EraseBool(CheckPendingKey);
            if (!P4Client.TryGetConnection(out var connection, out var problem))
            {
                SetFailure(P4FailureKind.NotConfigured, problem);
                return;
            }

            IsChecking = true;
            NotifyChanged();
            try
            {
                var (changes, files) = await Task.Run(() => Query(connection));
                if (!changes.Succeeded)
                    SetFailure(changes.Failure, changes.FailureMessage);
                else if (!files.Succeeded)
                    SetFailure(files.Failure, files.FailureMessage);
                else
                    SetResult(ParseChanges(changes), files.Data.Count(record => record["depotFile"] != null));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                SetFailure(P4FailureKind.Failed, exception.Message);
            }
            finally
            {
                IsChecking = false;
                NotifyChanged();
            }
        }

        /// <summary>Asks for a check on the next editor tick, also after a domain reload.</summary>
        public static void RequestCheck() => SessionState.SetBool(CheckPendingKey, true);

        public static void NotifyChanged() => Changed?.Invoke();

        private static (P4Result Changes, P4Result Files) Query(P4Connection connection)
        {
            var changes = P4Client.Run(connection, P4Client.DefaultTimeoutMs, new[]
            {
                "changes", "-l", "-s", "submitted", "-m", MaxIncomingChanges.ToString(CultureInfo.InvariantCulture),
                connection.WorkspaceRoot + "#>have",
            });
            if (!changes.Succeeded) return (changes, changes);

            var files = P4Client.Run(connection, P4Client.DefaultTimeoutMs, new[] { "sync", "-n", connection.WorkspaceRoot });
            return (changes, files);
        }

        private static List<P4Change> ParseChanges(P4Result result) =>
            result.Data
                .Select(record => new P4Change
                {
                    Number = int.TryParse(record["change"], out var number) ? number : 0,
                    User = record["user"] ?? string.Empty,
                    Client = record["client"] ?? string.Empty,
                    UnixTime = long.TryParse(record["time"], out var time) ? time : 0,
                    Description = record["desc"] ?? string.Empty,
                })
                .Where(change => change.Number > 0)
                .OrderBy(change => change.Number)
                .ToList();

        private static void SetResult(List<P4Change> incoming, int filesBehind)
        {
            _state.Incoming = incoming;
            _state.FilesBehind = filesBehind;
            _state.Failure = P4FailureKind.None;
            _state.FailureMessage = string.Empty;
            _state.CheckedAtUtcTicks = DateTime.UtcNow.Ticks;
            Save();
        }

        private static void SetFailure(P4FailureKind failure, string message)
        {
            _state.Failure = failure;
            _state.FailureMessage = message;
            _state.CheckedAtUtcTicks = DateTime.UtcNow.Ticks;
            Save();
            NotifyChanged();
        }

        private static void Tick()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now < _nextTickTime) return;
            _nextTickTime = now + TickIntervalSeconds;

            if (IsChecking || PerforceGetLatest.IsSyncing || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (SessionState.GetBool(CheckPendingKey, false))
            {
                CheckNow();
                return;
            }

            var minutes = PollMinutes;
            if (minutes <= 0) return;
            var elapsed = DateTime.UtcNow - new DateTime(_state.CheckedAtUtcTicks, DateTimeKind.Utc);
            if (!HasResult || elapsed.TotalMinutes >= minutes)
                CheckNow();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !WarnOnPlay || !IsBehind) return;

            // Deliberately non-blocking: Play Mode is also started by tools and agents through the CLI.
            var message = $"Workspace is behind the server: {_state.Incoming.Count} changelist(s), {_state.FilesBehind} file(s). " +
                          "Get Latest in Window > FrozenBox > Perforce.";
            Debug.LogWarning("[Perforce] " + message);
            var notification = new GUIContent($"Perforce: {_state.Incoming.Count} changelist(s) behind the server");
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (window.GetType().Name == "GameView")
                    window.ShowNotification(notification, 4.0);
            }
        }

        private static Snapshot Load()
        {
            var json = SessionState.GetString(SnapshotKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return new Snapshot();
            try
            {
                return JsonUtility.FromJson<Snapshot>(json) ?? new Snapshot();
            }
            catch (ArgumentException)
            {
                return new Snapshot();
            }
        }

        private static void Save() => SessionState.SetString(SnapshotKey, JsonUtility.ToJson(_state));
    }
}
