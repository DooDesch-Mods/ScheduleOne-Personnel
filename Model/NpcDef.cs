using System.Collections.Generic;
using UnityEngine;

namespace Personnel.Model
{
    /// <summary>
    /// A single custom NPC definition, resolved either from a pack manifest entry or the public API. Holds only
    /// managed data (appearance knobs + layer sources) until it is realised into a vanilla
    /// <c>AvatarSettings</c> on demand (see <see cref="Appearance.AvatarSettingsFactory"/>).
    /// </summary>
    public sealed class NpcDef
    {
        /// <summary>Pack-scoped unique id.</summary>
        public string Id;

        /// <summary>Display name (falls back to <see cref="Id"/>).</summary>
        public string DisplayName;

        /// <summary>Originating pack name (or "API"); used for logging and the stable unique key.</summary>
        public string Source;

        /// <summary>The mod that registered the definition through <see cref="API.Register"/>; its translations word the
        /// dialogue lines. Null for pack NPCs, whose lines are used as written.</summary>
        internal System.Reflection.Assembly Owner;

        /// <summary>Absolute pack folder, used to resolve custom-layer PNGs. Null for API-registered defs.</summary>
        public string PackDir;

        /// <summary>The visual definition. Never null (defaults applied on load).</summary>
        public NpcAppearance Appearance = new NpcAppearance();

        /// <summary>
        /// Save-identity override: the id handed to S1API's WithIdentity and persisted in saves. Lets a pack
        /// keep old saves working after renaming an NPC (set it to the previous id). Null = <see cref="Id"/>.
        /// </summary>
        public string SaveId;

        /// <summary>Vanilla NPC id this definition takes over, or null for a new NPC (see <c>NpcEntry.replaces</c>).</summary>
        public string Replaces;

        /// <summary>Optional voice (another NPC's voice set and a pitch). Null = the NPC keeps its own voice.</summary>
        public NpcVoice Voice;

        /// <summary>Optional S1API-expressible behaviour. May be null.</summary>
        public NpcBehavior Behavior;

        /// <summary>Optional spawn hints for full S1API spawns. May be null.</summary>
        public NpcSpawn Spawn;

        /// <summary>Optional phone-contact presentation (visibility, map marker). May be null.</summary>
        public NpcContact Contact;

        /// <summary>Optional relationship defaults (delta, unlock, connections). May be null.</summary>
        public NpcRelationships Relationships;

        /// <summary>Optional customer economy defaults. Presence makes the NPC a customer. May be null.</summary>
        public NpcCustomer Customer;

        /// <summary>Optional dealer economy defaults. Presence makes the NPC a dealer. May be null.</summary>
        public NpcDealer Dealer;

        /// <summary>Supplier role data; null = not a supplier.</summary>
        public NpcSupplier Supplier;

        /// <summary>Police role data; null = not an officer. Presence adds one officer to the police station.</summary>
        public NpcPolice Police;

        /// <summary>Absolute path of the phone contact picture, or null.</summary>
        public string PortraitPath;
        /// <summary>Own dialogue lines; null = vanilla lines only.</summary>
        public NpcLines Lines;

        /// <summary>Optional inventory defaults. May be null.</summary>
        public NpcInventory Inventory;

        /// <summary>Optional daily schedule. May be null or empty.</summary>
        public List<NpcScheduleAction> Schedule;

        /// <summary>
        /// Raw per-consumer extension blocks, keyed by name (e.g. "backrooms"), each the block's minified JSON.
        /// Consumers parse their own block with their own schema; unknown blocks are ignored. Never null.
        /// </summary>
        public IReadOnlyDictionary<string, string> Extensions = new Dictionary<string, string>();

        /// <summary>Stable global key: "&lt;Source&gt;/&lt;Id&gt;". Used for de-duplication.</summary>
        public string Key => (Source ?? "?") + "/" + (Id ?? "?");
    }

    /// <summary>
    /// The full S1API-expressible avatar look. Field defaults mirror the game's own defaults
    /// (see <c>NPCAppearance.ApplyDefaultSettings</c>) so an empty definition still yields a valid NPC.
    /// </summary>
    public sealed class NpcAppearance
    {
        public float Gender = 0f;
        public float Height = 0.98f;
        public float Weight = 0.4f;
        public Color SkinColor = new Color32(150, 120, 95, 255);
        public string HairPath = "";
        public Color HairColor = Color.black;
        public float EyebrowScale = 1f;
        public float EyebrowThickness = 1f;
        public float EyebrowRestingHeight = 0f;
        public float EyebrowRestingAngle = 0f;
        public Color LeftEyeLidColor = new Color32(150, 120, 95, 255);
        public Color RightEyeLidColor = new Color32(150, 120, 95, 255);
        public float LeftEyeTop = 0.5f, LeftEyeBottom = 0.5f;
        public float RightEyeTop = 0.5f, RightEyeBottom = 0.5f;
        public string EyeballMaterial = "Default";
        public Color EyeBallTint = Color.white;
        public float PupilDilation = 1f;

        public List<NpcLayer> FaceLayers = new List<NpcLayer>();
        public List<NpcLayer> BodyLayers = new List<NpcLayer>();
        public List<NpcLayer> Accessories = new List<NpcLayer>();

        /// <summary>Extreme body distortion (Personify's Experimental tab), keyed by bone/mesh name. Not part of
        /// vanilla AvatarSettings - applied separately, see <see cref="API.ApplyDistortion"/>. Never null.</summary>
        public Dictionary<string, BoneDistortion> Distortion = new Dictionary<string, BoneDistortion>();
    }

    /// <summary>One bone's (or mesh's) distortion: non-uniform scale, or fully hidden.</summary>
    public sealed class BoneDistortion
    {
        public Vector3 Scale = Vector3.one;
        public bool Hide;
    }

    /// <summary>
    /// One avatar layer. Exactly one source is used, in priority order: a preloaded <see cref="Texture"/>
    /// (API callers), a pack-relative PNG <see cref="File"/> (registered as a cloned avatar layer), or an existing
    /// game layer <see cref="Path"/> (referenced directly). <see cref="Tint"/> colours it.
    /// </summary>
    public sealed class NpcLayer
    {
        /// <summary>Existing in-game layer Resources path (e.g. "Avatar/Layers/Face/...").</summary>
        public string Path;

        /// <summary>Pack-relative PNG filename for a custom layer (registered lazily via S1API AvatarLayerFactory).</summary>
        public string File;

        /// <summary>Preloaded texture supplied by an API caller instead of a file.</summary>
        public Texture2D Texture;

        /// <summary>Layer tint / colour.</summary>
        public Color Tint = Color.white;
    }

    /// <summary>S1API-expressible behaviour/stat defaults (intentionally small).</summary>
    public sealed class NpcBehavior
    {
        public float Aggression = 0f;
        public float MaxHealth = 100f;
        public float Scale = 1f;
        /// <summary>True: the NPC attacks any player it sees (vanilla sight and give-up rules). Host decides.</summary>
        public bool Hostile = false;
        /// <summary>Vanilla weapon the NPC fights with: a name from <see cref="Spawn.HostileBrain.Weapons"/>
        /// ("knife", "revolver", ...) or an asset path. Empty = fists.</summary>
        public string Weapon = "";
        /// <summary>"none" | "customer" | "dealer".</summary>
        public string Conversation = "none";
    }

    /// <summary>Spawn hints for full S1API spawns.</summary>
    public sealed class NpcSpawn
    {
        public Vector3? Position;

        /// <summary>Spawn yaw in degrees.</summary>
        public float? RotationY;

        /// <summary>Map region name (S1API.Map.Region), e.g. "Westville". Empty = unset.</summary>
        public string Region = "";

        /// <summary>Physical world NPC vs. phone-contact only. Null = physical exactly when a schedule exists.</summary>
        public bool? Physical;

        /// <summary>Auto-register as a world NPC without consumer code (resolved from spawn.auto / pack autoRegister).</summary>
        public bool Auto;
    }
}
