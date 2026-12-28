using System;

namespace Personnel.Spawn
{
    /// <summary>
    /// Buildings that carry another name since game 0.4.8. The game changed the serialized name itself, not only the
    /// localized one, so a pack written on one version names a building the other version does not list. Both
    /// directions are mapped: an older pack works on 0.4.8 and later, a newer pack on 0.4.7.
    /// Free of Unity and game types, so the off-game test compiles it.
    /// </summary>
    internal static class RenamedBuildings
    {
        private static readonly (string Old, string New)[] Pairs =
        {
            ("Cafe", "The Butter Box"),
            ("Chemical Plant A", "Koyama Chemical Company"),
            // No door an NPC can use since 0.4.8.
            ("Boutique Store", "Bleuball's Boutique"),
        };

        /// <summary>The name the running game uses for a building a pack names; any other name comes back trimmed.</summary>
        internal static string ForGame(string name, bool is048)
        {
            if (string.IsNullOrWhiteSpace(name)) return name;
            string wanted = name.Trim();
            foreach (var (old, renamed) in Pairs)
            {
                if (string.Equals(wanted, is048 ? old : renamed, StringComparison.OrdinalIgnoreCase))
                    return is048 ? renamed : old;
            }
            return wanted;
        }
    }
}
