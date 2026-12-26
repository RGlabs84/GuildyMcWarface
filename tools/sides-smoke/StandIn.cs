extern alias smoothbrain;
using System;
using System.Collections.Generic;
using System.Linq;
using GuildyMcWarface.Sides;
using HarmonyLib;
using UnityEngine;

namespace SidesSmoke
{
    // Nobody can join a smoke, so the players are STAND-INS: a real ZNetPeer in the server's own list, on a socket that goes nowhere and writes down what it
    // was sent, with a real character ZDO. What a player's game would send is put into the peer's own ZRpc as bytes (HandlePackage), so it takes the very
    // way a message from the network takes: the same handlers, the same patches, the same connection behind it.
    internal sealed class StandInSocket : ISocket
    {
        private readonly string _host;
        public readonly List<byte[]> Sent = new List<byte[]>();
        public StandInSocket(string host) { _host = host; }
        public bool IsConnected() => true;
        public void Send(ZPackage pkg) { Sent.Add(pkg.GetArray()); if (Sent.Count > 4000) Sent.RemoveRange(0, 2000); }
        public ZPackage Recv() => null;
        public int GetSendQueueSize() => 0;
        public int GetCurrentSendRate() => 0;
        public bool IsHost() => false;
        public void Dispose() { }
        public bool GotNewData() => false;
        public void Close() { }
        public string GetEndPointString() => _host;
        public void GetAndResetStats(out int totalSent, out int totalRecv) { totalSent = 0; totalRecv = 0; }
        public void GetConnectionQuality(out float localQuality, out float remoteQuality, out int ping, out float outByteSec, out float inByteSec) { localQuality = remoteQuality = 1f; ping = 0; outByteSec = inByteSec = 0f; }
        public ISocket Accept() => null;
        public int GetHostPort() => 0;
        public bool Flush() => true;
        public string GetHostName() => _host;
        public void VersionMatch() { }
    }

    internal sealed class StandIn
    {
        internal static readonly List<StandIn> All = new List<StandIn>();
        internal ZNetPeer Peer;
        internal StandInSocket Socket;
        internal ZDO Character;
        internal string Account, Name;
        internal long PlayerId;

        internal static StandIn Join(int number, string name, Vector3 at, int character = 0)
        {
            string host = (76561190000000000L + number).ToString();
            var s = new StandIn { Name = name, Account = "Steam_" + host, Socket = new StandInSocket(host), PlayerId = 70000 + number * 10 + character };
            s.Peer = new ZNetPeer(s.Socket, false) { m_uid = 910000 + number * 10 + character, m_playerName = name, m_playerID = s.PlayerId, m_refPos = at };
            int player = "Player".GetStableHashCode();
            ZDO z = ZDOMan.instance.CreateNewZDO(at, player);
            z.SetPrefab(player);
            z.Persistent = true;          // a server that also builds the objects near its players (the pack has one) would throw its own unsaved copy away
            z.Set(ZDOVars.s_playerID, s.PlayerId);
            z.Set(ZDOVars.s_playerName, name);
            z.SetOwner(s.Peer.m_uid);
            s.Character = z;
            s.Peer.m_characterID = z.m_uid;
            // what this server registers on every new connection, as far as this test needs it
            SidesServer.Register(s.Peer);
            if (AccessTools.TypeByName("Guilds.GuildList") != null) RegisterGuilds(s.Peer);
            s.Peer.m_rpc.Register<string>("RPC_RemoteCommand", ZNet.instance.RPC_RemoteCommand);
            s.Peer.m_rpc.Register<ZPackage>("RoutedRPC", ZRoutedRpc.instance.RPC_RoutedRPC);
            ZNet.instance.m_peers.Add(s.Peer);
            ZNet.instance.UpdatePlayerList();
            All.Add(s);
            return s;
        }

        private static void RegisterGuilds(ZNetPeer peer) => smoothbrain::Guilds.GuildList.GuildListManipulationListener.Postfix(ZNet.instance, peer);

        internal void Leave()
        {
            ZNet.instance.m_peers.Remove(Peer);
            Character.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(Character);
            ZNet.instance.UpdatePlayerList();
            All.Remove(this);
        }

        internal void Go(Vector3 at) { Character.SetPosition(at); Peer.m_refPos = at; }
        internal bool There => Character.IsValid() && ZDOMan.instance.GetZDO(Peer.m_characterID) == Character;

        /// <summary>As if this player's game had sent it.</summary>
        internal void Send(string method, params object[] args)
        {
            var p = new ZPackage();
            p.Write(method.GetStableHashCode());
            ZRpc.Serialize(args, ref p);
            p.SetPos(0);
            Peer.m_rpc.HandlePackage(p);
        }

        /// <summary>Everything this player's game was sent under a name, newest last.</summary>
        internal List<ZPackage> Got(string method)
        {
            int hash = method.GetStableHashCode();
            var list = new List<ZPackage>();
            foreach (byte[] b in Socket.Sent)
            {
                if (b.Length < 4 || BitConverter.ToInt32(b, 0) != hash) continue;
                var p = new ZPackage(b);
                p.ReadInt();
                list.Add(p);
            }
            return list;
        }

        /// <summary>Walks through a portal: asks, and reads the answer.</summary>
        internal (Verdict verdict, Side side, Vector3 home, float yaw) Ask(Side gate)
        {
            SidesServer.LastAsk.Clear();                       // the one request a second is checked on its own
            int before = Got(SidesServer.AnswerRpc).Count;
            Send(SidesServer.AskRpc, (int)gate);
            List<ZPackage> got = Got(SidesServer.AnswerRpc);
            if (got.Count != before + 1) return ((Verdict)(-1), Side.None, Vector3.zero, 0f);
            ZPackage p = got.Last().ReadPackage();
            return ((Verdict)p.ReadInt(), (Side)p.ReadInt(), p.ReadVector3(), p.ReadSingle());
        }
    }
}
