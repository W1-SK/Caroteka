using System.Net;
using Caroteka.Api.Infrastructure.Security;

namespace Caroteka.Tests.Unit.Security;

public class ClientPartitionKeyTests
{
    [Fact]
    public void Uses_ipv4_address_as_is()
    {
        ClientPartitionKey.From(IPAddress.Parse("203.0.113.7")).ShouldBe("203.0.113.7");
    }

    [Fact]
    public void Maps_ipv4_mapped_ipv6_to_ipv4()
    {
        ClientPartitionKey.From(IPAddress.Parse("::ffff:203.0.113.7")).ShouldBe("203.0.113.7");
    }

    [Fact]
    public void Groups_ipv6_addresses_by_64_bit_prefix()
    {
        var first = ClientPartitionKey.From(IPAddress.Parse("2001:db8:1:2::1"));
        var second = ClientPartitionKey.From(IPAddress.Parse("2001:db8:1:2:ffff:ffff:ffff:ffff"));
        var otherPrefix = ClientPartitionKey.From(IPAddress.Parse("2001:db8:1:3::1"));

        first.ShouldBe("2001:db8:1:2::/64");
        second.ShouldBe(first);
        otherPrefix.ShouldNotBe(first);
    }

    [Fact]
    public void Falls_back_to_shared_bucket_without_address()
    {
        ClientPartitionKey.From((IPAddress?)null).ShouldBe("unknown");
    }
}
