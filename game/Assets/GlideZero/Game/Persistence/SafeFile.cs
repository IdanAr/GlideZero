using System;
using System.IO;
using UnityEngine;

namespace GlideZero.Game.Persistence
{
    public enum FileTrouble
    {
        None,
        /// <summary>It was kept aside, and a new one started.</summary>
        Damaged,
        /// <summary>It is left alone, and nothing is saved until the game starts again.</summary>
        Unreadable,
    }

    /// <summary>
    /// A small JSON file of the player's. Saves go through a temporary file, so a crash can't
    /// leave half a file behind. A damaged file is kept aside, and one that can't be read is
    /// never written over.
    /// </summary>
    internal sealed class SafeFile
    {
        readonly string _path;
        readonly string _what;
        // The file is there but couldn't be read: saving would replace it with what little
        // is known now, so nothing is saved until the game starts again.
        bool _readFailed;
        bool _keptAside;
        bool _warnedNotSaved;

        public FileTrouble Trouble => _readFailed ? FileTrouble.Unreadable : _keptAside ? FileTrouble.Damaged : FileTrouble.None;

        /// <param name="what">What the file is called in warnings: "medal file".</param>
        public SafeFile(string path, string what)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("No file path.", nameof(path));
            _path = path;
            _what = what;
        }

        /// <summary>What the file holds, or a new one if it is missing, damaged or can't be read.</summary>
        public T Load<T>(Func<T, bool> isWhole) where T : class, new()
        {
            if (!File.Exists(_path)) return new T();
            try
            {
                var data = JsonUtility.FromJson<T>(File.ReadAllText(_path));
                if (data == null || !isWhole(data)) throw new ArgumentException("It is not whole.");
                return data;
            }
            catch (ArgumentException e)
            {
                KeepCorrupt(e.Message);
                return new T();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _readFailed = true;
                Debug.LogWarning($"The {_what} could not be read: {e.Message}. Nothing is saved in it until the game restarts.");
                return new T();
            }
        }

        /// <summary>Moves a corrupt file aside, so that a new one can start.</summary>
        void KeepCorrupt(string reason)
        {
            var backup = _path + ".corrupt";
            try
            {
                if (File.Exists(backup)) File.Delete(backup);
                File.Move(_path, backup);
                _keptAside = true;
                Debug.LogWarning($"The {_what} is corrupt ({reason}). It is kept as {backup}.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Left where it is, so a save must not overwrite it either.
                _readFailed = true;
                Debug.LogWarning($"The {_what} is corrupt ({reason}) and could not be moved aside: {e.Message}. "
                    + "Nothing is saved in it until the game restarts.");
            }
        }

        // A disk that can't be written loses a record or a choice, not the game.
        public void Save(object data)
        {
            if (_readFailed)
            {
                if (!_warnedNotSaved)
                    Debug.LogWarning($"This is not saved: the {_what} could not be read, so it is left alone.");
                _warnedNotSaved = true;
                return;
            }
            try
            {
                Write(JsonUtility.ToJson(data, true));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"The {_what} could not be written: {e.Message}");
            }
        }

        void Write(string text)
        {
            var temporary = _path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
            File.WriteAllText(temporary, text);
            if (File.Exists(_path)) File.Replace(temporary, _path, null);
            else File.Move(temporary, _path);
        }
    }
}
