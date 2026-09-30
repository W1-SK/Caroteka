using System.Net;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Health;

public class LivenessTests(CarotekaApiFactory factory) : IClassFixture<CarotekaApiFactory>
{
    [Fact]
    public async Task Live_endpoint_is_healthy_without_database()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Ready_endpoint_is_unhealthy_when_database_is_unreachable()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }
}
