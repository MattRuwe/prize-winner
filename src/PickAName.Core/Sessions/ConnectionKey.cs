using System.Net;
using System.Net.Sockets;

namespace PickAName.Core.Sessions;

/// <summary>
/// Which internet connection a wrong code came from (data entity WrongCodeCount.connection,
/// CAP-04-BR-16; join-code plan A5). Never logged, shown or put in an activity event.
/// </summary>
public static class ConnectionKey
{
    /// <summary>The one key shared by requests with no address.</summary>
    public const string Unknown = "unknown";

    /// <summary>
    /// An IPv4 address as it is, also when it arrives mapped into IPv6. Any other IPv6 address is cut to its
    /// first 64 bits: one home or phone holds the whole /64, so a script could otherwise change address for
    /// every guess.
    /// </summary>
    public static string For(IPAddress? address)
    {
        if (address is null)
        {
            return Unknown;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var network = address.GetAddressBytes();
        Array.Clear(network, 8, 8);
        return new IPAddress(network) + "/64";
    }
}
