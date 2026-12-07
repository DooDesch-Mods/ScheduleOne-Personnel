using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using DooDesch.Localization;
using MelonLoader.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Personnel.Content;

namespace Personnel.Cards
{
    /// <summary>Outcome of <see cref="CardLibrary.Import(byte[], string, string)"/>.</summary>
    public sealed class CardImportResult
    {
        public bool Ok;
        /// <summary>The card was already installed with the same content; nothing changed.</summary>
        public bool AlreadyInstalled;
        /// <summary>An older card with the same code was replaced.</summary>
        public bool Replaced;
        public string Code;
        public string Name;
        /// <summary>The definition id the NPC gets ("card_&lt;code&gt;").</summary>
        public string NpcId;
        public CardReadError Error;
        /// <summary>Readable reason on failure, or a short summary on success.</summary>
        public string Message;
    }

    /// <summary>One installed card, as listed by <see cref="CardLibrary.List"/>.</summary>
    public sealed class InstalledCard
    {
        public string Code;
        public string Name;
        public string Role;
        public string Creator;
        public string ContentHash;
        public string NpcId;
        public DateTime ImportedAt;
        /// <summary>Code of the card this one remixes, or null.</summary>
        public string BasedOn;
        /// <summary>How the card came in: "vault &lt;code&gt;", "inbox &lt;code&gt;" or the imported file's name.</summary>
        public string Source;
        /// <summary>Vanilla NPC id this card takes over, or null when it adds a new NPC.</summary>
        public string Replaces;
    }

    /// <summary>
    /// Installs NPC cards into one collection pack, <c>UserData/Personnel/Packs/Cards/</c>. Each card gets its own
    /// folder (<c>&lt;code&gt;/portrait.png</c>, <c>&lt;code&gt;/layers/*.png</c>) and one entry in the pack's
    /// manifest. The NPC id and save id are <c>card_&lt;code&gt;</c>, so two cards never collide and installing a
    /// newer version of the same card keeps the save. Packs load at startup: a card imported while the game runs
    /// takes effect after the next start (<see cref="PendingRestart"/>); PNGs dropped into
    /// <c>UserData/Personnel/Import/</c> are installed at startup before the packs load, so they work right away.
    /// </summary>
    public static class CardLibrary
    {
        public const string PackFolder = "Cards";
        public const string ExtensionKey = "card";
        private const string CodeAlphabet = "23456789abcdefghjkmnpqrstuvwxyz";

        private static readonly object Gate = new object();

        public static string PackDir => Path.Combine(PackLoader.PacksRoot, PackFolder);
        public static string ImportDir => Path.Combine(MelonEnvironment.UserDataDirectory, "Personnel", "Import");

        /// <summary>True once a card was installed or removed after the packs loaded; a restart applies it.</summary>
        public static bool PendingRestart { get; private set; }

        /// <summary>Fired after a card was installed or removed (any thread that changed it).</summary>
        public static event Action Changed;

        private static bool _packsLoaded;

        /// <summary>Called by Core once the packs are loaded; from then on changes need a restart.</summary>
        internal static void MarkPacksLoaded() => _packsLoaded = true;

        /// <summary>True for a 6-character card code from the vault alphabet.</summary>
        public static bool IsValidCode(string code) =>
            code != null && code.Length == 6 && code.All(c => CodeAlphabet.IndexOf(c) >= 0);

        /// <summary>A fresh random card code (Personify stamps it on a new card).</summary>
        public static string NewCode()
        {
            var bytes = new byte[6];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return new string(bytes.Select(b => CodeAlphabet[b % CodeAlphabet.Length]).ToArray());
        }

        /// <summary>Role by the vault's rule: dealer, supplier, police, customer block, else townsfolk.</summary>
        public static string RoleOf(JObject npc)
        {
            if (npc?["dealer"] is JObject) return "dealer";
            if (npc?["supplier"] is JObject) return "supplier";
            if (npc?["police"] is JObject) return "police";
            if (npc?["customer"] is JObject) return "customer";
            return "townsfolk";
        }

        // CardCodec has to stay free of MelonLoader, so its texts are listed here for the key list and translated when
        // an import fails. A text with values arrives as pattern plus values (CardReadResult.MessageKey).
        private static readonly string[] CodecTexts =
        {
            L10n.N("This file is not a PNG image."),
            L10n.N("The PNG could not be decoded: {0}"),
            L10n.N("This image is too small to be a card."),
            L10n.N("This image has no NPC card data."),
            L10n.N("This card uses format {0}; update Personnel to read it."),
            L10n.N("The card header is damaged."),
            L10n.N("This image lost its card data. It was probably compressed or converted; use the original PNG."),
            L10n.N("The card data is not valid: {0}"),
        };

        private static string ReadMessage(CardReadResult read) =>
            read.MessageKey == null ? read.Message : L10n.T(read.MessageKey, read.MessageArgs ?? new object[0]);

        /// <summary>Reads and installs a card PNG file.</summary>
        public static CardImportResult ImportFile(string path)
        {
            byte[] png;
            try { png = File.ReadAllBytes(path); }
            catch (Exception ex)
            {
                Core.Log?.Warning($"Card import: could not read '{path}': {ex.Message}");
                return new CardImportResult { Error = CardReadError.NotPng, Message = L10n.T("Could not read the file: {0}", ex.Message) };
            }
            return Import(png, Path.GetFileName(path));
        }

        /// <summary>
        /// Reads and installs a card PNG. Never throws; the result says what happened. <paramref name="vaultCode"/>
        /// is the code NPC Vault lists the card under: the vault hands out a new code when the card's own one is
        /// taken by a different card, and installing under the card's own code would replace that other card.
        /// </summary>
        public static CardImportResult Import(byte[] png, string sourceName, string vaultCode = null)
        {
            CardReadResult read = CardCodec.Read(png);
            if (!read.Ok)
            {
                Core.Log?.Warning($"Card import '{sourceName}': {read.Error} - {read.Message}");
                return new CardImportResult { Error = read.Error, Message = ReadMessage(read) };
            }

            try
            {
                lock (Gate) return Install(read, sourceName, vaultCode);
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"Card import '{sourceName}' failed: {ex}");
                return new CardImportResult { Error = CardReadError.Invalid, Message = L10n.T("The card could not be installed: {0}", ex.Message) };
            }
        }

        private static CardImportResult Install(CardReadResult read, string sourceName, string vaultCode)
        {
            CardContents c = read.Contents;
            JObject npc = JObject.Parse(c.NpcJson);
            JObject meta = null;
            if (!string.IsNullOrWhiteSpace(c.MetaJson))
            {
                try { meta = JObject.Parse(c.MetaJson); }
                catch (JsonException ex) { Core.Log?.Warning($"Card import '{sourceName}': meta.json is not valid JSON ({ex.Message}); continuing without it."); }
            }

            string code = meta?.Value<string>("cardId");
            if (IsValidCode(vaultCode) && vaultCode != code)
            {
                Core.Log?.Msg($"Card import '{sourceName}': the card calls itself '{code ?? "(none)"}', NPC Vault lists it as '{vaultCode}'; installing as '{vaultCode}'.");
                code = vaultCode;
            }
            if (!IsValidCode(code))
            {
                // A card without its own code gets a stable one from its content, so importing it twice still
                // lands on the same NPC.
                code = new string(Enumerable.Range(0, 6).Select(i => CodeAlphabet[Convert.ToInt32(read.ContentHash.Substring(i * 2, 2), 16) % CodeAlphabet.Length]).ToArray());
                Core.Log?.Msg($"Card import '{sourceName}': no valid card code in meta.json, using '{code}' from its content.");
            }

            JObject manifest = LoadManifest();
            var npcs = (JArray)manifest["npcs"];
            string name = npc.Value<string>("name") ?? npc.Value<string>("id") ?? code;

            foreach (JObject existing in npcs.OfType<JObject>())
            {
                var ext = existing["extensions"]?[ExtensionKey] as JObject;
                if (ext?.Value<string>("contentHash") == read.ContentHash)
                {
                    string have = ext.Value<string>("code");
                    if (EnsureAutoSpawn(existing, sourceName))
                    {
                        SaveManifest(manifest);
                        if (_packsLoaded) PendingRestart = true;
                    }
                    Core.Log?.Msg($"Card import '{sourceName}': '{name}' is already installed as card {have}.");
                    return new CardImportResult
                    {
                        Ok = true, AlreadyInstalled = true, Code = have, Name = name, NpcId = "card_" + have,
                        Message = L10n.T("{0} is already installed.", name),
                    };
                }
            }

            JObject previous = npcs.OfType<JObject>().FirstOrDefault(e => (e["extensions"]?[ExtensionKey] as JObject)?.Value<string>("code") == code);
            string cardDir = Path.Combine(PackDir, code);
            if (Directory.Exists(cardDir)) Directory.Delete(cardDir, true);
            Directory.CreateDirectory(cardDir);

            if (c.Portrait != null)
            {
                File.WriteAllBytes(Path.Combine(cardDir, CardCodec.PortraitEntry), c.Portrait);
                npc["portrait"] = code + "/" + CardCodec.PortraitEntry;
            }
            else npc.Remove("portrait");

            if (c.Layers.Count > 0)
            {
                Directory.CreateDirectory(Path.Combine(cardDir, "layers"));
                foreach (var kv in c.Layers) File.WriteAllBytes(Path.Combine(cardDir, "layers", kv.Key), kv.Value);
            }
            RewriteLayerFiles(npc["appearance"]?["faceLayers"] as JArray, code, c, sourceName);
            RewriteLayerFiles(npc["appearance"]?["bodyLayers"] as JArray, code, c, sourceName);

            // A card holds one NPC; links to other NPCs would point at ids that do not exist here.
            if (npc["relationships"] is JObject rel && rel.Remove("connections"))
                Core.Log?.Msg($"Card import '{sourceName}': dropped relationship connections (a card carries one NPC).");
            EnsureAutoSpawn(npc, sourceName);

            string id = "card_" + code;
            npc["id"] = id;
            npc["saveId"] = id;
            var extensions = npc["extensions"] as JObject ?? new JObject();
            extensions[ExtensionKey] = new JObject
            {
                ["code"] = code,
                ["contentHash"] = read.ContentHash,
                ["creator"] = AuthorOf(meta),
                ["basedOn"] = meta?["basedOn"]?.Type == JTokenType.Object ? meta["basedOn"].Value<string>("code") : null,
                ["importedAt"] = DateTime.UtcNow.ToString("o"),
                ["source"] = sourceName,
            };
            npc["extensions"] = extensions;

            // The vanilla NPC a card takes over is the player's choice, not part of the card: a newer version keeps it.
            npc.Remove("replaces");
            if (previous?.Value<string>("replaces") is string target && target.Length > 0)
            {
                npc["replaces"] = target;
                Core.Log?.Msg($"Card import '{sourceName}': the update keeps replacing '{target}'.");
            }
            if (previous != null) previous.Replace(npc);
            else npcs.Add(npc);
            SaveManifest(manifest);

            if (_packsLoaded) PendingRestart = true;
            Core.Log?.Msg($"Card import '{sourceName}': installed '{name}' as card {code} (npc {id}, {read.BitsPerChannel}-bit, {c.Layers.Count} layer file(s)){(previous != null ? ", replacing the older version" : "")}.");
            RaiseChanged();
            return new CardImportResult
            {
                Ok = true, Replaced = previous != null, Code = code, Name = name, NpcId = id,
                Message = previous != null ? L10n.T("{0} was updated.", name) : L10n.T("{0} was added.", name),
            };
        }

        // A converted card goes by its original author. A remix keeps that credit but is the remixer's work.
        private static string AuthorOf(JObject meta)
        {
            string author = meta?["credit"]?.Type == JTokenType.Object ? meta["credit"].Value<string>("author")?.Trim() : null;
            bool remix = meta?["basedOn"]?.Type == JTokenType.Object;
            return !remix && !string.IsNullOrEmpty(author) ? author : meta?.Value<string>("creator");
        }

        // Layer files in a card are "layers/<name>.png"; in the pack they live under "<code>/layers/". A layer that
        // points anywhere else (an absolute path, a missing file) is dropped, so a card can only use what it carries.
        private static void RewriteLayerFiles(JArray layers, string code, CardContents c, string sourceName)
        {
            if (layers == null) return;
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                if (!(layers[i] is JObject layer)) continue;
                string file = layer.Value<string>("file");
                if (string.IsNullOrWhiteSpace(file)) continue;
                string bare = file.StartsWith(CardCodec.LayersPrefix, StringComparison.Ordinal) ? file.Substring(CardCodec.LayersPrefix.Length) : null;
                if (bare != null && c.Layers.ContainsKey(bare))
                {
                    layer["file"] = code + "/layers/" + bare;
                    continue;
                }
                Core.Log?.Warning($"Card import '{sourceName}': layer file '{file}' is not inside the card - layer dropped.");
                layers.RemoveAt(i);
            }
        }

        /// <summary>Removes an installed card and its files. Returns false when no card has that code.</summary>
        public static bool Remove(string code)
        {
            try
            {
                lock (Gate)
                {
                    JObject manifest = LoadManifest();
                    var npcs = (JArray)manifest["npcs"];
                    JObject entry = npcs.OfType<JObject>().FirstOrDefault(e => (e["extensions"]?[ExtensionKey] as JObject)?.Value<string>("code") == code);
                    if (entry == null)
                    {
                        Core.Log?.Warning($"Card remove: no installed card with code '{code}'.");
                        return false;
                    }
                    entry.Remove();
                    SaveManifest(manifest);
                    string dir = Path.Combine(PackDir, code);
                    if (IsValidCode(code) && Directory.Exists(dir)) Directory.Delete(dir, true);
                    if (_packsLoaded) PendingRestart = true;
                    Core.Log?.Msg($"Card remove: removed card {code} ('{entry.Value<string>("name")}').");
                }
                RaiseChanged();
                return true;
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"Card remove '{code}' failed: {ex}");
                return false;
            }
        }

        /// <summary>One NPC entry on disk that takes over a vanilla NPC.</summary>
        public sealed class ReplacementEntry
        {
            public string Target;
            public string Pack;
            public string NpcId;
            public string Name;
            /// <summary>Card code when the entry is an installed card, else null.</summary>
            public string Code;
        }

        /// <summary>
        /// Points an installed card at a vanilla NPC (<paramref name="vanillaId"/>) or back to a new NPC (null). The
        /// choice lives in the Cards pack manifest only, so the card file stays neutral. Any other entry in any pack
        /// that replaces the same vanilla NPC loses its <c>replaces</c> (one replacement per vanilla NPC); those are
        /// returned in <paramref name="superseded"/>. Returns an error text, or null on success.
        /// </summary>
        public static string SetReplacement(string code, string vanillaId, out List<ReplacementEntry> superseded)
        {
            superseded = new List<ReplacementEntry>();
            vanillaId = string.IsNullOrWhiteSpace(vanillaId) ? null : vanillaId.Trim();
            if (vanillaId != null && global::Personnel.Replacements.ReplacementRules.BlockReason(vanillaId) is string why)
            {
                Core.Log?.Warning($"Card target: '{vanillaId}' is {why} and cannot be replaced.");
                return "blocked";
            }
            try
            {
                lock (Gate)
                {
                    JObject manifest = LoadManifest();
                    JObject entry = ((JArray)manifest["npcs"]).OfType<JObject>().FirstOrDefault(e => (e["extensions"]?[ExtensionKey] as JObject)?.Value<string>("code") == code);
                    if (entry == null)
                    {
                        Core.Log?.Warning($"Card target: no installed card with code '{code}'.");
                        return "not_found";
                    }
                    string before = entry.Value<string>("replaces");
                    if (string.Equals(before, vanillaId, StringComparison.OrdinalIgnoreCase))
                    {
                        Core.Log?.Msg($"Card target: card {code} already {(vanillaId == null ? "adds a new NPC" : "replaces " + vanillaId)}.");
                        return null;
                    }
                    if (vanillaId != null) entry["replaces"] = vanillaId;
                    else entry.Remove("replaces");
                    manifest["schemaVersion"] = PackLoader.SchemaVersion;
                    SaveManifest(manifest);
                    if (vanillaId != null) superseded = ReleaseTargetLocked(vanillaId, PackFolder, entry.Value<string>("id"));
                    if (_packsLoaded) PendingRestart = true;
                    Core.Log?.Msg($"Card target: card {code} ('{entry.Value<string>("name")}') now {(vanillaId == null ? "adds a new NPC" : "replaces " + vanillaId)}" +
                                  (superseded.Count > 0 ? $"; released {string.Join(", ", superseded.Select(s => s.Pack + "/" + s.NpcId))}." : "."));
                }
                RaiseChanged();
                return null;
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"Card target for '{code}' failed: {ex}");
                return "failed";
            }
        }

        /// <summary>
        /// Takes <paramref name="vanillaId"/> away from every pack entry except <paramref name="keepPack"/>/<paramref name="keepId"/>.
        /// Personify calls this before it installs a project that replaces the NPC. Returns the entries it changed.
        /// </summary>
        public static List<ReplacementEntry> ReleaseTarget(string vanillaId, string keepPack, string keepId)
        {
            try
            {
                lock (Gate) return ReleaseTargetLocked(vanillaId, keepPack, keepId);
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"Releasing replacement target '{vanillaId}' failed: {ex}");
                return new List<ReplacementEntry>();
            }
        }

        private static List<ReplacementEntry> ReleaseTargetLocked(string vanillaId, string keepPack, string keepId)
        {
            var changed = new List<ReplacementEntry>();
            foreach (var (pack, path, manifest) in PackManifests())
            {
                bool dirty = false;
                foreach (JObject e in ((manifest["npcs"] as JArray) ?? new JArray()).OfType<JObject>())
                {
                    if (!string.Equals(e.Value<string>("replaces"), vanillaId, StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(pack, keepPack, StringComparison.OrdinalIgnoreCase) && string.Equals(e.Value<string>("id"), keepId, StringComparison.OrdinalIgnoreCase)) continue;
                    e.Remove("replaces");
                    dirty = true;
                    changed.Add(new ReplacementEntry
                    {
                        Target = vanillaId, Pack = pack, NpcId = e.Value<string>("id"), Name = e.Value<string>("name"),
                        Code = (e["extensions"]?[ExtensionKey] as JObject)?.Value<string>("code"),
                    });
                }
                if (!dirty) continue;
                WriteAtomic(path, manifest.ToString(Formatting.Indented));
                Core.Log?.Msg($"Replacement of '{vanillaId}': pack '{pack}' no longer replaces it.");
            }
            if (changed.Count > 0 && _packsLoaded) PendingRestart = true;
            return changed;
        }

        /// <summary>Every pack entry on disk that replaces a vanilla NPC (parked packs excluded).</summary>
        public static List<ReplacementEntry> Replacements()
        {
            var list = new List<ReplacementEntry>();
            try
            {
                lock (Gate)
                {
                    foreach (var (pack, _, manifest) in PackManifests())
                        foreach (JObject e in ((manifest["npcs"] as JArray) ?? new JArray()).OfType<JObject>())
                        {
                            string target = e.Value<string>("replaces");
                            if (string.IsNullOrWhiteSpace(target)) continue;
                            list.Add(new ReplacementEntry
                            {
                                Target = target.Trim(), Pack = pack, NpcId = e.Value<string>("id"), Name = e.Value<string>("name"),
                                Code = (e["extensions"]?[ExtensionKey] as JObject)?.Value<string>("code"),
                            });
                        }
                }
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"Listing replacements failed: {ex.Message}");
            }
            return list;
        }

        // Every loadable pack's manifest, in load order. A manifest that does not parse is logged and skipped.
        private static IEnumerable<(string pack, string path, JObject manifest)> PackManifests()
        {
            string root = PackLoader.PacksRoot;
            if (!Directory.Exists(root)) yield break;
            string[] dirs = Directory.GetDirectories(root);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            foreach (string dir in dirs)
            {
                string pack = Path.GetFileName(dir);
                if (PackLoader.IsParked(pack)) continue;
                string path = Path.Combine(dir, "manifest.json");
                if (!File.Exists(path)) continue;
                JObject manifest = null;
                try { manifest = JObject.Parse(File.ReadAllText(path)); }
                catch (Exception ex) { Core.Log?.Warning($"Replacements: pack '{pack}' manifest is unreadable ({ex.Message}) - skipped."); }
                if (manifest != null) yield return (pack, path, manifest);
            }
        }

        private static void WriteAtomic(string path, string text)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, text);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>Every installed card, in manifest order.</summary>
        public static List<InstalledCard> List()
        {
            var list = new List<InstalledCard>();
            try
            {
                lock (Gate)
                {
                    foreach (JObject e in ((JArray)LoadManifest()["npcs"]).OfType<JObject>())
                    {
                        var ext = e["extensions"]?[ExtensionKey] as JObject;
                        if (ext == null) continue;
                        DateTime.TryParse(ext.Value<string>("importedAt"), null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime at);
                        list.Add(new InstalledCard
                        {
                            Code = ext.Value<string>("code"),
                            Name = e.Value<string>("name"),
                            Role = RoleOf(e),
                            Creator = ext.Value<string>("creator"),
                            ContentHash = ext.Value<string>("contentHash"),
                            NpcId = e.Value<string>("id"),
                            ImportedAt = at,
                            BasedOn = ext.Value<string>("basedOn"),
                            Source = ext.Value<string>("source"),
                            Replaces = e.Value<string>("replaces"),
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"Card list: could not read the Cards pack manifest: {ex.Message}");
            }
            return list;
        }

        /// <summary>
        /// Installs every PNG in <see cref="ImportDir"/>; installed files move to <c>Import/Done</c>, rejected ones to
        /// <c>Import/Failed</c> (the log names the reason). Runs at startup before the packs load.
        /// </summary>
        internal static void ImportDropFolder()
        {
            string dir = ImportDir;
            try
            {
                Directory.CreateDirectory(dir);
                string[] files = Directory.GetFiles(dir, "*.png");
                if (files.Length == 0) return;
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                int ok = 0, failed = 0;
                foreach (string f in files)
                {
                    CardImportResult r = ImportFile(f);
                    if (r.Ok) ok++; else failed++;
                    MoveTo(f, Path.Combine(dir, r.Ok ? "Done" : "Failed"));
                }
                Core.Log?.Msg($"Card drop folder: {ok} installed, {failed} rejected ({dir}).");
            }
            catch (Exception ex)
            {
                Core.Log?.Error($"Card drop folder '{dir}' failed: {ex.Message}");
            }
        }

        /// <summary>
        /// A card with a spawn point is a world NPC, but only cards made in Personify write <c>"auto": true</c>;
        /// cards converted on NPC Vault leave it out, and the Cards pack has no <c>autoRegister</c>, so such an NPC
        /// would never appear. Fills the missing key; an explicit <c>"auto": false</c> stays. Returns true if it
        /// changed the entry.
        /// </summary>
        private static bool EnsureAutoSpawn(JObject npc, string sourceName)
        {
            if (!(npc["spawn"] is JObject spawn) || spawn["auto"] != null) return false;
            spawn["auto"] = true;
            Core.Log?.Msg($"Card import '{sourceName}': the spawn point has no \"auto\"; set it so the NPC joins the world.");
            return true;
        }

        private static void MoveTo(string file, string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string target = Path.Combine(folder, Path.GetFileName(file));
                if (File.Exists(target))
                    target = Path.Combine(folder, Path.GetFileNameWithoutExtension(file) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                File.Move(file, target);
            }
            catch (Exception ex)
            {
                Core.Log?.Warning($"Card drop folder: could not move '{file}' to '{folder}': {ex.Message}");
            }
        }

        private static JObject LoadManifest()
        {
            string path = Path.Combine(PackDir, "manifest.json");
            JObject manifest = File.Exists(path) ? JObject.Parse(File.ReadAllText(path)) : null;
            if (manifest == null)
            {
                manifest = new JObject
                {
                    ["name"] = "Cards",
                    ["author"] = "NPC cards",
                    ["schemaVersion"] = PackLoader.SchemaVersion,
                    ["packId"] = "cards",
                };
            }
            if (!(manifest["npcs"] is JArray)) manifest["npcs"] = new JArray();
            return manifest;
        }

        private static void SaveManifest(JObject manifest)
        {
            Directory.CreateDirectory(PackDir);
            string path = Path.Combine(PackDir, "manifest.json");
            string temp = path + ".tmp";
            File.WriteAllText(temp, manifest.ToString(Formatting.Indented));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        private static void RaiseChanged()
        {
            try { Changed?.Invoke(); }
            catch (Exception ex) { Core.Log?.Warning("CardLibrary.Changed handler threw: " + ex.Message); }
        }
    }
}
