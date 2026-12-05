using LiteNetLib.Utils;
using System;
using System.IO;
using UnityEngine;

namespace MultiplayerARPG
{
    /// <summary>
    /// The offline (LAN) game's save files: characters, world buildings, storages and summon buffs. Each is a short
    /// header and then the data in the kit's network format, written by the same serialisers that send characters,
    /// buildings and items, so a saved character keeps everything one sent to a client does, custom data included.
    /// <para>
    /// That format leaves fields out depending on a few scripting defines, so the header records which of them were
    /// set, and a save made with different ones is refused instead of misread.
    /// </para>
    /// <para>
    /// Saves from before this format were written with BinaryFormatter. Unity 6 still reads them, and the next save
    /// rewrites them in this format. .NET 5 and later, which Unity 7 runs on, have no BinaryFormatter, so there an old
    /// save cannot be read: open it once in a Unity 6 build of the game first.
    /// </para>
    /// </summary>
    public static class PersistentSaveFile
    {
        /// <summary>The format's number. Raise it when the layout of the header changes.</summary>
        public const int FormatVersion = 1;

        private static readonly byte[] s_magic = { (byte)'O', (byte)'M', (byte)'S', (byte)'V' };

        [Flags]
        private enum FormatDefines
        {
            None = 0,
            DisableDifferMapRespawning = 1 << 0,
            DisableClassicPk = 1 << 1,
            DisableCustomCharacterCurrencies = 1 << 2,
            DisableCustomCharacterData = 1 << 3,
            SocketEnhancerTypes16 = 1 << 4,
            SocketEnhancerTypes32 = 1 << 5,
        }

        /// <summary>The defines this build was compiled with that change what the network serialisers write.</summary>
        private static FormatDefines CurrentDefines
        {
            get
            {
                FormatDefines defines = FormatDefines.None;
#if DISABLE_DIFFER_MAP_RESPAWNING
                defines |= FormatDefines.DisableDifferMapRespawning;
#endif
#if DISABLE_CLASSIC_PK
                defines |= FormatDefines.DisableClassicPk;
#endif
#if DISABLE_CUSTOM_CHARACTER_CURRENCIES
                defines |= FormatDefines.DisableCustomCharacterCurrencies;
#endif
#if DISABLE_CUSTOM_CHARACTER_DATA
                defines |= FormatDefines.DisableCustomCharacterData;
#endif
#if SOCKET_ENHANCER_TYPES_16
                defines |= FormatDefines.SocketEnhancerTypes16;
#endif
#if SOCKET_ENHANCER_TYPES_32
                defines |= FormatDefines.SocketEnhancerTypes32;
#endif
                return defines;
            }
        }

        /// <summary>
        /// Writes a save file: the header, then whatever <paramref name="write"/> puts. It goes to a temporary file that
        /// then replaces the old save, so a crash while saving leaves the previous save rather than half of a new one.
        /// </summary>
        public static void Write(string path, Action<NetDataWriter> write)
        {
            NetDataWriter writer = new NetDataWriter();
            for (int i = 0; i < s_magic.Length; ++i)
                writer.Put(s_magic[i]);
            writer.Put(FormatVersion);
            writer.Put((int)CurrentDefines);
            write(writer);

            string temporary = path + ".tmp";
            File.WriteAllBytes(temporary, writer.CopyData());
            if (!File.Exists(path))
            {
                File.Move(temporary, path);
                return;
            }
            try
            {
                File.Replace(temporary, path, null);
            }
            catch (Exception)
            {
                // Some platforms have no File.Replace; copying over the old save is the next best thing.
                File.Copy(temporary, path, true);
                File.Delete(temporary);
            }
        }

        /// <summary>
        /// True, with a reader positioned at the data, when <paramref name="bytes"/> are a save in this format; false when
        /// they are not, as an older BinaryFormatter save is not. Throws when the save is in this format but this build
        /// cannot read it.
        /// </summary>
        public static bool TryOpen(byte[] bytes, string path, out NetDataReader reader)
        {
            reader = null;
            if (bytes == null || bytes.Length < s_magic.Length + 2 * sizeof(int))
                return false;
            for (int i = 0; i < s_magic.Length; ++i)
            {
                if (bytes[i] != s_magic[i])
                    return false;
            }
            NetDataReader header = new NetDataReader(bytes, s_magic.Length, bytes.Length);
            int version = header.GetInt();
            FormatDefines defines = (FormatDefines)header.GetInt();
            if (version > FormatVersion)
                throw new InvalidDataException($"{path} was saved by a newer version of the kit (save format {version}; this build reads up to {FormatVersion}).");
            if (defines != CurrentDefines)
                throw new InvalidDataException($"{path} was saved by a build with different scripting defines ({defines}) than this one ({CurrentDefines}), so its data cannot be read. Build with the same defines to load it.");
            reader = header;
            return true;
        }

        /// <summary>What to tell the player when an old save cannot be read by this build.</summary>
        public static void LogUnreadableLegacySave(string path)
        {
            Debug.LogWarning($"{path} is a save from an older version of the kit, written with BinaryFormatter, which this platform does not have. Load it once in a Unity 6 build of the game, which converts it, to keep it.");
        }
    }
}
