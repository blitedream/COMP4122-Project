using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace KitchenRumble.Pvp
{
    internal static class LanHostAddress
    {
        static readonly string[] LocalVirtualAdapters =
        {
            "vmware network adapter", "vmware virtual ethernet adapter", "host-only", "host only",
            "vethernet (default switch)", "vethernet (wsl", "wi-fi direct", "vpn", "tap-windows",
            "wintun", "wireguard", "tailscale", "zerotier", "hamachi", "loopback"
        };

        internal static string Find()
        {
            IPAddress preferred = DefaultRouteAddress();
            IPAddress best = null;
            int bestScore = -1;
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                    var type = adapter.NetworkInterfaceType;
                    if (type != NetworkInterfaceType.Ethernet && type != NetworkInterfaceType.Wireless80211
                        && type != NetworkInterfaceType.GigabitEthernet && type != NetworkInterfaceType.FastEthernetT) continue;
                    string name = adapter.Name + " " + adapter.Description;
                    if (LocalVirtualAdapters.Any(marker => name.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0)) continue;

                    var properties = adapter.GetIPProperties();
                    bool hasGateway = properties.GatewayAddresses.Any(g => UsableIPv4(g.Address));
                    foreach (var unicast in properties.UnicastAddresses)
                    {
                        IPAddress ip = unicast.Address;
                        if (!UsableIPv4(ip)) continue;
                        int score = (ip.Equals(preferred) ? 2 : 0) + (hasGateway ? 1 : 0);
                        if (score <= bestScore) continue;
                        best = ip;
                        bestScore = score;
                    }
                }
            }
            catch (NetworkInformationException) { }
            catch (NotImplementedException) { }
            catch (PlatformNotSupportedException) { }
            return best?.ToString();
        }

        static bool UsableIPv4(IPAddress ip)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) return false;
            var bytes = ip.GetAddressBytes();
            return bytes[0] != 0 && bytes[0] < 224 && !(bytes[0] == 169 && bytes[1] == 254);
        }

        static IPAddress DefaultRouteAddress()
        {
            // UDP Connect selects a local interface without sending a packet.
            try
            {
                using (var route = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    route.Connect(IPAddress.Parse("192.0.2.1"), 9);
                    return (route.LocalEndPoint as IPEndPoint)?.Address;
                }
            }
            catch (SocketException) { return null; }
        }
    }
}
