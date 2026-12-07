// Copyright (c) 2026 DooDesch. DooDesch API License (see LICENSE.md): you may copy this file unchanged.
using System;
using System.Collections.Generic;
using System.Linq;
using DooDesch.Localization;
using Newtonsoft.Json.Linq;

namespace Personnel.Cards
{
    /// <summary>
    /// NPC cards for other mods (Personify calls this by reflection, so every member uses plain types: byte arrays,
    /// strings, JSON text and System delegates). A card is a PNG with one NPC in its pixels; see <see cref="CardCodec"/>
    /// for the format and <see cref="CardLibrary"/> for where installed cards live. Vault calls answer on the main
    /// thread.
    /// </summary>
    public static class CardsApi
    {
        /// <summary>Card size in pixels: 900 x 1260.</summary>
        public static int Width => CardCodec.Width;
        public static int Height => CardCodec.Height;

        /// <summary>A fresh card code for meta.json's <c>cardId</c>.</summary>
        public static string NewCode() => CardLibrary.NewCode();

        /// <summary>
        /// Builds the card PNG: <paramref name="rgba"/> is the card picture (8-bit RGBA, rows top to bottom,
        /// <see cref="Width"/> x <see cref="Height"/>), the rest is what the card carries. In <paramref name="npcJson"/>
        /// the portrait is "portrait.png" and custom layer files are "layers/&lt;name&gt;.png", matching
        /// <paramref name="layers"/>. Throws with a readable message when the data does not fit.
        /// </summary>
        public static byte[] WriteCard(byte[] rgba, string npcJson, string metaJson, byte[] portrait, Dictionary<string, byte[]> layers)
        {
            var contents = new CardContents { NpcJson = npcJson, MetaJson = metaJson, Portrait = portrait };
            if (layers != null) foreach (var kv in layers) contents.Layers[kv.Key] = kv.Value;
            byte[] png = CardCodec.Write(rgba, CardCodec.Width, CardCodec.Height, contents);
            Core.Log?.Msg($"Card written: {png.Length / 1024} KB, hash {CardCodec.ContentHash(contents).Substring(0, 12)}.");
            return png;
        }

        /// <summary>Content hash of what a card would carry (meta.json excluded): equal hash = same card.</summary>
        public static string ContentHash(string npcJson, byte[] portrait, Dictionary<string, byte[]> layers)
        {
            var contents = new CardContents { NpcJson = npcJson, Portrait = portrait };
            if (layers != null) foreach (var kv in layers) contents.Layers[kv.Key] = kv.Value;
            return CardCodec.ContentHash(contents);
        }

        /// <summary>
        /// Reads a card. JSON: <c>{ ok, error, message, contentHash, npc, meta, portrait (base64 or null),
        /// layers: { name: base64 } }</c>.
        /// </summary>
        public static string ReadCard(byte[] png)
        {
            CardReadResult r = CardCodec.Read(png);
            if (!r.Ok)
                return new JObject { ["ok"] = false, ["error"] = r.Error.ToString(), ["message"] = r.MessageKey == null ? r.Message : L10n.T(r.MessageKey, r.MessageArgs ?? new object[0]) }.ToString();
            var layers = new JObject();
            foreach (var kv in r.Contents.Layers) layers[kv.Key] = Convert.ToBase64String(kv.Value);
            return new JObject
            {
                ["ok"] = true,
                ["contentHash"] = r.ContentHash,
                ["npc"] = JObject.Parse(r.Contents.NpcJson),
                ["meta"] = string.IsNullOrWhiteSpace(r.Contents.MetaJson) ? null : JObject.Parse(r.Contents.MetaJson),
                ["portrait"] = r.Contents.Portrait == null ? null : Convert.ToBase64String(r.Contents.Portrait),
                ["layers"] = layers,
            }.ToString();
        }

        /// <summary>Installs a card PNG. JSON: <c>{ ok, alreadyInstalled, replaced, code, name, npcId, error, message, pendingRestart }</c>.</summary>
        public static string Import(byte[] png, string sourceName) => ToJson(CardLibrary.Import(png, sourceName));

        /// <summary>Installs a card PNG file (see <see cref="Import"/>).</summary>
        public static string ImportFile(string path) => ToJson(CardLibrary.ImportFile(path));

        /// <summary>
        /// Names the calling mod to NPC Vault: vault requests started until the scope is disposed send
        /// "Personnel/&lt;version&gt; &lt;product&gt;" as their User-Agent. <paramref name="product"/> is one token like
        /// "NPCCards/1.0.0". <c>using (CardsApi.Caller("NPCCards/1.0.0")) CardsApi.VaultInstall(code, done);</c>
        /// </summary>
        public static IDisposable Caller(string product)
        {
            if (string.IsNullOrWhiteSpace(product) || product.Length > 64 || product.Any(ch => ch <= ' ' || ch > '~' || ch == '(' || ch == ')'))
            {
                Core.Log?.Warning($"CardsApi.Caller: '{product}' is not a User-Agent product token like 'MyMod/1.0.0'; requests go out as Personnel's own.");
                return VaultClient.CallerScope(null);
            }
            return VaultClient.CallerScope(product);
        }

        /// <summary>
        /// Installed cards as a JSON array of <c>{ code, name, role, creator, contentHash, npcId, importedAt, basedOn,
        /// source }</c>. <c>source</c> says how the card came in: "vault &lt;code&gt;", "inbox &lt;code&gt;" (sent from the
        /// website), or a file name for the import folder.
        /// </summary>
        public static string List() => new JArray(CardLibrary.List().Select(c => new JObject
        {
            ["code"] = c.Code, ["name"] = c.Name, ["role"] = c.Role, ["creator"] = c.Creator, ["contentHash"] = c.ContentHash,
            ["npcId"] = c.NpcId, ["importedAt"] = c.ImportedAt == default ? null : c.ImportedAt.ToString("o"), ["basedOn"] = c.BasedOn,
            ["source"] = c.Source, ["replaces"] = c.Replaces,
        })).ToString();

        /// <summary>
        /// Sets which vanilla NPC an installed card takes over (<paramref name="vanillaId"/>), or makes it a new NPC
        /// again (null or ""). JSON: <c>{ ok, error, superseded: [{ target, pack, npcId, name, code }], pendingRestart }</c>.
        /// <c>superseded</c> lists the entries that replaced the same NPC before and no longer do.
        /// </summary>
        public static string SetReplacement(string code, string vanillaId)
        {
            string err = CardLibrary.SetReplacement(code, vanillaId, out var superseded);
            return new JObject
            {
                ["ok"] = err == null, ["error"] = err, ["superseded"] = Entries(superseded), ["pendingRestart"] = CardLibrary.PendingRestart,
            }.ToString();
        }

        /// <summary>
        /// Takes a vanilla NPC away from every pack entry but <paramref name="keepPack"/>/<paramref name="keepId"/>
        /// (one replacement per vanilla NPC). JSON array of the changed entries.
        /// </summary>
        public static string ReleaseTarget(string vanillaId, string keepPack, string keepId) => Entries(CardLibrary.ReleaseTarget(vanillaId, keepPack, keepId)).ToString();

        /// <summary>Every pack entry on disk that takes over a vanilla NPC: JSON array of <c>{ target, pack, npcId, name, code }</c>.</summary>
        public static string Replacements() => Entries(CardLibrary.Replacements()).ToString();

        /// <summary>
        /// Why a vanilla NPC cannot be replaced ("a story NPC", ...), or null when it can. Personify uses it to grey out
        /// targets.
        /// </summary>
        public static string BlockReason(string vanillaId) => global::Personnel.Replacements.ReplacementRules.BlockReason(vanillaId);

        private static JArray Entries(IEnumerable<CardLibrary.ReplacementEntry> list) => new JArray((list ?? Enumerable.Empty<CardLibrary.ReplacementEntry>()).Select(s => new JObject
        {
            ["target"] = s.Target, ["pack"] = s.Pack, ["npcId"] = s.NpcId, ["name"] = s.Name, ["code"] = s.Code,
        }));

        public static bool Remove(string code) => CardLibrary.Remove(code);

        /// <summary>True once cards changed since the game started; a restart applies them.</summary>
        public static bool PendingRestart() => CardLibrary.PendingRestart;

        /// <summary>Folder whose PNGs install at the next start.</summary>
        public static string ImportFolder() => CardLibrary.ImportDir;

        /// <summary>JSON <c>{ connected, userName, baseUrl }</c>.</summary>
        public static string VaultState() => new JObject
        {
            ["connected"] = VaultClient.IsConnected, ["userName"] = VaultClient.UserName, ["baseUrl"] = VaultClient.BaseUrl,
        }.ToString();

        /// <summary>Starts the device link; <paramref name="onUpdate"/> gets JSON <c>{ state, userCode, verifyUrl, userName, message }</c>.</summary>
        public static void VaultConnect(Action<string> onUpdate) => VaultClient.BeginConnect(s => onUpdate?.Invoke(new JObject
        {
            ["state"] = s.State.ToString().ToLowerInvariant(), ["userCode"] = s.UserCode, ["verifyUrl"] = s.VerifyUrl,
            ["userName"] = s.UserName, ["message"] = s.Message,
        }.ToString()));

        public static void VaultDisconnect(Action<bool> done) => VaultClient.Disconnect(done);

        /// <summary>GET a vault API path; <paramref name="done"/> gets (ok, body or error text).</summary>
        public static void VaultGet(string pathAndQuery, Action<bool, string> done) => VaultClient.GetJson(pathAndQuery, done);

        /// <summary>Downloads and installs a vault card; <paramref name="done"/> gets the <see cref="Import"/> JSON.</summary>
        public static void VaultInstall(string code, Action<string> done) => VaultClient.Install(code, r => done?.Invoke(ToJson(r)));

        /// <summary>Publishes a card; <paramref name="done"/> gets JSON <c>{ ok, duplicate, code, url, message }</c>.</summary>
        public static void VaultUpload(byte[] png, Action<string> done) => VaultClient.Upload(png, r => done?.Invoke(new JObject
        {
            ["ok"] = r.Ok, ["duplicate"] = r.Duplicate, ["code"] = r.Code, ["url"] = r.Url, ["message"] = r.Message,
        }.ToString()));

        private static string ToJson(CardImportResult r) => new JObject
        {
            ["ok"] = r.Ok, ["alreadyInstalled"] = r.AlreadyInstalled, ["replaced"] = r.Replaced, ["code"] = r.Code,
            ["name"] = r.Name, ["npcId"] = r.NpcId, ["error"] = r.Ok ? null : r.Error.ToString(), ["message"] = r.Message,
            ["pendingRestart"] = CardLibrary.PendingRestart,
        }.ToString();
    }
}
