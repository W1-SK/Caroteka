using System.Net;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Health;

// The default factory points at a closed port, so no container is needed here.
public class UnreachableDatabaseReadinessTests(CarotekaApiFactory factory) : IClassFixture<CarotekaApiFactory>
{
    [Fact]
    public async Task Ready_endpoint_is_unhealthy_when_database_is_unreachable()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }
}
