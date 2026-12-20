using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;

namespace SaberDeck.Core.Config
{
    /// <summary>Encrypts/decrypts secrets for the current Windows user (DPAPI on the game side,
    /// a fake in tests).</summary>
    public interface ISecretProtector
    {
        string Protect(string plaintext);
        /// <summary>Returns null if the data cannot be decrypted (e.g. other Windows user / PC).</summary>
        string? Unprotect(string protectedBase64);
        string Scheme { get; }
    }

    /// <summary>Stores the OBS passwords (one per OBS profile) separately from the normal config in
    /// UserData/SaberDeck/SaberDeck.secrets.json, encrypted with <see cref="ISecretProtector"/>.
    /// For desktop setup a user may write "obsPasswordPlain"; it is encrypted (for the active profile) and removed on next load.
    /// Files from 0.1–0.4 with a single "obsPassword" are read as the password of the default profile.</summary>
    public sealed class SecretStore
    {
        public const string FileName = "SaberDeck.secrets.json";
        public const string DefaultProfileId = "default";

        private readonly string _directory;
        private readonly ISecretProtector _protector;
        private readonly ILog _log;
        private readonly object _gate = new object();
        private readonly Dictionary<string, string> _passwords = new Dictionary<string, string>();
        private readonly HashSet<string> _undecryptable = new HashSet<string>();
        private string _activeProfile = DefaultProfileId;

        public string FilePath => Path.Combine(_directory, FileName);
        public bool HasObsPassword { get { lock (_gate) return _passwords.ContainsKey(_activeProfile); } }
        /// <summary>True if the active profile's stored password exists but could not be decrypted.</summary>
        public bool DecryptionFailed { get { lock (_gate) return _undecryptable.Contains(_activeProfile); } }

        public SecretStore(string directory, ISecretProtector protector, ILog log)
        {
            _directory = directory;
            _protector = protector;
            _log = log;
        }

        /// <summary>Selects whose password Get/Set/Has refer to.</summary>
        public void SetActiveProfile(string profileId)
        {
            lock (_gate) _activeProfile = string.IsNullOrEmpty(profileId) ? DefaultProfileId : profileId;
        }

        public string? GetObsPassword()
        {
            lock (_gate) return _passwords.TryGetValue(_activeProfile, out var p) ? p : null;
        }

        public void Load()
        {
            lock (_gate)
            {
                _passwords.Clear();
                _undecryptable.Clear();
                if (!File.Exists(FilePath)) return;
                JObject json;
                try
                {
                    json = JObject.Parse(File.ReadAllText(FilePath, Encoding.UTF8));
                }
                catch (Exception ex) when (ex is JsonException || ex is IOException)
                {
                    _log.Warn("Secrets file is unreadable (" + ex.GetType().Name + "); the password must be entered again.");
                    return;
                }

                // Legacy single password (0.1–0.4) = default profile.
                var legacy = (string?)json["obsPassword"];
                if (!string.IsNullOrEmpty(legacy)) Decrypt(DefaultProfileId, legacy!);
                if (json["obsPasswords"] is JObject map)
                    foreach (var prop in map.Properties())
                        if (prop.Value.Type == JTokenType.String && !string.IsNullOrEmpty((string?)prop.Value)) Decrypt(prop.Name, (string)prop.Value!);

                var plain = (string?)json["obsPasswordPlain"];
                if (!string.IsNullOrEmpty(plain))
                {
                    _passwords[_activeProfile] = plain!;
                    _undecryptable.Remove(_activeProfile);
                    _log.Info("Found a plain-text OBS password in the secrets file; encrypting it now.");
                    SaveLocked();
                    return;
                }
                if (!string.IsNullOrEmpty(legacy)) SaveLocked(); // rewrite in the new per-profile format
            }
        }

        private void Decrypt(string profileId, string stored)
        {
            var prefix = _protector.Scheme + ":";
            if (!stored.StartsWith(prefix, StringComparison.Ordinal))
            {
                _log.Warn("A stored OBS password uses an unknown format; please enter it again.");
                _undecryptable.Add(profileId);
                return;
            }
            var value = _protector.Unprotect(stored.Substring(prefix.Length));
            if (value == null)
            {
                _undecryptable.Add(profileId);
                _log.Warn("A stored OBS password could not be decrypted (different Windows user or PC?). Please enter it again.");
                return;
            }
            _passwords[profileId] = value;
        }

        public void SetObsPassword(string? password)
        {
            lock (_gate)
            {
                if (string.IsNullOrEmpty(password)) _passwords.Remove(_activeProfile);
                else _passwords[_activeProfile] = password!;
                _undecryptable.Remove(_activeProfile);
                SaveLocked();
            }
        }

        /// <summary>Key under which the Streamer.bot password is stored (same encrypted map as the OBS profiles).</summary>
        public const string StreamerBotKey = "streamerbot";

        public string? GetSecret(string key)
        {
            lock (_gate) return _passwords.TryGetValue(key, out var p) ? p : null;
        }

        public bool HasSecret(string key)
        {
            lock (_gate) return _passwords.ContainsKey(key);
        }

        public void SetSecret(string key, string? value)
        {
            lock (_gate)
            {
                if (string.IsNullOrEmpty(value)) _passwords.Remove(key);
                else _passwords[key] = value!;
                _undecryptable.Remove(key);
                SaveLocked();
            }
        }

        /// <summary>Removes a deleted profile's password.</summary>
        public void RemoveProfile(string profileId)
        {
            lock (_gate)
            {
                _passwords.Remove(profileId);
                _undecryptable.Remove(profileId);
                SaveLocked();
            }
        }

        private void SaveLocked()
        {
            try
            {
                Directory.CreateDirectory(_directory);
                var map = new JObject();
                foreach (var kv in _passwords)
                    map[kv.Key] = _protector.Scheme + ":" + _protector.Protect(kv.Value);
                var json = new JObject
                {
                    ["_comment"] = "Managed by SaberDeck. Passwords are encrypted for your Windows user. To set the active profile's password " +
                                   "from the desktop, replace this file content with {\"obsPasswordPlain\": \"your-password\"}; SaberDeck encrypts it on next start.",
                    ["obsPasswords"] = map,
                };
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json.ToString(Formatting.Indented), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception ex)
            {
                _log.Error("Could not save secrets file.", ex);
            }
        }
    }
}
