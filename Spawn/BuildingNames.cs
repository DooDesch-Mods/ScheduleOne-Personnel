using DooDesch.Compat;
using Il2CppScheduleOne.Map;

namespace Personnel.Spawn
{
    /// <summary>
    /// The name a schedule step uses to find a building. Game 0.4.7 has it in <c>BuildingName</c>; 0.4.8 replaced that
    /// with a localized <c>Name</c> and kept the old serialized value in <c>_legacyName</c>. The legacy value stays the
    /// key, so pack schedules keep naming buildings the same way in every game language.
    /// </summary>
    internal static class BuildingNames
    {
        internal static string Of(NPCEnterableBuilding building)
        {
            if (building == null) return string.Empty;
            string name = GameCompat.Get<string>(building, "_legacyName", "BuildingName");
            if (string.IsNullOrEmpty(name) && GameCompat.Is048) name = GameCompat.Get<string>(building, "Name");
            return name ?? string.Empty;
        }

        /// <summary>The name the running game uses for a building a pack names (see <see cref="RenamedBuildings"/>).</summary>
        internal static string ForGame(string packName) => RenamedBuildings.ForGame(packName, GameCompat.Is048);
    }
}
