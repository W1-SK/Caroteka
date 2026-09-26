using System.Net;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration;

public class HostSmokeTests(CarotekaApiFactory factory) : IClassFixture<CarotekaApiFactory>
{
    [Fact]
    public async Task Host_starts_and_returns_404_for_unknown_route()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/does-not-exist", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
