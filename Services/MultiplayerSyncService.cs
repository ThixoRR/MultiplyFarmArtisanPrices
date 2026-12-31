using System;
using System.Linq;
using MultiplyFarmArtisanPrices.Models;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace MultiplyFarmArtisanPrices.Services
{
    /// <summary>Handles Co-op host-to-farmhand configuration synchronization over SMAPI multiplayer messaging.</summary>
    internal sealed class MultiplayerSyncService
    {
        private const string SyncConfigMessageType = "SyncConfig";
        private const string RequestConfigMessageType = "RequestConfig";

        private readonly IModHelper Helper;
        private readonly IMonitor Monitor;
        private readonly IManifest Manifest;
        private readonly PriceConfigManager ConfigManager;

        public event Action? HostConfigSynced;

        public MultiplayerSyncService(
            IModHelper helper,
            IMonitor monitor,
            IManifest manifest,
            PriceConfigManager configManager
        )
        {
            this.Helper = helper;
            this.Monitor = monitor;
            this.Manifest = manifest;
            this.ConfigManager = configManager;
        }

        public void RequestConfigFromHostIfNeeded()
        {
            if (Context.IsMainPlayer || Context.IsSplitScreen || this.ConfigManager.IsHostSynced)
                return;

            long hostId = Game1.MasterPlayer.UniqueMultiplayerID;
            IMultiplayerPeer? hostPeer = this.Helper.Multiplayer.GetConnectedPlayer(hostId);
            if (hostPeer?.GetMod(this.Manifest.UniqueID) is not null)
            {
                this.Helper.Multiplayer.SendMessage(
                    message: true,
                    messageType: RequestConfigMessageType,
                    modIDs: new[] { this.Manifest.UniqueID },
                    playerIDs: new[] { hostId }
                );
            }
            else
            {
                this.Monitor.Log(
                    "Connected to a host without Multiply Farm & Artisan Prices. Shipping bin prices will follow the host (vanilla), while direct shop previews/sales use your local config.",
                    LogLevel.Info
                );
            }
        }

        public void OnPeerConnected(PeerConnectedEventArgs e)
        {
            if (!Context.IsMainPlayer || e.Peer.IsSplitScreen)
                return;

            if (e.Peer.GetMod(this.Manifest.UniqueID) is not null)
            {
                this.SendActiveConfigToPeers(new[] { e.Peer.PlayerID });
                this.Monitor.Log($"Synced price configuration to connected farmhand (ID: {e.Peer.PlayerID}).", LogLevel.Info);
            }
            else
            {
                this.Monitor.Log(
                    $"Farmhand (ID: {e.Peer.PlayerID}) joined without Multiply Farm & Artisan Prices. Shipping bin totals will still use your multiplier, but direct shop sales by that player will use vanilla prices.",
                    LogLevel.Info
                );
            }
        }

        public void OnModMessageReceived(ModMessageReceivedEventArgs e)
        {
            if (e.FromModID != this.Manifest.UniqueID)
                return;

            if (e.Type == RequestConfigMessageType && Context.IsMainPlayer)
            {
                this.SendActiveConfigToPeers(new[] { e.FromPlayerID });
                return;
            }

            if (e.Type == SyncConfigMessageType && !Context.IsMainPlayer)
            {
                IMultiplayerPeer? senderPeer = this.Helper.Multiplayer.GetConnectedPlayer(e.FromPlayerID);
                bool isFromHost =
                    senderPeer?.IsHost == true ||
                    (Game1.MasterPlayer is not null && e.FromPlayerID == Game1.MasterPlayer.UniqueMultiplayerID);

                if (!isFromHost)
                    return;

                PricingSettings? payload = e.ReadAs<PricingSettings>();
                if (payload is null)
                    return;

                this.ConfigManager.ApplyHostSyncedSettings(payload);
                this.Monitor.Log("Synced price configuration from multiplayer host. Local config.json is unchanged.", LogLevel.Info);
                this.HostConfigSynced?.Invoke();
            }
        }

        public void BroadcastToFarmhands()
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer || !Context.IsMultiplayer)
                return;

            long[] recipients = this.Helper.Multiplayer
                .GetConnectedPlayers()
                .Where(p => !p.IsSplitScreen && p.GetMod(this.Manifest.UniqueID) is not null)
                .Select(p => p.PlayerID)
                .ToArray();

            if (recipients.Length == 0)
                return;

            this.SendActiveConfigToPeers(recipients);
            this.Monitor.Log($"Broadcast updated price configuration to {recipients.Length} connected farmhand(s).", LogLevel.Info);
        }

        public int GetSyncedFarmhandCount()
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer || !Context.IsMultiplayer)
                return 0;

            return this.Helper.Multiplayer
                .GetConnectedPlayers()
                .Count(p => !p.IsSplitScreen && p.GetMod(this.Manifest.UniqueID) is not null);
        }

        private void SendActiveConfigToPeers(long[] playerIds)
        {
            this.Helper.Multiplayer.SendMessage(
                message: this.ConfigManager.ActiveSettings.Clone(),
                messageType: SyncConfigMessageType,
                modIDs: new[] { this.Manifest.UniqueID },
                playerIDs: playerIds
            );
        }
    }
}
