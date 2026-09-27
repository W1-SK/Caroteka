using System.Net;
using System.Net.Sockets;

namespace Caroteka.Api.Infrastructure.Security;

public static class ClientPartitionKey
{
    private const string Unknown = "unknown";

    public static string From(HttpContext context) => From(context.Connection.RemoteIpAddress);

    public static string From(IPAddress? address)
    {
        if (address is null)
        {
            return Unknown;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // A single client usually owns a whole /64, so per-address buckets would be trivial to rotate around.
            var bytes = address.GetAddressBytes();
            Array.Clear(bytes, 8, 8);
            return new IPAddress(bytes) + "/64";
        }

        return address.ToString();
    }
}
