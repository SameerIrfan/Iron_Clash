using System;
using System.Net;
using System.Net.Sockets;

namespace IronClash.Core.Net
{
    /// <summary>
    /// A client's plain UDP connection to a server, polled from the game loop. Not encrypted: for development and local
    /// playtests. A public release needs an encrypted transport and sign-in checked by the server.
    /// </summary>
    public sealed class UdpLink : IPacketLink, IDisposable
    {
        readonly IPEndPoint _server;
        Socket _socket;
        readonly byte[] _buffer = new byte[2048];

        public UdpLink(string host, int port)
        {
            var addresses = Dns.GetHostAddresses(host);
            IPAddress v4 = null;
            foreach (var a in addresses) if (a.AddressFamily == AddressFamily.InterNetwork) { v4 = a; break; }
            if (v4 == null) throw new SocketException((int)SocketError.HostNotFound);
            _server = new IPEndPoint(v4, port);
            _socket = Open();
        }

        Socket Open()
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            try { s.Connect(_server); } // only this server's packets are let in
            catch { s.Dispose(); throw; }
            return s;
        }

        public void Reopen()
        {
            Socket fresh;
            try { fresh = Open(); }
            catch (SocketException) { return; } // no network at all yet: keep the old one
            _socket.Dispose();
            _socket = fresh;
        }

        public void Send(byte[] packet)
        {
            if (packet == null) return;
            try { _socket.Send(packet); }
            catch (SocketException) { } // a full buffer or a network change: the next packet carries the same inputs again
        }

        public byte[] Receive()
        {
            try
            {
                if (_socket.Available <= 0 && !_socket.Poll(0, SelectMode.SelectRead)) return null;
                int n = _socket.Receive(_buffer);
                var p = new byte[n];
                Array.Copy(_buffer, p, n);
                return p;
            }
            catch (SocketException) { return null; } // nothing waiting, or the server is not up yet
        }

        public void Dispose() => _socket.Dispose();
    }

    /// <summary>Wraps a link in a bad connection (both ways), for trying the game at a given ping and loss.</summary>
    public sealed class ConditionedLink : IPacketLink, IDisposable
    {
        readonly IPacketLink _inner;
        readonly BadLink _up, _down;
        readonly Func<double> _now;
        /// <summary>Nothing gets through in either direction (for trying a dropout).</summary>
        public bool Cut;

        public ConditionedLink(IPacketLink inner, Func<double> now, double pingSeconds, float loss, uint seed)
        {
            _inner = inner;
            _now = now;
            _up = new BadLink(pingSeconds / 2, pingSeconds * 0.1, loss, 0f, seed);
            _down = new BadLink(pingSeconds / 2, pingSeconds * 0.1, loss, 0f, seed + 1);
        }

        public void Send(byte[] packet)
        {
            if (!Cut) _up.Send(packet, _now());
            Flush();
        }

        public byte[] Receive()
        {
            Flush();
            byte[] p;
            while ((p = _inner.Receive()) != null) if (!Cut) _down.Send(p, _now());
            return _down.Receive(_now());
        }

        void Flush()
        {
            byte[] p;
            while ((p = _up.Receive(_now())) != null) _inner.Send(p);
        }

        public void Reopen() => _inner.Reopen();

        public void Dispose() => (_inner as IDisposable)?.Dispose();
    }
}
