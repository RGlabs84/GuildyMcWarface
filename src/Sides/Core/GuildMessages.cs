using System;
using System.Globalization;
using System.IO;

namespace GuildyMcWarface.Sides
{
    public enum GuildMessage { Create, Update, Remove, Rename, Achievement }

    // In two-sides mode the server alone manages the two guilds. This says which messages from a player's game still pass: a member's own "last online",
    // and progress on an achievement of the player's own side. Read from the message's bytes (the game's ZPackage is a plain BinaryWriter stream:
    // Decompiled_1.0.32/assembly_valheim/ZPackage.cs), so the rule can be tested without the game.
    public static class GuildMessages
    {
        public const int MaxChanges = 32, MaxPath = 8;
        public const float MaxProgress = 10000f;

        public struct Answer
        {
            public bool Pass;
            public string Why;
            /// <summary>The number of the change, for the receipt the sender waits for; 0 when the message has none.</summary>
            public int ChangeId;
        }

        /// <param name="account">The sender's platform id, read off the connection.</param>
        /// <param name="character">The name the sender joined with.</param>
        /// <param name="ownGuildId">The number of the guild of the sender's side; 0 when the sender has none.</param>
        public static Answer Judge(GuildMessage kind, byte[] data, int position, string account, string character, int ownGuildId, DateTime now)
        {
            if (kind == GuildMessage.Create || kind == GuildMessage.Remove || kind == GuildMessage.Rename)
                return new Answer { Why = "the server makes, names and keeps the two guilds" };
            int id = 0;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data ?? new byte[0], false)))
                {
                    r.BaseStream.Position = Math.Max(0, position);
                    if (kind == GuildMessage.Achievement)
                    {
                        int guild = r.ReadInt32();
                        r.ReadString();
                        float step = r.ReadSingle();
                        if (ownGuildId == 0 || guild != ownGuildId) return new Answer { Why = "not the sender's own side" };
                        if (float.IsNaN(step) || step <= 0f || step > MaxProgress) return new Answer { Why = "not a step an achievement can take" };
                        return new Answer { Pass = true };
                    }

                    id = r.ReadInt32();
                    r.ReadString();                                      // the guild's name: a member is in one of the two only
                    int changes = r.ReadInt32();
                    if (changes == 0) return new Answer { ChangeId = id, Why = "nothing changed" };
                    if (changes < 0 || changes > MaxChanges) return new Answer { ChangeId = id, Why = "too many changes" };
                    string self = account + ":" + character;
                    for (int i = 0; i < changes; i++)
                    {
                        int length = r.ReadInt32();
                        if (length < 1 || length > MaxPath) return new Answer { ChangeId = id, Why = "a change with no place" };
                        var path = new string[length];
                        for (int j = 0; j < length; j++) path[j] = r.ReadString();
                        string type = r.ReadString();
                        string value = type.Length > 0 ? r.ReadString() : null;
                        bool ownLastOnline = length == 3 && path[0] == "Members" && !string.IsNullOrEmpty(account) && path[1] == self && path[2] == "lastOnline";
                        if (!ownLastOnline) return new Answer { ChangeId = id, Why = "a change of " + string.Join("/", path) + " is the server's" };
                        if (!type.StartsWith("System.DateTime, mscorlib,", StringComparison.Ordinal) ||
                            !DateTime.TryParse((value ?? "").Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeLocal, out DateTime at) ||
                            at > now.ToUniversalTime().AddDays(1))
                            return new Answer { ChangeId = id, Why = "not a time" };
                    }
                    if (r.BaseStream.Position != r.BaseStream.Length) return new Answer { ChangeId = id, Why = "more in the message than it says" };
                    return new Answer { Pass = true, ChangeId = id };
                }
            }
            catch (Exception)
            {
                return new Answer { ChangeId = id, Why = "it cannot be read" };
            }
        }
    }
}
