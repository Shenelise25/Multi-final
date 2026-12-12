using System;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LighthouseDefense
{
    internal enum LighthouseRole { Listen, Dedicated, Client }

    public struct JoinLighthouse : IBroadcast
    {
        public int protocol;
    }

    public struct LighthouseCommand : IBroadcast
    {
        public uint sequence;
        public Vector2 move;
        public Vector2 aim;
        public bool fire;
        public bool revive;
        public bool dash;
        public bool jump;
        public bool melee;
        public bool reload;
        public bool taunt;
        public int select;
        public int shop;
    }

    public struct LighthouseSnapshot : IBroadcast
    {
        public int slot;
        public int players;
        public int rejections;
        public bool dedicated;
        public string frame;
    }

    internal sealed class LighthouseLink : IDisposable
    {
        public const int DefaultPort = 47741;
        private const int ProtocolVersion = 5;
        private const int Slots = 2;
        private readonly NetworkManager network;
        private readonly SinglePrefabObjects prefabs;
        private readonly NetworkConnection[] peers = new NetworkConnection[Slots];
        private readonly HeroInput[] inputs = new HeroInput[Slots];
        private readonly uint[] lastSequence = new uint[Slots];
        private readonly float[] inputAt = new float[Slots];
        private uint nextSequence;
        private bool disposed;
        private int rejected;
        private LighthouseRole role;

        public Action<LighthouseSnapshot> SnapshotReceived;
        public int Players => (peers[0] != null ? 1 : 0) + (peers[1] != null ? 1 : 0);
        public int Rejections => rejected;
        public bool HasPlayer(int slot) => peers[slot] != null;
        public string Error { get; private set; }
        public long RoundTripTime => network.TimeManager.RoundTripTime;
        public bool LatencyEnabled => network.TransportManager.LatencySimulator.GetEnabled();

        public LighthouseLink()
        {
            var root = new GameObject("FishNet • Fener Nöbeti");
            root.SetActive(false);
            root.AddComponent<Tugboat>();
            network = root.AddComponent<NetworkManager>();
            prefabs = ScriptableObject.CreateInstance<SinglePrefabObjects>();
            network.SpawnablePrefabs = prefabs;
            root.SetActive(true);

            network.ServerManager.SetStartOnHeadless(false);
            network.TransportManager.Transport.SetMaximumClients(Slots);
            network.ServerManager.RegisterBroadcast<JoinLighthouse>(RegisterPlayer);
            network.ServerManager.RegisterBroadcast<LighthouseCommand>(ReceiveCommand);
            network.ServerManager.OnRemoteConnectionState += OnRemoteState;
            network.ServerManager.OnServerConnectionState += OnServerState;
            network.ClientManager.RegisterBroadcast<LighthouseSnapshot>(ReceiveSnapshot);
            network.ClientManager.OnAuthenticated += SendHello;
            network.ClientManager.OnClientConnectionState += OnClientState;
        }

        public void Open(LighthouseRole mode, string address, ushort port)
        {
            role = mode;
            if (mode != LighthouseRole.Client && !network.ServerManager.StartConnection(port))
            {
                Error = "Sunucu başlatılamadı. Portu kontrol et.";
                return;
            }

            if (mode != LighthouseRole.Dedicated &&
                !network.ClientManager.StartConnection(mode == LighthouseRole.Listen ? "127.0.0.1" : address, port))
                Error = "Bağlantı başlatılamadı. IP adresini ve portu kontrol et.";
        }

        public void ToggleLatency()
        {
            var simulator = network.TransportManager.LatencySimulator;
            simulator.SetLatency(150);
            simulator.SetEnabled(!simulator.GetEnabled());
        }

        public void SendInput(HeroInput input)
        {
            if (!network.ClientManager.Connection.IsAuthenticated)
                return;
            network.ClientManager.Broadcast(new LighthouseCommand
            {
                sequence = ++nextSequence,
                move = input.move,
                aim = input.aim,
                fire = input.fire,
                revive = input.revive,
                dash = input.dash,
                jump = input.jump,
                melee = input.melee,
                reload = input.reload,
                taunt = input.taunt,
                select = input.select,
                shop = input.shop
            });
        }

        public HeroInput ReadInput(int slot)
        {
            HeroInput input = Time.unscaledTime - inputAt[slot] <= .5f ? inputs[slot] : default;
            // Taps act once even though the packet is reused for several server ticks.
            inputs[slot].dash = inputs[slot].jump = inputs[slot].melee = false;
            inputs[slot].reload = inputs[slot].taunt = false;
            inputs[slot].select = inputs[slot].shop = 0;
            return input;
        }

        public void RemoveInactivePeers()
        {
            for (int i = 0; i < Slots; i++)
            {
                NetworkConnection peer = peers[i];
                if (peer == null || IsLocalHost(peer) || Time.unscaledTime - inputAt[i] <= 6f)
                    continue;
                ReleaseSlot(i);
                peer.Disconnect(true);
            }
        }

        public void SendFrame(MatchFrame frame)
        {
            string json = JsonUtility.ToJson(frame);
            int playerCount = Players;
            for (int i = 0; i < Slots; i++)
            {
                NetworkConnection peer = peers[i];
                if (peer == null || IsLocalHost(peer))
                    continue;
                peer.Broadcast(new LighthouseSnapshot
                {
                    slot = i,
                    players = playerCount,
                    rejections = rejected,
                    dedicated = role == LighthouseRole.Dedicated,
                    frame = json
                });
            }
        }

        private void SendHello()
        {
            network.ClientManager.Broadcast(new JoinLighthouse { protocol = ProtocolVersion });
        }

        private void RegisterPlayer(NetworkConnection connection, JoinLighthouse request, Channel channel)
        {
            if (Array.IndexOf(peers, connection) >= 0)
                return;

            int slot = IsLocalHost(connection) ? 0 : role == LighthouseRole.Listen ? 1 : Array.IndexOf(peers, null);
            if (request.protocol != ProtocolVersion || slot < 0 || peers[slot] != null)
            {
                connection.Disconnect(true);
                return;
            }

            peers[slot] = connection;
            lastSequence[slot] = 0;
            inputs[slot] = default;
            inputAt[slot] = Time.unscaledTime;
            Debug.Log($"Lighthouse player joined slot {slot + 1} ({role}).");
        }

        private bool IsLocalHost(NetworkConnection connection) =>
            role == LighthouseRole.Listen && network.ClientManager.Connection.IsAuthenticated &&
            connection.ClientId == network.ClientManager.Connection.ClientId;

        private void ReceiveCommand(NetworkConnection connection, LighthouseCommand command, Channel channel)
        {
            int slot = Array.IndexOf(peers, connection);
            if (slot < 0 || IsLocalHost(connection) || command.sequence <= lastSequence[slot])
                return;

            lastSequence[slot] = command.sequence;
            if (!ValidDirection(command.move))
            {
                rejected++;
                inputs[slot] = default;
                Debug.Log($"Lighthouse server rejected an invalid movement request from slot {slot + 1}.");
                return;
            }

            // Only intent reaches the match: speeds, cooldowns and damage are decided by the server.
            // A shot needs a unit aim direction; anything else is dropped instead of firing.
            // Taps are merged with any not yet consumed, so two packets in one server frame lose nothing.
            bool aimed = LighthouseMatch.ValidAim(command.aim);
            HeroInput previous = inputs[slot];
            inputs[slot] = new HeroInput
            {
                move = command.move, aim = aimed ? command.aim : Vector2.zero, fire = command.fire && aimed,
                revive = command.revive,
                dash = command.dash || previous.dash, jump = command.jump || previous.jump,
                melee = command.melee || previous.melee, reload = command.reload || previous.reload,
                taunt = command.taunt || previous.taunt,
                select = command.select > 0 && command.select <= LighthouseMatch.WeaponCount ? command.select : previous.select,
                shop = command.shop > 0 && command.shop <= LighthouseMatch.ShopRepair ? command.shop : previous.shop
            };
            inputAt[slot] = Time.unscaledTime;
        }

        private static bool ValidDirection(Vector2 value) =>
            !float.IsNaN(value.x) && !float.IsNaN(value.y) &&
            !float.IsInfinity(value.x) && !float.IsInfinity(value.y) &&
            value.sqrMagnitude <= 1.01f;

        private void ReceiveSnapshot(LighthouseSnapshot state, Channel channel)
        {
            if (role == LighthouseRole.Client)
                SnapshotReceived?.Invoke(state);
        }

        private void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Stopped)
                return;
            int slot = Array.IndexOf(peers, connection);
            if (slot >= 0)
                ReleaseSlot(slot);
        }

        private void ReleaseSlot(int slot)
        {
            peers[slot] = null;
            inputs[slot] = default;
            Debug.Log($"Lighthouse player left slot {slot + 1}.");
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (!disposed && args.ConnectionState == LocalConnectionState.Stopped)
                Error = "Sunucu kapandı.";
        }

        private void OnClientState(ClientConnectionStateArgs args)
        {
            if (!disposed && role != LighthouseRole.Dedicated && args.ConnectionState == LocalConnectionState.Stopped)
                Error = "Sunucu bağlantısı kapandı. Yeniden katılabilirsin.";
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            // On application quit Unity may already have destroyed the network object.
            if (!network)
                return;
            if (network.ClientManager.Started)
                network.ClientManager.StopConnection();
            if (network.ServerManager.Started)
                network.ServerManager.StopConnection(true);
            Object.Destroy(network.gameObject);
            Object.Destroy(prefabs);
        }
    }
}
